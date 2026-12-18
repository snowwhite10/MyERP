using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;

namespace MyERP.Modules.Finance.Application;

/// <summary>Current MD account snapshots for one saved FI asset-class mapping.</summary>
public sealed record FixedAssetAccountResolution(AccountInfo? AssetAccount, AccountInfo? ClearingAccount,
    string? RejectionReason);

/// <summary>
/// Reads MD only through its public company-scoped contract. Resolve again inside the approval transaction;
/// a mapping saved earlier does not guarantee the accounts are still eligible for posting.
/// </summary>
public sealed class FixedAssetAccountResolver(IChartOfAccounts chart)
{
    public async Task<FixedAssetAccountResolution> ResolveAsync(long companyId, long assetAccountId,
        long clearingAccountId, CancellationToken token = default)
    {
        // A scoped EF DbContext backs the MD contract; keep these reads sequential.
        var asset = assetAccountId > 0 ? await chart.FindByIdAsync(assetAccountId, token) : null;
        var clearing = clearingAccountId > 0 ? await chart.FindByIdAsync(clearingAccountId, token) : null;
        var reason = FixedAssetAccountMappingRules.RejectionReason(companyId,
            Snapshot(asset, assetAccountId), Snapshot(clearing, clearingAccountId));
        return new(asset, clearing, reason);
    }

    private static FixedAssetAccountSnapshot? Snapshot(AccountInfo? account, long expectedId)
    {
        if (account is null || account.Id != expectedId) return null;
        var kind = account.AccountType switch
        {
            AccountType.Asset => FixedAssetAccountKind.Asset,
            AccountType.Liability => FixedAssetAccountKind.Liability,
            _ => FixedAssetAccountKind.Other
        };
        return new(account.Id, account.CompanyId, account.IsActive, account.IsPostable, kind);
    }
}
