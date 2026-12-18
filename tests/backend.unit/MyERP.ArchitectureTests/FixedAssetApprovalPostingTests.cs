using MyERP.Modules.Finance.Application;
using MyERP.Shared.Errors;
using Xunit;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetApprovalPostingTests
{
    [Theory]
    [InlineData(409, "FI.GL_POSTING.MAPPING_CHANGED", typeof(ConflictException))]
    [InlineData(422, "FI.GL_POSTING.PERIOD_CLOSED", typeof(BusinessRuleException))]
    [InlineData(404, "FI.GL_POSTING.SOURCE_NOT_FOUND", typeof(NotFoundException))]
    [InlineData(500, "FI.GL_POSTING.WRITE_FAILED", typeof(InvalidOperationException))]
    public void PostingFailureRetainsNamedReason(int status, string code, Type exceptionType)
    {
        var error = FixedAssetApprovalPosting.ToException(status, code);
        Assert.IsType(exceptionType, error);
        Assert.Contains(code, error.ToString(), StringComparison.Ordinal);
    }
}
