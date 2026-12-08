using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyERP.Modules.Finance.Domain;

namespace MyERP.Modules.Finance.Application;

/// <summary>Canonical digest of the saved acquisition card at the posting source version.</summary>
public static class FixedAssetAcquisitionFingerprint
{
    private const string Domain = "FI-FIXED-ASSET-ACQUISITION-v1";

    public static string Create(FixedAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        var value = new StringBuilder(Domain);
        Add(asset.CompanyId.ToString(CultureInfo.InvariantCulture));
        Add(asset.Id.ToString(CultureInfo.InvariantCulture));
        Add(asset.Version.ToString(CultureInfo.InvariantCulture));
        Add(asset.AssetCode);
        Add(asset.Description);
        Add(asset.AssetClassId.ToString(CultureInfo.InvariantCulture));
        Add(asset.AcquisitionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add(asset.InServiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add(asset.Cost.ToString("0.0000", CultureInfo.InvariantCulture));
        Add(asset.Residual.ToString("0.0000", CultureInfo.InvariantCulture));
        Add(asset.UsefulLifeMonths.ToString(CultureInfo.InvariantCulture));
        Add(asset.Currency);
        Add(asset.CurrencyDecimals.ToString(CultureInfo.InvariantCulture));
        Add(asset.SourceReference ?? "");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value.ToString())));

        void Add(string item) => value.Append('|').Append(item.Length.ToString(CultureInfo.InvariantCulture))
            .Append(':').Append(item);
    }
}
