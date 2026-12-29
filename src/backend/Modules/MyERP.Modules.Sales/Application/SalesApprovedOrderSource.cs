using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Sales.Application;

/// <summary>
/// SD owner of the durable, reauthorised approved-order KPI source (REQ_F4116.5.3). One SQL Snapshot reads every order
/// of the company whose first approval business date falls in the interval (soft-deleted history included), saves the
/// rows with a digest for ten minutes and counts them with <see cref="SalesApprovedOrderKpiRules"/>.
/// </summary>
public sealed class SalesApprovedOrderSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IClock clock) : ISalesApprovedOrderSource
{
    public const string ViewPermission = "SAL.ORDER.VIEW";
    private const int MaxSourceRows = 100000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private sealed record Row(long OrderId, SalesOrderStatus Status, DateTime FirstApprovedAt, bool IsDeleted);

    public async Task<SalesApprovedOrderSnapshot> CaptureAsync(DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        Validate(actor.CompanyId, from, through);
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = through.AddDays(1).ToDateTime(TimeOnly.MinValue);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);
        // 軟刪除不移除已核准的歷史：直接以公司過濾，不套用全域篩選。
        var rows = await db.Set<SalesOrder>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.CompanyId == actor.CompanyId && x.FirstApprovedAt != null
                && x.FirstApprovedAt >= start && x.FirstApprovedAt < end)
            .OrderBy(x => x.Id)
            .Select(x => new Row(x.Id, x.Status, x.FirstApprovedAt!.Value, x.IsDeleted))
            .Take(MaxSourceRows + 1).ToArrayAsync(cancellationToken);
        if (rows.Length > MaxSourceRows) throw SourceLimit();
        var count = Calculate(actor.CompanyId, from, through, rows);
        var json = JsonSerializer.Serialize(rows, JsonOptions);
        // Use the persisted datetime2(6) value for both the initial response and later reads.
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = new SalesApprovedOrderManifestRecord
        {
            CompanyId = actor.CompanyId, CreatedBy = actor.UserId, CreatedAt = capturedAt.DateTime,
            ActorScopeDigest = ActorDigest(actor), FromDate = from, ThroughDate = through,
            ExpiresAt = capturedAt.AddMinutes(10), RowsJson = json, RowsSha256 = Digest(json),
            SourceCount = rows.Length, ApprovedCount = count,
        };
        db.Set<SalesApprovedOrderManifestRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new SalesApprovedOrderSnapshot(record.Id, from, through, capturedAt, record.ExpiresAt, count, rows.Length);
    }

    public async Task<SalesApprovedOrderSnapshot> ReadAsync(long manifestId, DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        Validate(actor.CompanyId, from, through);
        if (manifestId <= 0) throw InvalidManifest();
        var record = await db.Set<SalesApprovedOrderManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == manifestId && x.CompanyId == actor.CompanyId, cancellationToken);
        if (record is null || record.CreatedBy != actor.UserId || record.ActorScopeDigest != ActorDigest(actor)
            || record.FromDate != from || record.ThroughDate != through || clock.Now >= record.ExpiresAt)
            throw InvalidManifest();
        if (record.RowsSha256.Length != 64 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(record.RowsSha256), Encoding.ASCII.GetBytes(Digest(record.RowsJson))))
            throw Incomplete();
        Row[] rows;
        try { rows = JsonSerializer.Deserialize<Row[]>(record.RowsJson, JsonOptions) ?? throw Incomplete(); }
        catch (JsonException) { throw Incomplete(); }
        if (rows.Length != record.SourceCount || Calculate(actor.CompanyId, from, through, rows) != record.ApprovedCount)
            throw Incomplete();
        return new SalesApprovedOrderSnapshot(record.Id, from, through,
            new DateTimeOffset(record.CreatedAt, clock.Offset), record.ExpiresAt, record.ApprovedCount, record.SourceCount);
    }

    private static int Calculate(long companyId, DateOnly from, DateOnly through, Row[] rows)
    {
        if (rows.Any(x => x is null) || rows.Select(x => x.OrderId).Distinct().Count() != rows.Length)
            throw Incomplete();
        var result = SalesApprovedOrderKpiRules.Count(companyId, from, through,
            [.. rows.Select(x => new SalesApprovedOrderKpiSource(x.OrderId, companyId, x.Status, x.FirstApprovedAt, x.IsDeleted))]);
        return result is { Status: SalesApprovedOrderKpiStatus.Ready, Count: { } count } ? count : throw Incomplete();
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId || actor.UserId <= 0
            || actor.FilterFor(ViewPermission) is null)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "SD order view permission is required.");
        // The KPI is a company aggregate; a branch, department or own-record scope would expose a partial count.
        if (actor.FilterFor(ViewPermission)!.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company scope is required for the approved order count.");
        return actor;
    }

    private static void Validate(long companyId, DateOnly from, DateOnly through)
    {
        if (from == default) throw new RequestValidationException("from", "Choose a start date.");
        if (through == default) throw new RequestValidationException("through", "Choose an end date.");
        if (SalesApprovedOrderKpiRules.Count(companyId, from, through, []).Status == SalesApprovedOrderKpiStatus.InvalidRequest)
            throw new RequestValidationException("through", "Choose an inclusive interval of 1 to 366 days.");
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
        return Digest("MyERP.SD.ApprovedOrderActor.v1\n" + canonical);
    }

    private static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static BusinessRuleException Incomplete() => new("SAL.APPROVED_ORDER_KPI.SOURCE_INCOMPLETE", "Saved approved-order evidence is incomplete.");
    private static BusinessRuleException SourceLimit() => new("SAL.APPROVED_ORDER_KPI.SOURCE_LIMIT", "Approved-order source exceeds the capture limit.");
    private static ConflictException InvalidManifest() => new("SAL.APPROVED_ORDER_KPI.MANIFEST_INVALID", "Approved-order capture is unavailable or expired.");
}
