using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public static class PurchasePaymentSettlementWorkflowErrors
{
    /// <summary>409: the write-off is no longer Pending when SYS delivers the final decision.</summary>
    public const string ApprovalStateChanged = "FI.PAYMENT_SETTLEMENT.APPROVAL_STATE_CHANGED";
    /// <summary>409: SYS returned an approval state that does not belong to this submission.</summary>
    public const string ApprovalResultInvalid = "FI.PAYMENT_SETTLEMENT.APPROVAL_RESULT_INVALID";
    /// <summary>422: the company base currency differs from the saved write-off currency.</summary>
    public const string BaseCurrencyChanged = "FI.PAYMENT_SETTLEMENT.BASE_CURRENCY_CHANGED";
}

/// <summary>Write-off state after a submit or withdraw; <see cref="Posting"/> is set when it was posted.</summary>
public sealed record PurchasePaymentSettlementWorkflowResult(long Id, string DocumentNo,
    PurchasePaymentSettlementDocumentStatus Status, int Version, ApprovalState Approval,
    PurchasePaymentWriteOffPostingReceipt? Posting);

/// <summary>
/// Final approval of a purchase payment write-off inside the caller's open transaction (WU-FI-006b2; BR-FI-172): saves
/// Approved (the saved version becomes the posting source version), then posts through
/// <see cref="IPurchasePaymentWriteOffPostingService"/> with that version, the saved supplier and
/// <see cref="PurchasePaymentWriteOffFingerprint"/> of the saved lines, which re-checks balances under locks, decreases
/// the payment's unapplied amount and every payable's open amount and marks the document Posted. A Rejected or Fault
/// posting throws the FI posting code (bad lines travel as <c>lineErrors</c>); the caller's transaction must then roll
/// back (Fault has already rolled it back), leaving the document, balances and SYS round unchanged.
/// </summary>
public sealed class PurchasePaymentSettlementApprovalPosting(MyErpDbContext db,
    IPurchasePaymentWriteOffPostingService posting)
{
    public async Task<PurchasePaymentWriteOffPostingReceipt> ApproveAndPostAsync(
        PurchasePaymentSettlementDocument document, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Payment write-off approval posting requires the caller's open transaction.");
        document.Status = PurchasePaymentSettlementDocumentStatus.Approved;
        await db.SaveChangesAsync(token);
        var lines = await db.Set<PurchasePaymentSettlementDocumentLine>().AsNoTracking()
            .Where(x => x.SettlementDocumentId == document.Id).OrderBy(x => x.LineNo).ToListAsync(token);
        var result = await posting.PostInCurrentTransactionAsync(new PurchasePaymentWriteOffPostingCommand(
            document.CompanyId, document.Id, document.SupplierId, document.Version,
            PurchasePaymentWriteOffFingerprint.Create(document, lines)), token);
        if (result.Kind is not (PurchasePaymentPostingOutcomeKind.Posted or PurchasePaymentPostingOutcomeKind.Unchanged)
            || result.Receipt is null)
        {
            db.ChangeTracker.Clear();
            throw ToException(result);
        }
        document.Status = PurchasePaymentSettlementDocumentStatus.Posted;
        return result.Receipt;
    }

    /// <summary>FI write-off posting failure → ERP exception with the stable code; bad lines travel as <c>lineErrors</c>.</summary>
    internal static Exception ToException(PurchasePaymentWriteOffPostingResult result)
    {
        var code = result.ErrorCode ?? PurchasePaymentWriteOffPostingErrors.WriteFailed;
        if (result.LineErrors is { Count: > 0 } lineErrors && result.HttpStatus is 400 or 422)
            return new BusinessRuleException(code, "One or more lines cannot be settled.")
            {
                Extensions = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    [PurchasePaymentSettlementDraftService.LineErrorsExtension] = lineErrors
                }
            };
        return result.HttpStatus switch
        {
            404 => new NotFoundException(code, "Payment write-off", code),
            409 => new ConflictException(code, "The payment write-off could not be posted; reload and retry."),
            400 or 422 => new BusinessRuleException(code, "The payment write-off cannot be posted."),
            _ => new InvalidOperationException($"FI payment write-off posting failed ({result.HttpStatus} {code})."),
        };
    }
}

/// <summary>
/// SYS final decision for <c>AP.SETTLEMENT</c> inside SYS's approval transaction, before its SaveChanges:
/// Approved → approve and post in the same transaction (any posting failure throws, so the whole approval rolls back);
/// Rejected → Rejected (editable again, no balance effect; SYS keeps the reason in its history). SYS allows only one
/// pending round per document, so a Pending document identifies the round.
/// </summary>
public sealed class PurchasePaymentSettlementApprovalResultHandler(MyErpDbContext db,
    PurchasePaymentSettlementApprovalPosting approval) : IApprovalResultHandler
{
    public string DocumentType => PurchasePaymentSettlementDraftService.DocumentType;

    /// <summary>送審人收到審批結果通知時開啟的單據頁（REQ_F4117.30.4）。</summary>
    public string? DocumentPath(long documentId) => $"/ap/payment-settlements/{documentId}/edit";

    public async Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status is not (ApprovalStatus.Approved or ApprovalStatus.Rejected))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned approval transaction is required.");

        var document = await db.Set<PurchasePaymentSettlementDocument>()
            .SingleOrDefaultAsync(x => x.Id == result.DocumentId, cancellationToken)
            ?? throw new NotFoundException(PurchasePaymentSettlementErrors.NotFound, "Payment write-off", result.DocumentId);
        if (document.Status != PurchasePaymentSettlementDocumentStatus.Pending)
            throw new ConflictException(PurchasePaymentSettlementWorkflowErrors.ApprovalStateChanged,
                "The payment write-off is no longer waiting for approval.");
        if (result.Status == ApprovalStatus.Rejected)
            document.Status = PurchasePaymentSettlementDocumentStatus.Rejected;
        else
            await approval.ApproveAndPostAsync(document, cancellationToken);
    }
}

/// <summary>
/// WU-FI-006b2: submit a Draft or Rejected purchase payment write-off to SYS (re-checked with the Draft rules: Posted
/// payment, unapplied amount, payables of the supplier in the base currency within their open amounts, every bad line
/// in one 422; a zero-step workflow approves and posts in the same transaction) and withdraw a Pending one back to Draft.
/// Both need <c>AP.SETTLEMENT.SUBMIT</c>; the row is locked (UPDLOCK) before 404 → 409 (version) → 422 (status).
/// </summary>
public sealed class PurchasePaymentSettlementSubmissionService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, PurchasePaymentSettlementDraftService drafts,
    IApprovalWorkflowService workflow, PurchasePaymentSettlementApprovalPosting approval)
{
    private const int ApprovalRemarkMaxLength = 200;

    public Task<PurchasePaymentSettlementWorkflowResult> SubmitAsync(long id, int version,
        CancellationToken token = default) =>
        RunAsync(id, version, submit: true, async (companyId, document) =>
        {
            var lines = await db.Set<PurchasePaymentSettlementDocumentLine>().AsNoTracking()
                .Where(x => x.SettlementDocumentId == document.Id).OrderBy(x => x.LineNo)
                .Select(x => new PurchasePaymentSettlementLineInput(x.PayableId, x.Amount)).ToListAsync(token);
            var (_, baseCurrency) = await drafts.PrepareAsync(companyId, new(document.PaymentId,
                document.BusinessDate, lines, document.Remark), token);
            if (!string.Equals(baseCurrency, document.Currency, StringComparison.Ordinal))
                throw new BusinessRuleException(PurchasePaymentSettlementWorkflowErrors.BaseCurrencyChanged,
                    "The company base currency changed after the write-off was saved; edit and save it again.");
            document.Status = PurchasePaymentSettlementDocumentStatus.Pending;
            var state = await workflow.SubmitAsync(new ApprovalSubmission(
                PurchasePaymentSettlementDraftService.DocumentType, document.Id, document.DocumentNo,
                document.TotalAmount,
                document.Remark is { Length: > ApprovalRemarkMaxLength }
                    ? document.Remark[..ApprovalRemarkMaxLength]
                    : document.Remark), token);
            Verify(state, document.Id, ApprovalStatus.Pending, ApprovalStatus.Approved);
            PurchasePaymentWriteOffPostingReceipt? posted = null;
            if (state.Status == ApprovalStatus.Approved)
                posted = await approval.ApproveAndPostAsync(document, token);
            return (state, posted);
        }, token);

    public Task<PurchasePaymentSettlementWorkflowResult> WithdrawAsync(long id, int version,
        CancellationToken token = default) =>
        RunAsync(id, version, submit: false, async (_, document) =>
        {
            var state = await workflow.CancelAsync(PurchasePaymentSettlementDraftService.DocumentType, document.Id, token);
            Verify(state, document.Id, ApprovalStatus.Cancelled);
            document.Status = PurchasePaymentSettlementDocumentStatus.Draft;
            return (state, (PurchasePaymentWriteOffPostingReceipt?)null);
        }, token);

    private async Task<PurchasePaymentSettlementWorkflowResult> RunAsync(long id, int version, bool submit,
        Func<long, PurchasePaymentSettlementDocument,
            Task<(ApprovalState State, PurchasePaymentWriteOffPostingReceipt? Posted)>> action,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization,
            PurchasePaymentSettlementDraftService.SubmitPermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.ap_payment_settlement_doc WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
                id, companyId).ToListAsync(token);
            var document = await db.Set<PurchasePaymentSettlementDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
                ?? throw new NotFoundException(PurchasePaymentSettlementErrors.NotFound, "Payment write-off", id);
            if (version < 1 || document.Version != version) throw new ConflictException();
            var allowed = submit
                ? document.Status is PurchasePaymentSettlementDocumentStatus.Draft
                    or PurchasePaymentSettlementDocumentStatus.Rejected
                : document.Status == PurchasePaymentSettlementDocumentStatus.Pending;
            if (!allowed)
                throw new BusinessRuleException(PurchasePaymentSettlementErrors.InvalidStatus, submit
                    ? "Only a Draft or Rejected write-off can be submitted."
                    : "Only a Pending write-off can be withdrawn.");
            var (state, posted) = await action(companyId, document);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return new(document.Id, document.DocumentNo, document.Status, document.Version, state, posted);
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

    private static void Verify(ApprovalState state, long documentId, params ApprovalStatus[] allowed)
    {
        if (state is null || state.DocumentType != PurchasePaymentSettlementDraftService.DocumentType
            || state.DocumentId != documentId || state.InstanceId <= 0 || !allowed.Contains(state.Status))
            throw new ConflictException(PurchasePaymentSettlementWorkflowErrors.ApprovalResultInvalid,
                "SYS returned an invalid payment write-off approval state.");
    }
}
