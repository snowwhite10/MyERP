using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Sales.Application;

/// <summary>SD-owned saved sales facts; all four source reads share one SQL snapshot.</summary>
public sealed class SalesMovementReportService(MyErpDbContext db, SalesCompanyAccess company,
    SalesActionAccess access, IClock clock)
{
    public async Task<SalesDetailReport> ReadDetailAsync(SalesMovementQuery query, CancellationToken token)
    {
        var rows = await ReadAsync(query, token);
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, rows.Count,
            query.Page, query.PageSize, Totals(rows), Page(rows, query));
    }

    public async Task<SalesSummaryReport<SalesProductSummaryRow>> ReadByProductAsync(SalesMovementQuery query,
        CancellationToken token)
    {
        var rows = await ReadAsync(query, token);
        var groups = rows.GroupBy(x => (x.ItemId, x.Currency)).OrderBy(x => x.Key.ItemId)
            .ThenBy(x => x.Key.Currency, StringComparer.Ordinal).Select(g =>
            {
                var first = g.First();
                return new SalesProductSummaryRow(g.Key.ItemId, first.ItemCode, first.ItemName, g.Key.Currency,
                    Count(g, "Order"), Count(g, "Delivery"), Count(g, "Return"), Count(g, "Invoice"),
                    Quantity(g, "Order"), Quantity(g, "Delivery"), Quantity(g, "Return"), Quantity(g, "Invoice"),
                    Sum(g, "Order", x => x.OriginalNet), Sum(g, "Order", x => x.OriginalTax), Gross(g, "Order"),
                    Sum(g, "Return", x => x.OriginalNet), Sum(g, "Return", x => x.OriginalTax), Gross(g, "Return"),
                    Sum(g, "Invoice", x => x.OriginalNet), Sum(g, "Invoice", x => x.OriginalTax), Gross(g, "Invoice"));
            }).ToArray();
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, groups.Length, query.Page,
            query.PageSize, Totals(rows), groups.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray());
    }

    public async Task<SalesSummaryReport<SalesClientSummaryRow>> ReadByClientAsync(SalesMovementQuery query,
        CancellationToken token)
    {
        var rows = await ReadAsync(query, token);
        var groups = rows.GroupBy(x => (x.CustomerId, x.Currency)).OrderBy(x => x.Key.CustomerId)
            .ThenBy(x => x.Key.Currency, StringComparer.Ordinal).Select(g =>
            {
                var first = g.First();
                return new SalesClientSummaryRow(g.Key.CustomerId, first.CustomerCode, first.CustomerName,
                    g.Key.Currency, Count(g, "Order"), Count(g, "Delivery"), Count(g, "Return"), Count(g, "Invoice"),
                    Sum(g, "Order", x => x.OriginalNet), Sum(g, "Order", x => x.OriginalTax), Gross(g, "Order"),
                    Sum(g, "Return", x => x.OriginalNet), Sum(g, "Return", x => x.OriginalTax), Gross(g, "Return"),
                    Sum(g, "Invoice", x => x.OriginalNet), Sum(g, "Invoice", x => x.OriginalTax), Gross(g, "Invoice"));
            }).ToArray();
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, groups.Length, query.Page,
            query.PageSize, Totals(rows), groups.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray());
    }

    private static int Count(IEnumerable<SalesDetailRow> rows, string kind) => rows.Count(x => x.SourceType == kind);
    private static decimal Quantity(IEnumerable<SalesDetailRow> rows, string kind) =>
        rows.Where(x => x.SourceType == kind).Sum(x => x.Quantity);
    private static decimal Gross(IEnumerable<SalesDetailRow> rows, string kind) =>
        rows.Where(x => x.SourceType == kind).Sum(x => x.OriginalGross ?? 0m);
    private static SalesMovementTotals Totals(IReadOnlyList<SalesDetailRow> rows) => new(
        Count(rows, "Order"), Count(rows, "Delivery"), Count(rows, "Return"), Count(rows, "Invoice"),
        rows.GroupBy(x => x.Currency).OrderBy(x => x.Key, StringComparer.Ordinal).Select(g =>
            new SalesCurrencyTotal(g.Key, Sum(g, "Order", x => x.OriginalNet),
                Sum(g, "Order", x => x.OriginalTax), Gross(g, "Order"),
                Sum(g, "Return", x => x.OriginalNet), Sum(g, "Return", x => x.OriginalTax),
                Gross(g, "Return"),
                Sum(g, "Invoice", x => x.OriginalNet), Sum(g, "Invoice", x => x.OriginalTax),
                Gross(g, "Invoice"))).ToArray());
    private static decimal Sum(IEnumerable<SalesDetailRow> rows, string kind,
        Func<SalesDetailRow, decimal?> pick) => rows.Where(x => x.SourceType == kind).Sum(x => pick(x) ?? 0m);
    private static SalesDetailRow[] Page(IReadOnlyList<SalesDetailRow> rows, SalesMovementQuery query) =>
        rows.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray();

    private async Task<IReadOnlyList<SalesDetailRow>> ReadAsync(SalesMovementQuery query, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (query.From is null) errors["from"] = ["Start date is required."];
        if (query.Through is null) errors["through"] = ["End date is required."];
        if (query.From is { } start && query.Through is { } end)
        {
            if (end < start) errors["through"] = ["End date must not precede start date."];
            else if (end.DayNumber - start.DayNumber + 1 > 366)
                errors["through"] = ["Date range must not exceed 366 days."];
        }
        if (query.CustomerId is <= 0) errors["customerId"] = ["Customer must be positive."];
        if (query.ItemId is <= 0) errors["itemId"] = ["Item must be positive."];
        if (query.Page < 1) errors["page"] = ["Page must be positive."];
        if (query.PageSize is < 1 or > PagedRequest.MaxPageSize)
            errors["pageSize"] = ["Page size must be between 1 and 200."];
        if (!string.IsNullOrWhiteSpace(query.Sort)) errors["sort"] = ["This report has a fixed sort order."];
        if (errors.Count != 0) throw new RequestValidationException(errors);

        var companyId = company.RequireCompanyId();
        var scope = await access.RequireScopeAsync("SAL.REPORT.VIEW", token);
        IQueryable<SalesOrder> orders = db.Set<SalesOrder>().AsNoTracking().Where(x => x.CompanyId == companyId);
        orders = scope.EffectiveScope switch
        {
            DataScope.Company => orders,
            DataScope.Branch => orders.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => orders.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => orders.Where(x => x.OwnerUserId == scope.UserId)
        };
        if (query.CustomerId is { } customerId) orders = orders.Where(x => x.CustomerId == customerId);
        var orderLines = db.Set<SalesOrderLine>().AsNoTracking();
        if (query.ItemId is { } itemId) orderLines = orderLines.Where(x => x.ItemId == itemId);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var orderRows = await (from o in orders
            join l in orderLines on new { o.CompanyId, OrderId = o.Id } equals new { l.CompanyId, l.OrderId }
            where o.Status == SalesOrderStatus.Approved && o.BusinessDate >= query.From && o.BusinessDate <= query.Through
            select new SalesDetailRow("Order", o.Id, o.DocumentNo, o.BusinessDate, l.Id, l.LineNo, o.Id, l.Id,
                null, o.CustomerId, o.CustomerCode, o.CustomerName, o.CurrencyCode, l.ItemId, l.ItemCode,
                l.ItemName, l.Quantity, l.OriginalNet, l.OriginalTax, l.OriginalGross)).ToListAsync(token);
        var deliveryRows = await (from d in db.Set<SalesDelivery>().AsNoTracking()
            join o in orders on new { d.CompanyId, Id = d.OrderId } equals new { o.CompanyId, o.Id }
            join l in db.Set<SalesDeliveryLine>().AsNoTracking() on new { d.CompanyId, Id = d.Id }
                equals new { l.CompanyId, Id = l.DeliveryId }
            join ol in orderLines on new { l.CompanyId, Id = l.OrderLineId } equals new { ol.CompanyId, ol.Id }
            where d.Status == SalesDeliveryStatus.Posted && d.BusinessDate >= query.From && d.BusinessDate <= query.Through
            select new SalesDetailRow("Delivery", d.Id, d.DocumentNo, d.BusinessDate, l.Id, l.LineNo, o.Id,
                ol.Id, l.Id, o.CustomerId, o.CustomerCode, o.CustomerName, o.CurrencyCode, l.ItemId,
                ol.ItemCode, ol.ItemName, l.Quantity, null, null, null)).ToListAsync(token);
        var returnRows = await (from r in db.Set<SalesReturn>().AsNoTracking()
            join o in orders on new { r.CompanyId, Id = r.OrderId } equals new { o.CompanyId, o.Id }
            join l in db.Set<SalesReturnLine>().AsNoTracking() on new { r.CompanyId, Id = r.Id }
                equals new { l.CompanyId, Id = l.ReturnId }
            join ol in orderLines on new { l.CompanyId, Id = l.OrderLineId } equals new { ol.CompanyId, ol.Id }
            where r.Status == SalesReturnStatus.Posted && r.BusinessDate >= query.From && r.BusinessDate <= query.Through
            select new SalesDetailRow("Return", r.Id, r.DocumentNo, r.BusinessDate, l.Id, l.LineNo, o.Id,
                ol.Id, l.DeliveryLineId, o.CustomerId, o.CustomerCode, o.CustomerName, r.CurrencyCode,
                l.ItemId, ol.ItemCode, ol.ItemName, l.Quantity, l.OriginalNet, l.OriginalTax,
                l.OriginalGross)).ToListAsync(token);
        var invoiceRows = await (from i in db.Set<SalesInvoice>().AsNoTracking()
            join o in orders on new { i.CompanyId, Id = i.OrderId } equals new { o.CompanyId, o.Id }
            join l in db.Set<SalesInvoiceLine>().AsNoTracking() on new { i.CompanyId, Id = i.Id }
                equals new { l.CompanyId, Id = l.InvoiceId }
            join ol in orderLines on new { l.CompanyId, Id = l.OrderLineId } equals new { ol.CompanyId, ol.Id }
            where i.Status == SalesInvoiceStatus.Posted && i.BusinessDate >= query.From && i.BusinessDate <= query.Through
            select new SalesDetailRow("Invoice", i.Id, i.DocumentNo, i.BusinessDate, l.Id, l.LineNo, o.Id,
                ol.Id, l.DeliveryLineId, o.CustomerId, o.CustomerCode, o.CustomerName, i.CurrencyCode,
                l.ItemId, ol.ItemCode, ol.ItemName, l.Quantity, l.OriginalNet, l.OriginalTax,
                l.OriginalGross)).ToListAsync(token);
        await tx.CommitAsync(token);
        return orderRows.Concat(deliveryRows).Concat(returnRows).Concat(invoiceRows)
            .OrderBy(x => x.BusinessDate).ThenBy(x => x.SourceType, StringComparer.Ordinal)
            .ThenBy(x => x.DocumentId).ThenBy(x => x.LineNo).ToArray();
    }
}
