using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;

namespace MyERP.Modules.Finance.Application;

/// <summary>Builds the two-leg GL request from the saved card and freshly resolved mapping.</summary>
public static class FixedAssetPostingRequestFactory
{
    public const string InvalidSource = "FI.ASSET.CAPITALISATION_SOURCE_INVALID";
    public const string InvalidMapping = "FI.ASSET.CAPITALISATION_MAPPING_INVALID";

    public static GlPostingRequest Create(FixedAsset asset, FixedAssetAccountMapping mapping,
        FixedAssetAccountResolution accounts)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(accounts);
        if (asset.Id <= 0 || asset.CompanyId <= 0 || asset.Version <= 0 || asset.AssetClassId <= 0
            || asset.Status != FixedAssetStatus.Approved || asset.Cost <= 0
            || string.IsNullOrWhiteSpace(asset.Currency))
            throw new BusinessRuleException(InvalidSource, "The saved asset source is invalid.");
        if (mapping.CompanyId != asset.CompanyId || mapping.AssetClassId != asset.AssetClassId
            || mapping.Version <= 0 || mapping.AssetAccountId <= 0 || mapping.ClearingAccountId <= 0
            || mapping.AssetAccountId == mapping.ClearingAccountId || accounts.RejectionReason is not null
            || accounts.AssetAccount?.Id != mapping.AssetAccountId
            || accounts.ClearingAccount?.Id != mapping.ClearingAccountId
            || accounts.AssetAccount.AccountType != AccountType.Asset
            || accounts.ClearingAccount.AccountType != AccountType.Liability)
            throw new BusinessRuleException(InvalidMapping, "The asset acquisition account mapping is invalid.");

        var debit = Snapshot(asset.CompanyId, mapping.Version, mapping.AssetAccountId, accounts.AssetAccount);
        var credit = Snapshot(asset.CompanyId, mapping.Version, mapping.ClearingAccountId, accounts.ClearingAccount);
        var draft = GlJournalLineDraftRules.Build(asset.CompanyId, mapping.Version,
            [new(debit, asset.Cost, 0), new(credit, 0, asset.Cost)]);
        if (draft.Status != GlJournalLineDraftStatus.Allowed)
            throw new BusinessRuleException(InvalidMapping, "The asset acquisition journal is invalid.");

        var source = new GlPostingSource(asset.CompanyId, "FI", FixedAssetAcquisitionSource.AcquisitionType,
            asset.Id, asset.Version, FixedAssetAcquisitionFingerprint.Create(asset));
        return new(asset.CompanyId, source, asset.AcquisitionDate, asset.Currency, draft, mapping.Version);
    }

    private static GlAccountSnapshotResult Snapshot(long companyId, int mappingVersion, long id, AccountInfo? account) =>
        GlAccountSnapshotRules.Validate(companyId, id, account?.Code, mappingVersion, mappingVersion, account);
}
