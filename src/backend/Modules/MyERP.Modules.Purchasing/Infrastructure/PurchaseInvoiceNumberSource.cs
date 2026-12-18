using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Purchasing.Infrastructure;

internal sealed class PurchaseInvoiceNumberSource(MyErpDbContext db) : IFinancePurchaseInvoiceNumberSource
{
    public async Task<IReadOnlyDictionary<long, string>> GetInvoiceNumbersAsync(long companyId,
        IReadOnlyCollection<long> invoiceIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invoiceIds);
        var ids = invoiceIds.Where(id => id > 0).Distinct().ToArray();
        if (companyId <= 0 || ids.Length == 0 || db.CurrentCompanyId != companyId)
            return new Dictionary<long, string>();
        return await db.Set<PurchaseInvoice>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.SupplierInvoiceNumber, cancellationToken);
    }
}
