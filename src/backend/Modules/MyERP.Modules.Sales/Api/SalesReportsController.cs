using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Sales.Api;

/// <summary>SD-owned operational report reads.</summary>
[ApiController]
[Route("api/v1/sal/reports")]
public sealed class SalesReportsController(ISalesReportSource reports) : ControllerBase
{
    /// <summary>
    /// Sales order tracking (REQ_F4117.2.1). One row per Approved or Cancelled order line. Posted delivery,
    /// Posted return, Pending delivery and Posted invoice quantities remain separate. Open equals ordered minus
    /// Posted delivered for Approved orders, zero for Cancelled orders.
    /// </summary>
    /// <remarks>Inclusive required from/through, at most 366 days; optional positive customerId/itemId and openOnly.
    /// Fixed business-date/order-ID/line-number sort; sort parameter is rejected. Page size 1–200. Counts cover
    /// the full filtered set. The response is one-request SQL snapshot; cross-page manifest follows in BI-002a5.</remarks>
    [HttpGet("order-tracking")]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<SalesOrderTrackingReport> OrderTracking([FromQuery] SalesOrderTrackingQuery query,
        CancellationToken token) => reports.ReadOrderTrackingAsync(query, token);
}
