using MyERP.Modules.Finance.Application;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using Xunit;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetApprovalStateGuardTests
{
    [Theory]
    [InlineData("FA.ASSET", 51, 0, ApprovalStatus.Pending)]
    [InlineData("FA.ASSET", 52, 7, ApprovalStatus.Pending)]
    [InlineData("FI.OTHER_PAYMENT", 51, 7, ApprovalStatus.Pending)]
    [InlineData("FA.ASSET", 51, 7, ApprovalStatus.Cancelled)]
    public void Submission_rejects_a_foreign_or_invalid_sys_result(string type, long id,
        long instanceId, ApprovalStatus status)
    {
        var state = new ApprovalState(instanceId, type, id, status, null, 1);
        var error = Assert.Throws<ConflictException>(() =>
            FixedAssetApprovalStateGuard.VerifySubmitted(state, 51));
        Assert.Equal(FixedAssetApprovalStateGuard.InvalidResult, error.ErrorCode);
    }

    [Fact]
    public void Valid_pending_and_immediate_approval_belong_to_the_saved_asset()
    {
        FixedAssetApprovalStateGuard.VerifySubmitted(
            new ApprovalState(7, "FA.ASSET", 51, ApprovalStatus.Pending, 1, 2), 51);
        FixedAssetApprovalStateGuard.VerifySubmitted(
            new ApprovalState(8, "FA.ASSET", 51, ApprovalStatus.Approved, null, 0), 51);
    }

    [Fact]
    public void Withdrawal_requires_cancelled_state_for_the_same_asset()
    {
        FixedAssetApprovalStateGuard.VerifyWithdrawn(
            new ApprovalState(9, "FA.ASSET", 51, ApprovalStatus.Cancelled, null, 1), 51);
        var pending = Assert.Throws<ConflictException>(() => FixedAssetApprovalStateGuard.VerifyWithdrawn(
            new ApprovalState(9, "FA.ASSET", 51, ApprovalStatus.Pending, 1, 1), 51));
        Assert.Equal(FixedAssetApprovalStateGuard.InvalidResult, pending.ErrorCode);
        Assert.Throws<ConflictException>(() => FixedAssetApprovalStateGuard.VerifyWithdrawn(null, 51));
    }
}
