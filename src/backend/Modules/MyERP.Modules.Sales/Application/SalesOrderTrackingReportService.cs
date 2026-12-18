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

/// <summary>SD owner report: scoped, read only, and internally consistent within one SQL snapshot.</summary>
public sealed class SalesOrderTrackingReportService(MyErpDbContext db, SalesCompanyAccess company,
    SalesActionAccess access, ICurrentAuthorization authorization, IClock clock,
    SalesMovementReportService movements, SalesTrackingManifestStore manifests,
    IOperationalReportCursorKey cursorKey) : ISalesReportSource
{
    public Task<SalesDetailReport> ReadSalesDetailAsync(SalesMovementQuery query, CancellationToken token) =>
        movements.ReadDetailAsync(query, token);
    public Task<SalesSummaryReport<SalesProductSummaryRow>> ReadSummaryByProductAsync(SalesMovementQuery query,
        CancellationToken token) => movements.ReadByProductAsync(query, token);
    public Task<SalesSummaryReport<SalesClientSummaryRow>> ReadSummaryByClientAsync(SalesMovementQuery query,
        CancellationToken token) => movements.ReadByClientAsync(query, token);
    public async Task<SalesOrderTrackingReport> ReadOrderTrackingAsync(SalesOrderTrackingQuery query,
        CancellationToken token)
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
        var actor = await authorization.GetAsync(token)
            ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Sales report permission is required.");
        var binding = new OperationalReportBinding(companyId, SalesReportActorDigest.Compute(actor),
            OperationalReportKind.SalesOrderTracking, query.From!.Value, query.Through!.Value,
            query.CustomerId, query.ItemId, query.OpenOnly, query.PageSize);
        if (query.ContinuationToken is not null && query.SourceSetToken is not null)
            throw new RequestValidationException("sourceSetToken", "Use either a saved source set or a continuation.");
        if (query.SourceSetToken is not null && query.Page != 1)
            throw new RequestValidationException("page", "A saved source set starts at page 1.");
        if (query.ContinuationToken is not null || query.SourceSetToken is not null)
        {
            var savedToken = query.SourceSetToken ?? query.ContinuationToken!;
            var checkedToken = OperationalReportCursor.Validate(savedToken, binding, cursorKey.Key,
                clock.Now, DateTimeOffset.MaxValue);
            if (checkedToken.Status != OperationalCursorStatus.Ok || checkedToken.Position is not { } position
                || position.CutoffSequence != position.ManifestId ||
                query.SourceSetToken is not null && position.PageNumber != 2 ||
                query.Page != 1 && query.Page != position.PageNumber)
                throw new RequestValidationException(query.SourceSetToken is null ? "continuationToken" : "sourceSetToken",
                    "The report token is invalid or its filters changed.");
            var saved = await manifests.LoadAsync(binding, position.ManifestId, clock.Now, token)
                ?? throw new ConflictException("SAL.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
            var pageNumber = query.SourceSetToken is null ? position.PageNumber : 1;
            return Report(saved, pageNumber, query, NextToken(binding, position.ManifestId,
                pageNumber, saved.Count), SourceToken(binding, position.ManifestId));
        }
        IQueryable<SalesOrder> orders = db.Set<SalesOrder>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && (x.Status == SalesOrderStatus.Approved ||
                x.Status == SalesOrderStatus.Cancelled) && x.BusinessDate >= query.From &&
                x.BusinessDate <= query.Through);
        orders = scope.EffectiveScope switch
        {
            DataScope.Company => orders,
            DataScope.Branch => orders.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => orders.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => orders.Where(x => x.OwnerUserId == scope.UserId)
        };
        if (query.CustomerId is { } customerId) orders = orders.Where(x => x.CustomerId == customerId);

        var lines = from order in orders
            join line in db.Set<SalesOrderLine>().AsNoTracking()
                on new { order.CompanyId, OrderId = order.Id } equals new { line.CompanyId, line.OrderId }
            select new
            {
                order, line,
                delivered = db.Set<SalesDeliveryLine>()
                    .Join(db.Set<SalesDelivery>(), l => new { l.CompanyId, Id = l.DeliveryId },
                        h => new { h.CompanyId, h.Id }, (l, h) => new { l, h })
                    .Where(x => x.l.CompanyId == companyId && x.l.OrderLineId == line.Id &&
                        x.h.Status == SalesDeliveryStatus.Posted)
                    .Sum(x => (decimal?)x.l.Quantity) ?? 0m
            };
        if (query.ItemId is { } itemId) lines = lines.Where(x => x.line.ItemId == itemId);
        if (query.OpenOnly) lines = lines.Where(x => x.order.Status == SalesOrderStatus.Approved &&
            x.line.Quantity > x.delivered);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var source = await lines.OrderBy(x => x.order.BusinessDate).ThenBy(x => x.order.Id)
            .ThenBy(x => x.line.LineNo)
            .Select(x => new
            {
                x.order.Id, x.order.DocumentNo, x.order.BusinessDate, x.order.Status, x.order.CustomerId,
                x.order.CustomerCode, x.order.CustomerName, x.order.CurrencyCode,
                LineId = x.line.Id, x.line.LineNo, x.line.ItemId, x.line.ItemCode, x.line.ItemName,
                x.line.Quantity, x.line.OriginalGross, x.delivered,
                Returned = db.Set<SalesReturnLine>()
                    .Join(db.Set<SalesReturn>(), l => new { l.CompanyId, Id = l.ReturnId },
                        h => new { h.CompanyId, h.Id }, (l, h) => new { l, h })
                    .Where(r => r.l.CompanyId == companyId && r.l.OrderLineId == x.line.Id &&
                        r.h.Status == SalesReturnStatus.Posted)
                    .Sum(r => (decimal?)r.l.Quantity) ?? 0m,
                Pending = db.Set<SalesDeliveryLine>()
                    .Join(db.Set<SalesDelivery>(), l => new { l.CompanyId, Id = l.DeliveryId },
                        h => new { h.CompanyId, h.Id }, (l, h) => new { l, h })
                    .Where(d => d.l.CompanyId == companyId && d.l.OrderLineId == x.line.Id &&
                        d.h.Status == SalesDeliveryStatus.Pending && !d.h.IsDeleted)
                    .Sum(d => (decimal?)d.l.Quantity) ?? 0m,
                Invoiced = db.Set<SalesInvoiceLine>()
                    .Join(db.Set<SalesInvoice>(), l => new { l.CompanyId, Id = l.InvoiceId },
                        h => new { h.CompanyId, h.Id }, (l, h) => new { l, h })
                    .Where(i => i.l.CompanyId == companyId && i.l.OrderLineId == x.line.Id &&
                        i.h.Status == SalesInvoiceStatus.Posted)
                    .Sum(i => (decimal?)i.l.Quantity) ?? 0m
            }).ToListAsync(token);
        var rows = source.Select(x => new SalesOrderTrackingRow(x.Id, x.DocumentNo, x.BusinessDate,
            x.Status.ToString(), x.CustomerId, x.CustomerCode, x.CustomerName, x.CurrencyCode, x.LineId,
            x.LineNo, x.ItemId, x.ItemCode, x.ItemName, x.Quantity, x.delivered, x.Returned, x.Pending,
            x.Invoiced, x.Status == SalesOrderStatus.Approved ? x.Quantity - x.delivered : 0m,
            x.OriginalGross)).ToArray();
        var manifest = SalesTrackingManifest.Create(rows);
        long manifestId = 0;
        if (query.Page == 1)
            manifestId = await manifests.SaveAsync(binding, manifest, actor.UserId, clock.Now,
                clock.Now.AddMinutes(10), token);
        await tx.CommitAsync(token);
        return Report(manifest, query.Page, query,
            manifestId == 0 ? null : NextToken(binding, manifestId, query.Page, manifest.Count),
            manifestId == 0 ? null : SourceToken(binding, manifestId));
    }

    private SalesOrderTrackingReport Report(SalesTrackingManifest manifest, int page,
        SalesOrderTrackingQuery query, string? nextToken, string? sourceSetToken)
    {
        var slice = manifest.Page(page, query.PageSize);
        return new SalesOrderTrackingReport(query.From!.Value, query.Through!.Value, clock.LocalNow,
            slice.TotalCount, page, query.PageSize, slice.Totals, slice.Items, nextToken, sourceSetToken);
    }

    private string SourceToken(OperationalReportBinding binding, long manifestId) =>
        OperationalReportCursor.Issue(binding,
            new OperationalReportPosition(manifestId, manifestId, 2), cursorKey.Key).Token
        ?? throw new InvalidOperationException("Could not sign the sales report source set.");

    private string? NextToken(OperationalReportBinding binding, long manifestId, int page, int count)
    {
        if ((long)page * binding.PageSize >= count) return null;
        var issued = OperationalReportCursor.Issue(binding,
            new OperationalReportPosition(manifestId, manifestId, page + 1), cursorKey.Key);
        return issued.Token ?? throw new InvalidOperationException("Could not sign the sales report continuation.");
    }
}
