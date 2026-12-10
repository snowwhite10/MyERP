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

    /// <summary>Sales detail (REQ_F4117.2.2): SD's saved Approved order and Posted delivery, return and invoice lines.</summary>
    /// <remarks>Requires both BI.SALES_REPORT.VIEW and SAL.REPORT.VIEW on every page. Required inclusive from/through
    /// span at most 366 days; optional positive customerId/itemId; pageSize 1–200 and fixed sort (sort is rejected).
    /// Amounts are saved original currency; delivery has no commercial amount. Pass nextToken as continuationToken, or
    /// share sourceSetToken with either summary using unchanged filters and page size. SD rechecks actor, company and
    /// SYS scope; invalid, changed or cross-view tokens return 400, expired/corrupt saved sets 409. Read-only.</remarks>
    [HttpGet("sales-detail")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesDetailReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesDetailReport> SalesDetail([FromQuery] SalesMovementQuery query, CancellationToken token) =>
        source.ReadSalesDetailAsync(query, token);

    /// <summary>Sales summary by product and currency (REQ_F4117.2.3), from SD's saved detail set.</summary>
    /// <remarks>Uses the sales-detail filters and sourceSetToken protocol. Both BI and SD VIEW permissions are
    /// checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("sales-by-product")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesSummaryReport<SalesProductSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesSummaryReport<SalesProductSummaryRow>> SalesByProduct(
        [FromQuery] SalesMovementQuery query, CancellationToken token) =>
        source.ReadSummaryByProductAsync(query, token);

    /// <summary>Sales summary by client and currency (REQ_F4117.2.4), from SD's saved detail set.</summary>
    /// <remarks>Uses the sales-detail filters and sourceSetToken protocol. Both BI and SD VIEW permissions are
    /// checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("sales-by-client")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesSummaryReport<SalesClientSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesSummaryReport<SalesClientSummaryRow>> SalesByClient(
        [FromQuery] SalesMovementQuery query, CancellationToken token) =>
        source.ReadSummaryByClientAsync(query, token);
}
