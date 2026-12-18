using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>FI owner of a durable and reauthorised company-base-currency as-of receivables source set.</summary>
public sealed class FinanceOpenArSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ICurrencyLookup currencies, IClock clock) : IFinanceOpenArSource
{
    public const string ViewPermission = "AR.OPEN_REPORT.VIEW";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private sealed record Payload(FiOpenArPrincipal[] Principals, FiOpenArAllocation[] Allocations);

    public async Task<FinanceOpenArSnapshot> CaptureAsync(DateOnly asOf,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ValidateDate(asOf);
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(cancellationToken))?.Code
            ?? throw new BusinessRuleException("FI.OPEN_AR.BASE_CURRENCY_MISSING", "Company base currency is missing.");
        if (baseCurrency.Length != 3 || baseCurrency.Any(c => c is < 'A' or > 'Z'))
            throw new BusinessRuleException("FI.OPEN_AR.BASE_CURRENCY_INVALID", "Company base currency is invalid.");
        var companyId = actor.CompanyId;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);

        // Read the GL authority first. Snapshot fixes the exact committed set, including later backdated postings.
        var keys = await db.Set<GlSourceKey>().AsNoTracking().Where(x => x.CompanyId == companyId
            && ((x.SourceModule == "SD" && (x.SourceType == "Invoice" || x.SourceType == "Return"))
                || (x.SourceModule == "FI" && x.SourceType == CollectionSettlement.CollectionWriteOffType)))
            .ToListAsync(cancellationToken);
        var keyIds = keys.Select(x => x.Id).ToArray();
        var journals = await db.Set<GlJournal>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && keyIds.Contains(x.SourceKeyId))
            .ToListAsync(cancellationToken);
        var byKey = journals.GroupBy(x => x.SourceKeyId).ToDictionary(x => x.Key, x => x.ToArray());
        if (keys.Any(x => !byKey.TryGetValue(x.Id, out var match) || match.Length != 1)) throw Incomplete();
        var eligible = keys.Select(x => (Key: x, Journal: byKey[x.Id][0]))
            .Where(x => x.Journal.BusinessDate <= asOf).ToArray();
        if (eligible.Any(x => x.Journal.Status != GlJournalStatus.Posted
            || x.Journal.BaseCurrency != baseCurrency)) throw Incomplete();

        var sources = await db.Set<SalesSource>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate <= asOf)
            .ToListAsync(cancellationToken);
        var receivables = await db.Set<PostedReceivable>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.PostingDate <= asOf)
            .ToListAsync(cancellationToken);
        var settlements = await db.Set<CollectionSettlement>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate <= asOf)
            .ToListAsync(cancellationToken);
        var receiptIds = settlements.Select(x => x.ReceiptId).ToArray();
        var receipts = await db.Set<CollectionReceipt>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && receiptIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var invoiceSources = sources.Where(x => x.SourceType == SalesSourceType.Invoice).ToArray();
        var creditSources = sources.Where(x => x.SourceType == SalesSourceType.Return).ToArray();
        var invoiceKeys = eligible.Where(x => x.Key.SourceModule == "SD" && x.Key.SourceType == "Invoice").ToArray();
        var creditKeys = eligible.Where(x => x.Key.SourceModule == "SD" && x.Key.SourceType == "Return").ToArray();
        var settlementKeys = eligible.Where(x => x.Key.SourceModule == "FI").ToArray();
        if (invoiceSources.Length != invoiceKeys.Length || creditSources.Length != creditKeys.Length
            || settlements.Count != settlementKeys.Length || receivables.Count != invoiceKeys.Length)
            throw Incomplete();

        var sourceByJournal = sources.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
        var receivableBySource = receivables.GroupBy(x => (x.SourceType, x.SourceId))
            .ToDictionary(x => x.Key, x => x.ToArray());
        var principalRows = new List<FiOpenArPrincipal>(invoiceKeys.Length);
        foreach (var entry in invoiceKeys)
        {
            if (!sourceByJournal.TryGetValue(entry.Journal.Id, out var matches) || matches.Length != 1
                || matches[0].SourceType != SalesSourceType.Invoice) throw Incomplete();
            var source = matches[0];
            if (!ValidSalesEvidence(source, entry.Key, entry.Journal, baseCurrency)
                || !receivableBySource.TryGetValue(("Invoice", source.SourceId), out var ar) || ar.Length != 1)
                throw Incomplete();
            var row = ar[0];
            if (row.CustomerId != source.CustomerId || row.PostingDate != source.BusinessDate
                || row.BaseCurrency != baseCurrency || row.OriginalBaseAmount != source.BaseGrossAmount)
                throw Incomplete();
            principalRows.Add(new FiOpenArPrincipal(row.Id, companyId, row.CustomerId, source.SourceId,
                source.BusinessDate, 1, true, entry.Journal.Id, baseCurrency, row.OriginalBaseAmount));
        }

        var creditIds = creditSources.Select(x => x.Id).ToArray();
        var creditAllocations = await db.Set<CreditAllocation>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && creditIds.Contains(x.CreditSourceId))
            .ToListAsync(cancellationToken);
        var creditsBySource = creditAllocations.GroupBy(x => x.CreditSourceId)
            .ToDictionary(x => x.Key, x => x.ToArray());
        var principalById = principalRows.ToDictionary(x => x.ReceivableId);
        var allocationRows = new List<FiOpenArAllocation>(creditAllocations.Count);
        foreach (var entry in creditKeys)
        {
            if (!sourceByJournal.TryGetValue(entry.Journal.Id, out var matches) || matches.Length != 1
                || matches[0].SourceType != SalesSourceType.Return) throw Incomplete();
            var source = matches[0];
            if (!ValidSalesEvidence(source, entry.Key, entry.Journal, baseCurrency)
                || !creditsBySource.TryGetValue(source.Id, out var credits) || credits.Length == 0
                || SumAmounts(credits.Select(x => x.BaseGrossAmount)) != source.BaseGrossAmount)
                throw Incomplete();
            foreach (var credit in credits)
            {
                if (!principalById.TryGetValue(credit.ReceivableId, out var principal)
                    || principal.CustomerId != source.CustomerId) throw Incomplete();
                allocationRows.Add(new FiOpenArAllocation(credit.Id, companyId, credit.ReceivableId,
                    FiOpenArAllocationKind.Credit, source.BusinessDate, 1, true,
                    entry.Journal.Id, baseCurrency, credit.BaseGrossAmount));
            }
        }

        var settlementIds = settlements.Select(x => x.Id).ToArray();
        var settledAllocations = await db.Set<CollectionAllocation>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && settlementIds.Contains(x.SettlementId))
            .ToListAsync(cancellationToken);
        var settlementsByJournal = settlements.GroupBy(x => x.GlJournalId)
            .ToDictionary(x => x.Key, x => x.ToArray());
        var allocationsBySettlement = settledAllocations.GroupBy(x => x.SettlementId)
            .ToDictionary(x => x.Key, x => x.ToArray());
        foreach (var entry in settlementKeys)
        {
            if (!settlementsByJournal.TryGetValue(entry.Journal.Id, out var matches) || matches.Length != 1)
                throw Incomplete();
            var settlement = matches[0];
            if (settlement.SourceId != entry.Key.SourceId || settlement.SourceVersion != entry.Key.SourceVersion
                || settlement.Fingerprint != entry.Key.Fingerprint || settlement.BusinessDate != entry.Journal.BusinessDate
                || settlement.BaseCurrency != baseCurrency || settlement.SourceType != CollectionSettlement.CollectionWriteOffType
                || !allocationsBySettlement.TryGetValue(settlement.Id, out var lines) || lines.Length == 0
                || SumAmounts(lines.Select(x => x.Amount)) != settlement.TotalAmount
                || !receipts.TryGetValue(settlement.ReceiptId, out var receipt)
                || receipt.CustomerId != settlement.CustomerId || receipt.BaseCurrency != baseCurrency)
                throw Incomplete();
            foreach (var line in lines)
            {
                if (line.ReceiptId != settlement.ReceiptId
                    || !principalById.TryGetValue(line.ReceivableId, out var principal)
                    || principal.CustomerId != settlement.CustomerId) throw Incomplete();
                allocationRows.Add(new FiOpenArAllocation(line.Id, companyId, line.ReceivableId,
                    FiOpenArAllocationKind.Settlement, settlement.BusinessDate, 1, true,
                    entry.Journal.Id, baseCurrency, line.Amount));
            }
        }

        var result = FiOpenArKpiRules.Calculate(companyId, asOf, 1, baseCurrency, principalRows, allocationRows);
        if (result.Status != FiOpenArKpiStatus.Ready || result.Amount is null) throw Incomplete();
        var json = JsonSerializer.Serialize(new Payload([.. principalRows], [.. allocationRows]), JsonOptions);
        // Use the persisted datetime2(6) value for both the initial response and later reads.
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = new FiOpenArManifestRecord
        {
            CompanyId = companyId, CreatedBy = actor.UserId, CreatedAt = capturedAt.DateTime,
            ActorScopeDigest = ActorDigest(actor), AsOfDate = asOf, BaseCurrency = baseCurrency,
            ExpiresAt = capturedAt.AddMinutes(10), RowsJson = json, RowsSha256 = Digest(json),
            PrincipalCount = result.PrincipalCount, AllocationCount = result.AppliedCount
        };
        db.Set<FiOpenArManifestRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new FinanceOpenArSnapshot(record.Id, asOf, baseCurrency, capturedAt, record.ExpiresAt,
            result.Amount.Value, result.PrincipalCount, result.AppliedCount);
    }

    public async Task<FinanceOpenArSnapshot> ReadAsync(long manifestId, DateOnly asOf,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ValidateDate(asOf);
        if (manifestId <= 0) throw InvalidManifest();
        var record = await db.Set<FiOpenArManifestRecord>().AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == manifestId && x.CompanyId == actor.CompanyId, cancellationToken);
        if (record is null || record.CreatedBy != actor.UserId || record.ActorScopeDigest != ActorDigest(actor)
            || record.AsOfDate != asOf || clock.Now >= record.ExpiresAt) throw InvalidManifest();
        if (record.RowsSha256.Length != 64 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(record.RowsSha256), Encoding.ASCII.GetBytes(Digest(record.RowsJson))))
            throw Incomplete();
        Payload payload;
        try { payload = JsonSerializer.Deserialize<Payload>(record.RowsJson, JsonOptions) ?? throw Incomplete(); }
        catch (JsonException) { throw Incomplete(); }
        if (payload.Principals is null || payload.Allocations is null
            || payload.Principals.Length != record.PrincipalCount || payload.Allocations.Length != record.AllocationCount)
            throw Incomplete();
        var result = FiOpenArKpiRules.Calculate(actor.CompanyId, asOf, 1, record.BaseCurrency,
            payload.Principals, payload.Allocations);
        if (result.Status != FiOpenArKpiStatus.Ready || result.Amount is null
            || result.PrincipalCount != record.PrincipalCount || result.AppliedCount != record.AllocationCount)
            throw Incomplete();
        return new FinanceOpenArSnapshot(record.Id, asOf, record.BaseCurrency,
            new DateTimeOffset(record.CreatedAt, clock.Offset), record.ExpiresAt,
            result.Amount.Value, result.PrincipalCount, result.AppliedCount);
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId || actor.UserId <= 0
            || actor.FilterFor(ViewPermission) is null)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "FI open AR permission is required.");
        // FI AR rows have no branch, department or owner dimension. A narrower scope cannot be safely widened.
        if (actor.FilterFor(ViewPermission)!.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company scope is required for aggregate open AR.");
        return actor;
    }

    private static bool ValidSalesEvidence(SalesSource source, GlSourceKey key, GlJournal journal, string currency) =>
        source.SourceId == key.SourceId && source.SourceVersion == key.SourceVersion
        && source.Fingerprint == key.Fingerprint && source.BusinessDate == journal.BusinessDate
        && source.BaseCurrency == journal.BaseCurrency && source.BaseCurrency == currency
        && source.CustomerId > 0 && source.BaseGrossAmount > 0m;

    private static decimal SumAmounts(IEnumerable<decimal> values)
    {
        try
        {
            decimal total = 0m;
            foreach (var amount in values) total = checked(total + amount);
            return total;
        }
        catch (OverflowException) { throw Incomplete(); }
    }

    private static void ValidateDate(DateOnly asOf)
    {
        if (asOf == default) throw new RequestValidationException("asOf", "Choose an as-of date.");
    }

    private static string ActorDigest(UserCompanyAuthorization actor)
    {
        var scope = actor.FilterFor(ViewPermission)!;
        var canonical = string.Join('|', "v1", actor.UserId.ToString(CultureInfo.InvariantCulture),
            actor.CompanyId.ToString(CultureInfo.InvariantCulture), actor.IsFullAccess ? "1" : "0",
            scope.EffectiveScope.ToString(), actor.BranchId?.ToString(CultureInfo.InvariantCulture) ?? "",
            actor.DepartmentId?.ToString(CultureInfo.InvariantCulture) ?? "",
            string.Join(',', actor.RoleIds.OrderBy(x => x)),
            string.Join(',', actor.Permissions.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => x.Key + ":" + x.Value)));
        return Digest("MyERP.FI.OpenArActor.v1\n" + canonical);
    }

    private static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static BusinessRuleException Incomplete() => new("FI.OPEN_AR.SOURCE_INCOMPLETE", "Committed receivable evidence is incomplete.");
    private static ConflictException InvalidManifest() => new("FI.OPEN_AR.MANIFEST_INVALID", "Open AR capture is unavailable or expired.");
}
