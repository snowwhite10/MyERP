using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>
/// Reports to MD that a supplier is referenced by PUR data of the current company, so MD refuses to delete it
/// (ADR-309): invitations of live RFQs, live purchase orders and live purchase invoices of any status. Supplier
/// quotations and awards need an invitation of a sent RFQ, and receipts and returns need an approved order; neither
/// parent can be deleted, so the parents cover them. Soft-deleted documents do not count.
/// </summary>
public sealed class PurchasingSupplierUsage(MyErpDbContext db) : ISupplierUsage
{
    public async Task<bool> IsUsedAsync(long supplierId, CancellationToken cancellationToken = default) =>
        supplierId > 0
        && (await db.Set<Rfq>().AnyAsync(x => x.Invitations.Any(i => i.SupplierId == supplierId), cancellationToken)
            || await db.Set<PurchaseOrderSource>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken)
            || await db.Set<PurchaseInvoice>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken));
}

/// <summary>
/// Reports to MD that a tax code is used by a supplier quotation revision (quote date), an RFQ award (comparison
/// date) or a live purchase order (business date) in the asked period (ADR-049, ADR-309). PUR lines store the MD tax
/// rate ID, so the distinct IDs are translated to codes by MD's <see cref="ITaxRateCodeLookup"/>. An order without
/// a business date counts for every period, because its period is unknown.
/// </summary>
public sealed class PurchasingTaxCodeUsage(MyErpDbContext db, ITaxRateCodeLookup taxCodes) : ITaxCodeUsage
{
    public async Task<bool> IsInUseAsync(string taxCode, DateOnly from, DateOnly? to, CancellationToken token = default)
    {
        var end = to ?? DateOnly.MaxValue;
        var quoted = db.Set<QuotationRevision>().Where(x => x.QuoteDate >= from && x.QuoteDate <= end)
            .SelectMany(x => x.Lines).Select(x => x.TaxRateId);
        var awarded = db.Set<RfqAward>().Where(x => x.ComparisonDate >= from && x.ComparisonDate <= end)
            .Select(x => x.TaxRateId);
        var ordered = from line in db.Set<PurchaseOrderSourceLine>()
                      join order in db.Set<PurchaseOrderSource>() on line.PurchaseOrderId equals order.Id
                      where line.TaxRateId != null
                          && (order.BusinessDate == null || (order.BusinessDate >= @from && order.BusinessDate <= end))
                      select line.TaxRateId!.Value;
        var rateIds = await quoted.Union(awarded).Union(ordered).ToListAsync(token);
        return (await taxCodes.CodesAsync(rateIds, token)).Values
            .Any(x => string.Equals(x.Code, taxCode, StringComparison.OrdinalIgnoreCase));
    }
}
