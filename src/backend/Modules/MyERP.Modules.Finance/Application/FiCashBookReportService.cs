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
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// WU-FI-010a3b2b (ADR-285): frozen, paged fund-account cash book. A first page (no token) reads the verified
/// <see cref="FiCashBookSource"/> SQL Snapshot once and saves it as an immutable <c>ar_report_manifest</c> row of kind
/// <see cref="FiReportKind.CashBook"/> (digest, 10-minute TTL, SHA-256 payload hash). Continuations re-check
/// <c>CM.CASH_BOOK.VIEW</c> with company scope, MD account visibility and the actor scope digest, validate the signed
/// token (<see cref="FiReportCursorTokenRules"/>) against the repeated request, and page only the saved rows, so a
/// later or backdated posting appears only in a new first page. Gone or expired → 409; bad token → 400; a saved row
/// that fails its integrity check → 500 with no partial page.
/// </summary>
public sealed class FiCashBookReportService(MyErpDbContext db, FiCashBookSource source, ICurrentCompany company,
    ICurrentAuthorization authorization, IFundAccountLookup funds, ICurrencyLookup currencies,
    IOperationalReportCursorKey cursorKey, IClock clock) : IFinanceCashBookSource
{
    public static readonly TimeSpan ManifestTtl = TimeSpan.FromMinutes(10);
    public const int MaxPageSize = 200;
    /// <summary>Largest frozen in-range set (the manifest table allows at most 10,000 members).</summary>
    public const int MaxFrozenRows = 10_000;
    public const string TokenField = "continuationToken";
    public const string ManifestExpired = "FI.CASH_BOOK.MANIFEST_EXPIRED";
    public const string ManifestInconsistent = "FI.CASH_BOOK.MANIFEST_INCONSISTENT";
    private const long SnapshotCutoffSequence = 1;
    private const string KeyDomain = "MyERP.FI.CashBookCursor.Key.v1";
    private const string PayloadDomain = "MyERP.FI.CashBookManifestPayload.v1\n";
    private const string ContentDomain = "MyERP.FI.CashBookContent.v1\n";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record ManifestPayload(IReadOnlyList<long> MemberIds, decimal Opening, decimal Debits,
        decimal Credits, decimal Closing);

    public async Task<FinanceCashBookPage> ReadPageAsync(FinanceCashBookQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var actor = await RequireActorAsync(cancellationToken);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (query.FundAccountId <= 0) errors["fundAccountId"] = ["Choose a fund account."];
        if (query.From == default || query.Through == default || query.From > query.Through
            || query.Through.DayNumber - query.From.DayNumber + 1 > FiCashBookSource.MaxRangeDays)
            errors["dateRange"] = [$"Choose a date range of 1 to {FiCashBookSource.MaxRangeDays} days."];
        if (query.PageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"Page size must be between 1 and {MaxPageSize}."];
        if (query.ContinuationToken is not null && string.IsNullOrWhiteSpace(query.ContinuationToken))
            errors[TokenField] = [FiReportProblemRules.TokenInvalid];
        if (errors.Count > 0) throw new RequestValidationException(errors);

        // MD visibility is re-checked on every page: a now-foreign or removed account stops serving old tokens.
        _ = await funds.FindByIdAsync(query.FundAccountId, cancellationToken)
            ?? throw new NotFoundException(FiCashBookErrors.FundAccountNotFound, "Fund account", query.FundAccountId);
        var currency = await currencies.GetBaseCurrencyAsync(cancellationToken)
            ?? throw new BusinessRuleException(FiCashBookErrors.BaseCurrencyMissing, "Company base currency is missing.");

        var scope = FiReportActorScopeRules.Digest(actor.UserId, actor.CompanyId, FiReportKind.CashBook,
            actor.RoleIds, FiReportPartnerScope.All);
        if (!scope.IsValid)
            throw new InternalErrorException(ManifestInconsistent, "Cash book actor scope could not be summarised.");
        var binding = new FiReportCursorBinding(actor.CompanyId, scope.Digest, FiReportKind.CashBook,
            query.FundAccountId, null, query.From, query.Through, null, currency.Code, query.PageSize);
        var key = HMACSHA256.HashData(cursorKey.Key, Encoding.UTF8.GetBytes(KeyDomain));
        var now = clock.Now;

        return query.ContinuationToken is null
            ? await FirstAsync(query, binding, key, now, actor.UserId, cancellationToken)
            : await ContinueAsync(query.ContinuationToken, binding, key, now, cancellationToken);
    }

    private async Task<FinanceCashBookPage> FirstAsync(FinanceCashBookQuery query, FiReportCursorBinding binding,
        byte[] key, DateTimeOffset now, long actorId, CancellationToken token)
    {
        var snapshot = await source.ReadAsync(query.FundAccountId, query.From, query.Through, token);
        if (snapshot.Lines.Count > MaxFrozenRows)
            throw new BusinessRuleException(FiCashBookErrors.TooManyRows,
                $"The cash book has more than {MaxFrozenRows} movements in this range. Narrow the date range.");
        if (snapshot.CompanyId != binding.CompanyId || snapshot.FundAccountId != binding.PartnerId
            || snapshot.BaseCurrency != binding.Currency)
            throw Corrupt(0);

        var manifestJson = JsonSerializer.Serialize(new ManifestPayload(
            snapshot.Lines.Select(x => x.JournalLineId).ToArray(), snapshot.Opening, snapshot.Debits,
            snapshot.Credits, snapshot.Closing), JsonOptions);
        var reportJson = JsonSerializer.Serialize(snapshot, JsonOptions);
        var record = new FiReportManifestRecord
        {
            CompanyId = binding.CompanyId, CreatedAt = now.DateTime, CreatedBy = actorId,
            ReportKind = FiReportKind.CashBook, ActorScopeDigest = binding.ActorScopeDigest!,
            PartnerId = binding.PartnerId, FromDate = binding.From, ThroughDate = binding.Through,
            Currency = binding.Currency!, PageSize = binding.PageSize, CutoffSequence = SnapshotCutoffSequence,
            ContentDigest = ContentDigest(snapshot), ExpiresAt = now + ManifestTtl,
            MemberCount = snapshot.Lines.Count, ManifestJson = manifestJson, ReportJson = reportJson,
            PayloadSha256 = PayloadHash(manifestJson, reportJson)
        };
        db.Set<FiReportManifestRecord>().Add(record);
        await db.SaveChangesAsync(token);
        db.Entry(record).State = EntityState.Detached;
        return Page(snapshot, record, 1, binding, key);
    }

    private async Task<FinanceCashBookPage> ContinueAsync(string tokenText, FiReportCursorBinding binding,
        byte[] key, DateTimeOffset now, CancellationToken token)
    {
        // 1st pass: signature and repeated binding only, so a bad or foreign token never loads a manifest.
        var signed = FiReportCursorTokenRules.Validate(tokenText, binding, key, now, DateTimeOffset.MaxValue);
        if (signed.Status != FiReportCursorValidationStatus.Valid) throw ToException(FiReportProblemRules.Map(signed));
        var position = signed.Position!;

        var record = await db.Set<FiReportManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == position.ManifestId && x.CompanyId == binding.CompanyId, token);
        var live = FiReportCursorTokenRules.Validate(tokenText, binding, key, now, record?.ExpiresAt);
        if (live.Status != FiReportCursorValidationStatus.Valid) throw ToException(FiReportProblemRules.Map(live));

        if (record!.ReportKind != FiReportKind.CashBook || record.ActorScopeDigest != binding.ActorScopeDigest
            || record.PartnerId != binding.PartnerId || record.FromDate != binding.From
            || record.ThroughDate != binding.Through || record.AsOfDate is not null || record.KindFilter is not null
            || record.Currency != binding.Currency || record.PageSize != binding.PageSize
            || record.CutoffSequence != position.CutoffSequence)
            throw Corrupt(record.Id);
        var snapshot = Read(record);
        if (position.PageNumber < 2 || (long)(position.PageNumber - 1) * binding.PageSize >= snapshot.Lines.Count)
            throw Corrupt(record.Id);
        return Page(snapshot, record, position.PageNumber, binding, key);
    }

    private static FinanceCashBookPage Page(FiCashBookSnapshot s, FiReportManifestRecord record, int pageNumber,
        FiReportCursorBinding binding, byte[] key)
    {
        var size = binding.PageSize;
        var skip = (pageNumber - 1) * size;
        var rows = s.Lines.Skip(skip).Take(size).Select(x => new FinanceCashBookLine(x.JournalLineId, x.JournalId,
            x.BusinessDate, x.PostedAt, x.SourceModule, x.SourceType, x.SourceId, x.AccountCode, x.Debit, x.Credit,
            x.RunningBalance)).ToArray();
        string? next = null;
        if (skip + rows.Length < s.Lines.Count)
        {
            var issued = FiReportCursorTokenRules.Issue(binding,
                new FiReportCursorPosition(record.CutoffSequence, record.Id, pageNumber + 1), key);
            if (issued.Status != FiReportCursorIssueStatus.Issued) throw ToException(FiReportProblemRules.Map(issued));
            next = issued.Token;
        }

        return new FinanceCashBookPage(s.CompanyId, s.FundAccountId, s.FundAccountCode, s.FundAccountName,
            s.FundAccountActive, s.BaseCurrency, s.From, s.Through, s.OpeningEffectiveDate, s.Opening, s.Debits,
            s.Credits, s.Closing, pageNumber, size, s.Lines.Count, rows, next, record.ExpiresAt);
    }

    /// <summary>Saved snapshot after the payload hash, member list, totals and content digest all agree.</summary>
    private static FiCashBookSnapshot Read(FiReportManifestRecord record)
    {
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(record.PayloadSha256),
                Encoding.ASCII.GetBytes(PayloadHash(record.ManifestJson, record.ReportJson))))
            throw Corrupt(record.Id);
        try
        {
            var payload = JsonSerializer.Deserialize<ManifestPayload>(record.ManifestJson, JsonOptions);
            var snapshot = JsonSerializer.Deserialize<FiCashBookSnapshot>(record.ReportJson, JsonOptions);
            if (payload?.MemberIds is null || snapshot?.Lines is null
                || snapshot.CompanyId != record.CompanyId || snapshot.FundAccountId != record.PartnerId
                || snapshot.From != record.FromDate || snapshot.Through != record.ThroughDate
                || snapshot.BaseCurrency != record.Currency || snapshot.Lines.Count != record.MemberCount
                || !payload.MemberIds.SequenceEqual(snapshot.Lines.Select(x => x.JournalLineId))
                || payload.Opening != snapshot.Opening || payload.Debits != snapshot.Debits
                || payload.Credits != snapshot.Credits || payload.Closing != snapshot.Closing
                || ContentDigest(snapshot) != record.ContentDigest)
                throw Corrupt(record.Id);
            return snapshot;
        }
        catch (JsonException) { throw Corrupt(record.Id); }
    }

    /// <summary>Lowercase hex SHA-256 of the canonical header and every ordered row (ADR-094 content digest).</summary>
    private static string ContentDigest(FiCashBookSnapshot s)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(ContentDomain);
        sb.Append(inv, $"{s.CompanyId}|{s.FundAccountId}|{s.BaseCurrency}|{s.From:yyyy-MM-dd}|{s.Through:yyyy-MM-dd}|")
            .Append(inv, $"{s.OpeningEffectiveDate:yyyy-MM-dd}|{s.Opening}|{s.Debits}|{s.Credits}|{s.Closing}\n");
        foreach (var x in s.Lines)
            sb.Append(inv, $"{x.JournalLineId}|{x.JournalId}|{x.BusinessDate:yyyy-MM-dd}|{x.SourceModule}|")
                .Append(inv, $"{x.SourceType}|{x.SourceId}|{x.AccountCode}|{x.Debit}|{x.Credit}|{x.RunningBalance}\n");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    private static string PayloadHash(string manifestJson, string reportJson) => Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(PayloadDomain + manifestJson + "\n" + reportJson)));

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor is null || actor.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.RoleIds.Count == 0
            || actor.FilterFor(FiCashBookSource.ViewPermission)?.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company cash book permission is required.");
        return actor;
    }

    private static InternalErrorException Corrupt(long id) =>
        new(ManifestInconsistent, $"Saved cash book manifest {id} failed its integrity check.");

    private static ErpException ToException(FiReportProblem? problem) => problem switch
    {
        null => Corrupt(0),
        { Status: 400 } => new RequestValidationException(problem.FieldErrors.Count == 0
            ? new Dictionary<string, string[]> { [TokenField] = [problem.ErrorCode] }
            : problem.FieldErrors.GroupBy(x => x.Key switch
            {
                "token" => TokenField,
                "partnerId" => "fundAccountId",
                "from" or "through" => "dateRange",
                _ => x.Key
            }, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.SelectMany(x => x.Value).ToArray(),
                StringComparer.Ordinal)),
        { Status: 409 } => new ConflictException(ManifestExpired,
            "The saved cash book has expired. Open the cash book again to read the latest movements."),
        _ => new InternalErrorException(ManifestInconsistent,
            "Cash book manifest is inconsistent: " + string.Join("; ", problem.InternalDetails))
    };
}
