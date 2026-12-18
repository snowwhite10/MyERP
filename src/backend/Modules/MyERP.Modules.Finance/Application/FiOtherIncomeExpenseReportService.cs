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
/// Other income／expense report request. <see cref="ContinuationToken"/> is null for a fresh first page; continuations
/// repeat the same <see cref="From"/>, <see cref="Through"/>, <see cref="KindFilter"/> and <see cref="PageSize"/>.
/// Export takes the first page's export token or any continuation token of the same manifest.
/// </summary>
public sealed record FiOtherIncomeExpenseReportQuery(DateOnly From, DateOnly Through,
    OtherIncomeExpenseKind? KindFilter, int PageSize, string? ContinuationToken);

/// <summary>One page of a saved other income／expense manifest. <see cref="ExportToken"/> is only on the first page.</summary>
public sealed record FiOtherIncomeExpenseReportResult(OtherIncomeExpensePage Page, string? NextToken,
    string? ExportToken);

/// <summary>CSV text without BOM of every row of one saved manifest.</summary>
public sealed record FiOtherIncomeExpenseReportExport(string Content, int RowCount);

/// <summary>
/// FI other income／expense first／continuation pages and frozen export over a saved <c>ar_report_manifest</c>
/// (WU-BI-001a17, ADR-274). Every call re-checks <c>FI.OTHER_REPORT.VIEW</c> with company scope and recomputes the
/// actor scope digest, then delegates to <see cref="FiReportContinuationRules.ReadOtherIncomeExpense"/>／
/// <see cref="FiReportContinuationRules.ExportOtherIncomeExpense"/> (ADR-093～102). A first page reads committed
/// evidence through the single SQL Snapshot of <see cref="FiOtherIncomeExpenseSource"/> and saves the manifest with its
/// rows; continuations and exports re-read only the saved rows, so later or backdated posts enter only a new manifest.
/// <para>
/// Collection and payment sources have separate identities, so the same numeric source ID can appear once per kind.
/// The saved set keys members by kind (collection <c>2·id</c>, payment <c>2·id+1</c>) so ADR-094 member uniqueness
/// holds; pages and the export file always show the original source ID.
/// </para>
/// </summary>
public sealed class FiOtherIncomeExpenseReportService(MyErpDbContext db, FiOtherIncomeExpenseSource source,
    ICurrentCompany company, ICurrentAuthorization authorization, ICurrencyLookup currencies,
    IOperationalReportCursorKey cursorKey, IClock clock)
{
    public static readonly TimeSpan ManifestTtl = TimeSpan.FromMinutes(10);
    public const string TokenField = "continuationToken";
    private const string KeyDomain = "MyERP.FI.ReportCursor.Key.v1";

    public async Task<FiOtherIncomeExpenseReportResult> ReadAsync(FiOtherIncomeExpenseReportQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var actor = await RequireActorAsync(cancellationToken);
        var request = await RequestAsync(query, actor, cancellationToken);
        var now = clock.Now;

        OtherIncomeExpenseReport? fresh = null;
        if (query.ContinuationToken is null)
        {
            if (query.PageSize is < 1 or > OtherIncomeExpenseRules.MaxPageSize)
                throw new RequestValidationException("pageSize",
                    $"Page size must be between 1 and {OtherIncomeExpenseRules.MaxPageSize}.");
            fresh = Encode(await source.ReadAsync(query.From, query.Through, query.KindFilter, cancellationToken));
        }

        FiReportManifestRecord? saved = null;
        var result = FiReportContinuationRules.ReadOtherIncomeExpense(request, Scope(actor), Key(), now, ManifestTtl,
            _ => fresh,
            manifest =>
            {
                saved = FiReportManifestCodec.CreateOther(manifest, fresh!, actor.UserId);
                db.Set<FiReportManifestRecord>().Add(saved);
                db.SaveChanges();
                db.Entry(saved).State = EntityState.Detached;
                return saved.Id;
            },
            id => (saved = Load(id, actor.CompanyId)) is null ? null : ReadManifest(saved),
            _ => ReadReport(saved));
        if (result.Problem is not null) throw ToException(result.Problem);
        var page = result.Page!;
        return new FiOtherIncomeExpenseReportResult(page with { Rows = Decode(page.Rows) }, result.NextToken,
            result.ExportToken);
    }

    public async Task<FiOtherIncomeExpenseReportExport> ExportAsync(FiOtherIncomeExpenseReportQuery query,
        IReadOnlyList<string> headers, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var actor = await RequireActorAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(query.ContinuationToken))
            throw new RequestValidationException(TokenField, "Open the report before exporting it.");
        var request = await RequestAsync(query, actor, cancellationToken);

        FiReportManifestRecord? saved = null;
        OtherIncomeExpenseReport? reread = null;
        var result = FiReportContinuationRules.ExportOtherIncomeExpense(request, Scope(actor), Key(), clock.Now,
            headers,
            id => (saved = Load(id, actor.CompanyId)) is null ? null : ReadManifest(saved),
            _ => reread = ReadReport(saved));
        if (result.Problem is not null) throw ToException(result.Problem);

        // The rules verified every saved member against the manifest; the file itself shows the original source IDs.
        var shown = OtherIncomeExpenseRules.Export(reread! with { Rows = Decode(reread!.Rows) }, headers);
        if (shown.Content is null || shown.RowCount != result.RowCount) throw Corrupt(saved?.Id ?? 0);
        return new FiOtherIncomeExpenseReportExport(shown.Content, shown.RowCount);
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor is null || actor.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.RoleIds.Count == 0
            || actor.FilterFor(FiOtherIncomeExpenseSource.ViewPermission)?.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED",
                "Company other income and expense report permission is required.");
        return actor;
    }

    private async Task<FiReportContinuationRequest> RequestAsync(FiOtherIncomeExpenseReportQuery query,
        UserCompanyAuthorization actor, CancellationToken token)
    {
        var currency = await currencies.GetBaseCurrencyAsync(token)
            ?? throw new BusinessRuleException("FI.OTHER_REPORT.BASE_CURRENCY_MISSING",
                "Company base currency is missing.");
        return new FiReportContinuationRequest(query.ContinuationToken, actor.CompanyId,
            FiReportKind.OtherIncomeExpense, null, null, query.From, query.Through, query.KindFilter, currency.Code,
            query.PageSize);
    }

    /// <summary>Company-scope report: every source of the company; any role change rejects old tokens.</summary>
    private static FiReportActorScope Scope(UserCompanyAuthorization actor) =>
        new(actor.UserId, actor.RoleIds, FiReportPartnerScope.All);

    private byte[] Key() => HMACSHA256.HashData(cursorKey.Key, Encoding.UTF8.GetBytes(KeyDomain));

    /// <summary>Kind-keyed member IDs: collection <c>2·id</c>, payment <c>2·id+1</c> (order within a kind is kept).</summary>
    private static OtherIncomeExpenseReport Encode(OtherIncomeExpenseReport report) => report with
    {
        Rows = report.Rows.Select(r => r with
        {
            SourceId = checked(r.SourceId * 2 + (r.Kind == OtherIncomeExpenseKind.OtherPayment ? 1 : 0))
        }).ToList()
    };

    /// <summary>Inverse of <see cref="Encode"/>; a key whose parity disagrees with its kind is a corrupt saved set.</summary>
    private static List<OtherIncomeExpenseRow> Decode(IReadOnlyList<OtherIncomeExpenseRow> rows) =>
        rows.Select(r => (r.SourceId & 1) == (r.Kind == OtherIncomeExpenseKind.OtherPayment ? 1 : 0)
            ? r with { SourceId = r.SourceId >> 1 }
            : throw Corrupt(0)).ToList();

    /// <summary>
    /// Synchronous by contract: <see cref="FiReportContinuationRules"/> callbacks are synchronous (ADR-098). Only the
    /// caller's company is searched, so another company's manifest ID reads as gone.
    /// </summary>
    private FiReportManifestRecord? Load(long id, long companyId) =>
        db.Set<FiReportManifestRecord>().AsNoTracking()
            .SingleOrDefault(x => x.Id == id && x.CompanyId == companyId);

    private static FiReportManifest ReadManifest(FiReportManifestRecord record) =>
        FiReportManifestCodec.ReadManifest(record) ?? throw Corrupt(record.Id);

    private static OtherIncomeExpenseReport ReadReport(FiReportManifestRecord? record) =>
        record is null ? throw Corrupt(0) : FiReportManifestCodec.ReadOther(record) ?? throw Corrupt(record.Id);

    private static InternalErrorException Corrupt(long id) =>
        new("FI.REPORT.MANIFEST_INCONSISTENT", $"Saved FI report manifest {id} failed its integrity check.");

    private static ErpException ToException(FiReportProblem problem) => problem.Status switch
    {
        400 => new RequestValidationException(problem.FieldErrors.Count == 0
            ? new Dictionary<string, string[]> { [TokenField] = [problem.ErrorCode] }
            : problem.FieldErrors.ToDictionary(x => x.Key == "token" ? TokenField : x.Key, x => x.Value,
                StringComparer.Ordinal)),
        409 => new ConflictException(problem.ErrorCode, "The saved report has expired. Start a new report."),
        422 => new BusinessRuleException(problem.ErrorCode, "The report has too many rows. Narrow the filter."),
        _ => new InternalErrorException(problem.ErrorCode,
            "FI report manifest is inconsistent: " + string.Join("; ", problem.InternalDetails))
    };
}
