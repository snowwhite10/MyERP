using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public sealed record FixedAssetAccountMapInput(int Version, long AssetAccountId, long ClearingAccountId)
{
    public static FixedAssetAccountMapInput Validate(FixedAssetAccountMapInput input)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (input.Version < 0) errors["version"] = ["Version must be nonnegative."];
        if (input.AssetAccountId <= 0) errors["assetAccountId"] = ["Asset account ID must be positive."];
        if (input.ClearingAccountId <= 0 || input.ClearingAccountId == input.AssetAccountId)
            errors["clearingAccountId"] = ["Clearing account ID must be positive and different from the asset account."];
        if (errors.Count != 0) throw new RequestValidationException(errors);
        return input;
    }
}

public sealed record FixedAssetAccountMapDetail(long AssetClassId, long? AssetAccountId,
    long? ClearingAccountId, int Version, bool Configured);

/// <summary>FI-owned, company-scoped acquisition map. MD rows are read only through public contracts.</summary>
public sealed class FixedAssetAccountMapService(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IAssetClassLookup classes, FixedAssetAccountResolver resolver)
{
    public const string ViewPermission = "FA.ACCOUNT_MAP.VIEW";
    public const string EditPermission = "FA.ACCOUNT_MAP.EDIT";
    public const string VersionConflict = "FI.ASSET_MAP.VERSION_CONFLICT";

    public async Task<FixedAssetAccountMapDetail> GetAsync(long classId, CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        await RequireClassAsync(classId, companyId, token);
        var row = await db.Set<FixedAssetAccountMapping>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.AssetClassId == classId, token);
        return Detail(classId, row);
    }

    public async Task<FixedAssetAccountMapDetail> SaveAsync(long classId, FixedAssetAccountMapInput request,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, EditPermission, token);
        if (classId <= 0) throw new RequestValidationException("assetClassId", "Asset class ID must be positive.");
        var input = FixedAssetAccountMapInput.Validate(request);
        var assetClass = await RequireClassAsync(classId, companyId, token);
        if (!assetClass.IsActive)
            throw new BusinessRuleException("FI.ASSET_MAP.CLASS_INACTIVE", "Asset class is inactive.");
        var resolved = await resolver.ResolveAsync(companyId, input.AssetAccountId, input.ClearingAccountId, token);
        if (resolved.RejectionReason is not null)
            throw new BusinessRuleException("FI.ASSET_MAP.ACCOUNT_INVALID", "Mapped accounts are not eligible for capitalisation.")
            {
                Extensions = new Dictionary<string, object?> { ["reason"] = resolved.RejectionReason }
            };
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.fa_asset_account_map WITH (UPDLOCK, HOLDLOCK) WHERE [company_id] = {0} AND [asset_class_id] = {1}",
                companyId, classId).ToListAsync(token);
            var row = await db.Set<FixedAssetAccountMapping>()
                .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.AssetClassId == classId, token);
            if (input.Version != (row?.Version ?? 0)) throw Conflict();
            if (row is null)
            {
                row = new FixedAssetAccountMapping { CompanyId = companyId, AssetClassId = classId };
                db.Add(row);
            }
            else if (row.AssetAccountId == input.AssetAccountId && row.ClearingAccountId == input.ClearingAccountId)
                return Detail(classId, row);
            row.AssetAccountId = input.AssetAccountId;
            row.ClearingAccountId = input.ClearingAccountId;
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Detail(classId, row);
        }
        catch (DbUpdateConcurrencyException) { throw Conflict(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { throw Conflict(); }
    }

    private async Task<AssetClassInfo> RequireClassAsync(long classId, long companyId, CancellationToken token)
    {
        if (classId <= 0) throw new RequestValidationException("assetClassId", "Asset class ID must be positive.");
        var assetClass = await classes.FindByIdAsync(classId, token);
        return assetClass is not null && assetClass.CompanyId == companyId ? assetClass
            : throw new NotFoundException("FI.ASSET_MAP.CLASS_NOT_FOUND", "Asset class", classId);
    }

    private static FixedAssetAccountMapDetail Detail(long classId, FixedAssetAccountMapping? row) =>
        new(classId, row?.AssetAccountId, row?.ClearingAccountId, row?.Version ?? 0, row is not null);

    private static ConflictException Conflict() => new(VersionConflict,
        "The asset account map changed. Reload before saving.");
}
