using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>BI 採購報表；只經 PUR 已驗證的來源契約讀取。</summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingPurchaseReportsController(IPurchaseReportSource source) : ControllerBase
{
    /// <summary>
    /// Purchase order tracking (REQ_F4117.1.1): return PUR's current-company, scoped, committed order-line report.
    /// Requires both BI.PURCHASE_REPORT.VIEW and PUR.REPORT.VIEW. BI never reads PUR tables.
    /// </summary>
    /// <remarks>
    /// Required inclusive from/through span at most 366 days. Optional positive supplierId/materialId and openOnly;
    /// pageSize 1–200, fixed sort. Each row separates ordered, Posted received, Posted returned, pending receipt and
    /// open quantity. Totals cover all eligible rows. Pass nextToken as continuationToken with unchanged filters/page
    /// size to read the same saved source set; every request rechecks both permissions and PUR's current SYS scope.
    /// Invalid or changed tokens return 400; expired/corrupt saved sets return 409. Read-only.
    /// </remarks>
    [HttpGet("purchase-order-tracking")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseOrderTrackingReport> PurchaseOrderTracking([FromQuery] PurchaseOrderTrackingQuery query,
        CancellationToken token) => source.ReadOrderTrackingAsync(query, token);

    /// <summary>Purchase detail (REQ_F4117.1.2): Approved order and Posted receipt/return lines from PUR.</summary>
    /// <remarks>Both BI.PURCHASE_REPORT.VIEW and PUR.REPORT.VIEW are checked on every page. Required inclusive
    /// from/through span at most 366 days; optional positive supplierId/materialId; pageSize 1–200 and fixed sort.
    /// Pass nextToken as continuationToken, or share sourceSetToken with either summary using unchanged filters and
    /// page size. Invalid, changed or cross-view tokens return 400; expired/corrupt saved sets return 409.</remarks>
    [HttpGet("purchase-detail")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseDetailReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseDetailReport> PurchaseDetail([FromQuery] PurchaseMovementQuery query,
        CancellationToken token) => source.ReadPurchaseDetailAsync(query, token);

    /// <summary>Purchase summary by product and currency (REQ_F4117.1.3), from PUR's saved detail set.</summary>
    /// <remarks>Uses the purchase-detail filters and sourceSetToken protocol. Both BI and PUR VIEW permissions
    /// are checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("purchase-by-product")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseSummaryReport<PurchaseProductSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseSummaryReport<PurchaseProductSummaryRow>> PurchaseByProduct(
        [FromQuery] PurchaseMovementQuery query, CancellationToken token) =>
        source.ReadSummaryByProductAsync(query, token);

    /// <summary>Purchase summary by supplier and currency (REQ_F4117.1.4), from PUR's saved detail set.</summary>
    /// <remarks>Uses the purchase-detail filters and sourceSetToken protocol. Both BI and PUR VIEW permissions
    /// are checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("purchase-by-supplier")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseSummaryReport<PurchaseSupplierSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseSummaryReport<PurchaseSupplierSummaryRow>> PurchaseBySupplier(
        [FromQuery] PurchaseMovementQuery query, CancellationToken token) =>
        source.ReadSummaryBySupplierAsync(query, token);
}
