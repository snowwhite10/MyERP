using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.MasterData.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.MasterData.Application;

/// <summary>Read only company scoped MD boundary for FI Draft validation.</summary>
public sealed class AssetClassLookup(MyErpDbContext db) : IAssetClassLookup
{
    public Task<AssetClassInfo?> FindByIdAsync(long id, CancellationToken token = default)
    {
        if (db.CurrentCompanyId is not > 0)
            throw new ForbiddenException("COMMON.COMPANY.ACCESS_DENIED", "Current company is required.");
        return db.Set<AssetClass>().AsNoTracking().Where(x => id > 0 && x.Id == id)
            .Select(x => new AssetClassInfo(x.Id, x.CompanyId, x.Version, x.Code, x.Name, x.IsActive))
            .SingleOrDefaultAsync(token);
    }
}
