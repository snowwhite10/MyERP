using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;
using MyERP.Shared.Time;
using System.Security.Cryptography;
using System.Text;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// AR detail request. <see cref="ContinuationToken"/> is null for a fresh first page; continuations repeat the same
/// <see cref="AsOf"/>, <see cref="CustomerId"/> and <see cref="PageSize"/>. Export takes the first page's export token
/// or any continuation token of the same manifest.
/// </summary>
public sealed record FiArDetailReportQuery(DateOnly AsOf, long? CustomerId, bool IncludeZeroOpen, int PageSize,
    string? ContinuationToken);

/// <summary>
/// One page of a saved AR detail manifest. <see cref="IncludeZeroOpen"/> is the saved read's option (a continuation
/// always returns the frozen set). <see cref="ExportToken"/> is only on the first page.
/// </summary>
public sealed record FiArDetailReportResult(ArApDetailPage Page, bool IncludeZeroOpen, string? NextToken,
    string? ExportToken);

/// <summary>CSV text without BOM of every row of one saved manifest.</summary>
public sealed record FiArDetailReportExport(string Content, int RowCount);

/// <summary>
/// FI AR detail first／continuation pages and frozen export over a saved manifest (WU-BI-001a14, ADR-271). Every call
/// re-checks <c>AR.DETAIL.VIEW</c> with company scope and recomputes the actor scope digest, then delegates to
/// <see cref="FiReportContinuationRules.ReadArAp"/>／<see cref="FiReportContinuationRules.ExportArAp"/> (ADR-093～102).
/// A first page reads committed evidence through <see cref="FiArApDetailSource"/> and saves the manifest with its
/// rows; continuations and exports re-read only the saved rows, so later or backdated posts enter only a new
/// manifest. The signing key is derived from the configured report key (never stored in the repo).
/// </summary>
public sealed class FiArDetailReportService(MyErpDbContext db, FiArApDetailSource source, ICurrentCompany company,
    ICurrentAuthorization authorization, ICurrencyLookup currencies, IOperationalReportCursorKey cursorKey,
    IClock clock)
{
    public static readonly TimeSpan ManifestTtl = TimeSpan.FromMinutes(10);
    public const string TokenField = "continuationToken";
    private const string KeyDomain = "MyERP.FI.ReportCursor.Key.v1";

    public async Task<FiArDetailReportResult> ReadAsync(FiArDetailReportQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var actor = await RequireActorAsync(cancellationToken);
        var request = await RequestAsync(query, actor, cancellationToken);
        var scope = Scope(actor);
        var now = clock.Now;

        ArApDetailReport? fresh = null;
        if (query.ContinuationToken is null)
        {
            if (query.PageSize is < 1 or > FiReportCursorTokenRules.MaxPageSize)
                throw new RequestValidationException("pageSize",
                    $"Page size must be between 1 and {FiReportCursorTokenRules.MaxPageSize}.");
            fresh = await source.ReadReceivablesAsOfAsync(query.AsOf, query.CustomerId, query.IncludeZeroOpen,
                cancellationToken);
        }

        FiReportManifestRecord? saved = null;
        ArApDetailReport? reread = null;
        var result = FiReportContinuationRules.ReadArAp(request, scope, Key(), now, ManifestTtl,
            _ => fresh,
            manifest =>
            {
                saved = FiReportManifestCodec.CreateArAp(manifest, fresh!, actor.UserId);
                db.Set<FiReportManifestRecord>().Add(saved);
                db.SaveChanges();
                db.Entry(saved).State = EntityState.Detached;
                return saved.Id;
            },
            id => (saved = Load(id, actor.CompanyId)) is null ? null : ReadManifest(saved),
            _ => reread = ReadReport(saved));
        if (result.Problem is not null) throw ToException(result.Problem);
        return new FiArDetailReportResult(result.Page!, (fresh ?? reread ?? ReadReport(saved)).IncludeZeroOpen,
            result.NextToken, result.ExportToken);
    }

    public async Task<FiArDetailReportExport> ExportAsync(FiArDetailReportQuery query, IReadOnlyList<string> headers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var actor = await RequireActorAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(query.ContinuationToken))
            throw new RequestValidationException(TokenField, "Open the report before exporting it.");
        var request = await RequestAsync(query, actor, cancellationToken);

        FiReportManifestRecord? saved = null;
        var result = FiReportContinuationRules.ExportArAp(request, Scope(actor), Key(), clock.Now, headers,
            id => (saved = Load(id, actor.CompanyId)) is null ? null : ReadManifest(saved),
            _ => ReadReport(saved));
        if (result.Problem is not null) throw ToException(result.Problem);
        return new FiArDetailReportExport(result.Content!, result.RowCount);
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor is null || actor.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.RoleIds.Count == 0
            || actor.FilterFor(FiArApDetailSource.ReceivableViewPermission)?.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "AR detail report permission is required.");
        return actor;
    }

    private async Task<FiReportContinuationRequest> RequestAsync(FiArDetailReportQuery query,
        UserCompanyAuthorization actor, CancellationToken token)
    {
        var currency = await currencies.GetBaseCurrencyAsync(token)
            ?? throw new BusinessRuleException(FiArApDetailSource.BaseCurrencyMissingCode,
                "Company base currency is missing.");
        return new FiReportContinuationRequest(query.ContinuationToken, actor.CompanyId, FiReportKind.ArDetail,
            query.CustomerId, query.AsOf, null, null, null, currency.Code, query.PageSize);
    }

    /// <summary>Company-scope AR detail: every customer of the company; any role change rejects old tokens.</summary>
    private static FiReportActorScope Scope(UserCompanyAuthorization actor) =>
        new(actor.UserId, actor.RoleIds, FiReportPartnerScope.All);

    private byte[] Key() => HMACSHA256.HashData(cursorKey.Key, Encoding.UTF8.GetBytes(KeyDomain));

    /// <summary>
    /// Synchronous by contract: <see cref="FiReportContinuationRules"/> callbacks are synchronous (ADR-098). Only the
    /// caller's company is searched, so another company's manifest ID reads as gone.
    /// </summary>
    private FiReportManifestRecord? Load(long id, long companyId) =>
        db.Set<FiReportManifestRecord>().AsNoTracking()
            .SingleOrDefault(x => x.Id == id && x.CompanyId == companyId);

    private static FiReportManifest ReadManifest(FiReportManifestRecord record) =>
        FiReportManifestCodec.ReadManifest(record) ?? throw Corrupt(record.Id);

    private static ArApDetailReport ReadReport(FiReportManifestRecord? record) =>
        record is null ? throw Corrupt(0) : FiReportManifestCodec.ReadArAp(record) ?? throw Corrupt(record.Id);

    private static InternalErrorException Corrupt(long id) =>
        new("FI.REPORT.MANIFEST_INCONSISTENT", $"Saved FI report manifest {id} failed its integrity check.");

    private static ErpException ToException(FiReportProblem problem) => problem.Status switch
    {
        400 => new RequestValidationException(problem.FieldErrors.Count == 0
            ? new Dictionary<string, string[]> { [TokenField] = [problem.ErrorCode] }
            : problem.FieldErrors.ToDictionary(x => x.Key switch
            {
                "token" => TokenField,
                "partnerId" => "customerId",
                _ => x.Key
            }, x => x.Value, StringComparer.Ordinal)),
        409 => new ConflictException(problem.ErrorCode, "The saved report has expired. Start a new report."),
        422 => new BusinessRuleException(problem.ErrorCode, "The report has too many rows. Narrow the filter."),
        _ => new InternalErrorException(problem.ErrorCode,
            "FI report manifest is inconsistent: " + string.Join("; ", problem.InternalDetails))
    };
}
