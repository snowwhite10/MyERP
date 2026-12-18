using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public sealed record FixedAssetDraftRequest(string? AssetCode, string? Description, long AssetClassId,
    DateOnly? AcquisitionDate, DateOnly? InServiceDate, decimal Cost, decimal Residual,
    int? UsefulLifeMonths, string? SourceReference);

public sealed record FixedAssetDraftDetail(long Id, string AssetCode, string Description, long AssetClassId,
    DateOnly AcquisitionDate, DateOnly InServiceDate, decimal Cost, decimal Residual,
    int UsefulLifeMonths, string Currency, int CurrencyDecimals, string? SourceReference,
    FixedAssetStatus Status, int Version, FixedAssetPostingLink? Posting = null);

public sealed record FixedAssetPostingLink(long JournalId, DateOnly BusinessDate, decimal Amount,
    int SourceVersion);

/// <summary>Authorised company Draft writes. GL and acquisition sources are never written here.</summary>
public sealed class FixedAssetDraftService(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IAssetClassLookup classes, ICurrencyLookup currencies)
{
    public const string ViewPermission = "FA.ASSET.VIEW";
    public const string CreatePermission = "FA.ASSET.CREATE";
    public const string EditPermission = "FA.ASSET.EDIT";
    public const string NotFoundCode = "FI.ASSET.NOT_FOUND";
    public const string DuplicateCode = "FI.ASSET.CODE_DUPLICATE";
    public const string InvalidStatusCode = "FI.ASSET.INVALID_STATUS";

    public async Task<FixedAssetDraftDetail> CreateAsync(FixedAssetDraftRequest request, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, CreatePermission, token);
        var draft = await ValidateAsync(request, token);
        var asset = new FixedAsset
        {
            CompanyId = companyId, AssetCode = draft.AssetCode, Description = draft.Description,
            Currency = draft.CurrencyCode
        };
        Apply(asset, draft);
        db.Add(asset);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException ex) when (IsCodeDuplicate(ex)) { throw Duplicate(); }
        return Detail(asset);
    }

    public async Task<FixedAssetDraftDetail> ReplaceAsync(long id, int version, FixedAssetDraftRequest request,
        CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, EditPermission, token);
        if (id <= 0) throw new RequestValidationException("id", "Asset ID must be positive.");
        if (version <= 0) throw new RequestValidationException("version", "Version must be positive.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.fa_asset WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
                id, companyId).ToListAsync(token);
            var asset = await db.Set<FixedAsset>().SingleOrDefaultAsync(x => x.Id == id, token)
                ?? throw new NotFoundException(NotFoundCode, "Asset", id);
            if (asset.Version != version) throw new ConflictException();
            if (asset.Status is not (FixedAssetStatus.Draft or FixedAssetStatus.Rejected))
                throw new BusinessRuleException(InvalidStatusCode, "Only Draft or Rejected assets can be edited.");
            var draft = await ValidateAsync(request, token);
            if (draft.AssetCode != asset.AssetCode)
                throw new BusinessRuleException("FI.ASSET.CODE_IMMUTABLE", "The asset code cannot be changed.");
            Apply(asset, draft);
            asset.Status = FixedAssetStatus.Draft;
            db.Entry(asset).Property(x => x.Description).IsModified = true;
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Detail(asset);
        }
        catch (DbUpdateConcurrencyException) { throw new ConflictException(); }
        catch (DbUpdateException ex) when (IsCodeDuplicate(ex)) { throw Duplicate(); }
    }

    public async Task<FixedAssetDraftDetail> GetAsync(long id, CancellationToken token = default)
    {
        await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        if (id <= 0) throw new RequestValidationException("id", "Asset ID must be positive.");
        var asset = await db.Set<FixedAsset>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException(NotFoundCode, "Asset", id);
        if (asset.Status is not (FixedAssetStatus.Posted or FixedAssetStatus.Disposed)) return Detail(asset);
        var posting = await (from source in db.Set<FixedAssetAcquisitionSource>().AsNoTracking()
                             join journal in db.Set<GlJournal>().AsNoTracking()
                                 on new { source.CompanyId, Id = source.GlJournalId }
                                 equals new { journal.CompanyId, journal.Id }
                             join key in db.Set<GlSourceKey>().AsNoTracking()
                                 on new { journal.CompanyId, Id = journal.SourceKeyId }
                                 equals new { key.CompanyId, key.Id }
                             where source.AssetId == asset.Id && journal.Status == GlJournalStatus.Posted
                                 && key.SourceModule == "FI" && key.SourceType == FixedAssetAcquisitionSource.AcquisitionType
                                 && key.SourceId == asset.Id && key.SourceVersion == source.SourceVersion
                                 && key.Fingerprint == source.Fingerprint
                             select new FixedAssetPostingLink(journal.Id, journal.BusinessDate,
                                 journal.TotalDebit, source.SourceVersion)).SingleOrDefaultAsync(token);
        return Detail(asset) with { Posting = posting };
    }

    private async Task<FixedAssetAcquisitionDraft> ValidateAsync(FixedAssetDraftRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        var assetClass = request.AssetClassId > 0 ? await classes.FindByIdAsync(request.AssetClassId, token) : null;
        var currency = await currencies.GetBaseCurrencyAsync(token);
        var result = FixedAssetAcquisitionDraftRules.Validate(new(request.AssetCode, request.Description,
            request.AssetClassId, assetClass is null ? null : new(assetClass.Id, assetClass.IsActive),
            request.AcquisitionDate, request.InServiceDate, request.Cost, request.Residual,
            request.UsefulLifeMonths, currency is null ? null : new(currency.Code, currency.DecimalPlaces),
            request.SourceReference));
        if (result.IsValid) return result.Draft!;
        var errors = result.Errors.ToDictionary(x => x.Field, x => new[] { x.Error.ToString() }, StringComparer.Ordinal);
        throw new RequestValidationException(errors);
    }

    private static void Apply(FixedAsset asset, FixedAssetAcquisitionDraft draft)
    {
        asset.Description = draft.Description;
        asset.AssetClassId = draft.AssetClassId;
        asset.AcquisitionDate = draft.AcquisitionDate;
        asset.InServiceDate = draft.InServiceDate;
        asset.Cost = draft.Cost;
        asset.Residual = draft.Residual;
        asset.UsefulLifeMonths = draft.UsefulLifeMonths;
        asset.Currency = draft.CurrencyCode;
        asset.CurrencyDecimals = draft.CurrencyDecimals;
        asset.SourceReference = draft.SourceReference;
    }

    private static FixedAssetDraftDetail Detail(FixedAsset a) => new(a.Id, a.AssetCode, a.Description,
        a.AssetClassId, a.AcquisitionDate, a.InServiceDate, a.Cost, a.Residual, a.UsefulLifeMonths,
        a.Currency, a.CurrencyDecimals, a.SourceReference, a.Status, a.Version);

    private static bool IsCodeDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 } sql &&
        sql.Message.Contains("ux_fa_asset_company_id_asset_code", StringComparison.OrdinalIgnoreCase);

    private static ConflictException Duplicate() => new(DuplicateCode, "This asset code is already reserved.");
}
