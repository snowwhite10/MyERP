using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>The asset class locked and revalidated by the current acquisition posting attempt.</summary>
public sealed class FixedAssetPostingScope
{
    public long AssetClassId { get; set; }
}

/// <summary>Reads the FI mapping version for the current asset class inside the joined GL transaction.</summary>
public sealed class FixedAssetMappingVersionSource(MyErpDbContext db, FixedAssetPostingScope scope)
    : IGlPostingMappingVersionSource
{
    public string SourceModule => "FI";
    public string SourceType => FixedAssetAcquisitionSource.AcquisitionType;

    public async Task<int> ReadCurrentVersionAsync(long companyId, CancellationToken cancellationToken) =>
        companyId <= 0 || db.CurrentCompanyId != companyId || scope.AssetClassId <= 0
            ? 0
            : await db.Set<FixedAssetAccountMapping>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.AssetClassId == scope.AssetClassId)
                .Select(x => x.Version).SingleOrDefaultAsync(cancellationToken);
}
