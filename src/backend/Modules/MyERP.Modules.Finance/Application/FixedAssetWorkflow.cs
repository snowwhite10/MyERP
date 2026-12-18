using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public sealed record FixedAssetWorkflowResult(long Id, FixedAssetStatus Status, int Version,
    ApprovalState Approval, FixedAssetPostingLink? Posting);

/// <summary>Applies a final SYS decision within the SYS transaction after locking the asset card.</summary>
public sealed class FixedAssetApprovalResultHandler(MyErpDbContext db,
    Func<FixedAssetApprovalPosting> approvalFactory) : IApprovalResultHandler
{
    public string DocumentType => FixedAssetApprovalStateGuard.DocumentType;

    public async Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status is not (ApprovalStatus.Approved or ApprovalStatus.Rejected))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned approval transaction is required.");

        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.fa_asset WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {0} AND [is_deleted] = 0",
            result.DocumentId).ToListAsync(cancellationToken);
        var asset = await db.Set<FixedAsset>().SingleOrDefaultAsync(x => x.Id == result.DocumentId, cancellationToken)
            ?? throw new NotFoundException(FixedAssetDraftService.NotFoundCode, "Asset", result.DocumentId);
        FixedAssetApprovalStateGuard.VerifyDecision(asset.Status, asset.ApprovalInstanceId, result.InstanceId);
        if (result.Status == ApprovalStatus.Rejected)
            asset.Status = FixedAssetStatus.Rejected;
        else
            await approvalFactory().ApproveAndPostAsync(asset, cancellationToken);
    }
}

/// <summary>Submits or withdraws one current-company asset card within the FI and SYS transaction.</summary>
public sealed class FixedAssetSubmissionService(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IApprovalWorkflowService workflow,
    FixedAssetApprovalPosting approval)
{
    public const string SubmitPermission = "FA.ASSET.SUBMIT";

    public Task<FixedAssetWorkflowResult> SubmitAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, true, token);

    public Task<FixedAssetWorkflowResult> WithdrawAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, false, token);

    private async Task<FixedAssetWorkflowResult> RunAsync(long id, int version, bool submit, CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, SubmitPermission, token);
        if (id <= 0) throw new RequestValidationException("id", "Asset ID must be positive.");
        if (version <= 0) throw new RequestValidationException("version", "Version must be positive.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.fa_asset WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
                id, companyId).ToListAsync(token);
            var asset = await db.Set<FixedAsset>().SingleOrDefaultAsync(x => x.Id == id, token)
                ?? throw new NotFoundException(FixedAssetDraftService.NotFoundCode, "Asset", id);
            if (asset.Version != version) throw new ConflictException();
            if (submit ? asset.Status is not (FixedAssetStatus.Draft or FixedAssetStatus.Rejected)
                : asset.Status != FixedAssetStatus.Pending)
                throw new BusinessRuleException(FixedAssetDraftService.InvalidStatusCode,
                    submit ? "Only Draft or Rejected assets can be submitted."
                        : "Only Pending assets can be withdrawn.");

            ApprovalState state;
            FixedAssetPostingLink? posted = null;
            if (submit)
            {
                asset.Status = FixedAssetStatus.Pending;
                state = await workflow.SubmitAsync(new ApprovalSubmission(
                    FixedAssetApprovalStateGuard.DocumentType, asset.Id, asset.AssetCode, asset.Cost,
                    asset.SourceReference), token);
                FixedAssetApprovalStateGuard.VerifySubmitted(state, asset.Id);
                asset.ApprovalInstanceId = state.InstanceId;
                if (state.Status == ApprovalStatus.Approved)
                    posted = await approval.ApproveAndPostAsync(asset, token);
            }
            else
            {
                state = await workflow.CancelAsync(FixedAssetApprovalStateGuard.DocumentType, asset.Id, token);
                FixedAssetApprovalStateGuard.VerifyWithdrawn(state, asset.Id);
                if (asset.ApprovalInstanceId != state.InstanceId)
                    throw new ConflictException(FixedAssetApprovalStateGuard.InvalidResult,
                        "SYS returned a different asset approval round.");
                asset.Status = FixedAssetStatus.Draft;
                asset.ApprovalInstanceId = null;
            }

            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return new(asset.Id, asset.Status, asset.Version, state, posted);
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
}
