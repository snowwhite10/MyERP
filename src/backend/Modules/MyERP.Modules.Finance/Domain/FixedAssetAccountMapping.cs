using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>One FI-owned acquisition account mapping per company and MD asset class.</summary>
public sealed class FixedAssetAccountMapping : BusinessEntity
{
    public long AssetClassId { get; set; }
    public long AssetAccountId { get; set; }
    public long ClearingAccountId { get; set; }
}
