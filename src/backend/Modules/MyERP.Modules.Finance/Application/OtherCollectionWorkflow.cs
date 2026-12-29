using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public static class OtherCollectionWorkflowErrors
{
    /// <summary>409: the other collection is no longer Pending when SYS delivers the final decision.</summary>
    public const string ApprovalStateChanged = "FI.OTHER_COLLECTION.APPROVAL_STATE_CHANGED";
    /// <summary>409: SYS returned an approval state that does not belong to this submission.</summary>
    public const string ApprovalResultInvalid = "FI.OTHER_COLLECTION.APPROVAL_RESULT_INVALID";
    /// <summary>422: the company base currency differs from the saved document currency.</summary>
    public const string BaseCurrencyChanged = "FI.OTHER_COLLECTION.BASE_CURRENCY_CHANGED";
}

/// <summary>Other collection state after a submit or withdraw; <see cref="Posting"/> is set when it was posted.</summary>
public sealed record OtherCollectionWorkflowResult(long Id, string DocumentNo, OtherCollectionDocumentStatus Status,
    int Version, ApprovalState Approval, OtherCollectionPostingReceipt? Posting);

/// <summary>
/// Final approval of an other collection inside the caller's open transaction (WU-FI-007b1, ADR-259; BR-FI-053/056/057):
/// saves Approved (the saved version becomes the posting source version), posts through
/// <see cref="IOtherCollectionPostingService"/> with that version and <see cref="OtherCollectionFingerprint"/>, which
/// marks the document Posted. Any Rejected or Fault posting throws the FI posting code; the caller's transaction must
/// then roll back (Fault has already rolled it back), leaving the document and SYS round unchanged.
/// </summary>
public sealed class OtherCollectionApprovalPosting(MyErpDbContext db, IOtherCollectionPostingService posting)
{
    public async Task<OtherCollectionPostingReceipt> ApproveAndPostAsync(OtherCollectionDocument document,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "Other collection approval posting requires the caller's open transaction.");
        document.Status = OtherCollectionDocumentStatus.Approved;
        await db.SaveChangesAsync(token);
        var result = await posting.PostInCurrentTransactionAsync(new OtherCollectionPostingCommand(
            document.CompanyId, document.Id, document.Version, OtherCollectionFingerprint.Create(document)), token);
        if (result.Kind is not (OtherCollectionPostingOutcomeKind.Posted or OtherCollectionPostingOutcomeKind.Unchanged)
            || result.Receipt is null)
        {
            db.ChangeTracker.Clear();
            throw ToException(result.HttpStatus, result.ErrorCode ?? OtherCollectionPostingErrors.WriteFailed);
        }
        document.Status = OtherCollectionDocumentStatus.Posted;
        return result.Receipt;
    }

    /// <summary>FI posting status → the matching ERP exception, keeping the stable posting error code (BR-FI-057).</summary>
    internal static Exception ToException(int status, string code) => status switch
    {
        404 => new NotFoundException(code, "Other collection", code),
        409 => new ConflictException(code, "The other collection could not be posted; reload and retry."),
        400 or 422 => new BusinessRuleException(code, "The other collection cannot be posted."),
        _ => new InvalidOperationException($"FI other collection posting failed ({status} {code})."),
    };
}

/// <summary>
/// SYS final decision for <c>AR.OTHER_COLLECTION</c> inside SYS's approval transaction, before its SaveChanges:
/// Approved → approve and post in the same transaction (any posting failure throws, so the whole approval rolls back);
/// Rejected → Rejected (editable or resubmittable, no ledger effect; SYS keeps the reason in its history). SYS allows
/// only one pending round per document, so a Pending document identifies the round.
/// </summary>
public sealed class OtherCollectionApprovalResultHandler(MyErpDbContext db, OtherCollectionApprovalPosting approval)
    : IApprovalResultHandler
{
    public string DocumentType => OtherCollectionDocumentService.DocumentType;

    /// <summary>送審人收到審批結果通知時開啟的單據頁（REQ_F4117.30.4）。</summary>
    public string? DocumentPath(long documentId) => "/ar/other-collections";

    public async Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status is not (ApprovalStatus.Approved or ApprovalStatus.Rejected))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned approval transaction is required.");

        var document = await db.Set<OtherCollectionDocument>()
            .SingleOrDefaultAsync(x => x.Id == result.DocumentId, cancellationToken)
            ?? throw new NotFoundException(OtherCollectionDocumentErrors.NotFound, "Other collection", result.DocumentId);
        if (document.Status != OtherCollectionDocumentStatus.Pending)
            throw new ConflictException(OtherCollectionWorkflowErrors.ApprovalStateChanged,
                "The other collection is no longer waiting for approval.");
        if (result.Status == ApprovalStatus.Rejected)
            document.Status = OtherCollectionDocumentStatus.Rejected;
        else
            await approval.ApproveAndPostAsync(document, cancellationToken);
    }
}

/// <summary>
/// WU-FI-007b1 (ADR-259): submit a Draft or Rejected other collection to SYS (MD re-checked; a zero-step workflow
/// approves and posts in the same transaction) and withdraw a Pending one back to Draft. Both need
/// <c>AR.OTHER_COLLECTION.SUBMIT</c>; the row is locked (UPDLOCK) before 404 → 409 (version) → 422 (status).
/// Mirrors <see cref="OtherPaymentSubmissionService"/>.
/// </summary>
public sealed class OtherCollectionSubmissionService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, OtherCollectionDocumentService documents, IApprovalWorkflowService workflow,
    OtherCollectionApprovalPosting approval)
{
    private const int ApprovalRemarkMaxLength = 200;

    public Task<OtherCollectionWorkflowResult> SubmitAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, submit: true, async document =>
        {
            var baseCurrency = await documents.PrepareAsync(new(document.PayerDescription, document.IncomeCategoryId,
                document.BankAccountId, document.BankReference, document.BusinessDate, document.Amount,
                document.Remark), token);
            if (!string.Equals(baseCurrency, document.Currency, StringComparison.Ordinal))
                throw new BusinessRuleException(OtherCollectionWorkflowErrors.BaseCurrencyChanged,
                    "The company base currency changed after the other collection was saved; edit and save it again.");
            document.Status = OtherCollectionDocumentStatus.Pending;
            var state = await workflow.SubmitAsync(new ApprovalSubmission(OtherCollectionDocumentService.DocumentType,
                document.Id, document.DocumentNo, document.Amount,
                document.Remark is { Length: > ApprovalRemarkMaxLength }
                    ? document.Remark[..ApprovalRemarkMaxLength]
                    : document.Remark), token);
            Verify(state, document.Id, ApprovalStatus.Pending, ApprovalStatus.Approved);
            OtherCollectionPostingReceipt? posted = null;
            if (state.Status == ApprovalStatus.Approved)
                posted = await approval.ApproveAndPostAsync(document, token);
            return (state, posted);
        }, token);

    public Task<OtherCollectionWorkflowResult> WithdrawAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, submit: false, async document =>
        {
            var state = await workflow.CancelAsync(OtherCollectionDocumentService.DocumentType, document.Id, token);
            Verify(state, document.Id, ApprovalStatus.Cancelled);
            document.Status = OtherCollectionDocumentStatus.Draft;
            return (state, (OtherCollectionPostingReceipt?)null);
        }, token);

    private async Task<OtherCollectionWorkflowResult> RunAsync(long id, int version, bool submit,
        Func<OtherCollectionDocument, Task<(ApprovalState State, OtherCollectionPostingReceipt? Posted)>> action,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization,
            OtherCollectionDocumentService.SubmitPermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.ar_other_collection_doc WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
                id, companyId).ToListAsync(token);
            var document = await db.Set<OtherCollectionDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
                ?? throw new NotFoundException(OtherCollectionDocumentErrors.NotFound, "Other collection", id);
            if (version < 1 || document.Version != version) throw new ConflictException();
            var allowed = submit
                ? document.Status is OtherCollectionDocumentStatus.Draft or OtherCollectionDocumentStatus.Rejected
                : document.Status == OtherCollectionDocumentStatus.Pending;
            if (!allowed)
                throw new BusinessRuleException(OtherCollectionDocumentErrors.InvalidStatus, submit
                    ? "Only a Draft or Rejected other collection can be submitted."
                    : "Only a Pending other collection can be withdrawn.");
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
        if (state is null || state.DocumentType != OtherCollectionDocumentService.DocumentType
            || state.DocumentId != documentId || state.InstanceId <= 0 || !allowed.Contains(state.Status))
            throw new ConflictException(OtherCollectionWorkflowErrors.ApprovalResultInvalid,
                "SYS returned an invalid other collection approval state.");
    }
}
