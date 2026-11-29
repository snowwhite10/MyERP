using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>
/// WU-BI-002a1（REQ_F4117.1.1、BR-BI-012／013／018／019、ADR-240）：PUR 擁有者採購訂單追蹤讀取。
/// 只讀目前公司未刪的已承諾訂單（Approved／Cancelled），套 PUR.REPORT.VIEW 資料範圍（擁有人／分行／部門）；
/// 合計、頁與退貨量在同一 SQL 快照交易讀取；已過帳退貨不重開未結量（PUR 收貨可收量 = 訂購 − 已收 − 待審）。
/// 不寫入任何列；跨頁固定來源集合（manifest／續頁 token）屬後續切片。
/// </summary>
public sealed class PurchaseOrderTrackingReportService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, PurchaseReferenceNames names, IClock clock) : IPurchaseReportSource
{
    private const string Approved = "Approved";
    private const string Cancelled = "Cancelled";

    public async Task<PurchaseOrderTrackingReport> ReadOrderTrackingAsync(PurchaseOrderTrackingQuery query,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        var companyId = access.RequireCompanyId();
        var (from, through) = Validate(query);
        var grants = await authorization.GetAsync(token);
        var scope = (grants?.CompanyId == companyId ? grants.FilterFor(PurchasingPermissions.ReportView) : null)
            ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Purchase report permission is required.");

        var orders = ApplyScope(db.Set<PurchaseOrderSource>().AsNoTracking(), scope)
            .Where(o => o.CompanyId == companyId && (o.Status == Approved || o.Status == Cancelled)
                && o.BusinessDate >= from && o.BusinessDate <= through);
        if (query.SupplierId is { } supplierId) orders = orders.Where(o => o.SupplierId == supplierId);
        var lines = from o in orders
            join l in db.Set<PurchaseOrderSourceLine>().AsNoTracking()
                on new { o.CompanyId, PurchaseOrderId = o.Id } equals new { l.CompanyId, l.PurchaseOrderId }
            select new { Order = o, Line = l };
        if (query.MaterialId is { } materialId) lines = lines.Where(x => x.Line.MaterialId == materialId);
        if (query.OpenOnly)
            lines = lines.Where(x => x.Order.Status == Approved && x.Line.Quantity > x.Line.PostedReceived);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var count = await lines.CountAsync(token);
        var open = await lines.CountAsync(x => x.Order.Status == Approved && x.Line.Quantity > x.Line.PostedReceived, token);
        var cancelled = await lines.CountAsync(x => x.Order.Status == Cancelled, token);
        var page = await lines
            .OrderBy(x => x.Order.BusinessDate).ThenBy(x => x.Order.Id).ThenBy(x => x.Line.LineNo)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(x => new
            {
                x.Order.Id, x.Order.DocumentNo, x.Order.BusinessDate, x.Order.Status, x.Order.SupplierId,
                x.Order.Currency, LineId = x.Line.Id, x.Line.LineNo, x.Line.MaterialId, x.Line.Quantity,
                x.Line.PostedReceived, x.Line.PendingReceiptReserved, x.Line.OriginalGross,
                // posted_returned is only ever set by a Posted return on a Posted receipt line (ck_pur_receipt_line_quantities).
                Returned = db.Set<PurchaseReceiptSourceLine>()
                    .Where(r => r.CompanyId == companyId && r.PurchaseOrderLineId == x.Line.Id)
                    .Sum(r => (decimal?)r.PostedReturned) ?? 0m
            })
            .ToListAsync(token);
        await tx.CommitAsync(token);

        var saved = await names.LoadAsync(page.Select(x => x.SupplierId), page.Select(x => x.MaterialId), [], token);
        var rows = page.Select(x =>
        {
            var (supplierCode, supplierName) = saved.Supplier(x.SupplierId);
            var (materialCode, materialName) = saved.Item(x.MaterialId);
            return new PurchaseOrderTrackingRow(x.Id, x.DocumentNo, x.BusinessDate!.Value, x.Status, x.SupplierId,
                supplierCode, supplierName, x.Currency, x.LineId, x.LineNo, x.MaterialId, materialCode, materialName,
                x.Quantity, x.PostedReceived, x.Returned, x.PendingReceiptReserved,
                x.Status == Approved ? x.Quantity - x.PostedReceived : 0m, x.OriginalGross);
        }).ToArray();
        return new PurchaseOrderTrackingReport(from, through, clock.LocalNow, count, query.Page, query.PageSize,
            new PurchaseOrderTrackingTotals(count, open, cancelled), rows);
    }

    private static (DateOnly From, DateOnly Through) Validate(PurchaseOrderTrackingQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (query.From is null) errors["from"] = ["Start date is required."];
        if (query.Through is null) errors["through"] = ["End date is required."];
        else if (query.From is { } start && query.Through is { } end)
        {
            if (end < start) errors["through"] = ["End date must not precede start date."];
            else if (end.DayNumber - start.DayNumber + 1 > PurchaseOrderTrackingQuery.MaxDays)
                errors["through"] = [$"The date range can cover at most {PurchaseOrderTrackingQuery.MaxDays} days."];
        }
        if (query.SupplierId is <= 0) errors["supplierId"] = ["Supplier must be positive."];
        if (query.MaterialId is <= 0) errors["materialId"] = ["Material must be positive."];
        if (query.Page < 1) errors["page"] = ["page must be 1 or greater."];
        if (query.PageSize is < 1 or > PagedRequest.MaxPageSize)
            errors["pageSize"] = [$"pageSize must be between 1 and {PagedRequest.MaxPageSize}."];
        if (!string.IsNullOrWhiteSpace(query.Sort)) errors["sort"] = ["This report has a fixed sort order."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return (query.From!.Value, query.Through!.Value);
    }

    private static IQueryable<PurchaseOrderSource> ApplyScope(IQueryable<PurchaseOrderSource> query,
        DataScopeFilter scope) => scope.EffectiveScope switch
        {
            DataScope.Company => query,
            DataScope.Branch => query.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => query.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => query.Where(x => x.OwnerId == scope.UserId)
        };
}
