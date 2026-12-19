using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>The opening being posted by the current scope (hand-off to <see cref="FiCashOpeningMappingVersionSource"/>).</summary>
public sealed class FiCashOpeningPostingScope
{
    public long OpeningId { get; set; }
}

/// <summary>
/// GL <c>FI/CashOpening</c> mapping version (ADR-283): the offset account is part of the opening row, so the saved row
/// version is the mapping version. Read on the scoped DbContext inside the posting transaction; no opening in scope or
/// another company → 0 (GL rejects).
/// </summary>
public sealed class FiCashOpeningMappingVersionSource(MyErpDbContext db, FiCashOpeningPostingScope scope)
    : IGlPostingMappingVersionSource
{
    public string SourceModule => FinanceModuleContracts.ModuleCode;

    public string SourceType => FiCashOpeningPostingService.SourceType;

    public async Task<int> ReadCurrentVersionAsync(long companyId, CancellationToken cancellationToken) =>
        companyId <= 0 || db.CurrentCompanyId != companyId || scope.OpeningId <= 0
            ? 0
            : await db.Set<FiCashOpening>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.Id == scope.OpeningId)
                .Select(x => x.Version).SingleOrDefaultAsync(cancellationToken);
}

/// <summary>
/// Versioned canonical hash of the opening fields the posting writes: company, opening ID, fund account, effective
/// date, currency, amount (4 decimals) and offset account. Length-prefixed; <c>FI-CASH-OPENING-v1:</c> + 64 hex.
/// </summary>
public static class FiCashOpeningFingerprint
{
    public const string Prefix = "FI-CASH-OPENING-v1:";

    public static string Create(FiCashOpening opening)
    {
        ArgumentNullException.ThrowIfNull(opening);
        var canonical = new StringBuilder(Prefix);
        foreach (var value in new[]
                 {
                     opening.CompanyId.ToString(CultureInfo.InvariantCulture),
                     opening.Id.ToString(CultureInfo.InvariantCulture),
                     opening.FundAccountId.ToString(CultureInfo.InvariantCulture),
                     opening.EffectiveDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                     opening.BaseCurrency,
                     opening.Amount.ToString("0.0000", CultureInfo.InvariantCulture),
                     (opening.OffsetAccountId ?? 0).ToString(CultureInfo.InvariantCulture)
                 })
            canonical.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
        return Prefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }
}

/// <summary>
/// WU-FI-010a3b1c (ADR-283, BR-FI-080a): posts an approved opening inside the caller's transaction. Lock order:
/// applock <c>fi_cash_opening:{company}:{fund}</c>, then the fund's <c>fi_cash_book_line</c> key range (UPDLOCK,
/// HOLDLOCK) so no cash posting can slip in between the history check and the opening line, then the GL period/source
/// keys inside <see cref="IGlJoinedPostingService"/>. Positive: Dr fund ledger, Cr equity offset; negative: the
/// reverse; the fund leg is line 1 and is projected to <c>fi_cash_book_line</c>. Zero: Posted with no GL or cash line.
/// GL's permanent source key makes a replayed or concurrent second posting impossible; GL Unchanged means FI lost its
/// evidence and is a 500 with a full rollback.
/// </summary>
internal sealed class FiCashOpeningPostingService(
    MyErpDbContext db,
    ICurrentCompany company,
    FiCashOpeningDraftService drafts,
    IChartOfAccounts chart,
    IGlJoinedPostingService joined,
    FiCashOpeningPostingScope scope) : IFiCashOpeningPosting
{
    public const string SourceType = "CashOpening";

    internal int LockTimeoutMilliseconds { get; set; } = 15_000;

    public async Task PostApprovedAsync(FiCashOpening opening, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(opening);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("FI cash opening posting requires the caller's open SQL transaction.");
        if (company.CompanyId != opening.CompanyId || db.CurrentCompanyId != opening.CompanyId)
            throw FiCashOpeningDraftService.Missing(opening.FundAccountId);
        if (opening.Status != FiCashOpeningStatus.Pending || opening.ApprovalInstanceId is not > 0)
            throw new ConflictException(FiCashOpeningWorkflowErrors.ApprovalStateChanged,
                "The cash opening is no longer waiting for approval.");
        if (!await PostingServiceSupport.TryLockAsync(db, string.Create(CultureInfo.InvariantCulture,
                $"fi_cash_opening:{opening.CompanyId}:{opening.FundAccountId}"), LockTimeoutMilliseconds, cancellationToken))
            throw new ConflictException(FiCashOpeningWorkflowErrors.LockTimeout,
                "Another transaction is posting this fund account; retry later.");

        var (account, currency) = await drafts.PrepareAsync(opening.FundAccountId, cancellationToken);
        if (!string.Equals(currency, opening.BaseCurrency, StringComparison.Ordinal))
            throw new BusinessRuleException(FiCashOpeningWorkflowErrors.BaseCurrencyChanged,
                "The company base currency changed after the opening was saved.");
        var offset = await FiCashOpeningDraftService.RequireOffsetAsync(chart, account, opening.Amount,
            opening.OffsetAccountId, cancellationToken);
        await drafts.RequireNoHistoryAsync(opening.CompanyId, opening.FundAccountId, cancellationToken);

        if (opening.Amount == 0m)
        {
            // BR-FI-080a: explicit zero is approved evidence, never a zero-amount GL or cash line.
            opening.Status = FiCashOpeningStatus.Posted;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var magnitude = Math.Abs(opening.Amount);
        var legs = opening.Amount > 0m
            ? new[] { (account.LedgerAccountCode!, magnitude, 0m), (offset!.Code, 0m, magnitude) }
            : new[] { (account.LedgerAccountCode!, 0m, magnitude), (offset!.Code, magnitude, 0m) };
        var mappingVersion = opening.Version;
        var (draft, invalidLine) = await PostingJournalDraft.BuildAsync(chart, opening.CompanyId, mappingVersion, legs,
            cancellationToken);
        if (draft is null)
            throw new BusinessRuleException(FiCashOpeningErrors.OffsetAccountInvalid,
                $"Journal line {invalidLine} uses an account that cannot be posted.");

        scope.OpeningId = opening.Id;
        var posted = await joined.PostInCurrentTransactionAsync(new GlPostingRequest(opening.CompanyId,
            new GlPostingSource(opening.CompanyId, FinanceModuleContracts.ModuleCode, SourceType, opening.Id,
                opening.Version, FiCashOpeningFingerprint.Create(opening)),
            opening.EffectiveDate, currency, draft, mappingVersion), cancellationToken);
        switch (posted.Kind)
        {
            case GlPostingOutcomeKind.Posted when posted.JournalId is > 0:
                break;
            case GlPostingOutcomeKind.Rejected:
                db.ChangeTracker.Clear();
                throw ToException(posted.HttpStatus ?? 500, posted.ErrorCode ?? FiCashOpeningWorkflowErrors.InconsistentState);
            case GlPostingOutcomeKind.Fault:
                db.ChangeTracker.Clear();
                throw ToException(posted.HttpStatus ?? 500, posted.ErrorCode ?? FiCashOpeningWorkflowErrors.InconsistentState);
            default:
                await FaultAsync();
                break;
        }

        var journal = await db.Set<GlJournal>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.CompanyId == opening.CompanyId && x.Id == posted.JournalId, cancellationToken);
        var cashLeg = await db.Set<GlJournalLine>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.CompanyId == opening.CompanyId && x.JournalId == posted.JournalId && x.Sequence == 1, cancellationToken);
        if (journal is null || cashLeg is null || journal.BusinessDate != opening.EffectiveDate
            || journal.BaseCurrency != currency || cashLeg.Debit - cashLeg.Credit != opening.Amount)
            await FaultAsync();

        db.Set<FiCashBookLine>().Add(new FiCashBookLine
        {
            FundAccountId = opening.FundAccountId,
            GlAccountId = cashLeg!.AccountId,
            JournalId = journal!.Id,
            JournalLineId = cashLeg.Id,
            SourceKeyId = journal.SourceKeyId,
            BusinessDate = journal.BusinessDate,
            PostedAt = journal.CreatedAt,
            Debit = cashLeg.Debit,
            Credit = cashLeg.Credit,
            BaseCurrency = journal.BaseCurrency
        });
        opening.Status = FiCashOpeningStatus.Posted;
        opening.GlSourceKeyId = journal.SourceKeyId;
        opening.GlJournalId = journal.Id;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>GL posting status → the matching ERP exception, keeping GL's stable error code.</summary>
    private static Exception ToException(int status, string code) => status switch
    {
        404 => new NotFoundException(code, "Cash opening posting", code),
        409 => new ConflictException(code, "The cash opening could not be posted; reload and retry."),
        400 or 422 => new BusinessRuleException(code, "The cash opening cannot be posted."),
        _ => new InvalidOperationException($"FI cash opening posting failed ({status} {code})."),
    };

    private async Task FaultAsync()
    {
        db.ChangeTracker.Clear();
        await PostingServiceSupport.RollbackCallerTransactionAsync(db);
        throw new InvalidOperationException(
            $"FI cash opening posting failed ({FiCashOpeningWorkflowErrors.InconsistentState}).");
    }
}
