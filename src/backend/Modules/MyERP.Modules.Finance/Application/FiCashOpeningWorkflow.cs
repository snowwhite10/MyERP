using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public static class FiCashOpeningWorkflowErrors
{
    /// <summary>409: the opening is no longer Pending for this SYS round when the final decision arrives.</summary>
    public const string ApprovalStateChanged = "FI.CASH_OPENING.APPROVAL_STATE_CHANGED";
    /// <summary>409: SYS returned a state that does not belong to this submission.</summary>
    public const string ApprovalResultInvalid = "FI.CASH_OPENING.APPROVAL_RESULT_INVALID";
    /// <summary>422: the company base currency differs from the saved opening currency.</summary>
    public const string BaseCurrencyChanged = "FI.CASH_OPENING.BASE_CURRENCY_CHANGED";
    /// <summary>409: another transaction holds the opening posting lock; retry later.</summary>
    public const string LockTimeout = "FI.CASH_OPENING.LOCK_TIMEOUT";
    /// <summary>500: GL already holds the opening source key, or the posted journal does not match; rolled back.</summary>
    public const string InconsistentState = "FI.CASH_OPENING.INCONSISTENT_STATE";
}

/// <summary>Opening after submit or withdraw, with the SYS round state.</summary>
public sealed record FiCashOpeningWorkflowResult(FiCashOpeningDetail Opening, ApprovalState Approval);

/// <summary>Client version for submit/withdraw.</summary>
public sealed record FiCashOpeningVersionRequest(int Version);

/// <summary>
/// WU-FI-010a3b1c (ADR-283): final approval of a Pending opening inside the caller's open transaction. MD account,
/// base currency, offset account and the absence of any cash-book history are re-checked under locks. Nonzero posts one
/// balanced GL source (fund ledger vs. equity offset) and its cash-side <c>fi_cash_book_line</c>; zero posts nothing
/// but is still Posted evidence. Any failure throws; the caller's transaction must roll back.
/// </summary>
public interface IFiCashOpeningPosting
{
    Task PostApprovedAsync(FiCashOpening opening, CancellationToken cancellationToken);
}

/// <summary>
/// SYS final decision for <c>CM.CASH_OPENING</c> inside SYS's approval transaction: Approved → atomic posting (any
/// failure rolls the whole approval back); Rejected → Rejected (editable, no ledger effect). The SYS instance must
/// equal the saved round, so an old round can never post a newer claim.
/// </summary>
public sealed class FiCashOpeningApprovalResultHandler(MyErpDbContext db, IFiCashOpeningPosting posting)
    : IApprovalResultHandler
{
    public string DocumentType => FiCashOpeningSubmissionService.DocumentType;

    /// <summary>送審人收到審批結果通知時開啟的單據頁（REQ_F4117.30.4）。</summary>
    public string? DocumentPath(long documentId) => "/cm/cash-openings";

    public async Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status is not (ApprovalStatus.Approved or ApprovalStatus.Rejected))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned approval transaction is required.");
        var opening = await db.Set<FiCashOpening>().SingleOrDefaultAsync(x => x.Id == result.DocumentId, cancellationToken)
            ?? throw new NotFoundException(FiCashOpeningErrors.NotFound, "Cash opening", result.DocumentId);
        if (opening.Status != FiCashOpeningStatus.Pending || opening.ApprovalInstanceId != result.InstanceId)
            throw new ConflictException(FiCashOpeningWorkflowErrors.ApprovalStateChanged,
                "The cash opening is no longer waiting for this approval round.");
        if (result.Status == ApprovalStatus.Rejected)
            opening.Status = FiCashOpeningStatus.Rejected;
        else
        {
            // SYS has not saved its own step and round yet; the GL writer refuses pending changes in the shared context.
            await db.SaveChangesAsync(cancellationToken);
            await posting.PostApprovedAsync(opening, cancellationToken);
        }
    }
}

/// <summary>
/// WU-FI-010a3b1b/c (ADR-283): submit a Draft or Rejected opening to SYS and withdraw a Pending one. Both need
/// <c>CM.CASH_OPENING.SUBMIT</c>; the row is locked (UPDLOCK) before 404 → 409 (version) → 422 (status). MD account,
/// base currency, offset account and cash history are re-checked before SYS is called. A zero-step SYS workflow approves
/// at once and the opening is posted in the same transaction, so no approved opening can exist without its GL evidence.
/// </summary>
public sealed class FiCashOpeningSubmissionService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, FiCashOpeningDraftService drafts, MyERP.Modules.MasterData.Contracts.IChartOfAccounts chart,
    IApprovalWorkflowService workflow, IFiCashOpeningPosting posting)
{
    public const string DocumentType = "CM.CASH_OPENING";
    public const string SubmitPermission = "CM.CASH_OPENING.SUBMIT";

    public Task<FiCashOpeningWorkflowResult> SubmitAsync(long fundAccountId, int version,
        CancellationToken token = default) =>
        RunAsync(fundAccountId, version, submit: true, async (opening, companyId) =>
        {
            var (account, currency) = await drafts.PrepareAsync(opening.FundAccountId, token);
            if (!string.Equals(currency, opening.BaseCurrency, StringComparison.Ordinal))
                throw new BusinessRuleException(FiCashOpeningWorkflowErrors.BaseCurrencyChanged,
                    "The company base currency changed after the opening was saved; edit and save it again.");
            await FiCashOpeningDraftService.RequireOffsetAsync(chart, account, opening.Amount, opening.OffsetAccountId,
                token);
            await drafts.RequireNoHistoryAsync(companyId, opening.FundAccountId, token);
            var state = await workflow.SubmitAsync(new ApprovalSubmission(DocumentType, opening.Id,
                $"OPEN-{account.Code}", Math.Abs(opening.Amount),
                $"{account.Code} {opening.EffectiveDate:yyyy-MM-dd} {opening.Amount:0.####} {opening.BaseCurrency}"), token);
            Verify(state, opening.Id, ApprovalStatus.Pending, ApprovalStatus.Approved);
            opening.Status = FiCashOpeningStatus.Pending;
            opening.ApprovalInstanceId = state.InstanceId;
            opening.ApprovalInstanceVersion = version;
            if (state.Status == ApprovalStatus.Approved)
            {
                await db.SaveChangesAsync(token);
                await posting.PostApprovedAsync(opening, token);
            }
            return (state, account);
        }, token);

    public Task<FiCashOpeningWorkflowResult> WithdrawAsync(long fundAccountId, int version,
        CancellationToken token = default) =>
        RunAsync(fundAccountId, version, submit: false, async (opening, _) =>
        {
            var state = await workflow.CancelAsync(DocumentType, opening.Id, token);
            Verify(state, opening.Id, ApprovalStatus.Cancelled);
            opening.Status = FiCashOpeningStatus.Draft;
            opening.ApprovalInstanceId = null;
            opening.ApprovalInstanceVersion = null;
            var account = await drafts.FindAccountAsync(opening.FundAccountId, token);
            return (state, account);
        }, token);

    private async Task<FiCashOpeningWorkflowResult> RunAsync(long fundAccountId, int version, bool submit,
        Func<FiCashOpening, long, Task<(ApprovalState State, MyERP.Modules.MasterData.Contracts.FundAccountInfo Account)>> action,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, SubmitPermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.fi_cash_opening WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE [company_id] = {0} AND [fund_account_id] = {1}", companyId, fundAccountId).ToListAsync(token);
            var opening = await db.Set<FiCashOpening>().SingleOrDefaultAsync(x => x.CompanyId == companyId
                && x.FundAccountId == fundAccountId, token) ?? throw FiCashOpeningDraftService.Missing(fundAccountId);
            if (version < 1 || opening.Version != version) throw new ConflictException();
            var allowed = submit
                ? opening.Status is FiCashOpeningStatus.Draft or FiCashOpeningStatus.Rejected
                : opening.Status == FiCashOpeningStatus.Pending;
            if (!allowed)
                throw new BusinessRuleException(FiCashOpeningErrors.InvalidStatus, submit
                    ? "Only a Draft or Rejected opening can be submitted."
                    : "Only a Pending opening can be withdrawn.");
            var (state, account) = await action(opening, companyId);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return new(await drafts.DetailAsync(opening, account, token), state);
        }
        catch (Exception ex)
        {
            if (db.Database.CurrentTransaction is not null)
                await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            if (ex is DbUpdateConcurrencyException) throw new ConflictException();
            throw;
        }
    }

    private static void Verify(ApprovalState state, long openingId, params ApprovalStatus[] allowed)
    {
        if (state is null || state.DocumentType != DocumentType || state.DocumentId != openingId
            || state.InstanceId <= 0 || !allowed.Contains(state.Status))
            throw new ConflictException(FiCashOpeningWorkflowErrors.ApprovalResultInvalid,
                "SYS returned an invalid cash opening approval state.");
    }
}
