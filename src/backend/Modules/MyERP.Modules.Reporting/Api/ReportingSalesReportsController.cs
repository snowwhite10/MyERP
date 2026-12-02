using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>BI sales report; reads only SD's authorised source contract.</summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingSalesReportsController(ISalesReportSource source) : ControllerBase
{
    /// <summary>Sales order tracking (REQ_F4117.2.1) from SD's committed source set.</summary>
    /// <remarks>Requires both BI.SALES_REPORT.VIEW and SAL.REPORT.VIEW. Required inclusive from/through span
    /// at most 366 days, optional positive customerId/itemId and openOnly, page size 1–200, fixed sort.
    /// Pass nextToken as continuationToken with unchanged filters. SD rechecks current actor, company and SYS
    /// scope on each page; invalid or changed token returns 400, expired/corrupt saved set returns 409.</remarks>
    [HttpGet("sales-order-tracking")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesOrderTrackingReport> SalesOrderTracking([FromQuery] SalesOrderTrackingQuery query,
        CancellationToken token) => source.ReadOrderTrackingAsync(query, token);
}
