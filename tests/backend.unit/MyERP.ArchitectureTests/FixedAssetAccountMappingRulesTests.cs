using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetAccountMappingRulesTests
{
    private static FixedAssetAccountSnapshot Asset(long company = 1, bool active = true,
        bool postable = true, FixedAssetAccountKind kind = FixedAssetAccountKind.Asset) =>
        new(10, company, active, postable, kind);

    private static FixedAssetAccountSnapshot Clearing(long company = 1, bool active = true,
        bool postable = true, FixedAssetAccountKind kind = FixedAssetAccountKind.Liability) =>
        new(20, company, active, postable, kind);

    [Fact]
    public void SameCompanyActivePostingAccountsAreUsable()
    {
        Assert.Null(FixedAssetAccountMappingRules.RejectionReason(1, Asset(), Clearing()));
    }

    [Theory]
    [InlineData(false, true, "AssetAccountMissing")]
    [InlineData(true, false, "ClearingAccountMissing")]
    public void MissingAccountIsRejected(bool assetPresent, bool clearingPresent, string expected)
    {
        Assert.Equal(expected, FixedAssetAccountMappingRules.RejectionReason(1,
            assetPresent ? Asset() : null, clearingPresent ? Clearing() : null));
    }

    [Theory]
    [InlineData(true, "AssetAccountInactive")]
    [InlineData(false, "ClearingAccountInactive")]
    public void InactiveAccountIsRejected(bool assetSide, string expected)
    {
        Assert.Equal(expected, FixedAssetAccountMappingRules.RejectionReason(1,
            Asset(active: !assetSide), Clearing(active: assetSide)));
    }

    [Theory]
    [InlineData(true, "AssetAccountCompanyMismatch")]
    [InlineData(false, "ClearingAccountCompanyMismatch")]
    public void ForeignAccountIsRejected(bool assetSide, string expected)
    {
        Assert.Equal(expected, FixedAssetAccountMappingRules.RejectionReason(1,
            Asset(company: assetSide ? 2 : 1), Clearing(company: assetSide ? 1 : 2)));
    }

    [Fact]
    public void NonPostingOrWrongTypeAccountsAreRejected()
    {
        Assert.Equal("AssetAccountNotPostable", FixedAssetAccountMappingRules.RejectionReason(1,
            Asset(postable: false), Clearing()));
        Assert.Equal("ClearingAccountNotPostable", FixedAssetAccountMappingRules.RejectionReason(1,
            Asset(), Clearing(postable: false)));
        Assert.Equal("AssetAccountWrongType", FixedAssetAccountMappingRules.RejectionReason(1,
            Asset(kind: FixedAssetAccountKind.Liability), Clearing()));
        Assert.Equal("ClearingAccountWrongType", FixedAssetAccountMappingRules.RejectionReason(1,
            Asset(), Clearing(kind: FixedAssetAccountKind.Asset)));
    }
}
