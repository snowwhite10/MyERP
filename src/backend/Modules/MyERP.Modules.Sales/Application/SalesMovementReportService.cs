using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Sales.Application;

/// <summary>SD-owned saved sales facts; all four source reads share one SQL snapshot.</summary>
public sealed class SalesMovementReportService(MyErpDbContext db, SalesCompanyAccess company,
    SalesActionAccess access, ICurrentAuthorization authorization, IClock clock,
    SalesMovementManifestStore manifests, IOperationalReportCursorKey cursorKey)
{
    public async Task<SalesDetailReport> ReadDetailAsync(SalesMovementQuery query, CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.SalesDetail, token);
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, result.Rows.Length,
            result.Page, query.PageSize, Totals(result.Rows), Page(result.Rows, result.Page, query.PageSize),
            result.NextToken, result.SourceSetToken);
    }

    public async Task<SalesSummaryReport<SalesProductSummaryRow>> ReadByProductAsync(SalesMovementQuery query,
        CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.SalesByProduct, token);
        var rows = result.Rows;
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
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, groups.Length, result.Page,
            query.PageSize, Totals(rows), groups.Skip((result.Page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
            result.NextToken, result.SourceSetToken);
    }

    public async Task<SalesSummaryReport<SalesClientSummaryRow>> ReadByClientAsync(SalesMovementQuery query,
        CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.SalesByClient, token);
        var rows = result.Rows;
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
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, groups.Length, result.Page,
            query.PageSize, Totals(rows), groups.Skip((result.Page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
            result.NextToken, result.SourceSetToken);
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
    private static SalesDetailRow[] Page(IReadOnlyList<SalesDetailRow> rows, int page, int pageSize) =>
        rows.Skip((page - 1) * pageSize).Take(pageSize).ToArray();

    private async Task<(SalesDetailRow[] Rows, int Page, string? NextToken, string? SourceSetToken)> FrozenAsync(
        SalesMovementQuery query, OperationalReportKind kind, CancellationToken token)
    {
        Validate(query);
        var companyId = company.RequireCompanyId();
        await access.RequireScopeAsync("SAL.REPORT.VIEW", token);
        var actor = await authorization.GetAsync(token)
            ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Sales report permission is required.");
        var binding = new OperationalReportBinding(companyId, SalesReportActorDigest.Compute(actor), kind,
            query.From!.Value, query.Through!.Value, query.CustomerId, query.ItemId, false, query.PageSize);
        var sourceBinding = binding with { Kind = OperationalReportKind.SalesDetail };
        if (query.ContinuationToken is not null && query.SourceSetToken is not null)
            throw new RequestValidationException("sourceSetToken", "Use a continuation or a source set, not both.");
        if (query.ContinuationToken is not null || query.SourceSetToken is not null)
        {
            var isSource = query.SourceSetToken is not null;
            var checkedToken = OperationalReportCursor.Validate(isSource ? query.SourceSetToken : query.ContinuationToken,
                isSource ? sourceBinding : binding, cursorKey.Key, clock.Now, DateTimeOffset.MaxValue);
            if (checkedToken.Status != OperationalCursorStatus.Ok || checkedToken.Position is not { } position
                || position.CutoffSequence != position.ManifestId ||
                (isSource ? query.Page != 1 || position.PageNumber != 2
                    : query.Page != 1 && query.Page != position.PageNumber))
                throw new RequestValidationException(isSource ? "sourceSetToken" : "continuationToken",
                    "The saved source set or continuation is invalid.");
            SalesDetailRow[] rows;
            try { rows = await manifests.LoadAsync(sourceBinding, position.ManifestId, clock.Now, token)
                ?? throw new ConflictException("SAL.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report."); }
            catch (InvalidDataException ex) { throw new ConflictException("SAL.REPORT.MANIFEST_CORRUPT", ex.Message); }
            var page = isSource ? 1 : position.PageNumber;
            return (rows, page, NextToken(binding, position.ManifestId, page, ViewCount(rows, kind)),
                isSource ? query.SourceSetToken : SourceToken(sourceBinding, position.ManifestId));
        }
        long id = 0;
        SalesDetailRow[] fresh;
        if (query.Page == 1)
        {
            id = await CaptureBoundedAsync(query, sourceBinding, actor.UserId, token);
            try { fresh = await manifests.LoadAsync(sourceBinding, id, clock.Now, token)
                ?? throw new ConflictException("SAL.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report."); }
            catch (InvalidDataException ex) { throw new ConflictException("SAL.REPORT.MANIFEST_CORRUPT", ex.Message); }
        }
        else fresh = (await ReadAsync(query, token)).ToArray();
        return (fresh, query.Page, id == 0 ? null : NextToken(binding, id, 1, ViewCount(fresh, kind)),
            id == 0 ? null : SourceToken(sourceBinding, id));
    }

    private static int ViewCount(SalesDetailRow[] rows, OperationalReportKind kind) => kind switch
    {
        OperationalReportKind.SalesByProduct => rows.Select(x => (x.ItemId, x.Currency)).Distinct().Count(),
        OperationalReportKind.SalesByClient => rows.Select(x => (x.CustomerId, x.Currency)).Distinct().Count(),
        _ => rows.Length
    };

    private string? NextToken(OperationalReportBinding binding, long id, int page, int count)
    {
        if ((long)page * binding.PageSize >= count) return null;
        return OperationalReportCursor.Issue(binding, new OperationalReportPosition(id, id, page + 1),
            cursorKey.Key).Token ?? throw new InvalidOperationException("Could not sign sales report continuation.");
    }

    private string SourceToken(OperationalReportBinding binding, long id) =>
        OperationalReportCursor.Issue(binding, new OperationalReportPosition(id, id, 2), cursorKey.Key).Token
        ?? throw new InvalidOperationException("Could not sign sales source set.");

    private async Task<IReadOnlyList<SalesDetailRow>> ReadAsync(SalesMovementQuery query, CancellationToken token,
        Func<IReadOnlyList<SalesDetailRow>, Task>? persist = null)
    {
        Validate(query);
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
        var rows = await ReadRowsAsync(query, orders, orderLines, token);
        if (persist is not null) await persist(rows);
        await tx.CommitAsync(token);
        return rows;
    }

    private async Task<long> CaptureBoundedAsync(SalesMovementQuery query, OperationalReportBinding binding,
        long actorId, CancellationToken token)
    {
        var sources = await SourceQueriesAsync(query, token);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var id = await manifests.SaveBoundedAsync(binding, OrderedRowsAsync(sources, token), actorId,
            clock.Now, clock.Now.AddMinutes(10), token);
        await tx.CommitAsync(token);
        return id;
    }

    private async Task<IQueryable<SalesDetailRow>[]> SourceQueriesAsync(SalesMovementQuery query,
        CancellationToken token)
    {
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
        return BuildSourceQueries(query, orders, orderLines);
    }

    private static void Validate(SalesMovementQuery query)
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
    }

    private async Task<IReadOnlyList<SalesDetailRow>> ReadRowsAsync(SalesMovementQuery query,
        IQueryable<SalesOrder> orders, IQueryable<SalesOrderLine> orderLines, CancellationToken token)
    {
        var companyId = company.RequireCompanyId();
        var sources = BuildSourceQueries(query, orders, orderLines);
        var rows = new List<SalesDetailRow>();
        foreach (var source in sources)
            await foreach (var row in source.AsAsyncEnumerable().WithCancellation(token)) rows.Add(row);
        rows.Sort(CompareRows);
        return rows;
    }

    private IQueryable<SalesDetailRow>[] BuildSourceQueries(SalesMovementQuery query,
        IQueryable<SalesOrder> orders, IQueryable<SalesOrderLine> orderLines)
    {
        var orderRows = (from o in orders
            join l in orderLines on new { o.CompanyId, OrderId = o.Id } equals new { l.CompanyId, l.OrderId }
            where o.Status == SalesOrderStatus.Approved && o.BusinessDate >= query.From && o.BusinessDate <= query.Through
            orderby o.BusinessDate, o.Id, l.LineNo
            select new SalesDetailRow("Order", o.Id, o.DocumentNo, o.BusinessDate, l.Id, l.LineNo, o.Id, l.Id,
                null, o.CustomerId, o.CustomerCode, o.CustomerName, o.CurrencyCode, l.ItemId, l.ItemCode,
                l.ItemName, l.Quantity, l.OriginalNet, l.OriginalTax, l.OriginalGross));
        var deliveryRows = (from d in db.Set<SalesDelivery>().AsNoTracking()
            join o in orders on new { d.CompanyId, Id = d.OrderId } equals new { o.CompanyId, o.Id }
            join l in db.Set<SalesDeliveryLine>().AsNoTracking() on new { d.CompanyId, Id = d.Id }
                equals new { l.CompanyId, Id = l.DeliveryId }
            join ol in orderLines on new { l.CompanyId, Id = l.OrderLineId } equals new { ol.CompanyId, ol.Id }
            where d.Status == SalesDeliveryStatus.Posted && d.BusinessDate >= query.From && d.BusinessDate <= query.Through
            orderby d.BusinessDate, d.Id, l.LineNo
            select new SalesDetailRow("Delivery", d.Id, d.DocumentNo, d.BusinessDate, l.Id, l.LineNo, o.Id,
                ol.Id, l.Id, o.CustomerId, o.CustomerCode, o.CustomerName, o.CurrencyCode, l.ItemId,
                ol.ItemCode, ol.ItemName, l.Quantity, null, null, null));
        var returnRows = (from r in db.Set<SalesReturn>().AsNoTracking()
            join o in orders on new { r.CompanyId, Id = r.OrderId } equals new { o.CompanyId, o.Id }
            join l in db.Set<SalesReturnLine>().AsNoTracking() on new { r.CompanyId, Id = r.Id }
                equals new { l.CompanyId, Id = l.ReturnId }
            join ol in orderLines on new { l.CompanyId, Id = l.OrderLineId } equals new { ol.CompanyId, ol.Id }
            where r.Status == SalesReturnStatus.Posted && r.BusinessDate >= query.From && r.BusinessDate <= query.Through
            orderby r.BusinessDate, r.Id, l.LineNo
            select new SalesDetailRow("Return", r.Id, r.DocumentNo, r.BusinessDate, l.Id, l.LineNo, o.Id,
                ol.Id, l.DeliveryLineId, o.CustomerId, o.CustomerCode, o.CustomerName, r.CurrencyCode,
                l.ItemId, ol.ItemCode, ol.ItemName, l.Quantity, l.OriginalNet, l.OriginalTax,
                l.OriginalGross));
        var invoiceRows = (from i in db.Set<SalesInvoice>().AsNoTracking()
            join o in orders on new { i.CompanyId, Id = i.OrderId } equals new { o.CompanyId, o.Id }
            join l in db.Set<SalesInvoiceLine>().AsNoTracking() on new { i.CompanyId, Id = i.Id }
                equals new { l.CompanyId, Id = l.InvoiceId }
            join ol in orderLines on new { l.CompanyId, Id = l.OrderLineId } equals new { ol.CompanyId, ol.Id }
            where i.Status == SalesInvoiceStatus.Posted && i.BusinessDate >= query.From && i.BusinessDate <= query.Through
            orderby i.BusinessDate, i.Id, l.LineNo
            select new SalesDetailRow("Invoice", i.Id, i.DocumentNo, i.BusinessDate, l.Id, l.LineNo, o.Id,
                ol.Id, l.DeliveryLineId, o.CustomerId, o.CustomerCode, o.CustomerName, i.CurrencyCode,
                l.ItemId, ol.ItemCode, ol.ItemName, l.Quantity, l.OriginalNet, l.OriginalTax,
                l.OriginalGross));
        return [orderRows, deliveryRows, returnRows, invoiceRows];
    }

    private static int CompareRows(SalesDetailRow a, SalesDetailRow b)
    {
        var result = a.BusinessDate.CompareTo(b.BusinessDate);
        if (result != 0) return result;
        result = StringComparer.Ordinal.Compare(a.SourceType, b.SourceType);
        if (result != 0) return result;
        result = a.DocumentId.CompareTo(b.DocumentId);
        return result != 0 ? result : a.LineNo.CompareTo(b.LineNo);
    }

    private static async IAsyncEnumerable<SalesDetailRow> OrderedRowsAsync(
        IQueryable<SalesDetailRow>[] sources,
        [global::System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token)
    {
        var enumerators = sources.Select(x => x.AsAsyncEnumerable().GetAsyncEnumerator(token)).ToArray();
        try
        {
            var hasRow = new bool[enumerators.Length];
            for (var i = 0; i < enumerators.Length; i++) hasRow[i] = await enumerators[i].MoveNextAsync();
            while (true)
            {
                var first = -1;
                for (var i = 0; i < enumerators.Length; i++)
                    if (hasRow[i] && (first < 0 || CompareRows(enumerators[i].Current,
                            enumerators[first].Current) < 0)) first = i;
                if (first < 0) yield break;
                yield return enumerators[first].Current;
                hasRow[first] = await enumerators[first].MoveNextAsync();
            }
        }
        finally
        {
            foreach (var enumerator in enumerators) await enumerator.DisposeAsync();
        }
    }
}
