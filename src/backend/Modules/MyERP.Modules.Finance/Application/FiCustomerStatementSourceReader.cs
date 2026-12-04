using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Application;

/// <summary>Reads FI-owned Posted AR evidence within the caller's SQL Snapshot transaction.</summary>
internal sealed class FiCustomerStatementSourceReader(MyErpDbContext db)
{
    private const int KeyPageSize = 100;

    public async Task<IReadOnlyList<FiStatementMovement>> ReadVerifiedAsync(long companyId,
        long customerId, string currency, DateOnly through, CancellationToken token = default)
    {
        if (db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.Snapshot)
            throw new InvalidOperationException("Customer statement source requires a Snapshot transaction.");
        var sourceCount = await db.Set<SalesSource>().AsNoTracking().CountAsync(x => x.CompanyId == companyId
            && x.BusinessDate <= through && x.BaseCurrency == currency, token);
        var receivableCount = await db.Set<PostedReceivable>().AsNoTracking().CountAsync(x => x.CompanyId == companyId
            && x.PostingDate <= through && x.BaseCurrency == currency, token);
        var settlementSourceCount = await db.Set<CollectionSettlement>().AsNoTracking().CountAsync(x => x.CompanyId == companyId
            && x.BusinessDate <= through && x.BaseCurrency == currency, token);
        var rows = new List<FiStatementMovement>();
        var invoiceCount = 0;
        var creditCount = 0;
        var settlementCount = 0;
        long lastKeyId = 0;
        while (true)
        {
            var keys = await db.Set<GlSourceKey>().AsNoTracking().Where(x => x.CompanyId == companyId
                && x.Id > lastKeyId
                && ((x.SourceModule == "SD" && (x.SourceType == "Invoice" || x.SourceType == "Return"))
                    || (x.SourceModule == "FI" && x.SourceType == CollectionSettlement.CollectionWriteOffType)))
                .OrderBy(x => x.Id).Take(KeyPageSize).ToArrayAsync(token);
            if (keys.Length == 0) break;
            lastKeyId = keys[^1].Id;
            var keyIds = keys.Select(x => x.Id).ToArray();
            var journals = await db.Set<GlJournal>().AsNoTracking().Where(x => x.CompanyId == companyId
                && keyIds.Contains(x.SourceKeyId)).ToArrayAsync(token);
            var byKey = journals.GroupBy(x => x.SourceKeyId).ToDictionary(x => x.Key, x => x.ToArray());
            var journalIds = journals.Select(x => x.Id).ToArray();
            var sources = await db.Set<SalesSource>().AsNoTracking().Where(x => x.CompanyId == companyId
                && x.BusinessDate <= through && x.BaseCurrency == currency
                && journalIds.Contains(x.GlJournalId)).ToArrayAsync(token);
            var settlements = await db.Set<CollectionSettlement>().AsNoTracking().Where(x => x.CompanyId == companyId
                && x.BusinessDate <= through && x.BaseCurrency == currency
                && journalIds.Contains(x.GlJournalId)).ToArrayAsync(token);
            var receiptIds = settlements.Select(x => x.ReceiptId).ToArray();
            var receipts = await db.Set<CollectionReceipt>().AsNoTracking().Where(x => x.CompanyId == companyId
                && receiptIds.Contains(x.Id)).ToArrayAsync(token);
            var receiptById = receipts.ToDictionary(x => x.Id);
            var invoiceSourceIds = sources.Where(x => x.SourceType == SalesSourceType.Invoice)
                .Select(x => x.SourceId).ToArray();
            var receivableQuery = db.Set<PostedReceivable>().AsNoTracking().Where(x => x.CompanyId == companyId
                && x.PostingDate <= through && x.BaseCurrency == currency);
            var receivables = await receivableQuery.Where(x => x.SourceType == "Invoice"
                && invoiceSourceIds.Contains(x.SourceId)).ToListAsync(token);
            var uniqueReceivables = receivables.DistinctBy(x => x.Id).ToArray();
            var sourceByJournal = sources.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
            var arBySource = uniqueReceivables.GroupBy(x => (x.SourceType, x.SourceId))
                .ToDictionary(x => x.Key, x => x.ToArray());
            var settlementByJournal = settlements.GroupBy(x => x.GlJournalId)
                .ToDictionary(x => x.Key, x => x.ToArray());
            async Task<Dictionary<long, PostedReceivable>> LoadReceivablesAsync(IEnumerable<long> ids)
            {
                var result = new Dictionary<long, PostedReceivable>();
                foreach (var batch in BatchReceivableIds(ids))
                {
                    var found = await receivableQuery.Where(x => batch.Contains(x.Id)).ToArrayAsync(token);
                    foreach (var item in found) result[item.Id] = item;
                }
                return result;
            }
            foreach (var key in keys)
            {
            if (!byKey.TryGetValue(key.Id, out var matches) || matches.Length != 1)
            {
                // An unmatched key is not necessarily in the requested date range; a dated source is checked below.
                continue;
            }
            var journal = matches[0];
            if (journal.BusinessDate > through) continue;
            if (journal.BaseCurrency != currency) continue;
            if (journal.Status != GlJournalStatus.Posted) throw Incomplete();
            if (key.SourceModule == "SD")
            {
                if (!sourceByJournal.TryGetValue(journal.Id, out var sourceMatches)
                    || sourceMatches.Length != 1) throw Incomplete();
                var source = sourceMatches[0];
                if (source.SourceType.ToString() != key.SourceType || source.SourceId != key.SourceId
                    || source.SourceVersion != key.SourceVersion || source.Fingerprint != key.Fingerprint
                    || source.BusinessDate != journal.BusinessDate || source.BaseCurrency != currency
                    || source.CustomerId <= 0 || source.BaseGrossAmount <= 0m) throw Incomplete();
                if (source.SourceType == SalesSourceType.Invoice)
                {
                    invoiceCount++;
                    if (!arBySource.TryGetValue(("Invoice", source.SourceId), out var ar)
                        || ar.Length != 1 || ar[0].CustomerId != source.CustomerId
                        || ar[0].PostingDate != source.BusinessDate || ar[0].BaseCurrency != currency
                        || ar[0].OriginalBaseAmount != source.BaseGrossAmount) throw Incomplete();
                    if (source.CustomerId == customerId)
                        rows.Add(Movement(ar[0].Id, source, journal, FiStatementMovementKind.Charge,
                            ar[0].OriginalBaseAmount));
                }
                else
                {
                    creditCount++;
                    long lastLineId = 0;
                    var lineCount = 0;
                    decimal total = 0m;
                    while (true)
                    {
                        var lines = await db.Set<CreditAllocation>().AsNoTracking().Where(x => x.CompanyId == companyId
                            && x.CreditSourceId == source.Id && x.Id > lastLineId)
                            .OrderBy(x => x.Id).Take(KeyPageSize).ToArrayAsync(token);
                        if (lines.Length == 0) break;
                        lastLineId = lines[^1].Id;
                        lineCount += lines.Length;
                        var arById = await LoadReceivablesAsync(lines.Select(x => x.ReceivableId));
                        total = Sum([total, .. lines.Select(x => x.BaseGrossAmount)]);
                        foreach (var line in lines)
                        {
                            if (!arById.TryGetValue(line.ReceivableId, out var creditedAr)
                                || creditedAr.CustomerId != source.CustomerId) throw Incomplete();
                            if (source.CustomerId == customerId)
                                rows.Add(Movement(line.Id, source, journal, FiStatementMovementKind.Credit,
                                    line.BaseGrossAmount));
                        }
                    }
                    if (lineCount == 0 || total != source.BaseGrossAmount) throw Incomplete();
                }
            }
            else
            {
                settlementCount++;
                if (!settlementByJournal.TryGetValue(journal.Id, out var settlementMatches)
                    || settlementMatches.Length != 1) throw Incomplete();
                var settlement = settlementMatches[0];
                if (settlement.SourceType != key.SourceType || settlement.SourceId != key.SourceId
                    || settlement.SourceVersion != key.SourceVersion || settlement.Fingerprint != key.Fingerprint
                    || settlement.BusinessDate != journal.BusinessDate || settlement.BaseCurrency != currency
                    || !receiptById.TryGetValue(settlement.ReceiptId, out var receipt)
                    || receipt.CustomerId != settlement.CustomerId || receipt.BaseCurrency != currency)
                    throw Incomplete();
                long lastAllocationId = 0;
                var allocationCount = 0;
                decimal allocationTotal = 0m;
                while (true)
                {
                    var lines = await db.Set<CollectionAllocation>().AsNoTracking().Where(x => x.CompanyId == companyId
                        && x.SettlementId == settlement.Id && x.Id > lastAllocationId)
                        .OrderBy(x => x.Id).Take(KeyPageSize).ToArrayAsync(token);
                    if (lines.Length == 0) break;
                    lastAllocationId = lines[^1].Id;
                    allocationCount += lines.Length;
                    var arById = await LoadReceivablesAsync(lines.Select(x => x.ReceivableId));
                    allocationTotal = Sum([allocationTotal, .. lines.Select(x => x.Amount)]);
                    foreach (var line in lines)
                    {
                        if (line.ReceiptId != settlement.ReceiptId
                            || !arById.TryGetValue(line.ReceivableId, out var settledAr)
                            || settledAr.CustomerId != settlement.CustomerId) throw Incomplete();
                        if (settlement.CustomerId == customerId)
                            rows.Add(new FiStatementMovement(line.Id, companyId, customerId, currency,
                                settlement.BusinessDate, journal.CreatedAt, journal.Id,
                                FiStatementMovementKind.Allocation, line.Amount, true, "FI",
                                settlement.SourceId, journal.Id));
                    }
                }
                if (allocationCount == 0 || allocationTotal != settlement.TotalAmount) throw Incomplete();
            }
            }
        }
        if (invoiceCount + creditCount != sourceCount
            || settlementCount != settlementSourceCount || invoiceCount != receivableCount)
            throw Incomplete();
        return rows;
    }

    internal static IEnumerable<long[]> BatchReceivableIds(IEnumerable<long> ids)
    {
        var seen = new HashSet<long>();
        var batch = new List<long>(KeyPageSize);
        foreach (var id in ids)
        {
            if (!seen.Add(id)) continue;
            batch.Add(id);
            if (batch.Count != KeyPageSize) continue;
            yield return batch.ToArray();
            batch.Clear();
        }
        if (batch.Count > 0) yield return batch.ToArray();
    }

    private static FiStatementMovement Movement(long lineId, SalesSource source, GlJournal journal,
        FiStatementMovementKind kind, decimal amount) => new(lineId, source.CompanyId,
        source.CustomerId, source.BaseCurrency, source.BusinessDate, journal.CreatedAt, journal.Id,
        kind, amount, true, "SD", source.SourceId, journal.Id);

    private static decimal Sum(IEnumerable<decimal> values)
    {
        try { return values.Aggregate(0m, (sum, value) => checked(sum + value)); }
        catch (OverflowException) { throw Incomplete(); }
    }

    private static BusinessRuleException Incomplete() => new("FI.STATEMENT.SOURCE_INCOMPLETE",
        "Committed customer statement evidence is incomplete.");
}
