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
    /// the full filtered set. Page one returns nextToken when more rows exist; continuationToken retrieves the next
    /// page from the committed owner snapshot and rechecks current authority. Changed/tampered tokens return 400;
    /// expired or corrupt saved sets return 409. A numeric page without a token uses a fresh SQL snapshot.</remarks>
    [HttpGet("order-tracking")]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesOrderTrackingReport> OrderTracking([FromQuery] SalesOrderTrackingQuery query,
        CancellationToken token) => reports.ReadOrderTrackingAsync(query, token);

    /// <summary>Saved Approved order, Posted delivery, return and invoice lines (REQ_F4117.2.2).</summary>
    /// <remarks>Each source uses its own inclusive business date. Amounts are saved original currency;
    /// delivery has no saved commercial amount and never substitutes for an invoice. Fixed sort, 1–200 page size.
    /// The sourceSetToken can start either summary from exactly these committed rows; nextToken advances this view.
    /// Tokens recheck current permission, actor and data scope. Invalid bindings return 400; expired/corrupt sets 409.</remarks>
    [HttpGet("sales-detail")]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesDetailReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesDetailReport> SalesDetail([FromQuery] SalesMovementQuery query, CancellationToken token) =>
        reports.ReadSalesDetailAsync(query, token);

    /// <summary>Group the sales detail by saved item identity and currency (REQ_F4117.2.3).</summary>
    /// <remarks>sourceSetToken from any SD movement view starts this summary on the same complete source set;
    /// nextToken advances only this view. A numeric page starts a fresh SQL snapshot.</remarks>
    [HttpGet("summary-by-product")]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesSummaryReport<SalesProductSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesSummaryReport<SalesProductSummaryRow>> SummaryByProduct(
        [FromQuery] SalesMovementQuery query, CancellationToken token) => reports.ReadSummaryByProductAsync(query, token);

    /// <summary>Group the sales detail by saved customer identity and currency (REQ_F4117.2.4).</summary>
    /// <remarks>sourceSetToken from any SD movement view starts this summary on the same complete source set;
    /// nextToken advances only this view. A numeric page starts a fresh SQL snapshot.</remarks>
    [HttpGet("summary-by-client")]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesSummaryReport<SalesClientSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesSummaryReport<SalesClientSummaryRow>> SummaryByClient(
        [FromQuery] SalesMovementQuery query, CancellationToken token) => reports.ReadSummaryByClientAsync(query, token);
}
