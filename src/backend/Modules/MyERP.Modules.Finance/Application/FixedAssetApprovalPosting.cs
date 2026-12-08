using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Application;

/// <summary>Capitalises a locked Pending card in the caller's SYS or FI transaction.</summary>
public sealed class FixedAssetApprovalPosting(MyErpDbContext db, IAssetClassLookup classes,
    FixedAssetAccountResolver accounts, IGlJoinedPostingService joined, FixedAssetPostingScope scope)
{
    public const string ClassInvalid = "FI.ASSET.CAPITALISATION_CLASS_INVALID";
    public const string MappingMissing = "FI.ASSET.CAPITALISATION_MAPPING_MISSING";
    public const string AccountInvalid = "FI.ASSET.CAPITALISATION_ACCOUNT_INVALID";
    public const string SourceExists = "FI.ASSET.CAPITALISATION_SOURCE_EXISTS";

    public async Task<FixedAssetPostingLink> ApproveAndPostAsync(FixedAsset asset, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Asset approval posting requires the caller's open transaction.");
        if (asset.Status != FixedAssetStatus.Pending)
            throw new ConflictException("FI.ASSET.APPROVAL_STATE_CHANGED", "The asset is no longer pending approval.");

        var assetClass = await classes.FindByIdAsync(asset.AssetClassId, token);
        if (assetClass is not { IsActive: true } || assetClass.CompanyId != asset.CompanyId)
            throw new BusinessRuleException(ClassInvalid, "The asset class is no longer eligible.");
        if (await db.Set<FixedAssetAcquisitionSource>().AsNoTracking()
            .AnyAsync(x => x.CompanyId == asset.CompanyId && x.AssetId == asset.Id, token))
            throw new ConflictException(SourceExists, "The acquisition source already exists.");

        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.fa_asset_account_map WITH (UPDLOCK, HOLDLOCK) " +
            "WHERE [company_id] = {0} AND [asset_class_id] = {1}",
            asset.CompanyId, asset.AssetClassId).ToListAsync(token);
        var mapping = await db.Set<FixedAssetAccountMapping>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == asset.CompanyId && x.AssetClassId == asset.AssetClassId, token);
        if (mapping is not { Version: > 0 })
            throw new BusinessRuleException(MappingMissing, "The asset acquisition account map is missing.");
        var resolved = await accounts.ResolveAsync(asset.CompanyId, mapping.AssetAccountId,
            mapping.ClearingAccountId, token);
        if (resolved.RejectionReason is not null)
            throw new BusinessRuleException(AccountInvalid, "The mapped accounts are no longer eligible.")
            {
                Extensions = new Dictionary<string, object?> { ["reason"] = resolved.RejectionReason }
            };

        asset.Status = FixedAssetStatus.Approved;
        await db.SaveChangesAsync(token);
        var sourceVersion = asset.Version;
        var request = FixedAssetPostingRequestFactory.Create(asset, mapping, resolved);
        scope.AssetClassId = asset.AssetClassId;
        GlPostingOutcome result;
        try
        {
            result = await joined.PostInCurrentTransactionAsync(request, token);
        }
        finally
        {
            scope.AssetClassId = 0;
        }
        if (result.Kind == GlPostingOutcomeKind.Unchanged)
            throw new ConflictException(SourceExists, "The acquisition source already exists.");
        if (result.Kind != GlPostingOutcomeKind.Posted || result.JournalId is not > 0)
            throw ToException(result.HttpStatus ?? 500, result.ErrorCode ?? GlPostingErrors.WriteFailed);

        db.Add(new FixedAssetAcquisitionSource
        {
            CompanyId = asset.CompanyId, AssetId = asset.Id, SourceId = asset.Id,
            SourceVersion = sourceVersion, Fingerprint = request.Source.Fingerprint,
            GlJournalId = result.JournalId.Value
        });
        asset.Status = FixedAssetStatus.Posted;
        await db.SaveChangesAsync(token);
        return new(result.JournalId.Value, asset.AcquisitionDate, asset.Cost, sourceVersion);
    }

    public static Exception ToException(int status, string code) => status switch
    {
        404 => new NotFoundException(code, "Asset", code),
        409 => new ConflictException(code, $"Asset capitalisation conflict: {code}"),
        400 or 422 => new BusinessRuleException(code, $"The asset cannot be capitalised: {code}"),
        _ => new InvalidOperationException($"Asset capitalisation failed ({status} {code}).")
    };
}
