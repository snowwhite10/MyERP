using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.MasterData.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.MasterData.Application;

/// <summary><see cref="ITaxRateCodeLookup"/> 實作：每次呼叫最多一次查詢，公司篩選明確寫在查詢內（含已刪除稅率）。</summary>
public sealed class TaxRateCodeLookup(MyErpDbContext db) : ITaxRateCodeLookup
{
    public async Task<IReadOnlyDictionary<long, TaxRateCodeReference>> CodesAsync(IReadOnlyCollection<long> rateIds,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(rateIds);
        var companyId = db.CurrentCompanyId is > 0 ? db.CurrentCompanyId.Value
            : throw new ForbiddenException("COMMON.COMPANY.ACCESS_DENIED", "Current company is required.");
        var ids = rateIds.Where(x => x > 0).Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<long, TaxRateCodeReference>();
        return await db.Set<TaxRate>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.CompanyId == companyId && ids.Contains(x.Id) && x.TaxCode!.CompanyId == companyId)
            .Select(x => new TaxRateCodeReference(x.Id, x.TaxCode!.Code, x.TaxCode.Name, x.RatePercent))
            .ToDictionaryAsync(x => x.RateId, token);
    }
}
