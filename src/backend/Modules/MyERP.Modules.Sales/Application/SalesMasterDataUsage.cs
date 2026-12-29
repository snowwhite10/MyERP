using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Sales.Application;

/// <summary>
/// Reports to MD that a customer is referenced by SD data of the current company, so MD refuses to delete it
/// (ADR-309): live quotations and orders of any status, and live price rules. Deliveries, invoices and returns always
/// belong to an order, and only a Draft order can be deleted, so the order alone covers them. Soft-deleted rows do
/// not count. Only SD tables are read; the company query filter scopes the lookup.
/// </summary>
public sealed class SalesCustomerUsage(MyErpDbContext db) : ICustomerUsage
{
    public async Task<bool> IsUsedAsync(long customerId, CancellationToken cancellationToken = default) =>
        customerId > 0
        && (await db.Set<SalesQuotation>().AnyAsync(x => x.CustomerId == customerId, cancellationToken)
            || await db.Set<SalesOrder>().AnyAsync(x => x.CustomerId == customerId, cancellationToken)
            || await db.Set<SalesPriceRule>().AnyAsync(x => x.CustomerId == customerId, cancellationToken));
}

/// <summary>
/// Reports to MD that a tax code is used by a live quotation or order dated in the asked period (ADR-049, ADR-309).
/// SD lines store the MD tax rate ID, so the distinct IDs used in the period are translated to codes by MD's
/// <see cref="ITaxRateCodeLookup"/>. Invoice lines copy the rate of their order, which can no longer be deleted.
/// </summary>
public sealed class SalesTaxCodeUsage(MyErpDbContext db, ITaxRateCodeLookup taxCodes) : ITaxCodeUsage
{
    public async Task<bool> IsInUseAsync(string taxCode, DateOnly from, DateOnly? to, CancellationToken token = default)
    {
        var end = to ?? DateOnly.MaxValue;
        var quoted = db.Set<SalesQuotation>().Where(x => x.BusinessDate >= from && x.BusinessDate <= end)
            .SelectMany(x => x.Lines).Select(x => x.TaxRateId);
        var ordered = db.Set<SalesOrder>().Where(x => x.BusinessDate >= from && x.BusinessDate <= end)
            .SelectMany(x => x.Lines).Select(x => x.TaxRateId);
        var rateIds = await quoted.Union(ordered).ToListAsync(token);
        return (await taxCodes.CodesAsync(rateIds, token)).Values
            .Any(x => string.Equals(x.Code, taxCode, StringComparison.OrdinalIgnoreCase));
    }
}
