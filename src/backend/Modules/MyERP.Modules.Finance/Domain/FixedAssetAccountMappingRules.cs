namespace MyERP.Modules.Finance.Domain;

/// <summary>FI-side snapshot of an MD account; callers read it through the MD public contract.</summary>
public enum FixedAssetAccountKind { Asset, Liability, Other }

public sealed record FixedAssetAccountSnapshot(long Id, long CompanyId, bool Active, bool Postable,
    FixedAssetAccountKind Kind);

/// <summary>
/// Pre-posting account gate for one fixed-asset acquisition (BR-FI-094). An absent or unusable account
/// produces a stable reason; no account or class table is queried from this FI domain rule.
/// The caller must separately verify mapping presence/version and lock the saved acquisition source.
/// </summary>
public static class FixedAssetAccountMappingRules
{
    public static string? RejectionReason(long companyId, FixedAssetAccountSnapshot? asset,
        FixedAssetAccountSnapshot? clearing)
    {
        var reason = AccountReason(companyId, asset, FixedAssetAccountKind.Asset, "AssetAccount");
        return reason ?? AccountReason(companyId, clearing, FixedAssetAccountKind.Liability, "ClearingAccount");
    }

    private static string? AccountReason(long companyId, FixedAssetAccountSnapshot? account,
        FixedAssetAccountKind requiredKind, string prefix)
    {
        if (account is null || account.Id <= 0) return prefix + "Missing";
        if (companyId <= 0 || account.CompanyId != companyId) return prefix + "CompanyMismatch";
        if (!account.Active) return prefix + "Inactive";
        if (!account.Postable) return prefix + "NotPostable";
        return account.Kind == requiredKind ? null : prefix + "WrongType";
    }
}
