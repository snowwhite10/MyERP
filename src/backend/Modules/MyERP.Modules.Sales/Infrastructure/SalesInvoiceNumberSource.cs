using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Sales.Infrastructure;

/// <summary>
/// WU-FI-SETTLE-BANNER (ADR-279): SD answers FI's display port with invoice document numbers from its own
/// <c>sal_invoice</c> rows, restricted to the requested company. The caller (an FI read already authorised by FI
/// permissions) only receives numbers for invoices it already references by ID.
/// </summary>
internal sealed class SalesInvoiceNumberSource(MyErpDbContext db) : IFinanceSalesInvoiceNumberSource
{
    public async Task<IReadOnlyDictionary<long, string>> GetInvoiceNumbersAsync(long companyId,
        IReadOnlyCollection<long> invoiceIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invoiceIds);
        var ids = invoiceIds.Where(id => id > 0).Distinct().ToArray();
        if (companyId <= 0 || ids.Length == 0 || db.CurrentCompanyId != companyId)
            return new Dictionary<long, string>();
        return await db.Set<SalesInvoice>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.DocumentNo, cancellationToken);
    }
}
