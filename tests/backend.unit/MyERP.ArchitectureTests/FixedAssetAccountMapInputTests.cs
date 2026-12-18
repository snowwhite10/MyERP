using MyERP.Modules.Finance.Application;
using MyERP.Shared.Errors;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetAccountMapInputTests
{
    [Theory]
    [InlineData(-1, 1, 2)]
    [InlineData(0, 0, 2)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 2, 2)]
    public void InvalidVersionOrAccountIdsNameTheField(int version, long asset, long clearing)
    {
        Assert.Throws<RequestValidationException>(() =>
            FixedAssetAccountMapInput.Validate(new(version, asset, clearing)));
    }

    [Fact]
    public void CreateVersionZeroAndDifferentPositiveAccountsAreAccepted()
    {
        var input = new FixedAssetAccountMapInput(0, 11, 12);
        Assert.Equal(input, FixedAssetAccountMapInput.Validate(input));
    }
}
