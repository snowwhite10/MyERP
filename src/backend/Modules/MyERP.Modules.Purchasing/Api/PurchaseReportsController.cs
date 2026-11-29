using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Purchasing.Api;

/// <summary>PUR 擁有者報表讀取（WU-BI-002a1、ADR-240）：唯讀，BI 報表頁（WU-BI-002c）另以 BI 權限包裝。</summary>
[ApiController]
[Route("api/v1/pur/reports")]
public sealed class PurchaseReportsController(IPurchaseReportSource reports) : ControllerBase
{
    /// <summary>
    /// Purchase order tracking (REQ_F4117.1.1): one row per line of an Approved or Cancelled, non-deleted order whose
    /// business date is within the inclusive <c>from</c>..<c>through</c> range (both required, at most 366 days).
    /// Ordered, Posted received, Posted returned and pending-receipt quantities are separate; open = ordered − Posted
    /// received for Approved lines and 0 for Cancelled ones. Needs PUR.REPORT.VIEW; the role's data scope applies.
    /// </summary>
    /// <remarks>
    /// Filters: <c>supplierId</c>, <c>materialId</c>, <c>openOnly</c>; paging <c>page</c>／<c>pageSize</c> (1–200); fixed
    /// sort business date → order ID → line number (<c>sort</c> is rejected). Totals cover the full filtered set. Supplier
    /// and material code/name come from saved MD references (inactive still shown; deleted are null). Read-only.
    /// </remarks>
    [HttpGet("order-tracking")]
    [RequirePermission(PurchasingPermissions.ReportView)]
    [ProducesResponseType<PurchaseOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PurchaseOrderTrackingReport> OrderTracking([FromQuery] PurchaseOrderTrackingQuery query,
        CancellationToken token) => reports.ReadOrderTrackingAsync(query, token);
}
