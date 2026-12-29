using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public static class PurchasePaymentWorkflowErrors
{
    /// <summary>409: the purchase payment is no longer Pending when SYS delivers the final decision.</summary>
    public const string ApprovalStateChanged = "FI.PURCHASE_PAYMENT.APPROVAL_STATE_CHANGED";
    /// <summary>409: SYS returned an approval state that does not belong to this submission.</summary>
    public const string ApprovalResultInvalid = "FI.PURCHASE_PAYMENT.APPROVAL_RESULT_INVALID";
    /// <summary>422: the company base currency differs from the saved document currency.</summary>
    public const string BaseCurrencyChanged = "FI.PURCHASE_PAYMENT.BASE_CURRENCY_CHANGED";
}

/// <summary>Purchase payment state after a submit or withdraw; <see cref="Posting"/> is set when it was posted.</summary>
public sealed record PurchasePaymentWorkflowResult(long Id, string DocumentNo, PurchasePaymentDocumentStatus Status,
    int Version, ApprovalState Approval, PurchasePaymentPostingReceipt? Posting);

/// <summary>
/// Final approval of a purchase payment inside the caller's open transaction (WU-FI-006b1; BR-FI-171): saves Approved
/// (the saved version becomes the posting source version), then posts through <see cref="IPurchasePaymentPostingService"/>
/// with that version, the saved supplier and <see cref="PurchasePaymentFingerprint"/>, which marks the document Posted
/// and writes the payment source and cash book line. Any Rejected or Fault posting throws the FI posting code; the
/// caller's transaction must then roll back (Fault has already rolled it back), leaving the document and SYS round
/// unchanged.
/// </summary>
public sealed class PurchasePaymentApprovalPosting(MyErpDbContext db, IPurchasePaymentPostingService posting)
{
    public async Task<PurchasePaymentPostingReceipt> ApproveAndPostAsync(PurchasePaymentDocument document,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Purchase payment approval posting requires the caller's open transaction.");
        document.Status = PurchasePaymentDocumentStatus.Approved;
        await db.SaveChangesAsync(token);
        var result = await posting.PostInCurrentTransactionAsync(new PurchasePaymentPostingCommand(
            document.CompanyId, document.Id, document.SupplierId, document.Version,
            PurchasePaymentFingerprint.Create(document)), token);
        if (result.Kind is not (PurchasePaymentPostingOutcomeKind.Posted or PurchasePaymentPostingOutcomeKind.Unchanged)
            || result.Receipt is null)
        {
            db.ChangeTracker.Clear();
            throw ToException(result.HttpStatus, result.ErrorCode ?? PurchasePaymentPostingErrors.WriteFailed);
        }
        document.Status = PurchasePaymentDocumentStatus.Posted;
        return result.Receipt;
    }

    /// <summary>FI posting status → the matching ERP exception, keeping the stable posting error code.</summary>
    internal static Exception ToException(int status, string code) => status switch
    {
        404 => new NotFoundException(code, "Purchase payment", code),
        409 => new ConflictException(code, "The purchase payment could not be posted; reload and retry."),
        400 or 422 => new BusinessRuleException(code, "The purchase payment cannot be posted."),
        _ => new InvalidOperationException($"FI purchase payment posting failed ({status} {code})."),
    };
}

/// <summary>
/// SYS final decision for <c>AP.PAYMENT</c> inside SYS's approval transaction, before its SaveChanges:
/// Approved → approve and post in the same transaction (any posting failure throws, so the whole approval rolls back);
/// Rejected → Rejected (editable or resubmittable, no ledger effect; SYS keeps the reason in its history). SYS allows
/// only one pending round per document, so a Pending document identifies the round.
/// </summary>
public sealed class PurchasePaymentApprovalResultHandler(MyErpDbContext db, PurchasePaymentApprovalPosting approval)
    : IApprovalResultHandler
{
    public string DocumentType => PurchasePaymentDraftService.DocumentType;

    /// <summary>送審人收到審批結果通知時開啟的單據頁（REQ_F4117.30.4）。</summary>
    public string? DocumentPath(long documentId) => "/ap/purchase-payments";

    public async Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status is not (ApprovalStatus.Approved or ApprovalStatus.Rejected))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned approval transaction is required.");

        var document = await db.Set<PurchasePaymentDocument>()
            .SingleOrDefaultAsync(x => x.Id == result.DocumentId, cancellationToken)
            ?? throw new NotFoundException(PurchasePaymentDraftErrors.NotFound, "Purchase payment", result.DocumentId);
        if (document.Status != PurchasePaymentDocumentStatus.Pending)
            throw new ConflictException(PurchasePaymentWorkflowErrors.ApprovalStateChanged,
                "The purchase payment is no longer waiting for approval.");
        if (result.Status == ApprovalStatus.Rejected)
            document.Status = PurchasePaymentDocumentStatus.Rejected;
        else
            await approval.ApproveAndPostAsync(document, cancellationToken);
    }
}

/// <summary>
/// WU-FI-006b1: submit a Draft or Rejected purchase payment to SYS (MD supplier, fund account and base currency
/// re-checked; a zero-step workflow approves and posts in the same transaction) and withdraw a Pending one back to
/// Draft. Both need <c>AP.PAYMENT.SUBMIT</c>; the row is locked (UPDLOCK) before 404 → 409 (version) → 422 (status).
/// </summary>
public sealed class PurchasePaymentSubmissionService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, PurchasePaymentDraftService drafts, IApprovalWorkflowService workflow,
    PurchasePaymentApprovalPosting approval)
{
    private const int ApprovalRemarkMaxLength = 200;

    public Task<PurchasePaymentWorkflowResult> SubmitAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, submit: true, async document =>
        {
            var baseCurrency = await drafts.PrepareAsync(new(document.SupplierId, document.BankAccountId,
                document.BankReference, document.BusinessDate, document.Amount, document.Remark), token);
            if (!string.Equals(baseCurrency, document.Currency, StringComparison.Ordinal))
                throw new BusinessRuleException(PurchasePaymentWorkflowErrors.BaseCurrencyChanged,
                    "The company base currency changed after the purchase payment was saved; edit and save it again.");
            document.Status = PurchasePaymentDocumentStatus.Pending;
            var state = await workflow.SubmitAsync(new ApprovalSubmission(PurchasePaymentDraftService.DocumentType,
                document.Id, document.DocumentNo, document.Amount,
                document.Remark is { Length: > ApprovalRemarkMaxLength }
                    ? document.Remark[..ApprovalRemarkMaxLength]
                    : document.Remark), token);
            Verify(state, document.Id, ApprovalStatus.Pending, ApprovalStatus.Approved);
            PurchasePaymentPostingReceipt? posted = null;
            if (state.Status == ApprovalStatus.Approved)
                posted = await approval.ApproveAndPostAsync(document, token);
            return (state, posted);
        }, token);

    public Task<PurchasePaymentWorkflowResult> WithdrawAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, submit: false, async document =>
        {
            var state = await workflow.CancelAsync(PurchasePaymentDraftService.DocumentType, document.Id, token);
            Verify(state, document.Id, ApprovalStatus.Cancelled);
            document.Status = PurchasePaymentDocumentStatus.Draft;
            return (state, (PurchasePaymentPostingReceipt?)null);
        }, token);

    private async Task<PurchasePaymentWorkflowResult> RunAsync(long id, int version, bool submit,
        Func<PurchasePaymentDocument, Task<(ApprovalState State, PurchasePaymentPostingReceipt? Posted)>> action,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization,
            PurchasePaymentDraftService.SubmitPermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.ap_purchase_payment_doc WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
                id, companyId).ToListAsync(token);
            var document = await db.Set<PurchasePaymentDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
                ?? throw new NotFoundException(PurchasePaymentDraftErrors.NotFound, "Purchase payment", id);
            if (version < 1 || document.Version != version) throw new ConflictException();
            var allowed = submit
                ? document.Status is PurchasePaymentDocumentStatus.Draft or PurchasePaymentDocumentStatus.Rejected
                : document.Status == PurchasePaymentDocumentStatus.Pending;
            if (!allowed)
                throw new BusinessRuleException(PurchasePaymentDraftErrors.InvalidStatus, submit
                    ? "Only a Draft or Rejected purchase payment can be submitted."
                    : "Only a Pending purchase payment can be withdrawn.");
            var (state, posted) = await action(document);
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
        if (state is null || state.DocumentType != PurchasePaymentDraftService.DocumentType
            || state.DocumentId != documentId || state.InstanceId <= 0 || !allowed.Contains(state.Status))
            throw new ConflictException(PurchasePaymentWorkflowErrors.ApprovalResultInvalid,
                "SYS returned an invalid purchase payment approval state.");
    }
}
