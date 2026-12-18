using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using Xunit;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetAcquisitionFingerprintTests
{
    [Fact]
    public void Acquisition_fingerprint_is_stable_and_changes_with_saved_accounting_fields()
    {
        var asset = new FixedAsset
        {
            CompanyId = 9, Id = 51, Version = 3, AssetCode = "FA-51", Description = "Machine",
            AssetClassId = 7, AcquisitionDate = new DateOnly(2026, 12, 9),
            InServiceDate = new DateOnly(2027, 1, 1), Cost = 1000m, Residual = 100m,
            UsefulLifeMonths = 24, Currency = "TWD", CurrencyDecimals = 0,
            SourceReference = "INV-3"
        };
        var first = FixedAssetAcquisitionFingerprint.Create(asset);
        Assert.Matches("^[0-9A-F]{64}$", first);
        Assert.Equal(first, FixedAssetAcquisitionFingerprint.Create(asset));
        asset.Cost = 1001m;
        Assert.NotEqual(first, FixedAssetAcquisitionFingerprint.Create(asset));
        asset.Cost = 1000m;
        asset.SourceReference = "INV-4";
        Assert.NotEqual(first, FixedAssetAcquisitionFingerprint.Create(asset));
        asset.SourceReference = "INV-3";
        asset.Version++;
        Assert.NotEqual(first, FixedAssetAcquisitionFingerprint.Create(asset));
    }
}
