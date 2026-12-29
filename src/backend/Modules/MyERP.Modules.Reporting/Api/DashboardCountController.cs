using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>SD- and INV-owned count cards of the management dashboard, each captured independently.</summary>
[ApiController]
[Route("api/v1/bi/dashboard")]
public sealed class DashboardCountController(ISalesApprovedOrderSource approvedOrders, IInventoryLowStockSource lowStock)
    : ControllerBase
{
    /// <summary>Distinct sales orders first approved in an inclusive business-date interval (REQ_F4116.5.3).</summary>
    /// <remarks>BI and SD permissions are checked on every request; SD requires company scope. Passing manifestId
    /// reauthorises the same committed SD source set; omit it to capture a new set. An empty saved set is zero.</remarks>
    [HttpGet("approved-orders")]
    [RequirePermission(ReportingPermissions.DashboardView)]
    [RequirePermission("SAL.ORDER.VIEW")]
    [ProducesResponseType<DashboardCountCard>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<DashboardCountCard> ApprovedOrders([FromQuery] DateOnly from, [FromQuery] DateOnly through,
        [FromQuery] long? manifestId, CancellationToken token)
    {
        var saved = manifestId is null
            ? await approvedOrders.CaptureAsync(from, through, token)
            : await approvedOrders.ReadAsync(manifestId.Value, from, through, token);
        return new("approvedOrders", saved.ApprovedCount, saved.ManifestId, saved.CapturedAt, saved.ExpiresAt, saved.SourceCount);
    }

    /// <summary>Item/warehouse keys below their positive safety threshold at the inclusive as-of date (REQ_F4116.5.4).</summary>
    /// <remarks>INV counts Posted movements through the as-of date; keys without a positive threshold are excluded and
    /// sourceCount is the number of keys with a threshold. Passing manifestId reauthorises the exact saved INV set.</remarks>
    [HttpGet("low-stock")]
    [RequirePermission(ReportingPermissions.DashboardView)]
    [RequirePermission("INV.SAFETY_STOCK.VIEW")]
    [ProducesResponseType<DashboardCountCard>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<DashboardCountCard> LowStock([FromQuery] DateOnly asOf, [FromQuery] long? manifestId, CancellationToken token)
    {
        var saved = manifestId is null
            ? await lowStock.CaptureAsync(asOf, null, token)
            : await lowStock.ReadAsync(manifestId.Value, asOf, null, token);
        return new("lowStock", saved.LowCount, saved.ManifestId, saved.CapturedAt, saved.ExpiresAt, saved.ThresholdCount);
    }
}

/// <summary>An integer dashboard card; <c>SourceCount</c> is the number of rows (orders or threshold keys) in the saved set.</summary>
public sealed record DashboardCountCard(string Key, int Count, long ManifestId, DateTimeOffset CapturedAt,
    DateTimeOffset ExpiresAt, int SourceCount);
