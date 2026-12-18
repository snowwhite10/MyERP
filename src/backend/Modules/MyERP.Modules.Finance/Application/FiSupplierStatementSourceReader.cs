using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Reads FI-owned Posted AP evidence within the caller's SQL Snapshot transaction (WU-FI-009a3, ADR-260).
/// A Posted purchase invoice payable is a positive charge; a Posted payment write-off allocation is negative.
/// Unapplied payments never enter AP (BR-FI-068). Any company source whose GL, FI source, payable or
/// allocation evidence disagrees rejects the whole capture instead of being counted as zero.
/// </summary>
internal sealed class FiSupplierStatementSourceReader(MyErpDbContext db)
{
    private const int KeyPageSize = 100;
    private const string PurchaseModule = PurchaseInvoiceAccountMapStore.PurchaseSourceModule;
    private const string PurchaseType = PurchaseInvoiceAccountMapStore.PurchaseInvoiceType;
    private const string WriteOffModule = PurchasePaymentAccountMapStore.PaymentSourceModule;
    private const string WriteOffType = PurchasePaymentSettlement.SettlementType;

    public async Task<IReadOnlyList<FiStatementMovement>> ReadVerifiedAsync(long companyId,
        long supplierId, string currency, DateOnly through, CancellationToken token = default)
        => await ReadVerifiedCoreAsync(companyId, supplierId, currency, through, token);

    /// <summary>Same verified FI evidence for every supplier, used by the AP detail owner.</summary>
    public async Task<IReadOnlyList<FiStatementMovement>> ReadAllVerifiedAsync(long companyId,
        string currency, DateOnly through, CancellationToken token = default)
        => await ReadVerifiedCoreAsync(companyId, null, currency, through, token);

    private async Task<IReadOnlyList<FiStatementMovement>> ReadVerifiedCoreAsync(long companyId,
        long? supplierId, string currency, DateOnly through, CancellationToken token)
    {
        if (db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.Snapshot)
            throw new InvalidOperationException("Supplier statement source requires a Snapshot transaction.");
        var sourceCount = await db.Set<PurchaseSource>().AsNoTracking().CountAsync(x => x.CompanyId == companyId
            && x.BusinessDate <= through && x.BaseCurrency == currency, token);
        var payableCount = await db.Set<PostedPayable>().AsNoTracking().CountAsync(x => x.CompanyId == companyId
            && x.PostingDate <= through && x.BaseCurrency == currency, token);
        var settlementSourceCount = await db.Set<PurchasePaymentSettlement>().AsNoTracking().CountAsync(
            x => x.CompanyId == companyId && x.BusinessDate <= through && x.BaseCurrency == currency, token);
        var rows = new List<FiStatementMovement>();
        var invoiceCount = 0;
        var settlementCount = 0;
        long lastKeyId = 0;
        while (true)
        {
            var keys = await db.Set<GlSourceKey>().AsNoTracking().Where(x => x.CompanyId == companyId
                && x.Id > lastKeyId
                && ((x.SourceModule == PurchaseModule && x.SourceType == PurchaseType)
                    || (x.SourceModule == WriteOffModule && x.SourceType == WriteOffType)))
                .OrderBy(x => x.Id).Take(KeyPageSize).ToArrayAsync(token);
            if (keys.Length == 0) break;
            lastKeyId = keys[^1].Id;
            var keyIds = keys.Select(x => x.Id).ToArray();
            var journals = await db.Set<GlJournal>().AsNoTracking().Where(x => x.CompanyId == companyId
                && keyIds.Contains(x.SourceKeyId)).ToArrayAsync(token);
            var byKey = journals.GroupBy(x => x.SourceKeyId).ToDictionary(x => x.Key, x => x.ToArray());
            var journalIds = journals.Select(x => x.Id).ToArray();
            var sources = await db.Set<PurchaseSource>().AsNoTracking().Where(x => x.CompanyId == companyId
                && x.BusinessDate <= through && x.BaseCurrency == currency
                && journalIds.Contains(x.GlJournalId)).ToArrayAsync(token);
            var sourceIds = sources.Select(x => x.Id).ToArray();
            var payables = await db.Set<PostedPayable>().AsNoTracking().Where(x => x.CompanyId == companyId
                && sourceIds.Contains(x.PurchaseSourceId)).ToArrayAsync(token);
            var settlements = await db.Set<PurchasePaymentSettlement>().AsNoTracking().Where(
                x => x.CompanyId == companyId && x.BusinessDate <= through && x.BaseCurrency == currency
                    && journalIds.Contains(x.GlJournalId)).ToArrayAsync(token);
            var paymentIds = settlements.Select(x => x.PaymentId).Distinct().ToArray();
            var payments = await db.Set<PurchasePaymentSource>().AsNoTracking().Where(
                x => x.CompanyId == companyId && paymentIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, token);
            var sourceByJournal = sources.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
            var payableBySource = payables.GroupBy(x => x.PurchaseSourceId).ToDictionary(x => x.Key, x => x.ToArray());
            var settlementByJournal = settlements.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
            foreach (var key in keys)
            {
                // An unmatched key is an uncommitted/failed posting; dated FI sources are reconciled by count below.
                if (!byKey.TryGetValue(key.Id, out var matches) || matches.Length != 1) continue;
                var journal = matches[0];
                if (journal.BusinessDate > through || journal.BaseCurrency != currency) continue;
                if (journal.Status != GlJournalStatus.Posted) throw Incomplete(key.SourceId);
                if (key.SourceModule == PurchaseModule)
                {
                    invoiceCount++;
                    if (!sourceByJournal.TryGetValue(journal.Id, out var sourceMatches)
                        || sourceMatches.Length != 1) throw Incomplete(key.SourceId);
                    var source = sourceMatches[0];
                    if (source.SourceType.ToString() != key.SourceType || source.SourceId != key.SourceId
                        || source.SourceVersion != key.SourceVersion || source.Fingerprint != key.Fingerprint
                        || source.BusinessDate != journal.BusinessDate || source.SupplierId <= 0
                        || source.BaseGrossAmount <= 0m
                        || !payableBySource.TryGetValue(source.Id, out var ap) || ap.Length != 1
                        || ap[0].SupplierId != source.SupplierId || ap[0].PostingDate != source.BusinessDate
                        || ap[0].BaseCurrency != currency || ap[0].OriginalBaseAmount != source.BaseGrossAmount)
                        throw Incomplete(key.SourceId);
                    if (supplierId is null || source.SupplierId == supplierId)
                        rows.Add(new FiStatementMovement(ap[0].Id, companyId, source.SupplierId, currency,
                            source.BusinessDate, journal.CreatedAt, journal.Id, FiStatementMovementKind.Charge,
                            ap[0].OriginalBaseAmount, true, PurchaseModule, source.SourceId, journal.Id));
                    continue;
                }

                settlementCount++;
                if (!settlementByJournal.TryGetValue(journal.Id, out var settlementMatches)
                    || settlementMatches.Length != 1) throw Incomplete(key.SourceId);
                var settlement = settlementMatches[0];
                if (settlement.SourceType != key.SourceType || settlement.SourceId != key.SourceId
                    || settlement.SourceVersion != key.SourceVersion || settlement.Fingerprint != key.Fingerprint
                    || settlement.BusinessDate != journal.BusinessDate
                    || !payments.TryGetValue(settlement.PaymentId, out var payment)
                    || payment.SupplierId != settlement.SupplierId || payment.BaseCurrency != currency
                    || payment.BusinessDate > through) throw Incomplete(key.SourceId);
                long lastAllocationId = 0;
                var allocationCount = 0;
                decimal allocationTotal = 0m;
                while (true)
                {
                    var lines = await db.Set<PurchasePaymentAllocation>().AsNoTracking().Where(
                        x => x.CompanyId == companyId && x.SettlementId == settlement.Id && x.Id > lastAllocationId)
                        .OrderBy(x => x.Id).Take(KeyPageSize).ToArrayAsync(token);
                    if (lines.Length == 0) break;
                    lastAllocationId = lines[^1].Id;
                    allocationCount += lines.Length;
                    var lineIds = lines.Select(x => x.PayableId).Distinct().ToArray();
                    var settled = await db.Set<PostedPayable>().AsNoTracking().Where(x => x.CompanyId == companyId
                        && x.PostingDate <= through && x.BaseCurrency == currency
                        && lineIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, token);
                    allocationTotal = Sum([allocationTotal, .. lines.Select(x => x.Amount)]);
                    foreach (var line in lines)
                    {
                        if (line.PaymentId != settlement.PaymentId
                            || !settled.TryGetValue(line.PayableId, out var payable)
                            || payable.SupplierId != settlement.SupplierId) throw Incomplete(key.SourceId);
                        if (supplierId is null || settlement.SupplierId == supplierId)
                            rows.Add(new FiStatementMovement(line.Id, companyId, settlement.SupplierId, currency,
                                settlement.BusinessDate, journal.CreatedAt, journal.Id,
                                FiStatementMovementKind.Allocation, line.Amount, true, WriteOffModule,
                                settlement.SourceId, journal.Id));
                    }
                }
                if (allocationCount == 0 || allocationTotal != settlement.TotalAmount) throw Incomplete(key.SourceId);
            }
        }
        if (invoiceCount != sourceCount || invoiceCount != payableCount
            || settlementCount != settlementSourceCount) throw Incomplete();
        return rows;
    }

    private static decimal Sum(IEnumerable<decimal> values)
    {
        try { return values.Aggregate(0m, (sum, value) => checked(sum + value)); }
        catch (OverflowException) { throw Incomplete(); }
    }

    private static BusinessRuleException Incomplete(long? sourceId = null) => new("FI.STATEMENT.SOURCE_INCOMPLETE",
        "Committed supplier statement evidence is incomplete."
        + (sourceId is > 0 ? $" Source ID: {sourceId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}." : ""));
}
