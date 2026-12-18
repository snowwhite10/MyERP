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
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, result.SavedPage.TotalCount,
            result.Page, query.PageSize, result.SavedPage.Totals, result.SavedPage.DetailRows,
            result.NextToken, result.SourceSetToken);
    }

    public async Task<SalesSummaryReport<SalesProductSummaryRow>> ReadByProductAsync(SalesMovementQuery query,
        CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.SalesByProduct, token);
        var saved = result.SavedPage;
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, saved.TotalCount,
            result.Page, query.PageSize, saved.Totals, saved.ProductRows,
            result.NextToken, result.SourceSetToken);
    }

    public async Task<SalesSummaryReport<SalesClientSummaryRow>> ReadByClientAsync(SalesMovementQuery query,
        CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.SalesByClient, token);
        var saved = result.SavedPage;
        return new(query.From!.Value, query.Through!.Value, clock.LocalNow, saved.TotalCount,
            result.Page, query.PageSize, saved.Totals, saved.ClientRows,
            result.NextToken, result.SourceSetToken);
    }

    private async Task<(SalesMovementManifestStore.SavedDetailPage SavedPage, int Page,
        string? NextToken, string? SourceSetToken)> FrozenAsync(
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
            var page = isSource ? 1 : position.PageNumber;
            SalesMovementManifestStore.SavedDetailPage savedPage;
            try
            {
                savedPage = await manifests.ReadPageAsync(sourceBinding, position.ManifestId,
                    clock.Now, kind, page, token)
                    ?? throw new ConflictException("SAL.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
            }
            catch (InvalidDataException ex) { throw new ConflictException("SAL.REPORT.MANIFEST_CORRUPT", ex.Message); }
            return (savedPage, page, NextToken(binding, position.ManifestId, page, savedPage.TotalCount),
                isSource ? query.SourceSetToken : SourceToken(sourceBinding, position.ManifestId));
        }
        var id = await CaptureBoundedAsync(query, sourceBinding, actor.UserId, token);
        SalesMovementManifestStore.SavedDetailPage firstPage;
        try
        {
            firstPage = await manifests.ReadPageAsync(sourceBinding, id, clock.Now, kind, query.Page, token)
                ?? throw new ConflictException("SAL.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
        }
        catch (InvalidDataException ex) { throw new ConflictException("SAL.REPORT.MANIFEST_CORRUPT", ex.Message); }
        return (firstPage, query.Page,
            query.Page == 1 ? NextToken(binding, id, 1, firstPage.TotalCount) : null,
            query.Page == 1 ? SourceToken(sourceBinding, id) : null);
    }

    private string? NextToken(OperationalReportBinding binding, long id, int page, int count)
    {
        if ((long)page * binding.PageSize >= count) return null;
        return OperationalReportCursor.Issue(binding, new OperationalReportPosition(id, id, page + 1),
            cursorKey.Key).Token ?? throw new InvalidOperationException("Could not sign sales report continuation.");
    }

    private string SourceToken(OperationalReportBinding binding, long id) =>
        OperationalReportCursor.Issue(binding, new OperationalReportPosition(id, id, 2), cursorKey.Key).Token
        ?? throw new InvalidOperationException("Could not sign sales source set.");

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
