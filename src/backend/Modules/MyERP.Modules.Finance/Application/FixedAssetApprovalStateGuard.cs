using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Modules.Finance.Domain;

namespace MyERP.Modules.Finance.Application;

/// <summary>Checks the identity and allowed result of a SYS asset submission before FI changes state.</summary>
public static class FixedAssetApprovalStateGuard
{
    public const string DocumentType = "FA.ASSET";
    public const string InvalidResult = "FI.ASSET.APPROVAL_RESULT_INVALID";

    public static void VerifySubmitted(ApprovalState? state, long assetId)
    {
        if (!Matches(state, assetId) || state!.Status is not (ApprovalStatus.Pending or ApprovalStatus.Approved))
            throw new ConflictException(InvalidResult, "SYS returned an invalid asset approval state.");
    }

    public static void VerifyWithdrawn(ApprovalState? state, long assetId)
    {
        if (!Matches(state, assetId) || state!.Status != ApprovalStatus.Cancelled)
            throw new ConflictException(InvalidResult, "SYS returned an invalid asset withdrawal state.");
    }

    public static void VerifyDecision(FixedAssetStatus status, long? savedInstanceId, long resultInstanceId)
    {
        if (status != FixedAssetStatus.Pending || savedInstanceId is not > 0 ||
            savedInstanceId != resultInstanceId)
            throw new ConflictException("FI.ASSET.APPROVAL_STATE_CHANGED",
                "The asset is no longer pending this approval round.");
    }

    private static bool Matches(ApprovalState? state, long assetId) =>
        state is { InstanceId: > 0 } && assetId > 0 && state.DocumentType == DocumentType
        && state.DocumentId == assetId;
}
