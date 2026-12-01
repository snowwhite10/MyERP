using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>BI 採購報表；目前只提供已驗證的 PUR 採購訂單追蹤來源。</summary>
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
}
