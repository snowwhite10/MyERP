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

/// <summary>FI owner of the durable, authorised Posted sales revenue source set.</summary>
public sealed class FinanceRevenueSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ICurrencyLookup currencies, IClock clock) : IFinanceRevenueSource
{
    public const string ViewPermission = "AR.REVENUE.VIEW";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private sealed record Payload(long CutoffSequence, FiRevenueKpiSource[] Sources);

    public async Task<FinanceRevenueSnapshot> CaptureAsync(DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ValidateInterval(from, through);
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(cancellationToken))?.Code
            ?? throw new ConflictException("FI.REVENUE.BASE_CURRENCY_MISSING", "Company base currency is not configured.");
        if (baseCurrency.Length != 3 || baseCurrency.Any(c => c is < 'A' or > 'Z'))
            throw new ConflictException("FI.REVENUE.BASE_CURRENCY_INVALID", "Company base currency is invalid.");
        var companyId = actor.CompanyId;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);
        // GL is the completeness authority: a committed SD Invoice/Return key without its FI AR row is incomplete.
        var startDate = from;
        var committed = await (from key in db.Set<GlSourceKey>().AsNoTracking()
            join journal in db.Set<GlJournal>().AsNoTracking()
                on new { key.CompanyId, KeyId = key.Id } equals new { journal.CompanyId, KeyId = journal.SourceKeyId }
            where key.CompanyId == companyId && key.SourceModule == "SD"
                && (key.SourceType == "Invoice" || key.SourceType == "Return")
                && journal.BusinessDate >= startDate && journal.BusinessDate <= through
            orderby journal.BusinessDate, key.Id
            select new { Key = key, Journal = journal }).ToListAsync(cancellationToken);
        var saved = await db.Set<SalesSource>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate >= from && x.BusinessDate <= through)
            .ToListAsync(cancellationToken);
        var byJournal = saved.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
        var rows = new List<FiRevenueKpiSource>(committed.Count);
        foreach (var entry in committed)
        {
            if (!byJournal.TryGetValue(entry.Journal.Id, out var matches) || matches.Length != 1)
                throw Incomplete();
            var source = matches[0];
            if (source.SourceId != entry.Key.SourceId || source.SourceVersion != entry.Key.SourceVersion
                || source.Fingerprint != entry.Key.Fingerprint || source.BusinessDate != entry.Journal.BusinessDate
                || source.BaseCurrency != entry.Journal.BaseCurrency
                || source.SourceType.ToString() != entry.Key.SourceType || entry.Journal.Status != GlJournalStatus.Posted)
                throw Incomplete();
            rows.Add(new FiRevenueKpiSource(source.SourceId, companyId,
                source.SourceType == SalesSourceType.Invoice ? FiRevenueKpiSourceKind.SalesInvoice : FiRevenueKpiSourceKind.SalesCredit,
                source.BusinessDate, source.Id, true, entry.Journal.Id, source.BaseCurrency, source.BaseNetAmount));
        }
        if (rows.Count != saved.Count) throw Incomplete();
        var cutoff = rows.Count == 0 ? 1L : rows.Max(x => x.CommitSequence);
        var result = FiRevenueKpiRules.Calculate(companyId, from, through, cutoff, baseCurrency, rows);
        if (result.Status != FiRevenueKpiStatus.Ready || result.Amount is null) throw Incomplete();
        var json = JsonSerializer.Serialize(new Payload(cutoff, [.. rows]), JsonOptions);
        // Use the persisted datetime2(6) value for both the initial response and later reads.
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = new FiRevenueManifestRecord
        {
            CompanyId = companyId, CreatedBy = actor.UserId, CreatedAt = capturedAt.DateTime,
            ActorScopeDigest = ActorDigest(actor), FromDate = from, ThroughDate = through,
            BaseCurrency = baseCurrency, ExpiresAt = capturedAt.AddMinutes(10), RowsJson = json,
            RowsSha256 = Digest(json), TotalCount = rows.Count
        };
        db.Set<FiRevenueManifestRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new FinanceRevenueSnapshot(record.Id, from, through, baseCurrency, capturedAt,
            record.ExpiresAt, result.Amount.Value, result.SourceCount);
    }

    public async Task<FinanceRevenueSnapshot> ReadAsync(long manifestId, DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ValidateInterval(from, through);
        if (manifestId <= 0) throw InvalidManifest();
        var record = await db.Set<FiRevenueManifestRecord>().AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == manifestId && x.CompanyId == actor.CompanyId, cancellationToken);
        if (record is null || record.CreatedBy != actor.UserId || record.ActorScopeDigest != ActorDigest(actor)
            || record.FromDate != from || record.ThroughDate != through || clock.Now >= record.ExpiresAt)
            throw InvalidManifest();
        if (record.RowsSha256.Length != 64 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(record.RowsSha256), Encoding.ASCII.GetBytes(Digest(record.RowsJson))))
            throw Incomplete();
        Payload payload;
        try { payload = JsonSerializer.Deserialize<Payload>(record.RowsJson, JsonOptions) ?? throw Incomplete(); }
        catch (JsonException) { throw Incomplete(); }
        if (payload.Sources is null || payload.Sources.Length != record.TotalCount || payload.CutoffSequence <= 0)
            throw Incomplete();
        var result = FiRevenueKpiRules.Calculate(actor.CompanyId, from, through, payload.CutoffSequence,
            record.BaseCurrency, payload.Sources);
        if (result.Status != FiRevenueKpiStatus.Ready || result.SourceCount != record.TotalCount || result.Amount is null)
            throw Incomplete();
        return new FinanceRevenueSnapshot(record.Id, from, through, record.BaseCurrency,
            new DateTimeOffset(record.CreatedAt, clock.Offset), record.ExpiresAt,
            result.Amount.Value, result.SourceCount);
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var companyId = company.CompanyId;
        var actor = await authorization.GetAsync(token);
        if (companyId is not > 0 || actor?.CompanyId != companyId || actor.UserId <= 0
            || actor.FilterFor(ViewPermission) is null)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "FI revenue permission is required.");
        return actor;
    }

    private static void ValidateInterval(DateOnly from, DateOnly through)
    {
        if (from == default || through < from || through.DayNumber - from.DayNumber >= 366)
            throw new RequestValidationException("through", "Revenue interval must contain 1 to 366 inclusive days.");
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
        return Digest("MyERP.FI.RevenueActor.v1\n" + canonical);
    }

    private static string Digest(string value) => Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static ConflictException Incomplete() => new("FI.REVENUE.SOURCE_INCOMPLETE", "Committed revenue evidence is incomplete.");
    private static ConflictException InvalidManifest() => new("FI.REVENUE.MANIFEST_INVALID", "Revenue capture is unavailable or expired.");
}
