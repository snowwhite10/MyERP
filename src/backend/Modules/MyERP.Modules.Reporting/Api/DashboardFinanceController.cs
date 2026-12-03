using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>FI-owned, independently captured management dashboard cards.</summary>
[ApiController]
[Route("api/v1/bi/dashboard")]
public sealed class DashboardFinanceController(IFinanceRevenueSource revenue, IFinanceOpenArSource openAr)
    : ControllerBase
{
    /// <summary>Posted sales revenue over an inclusive business-date interval (REQ_F4117.6.1).</summary>
    /// <remarks>BI and FI permissions are checked on every request. Passing manifestId reauthorises
    /// the same committed FI source set; omit it to capture a new set. An empty saved set is zero.</remarks>
    [HttpGet("revenue")]
    [RequirePermission(ReportingPermissions.DashboardView)]
    [RequirePermission("AR.REVENUE.VIEW")]
    [ProducesResponseType<DashboardFinanceCard>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<DashboardFinanceCard> Revenue([FromQuery] DateOnly from, [FromQuery] DateOnly through,
        [FromQuery] long? manifestId, CancellationToken token)
    {
        var saved = manifestId is null
            ? await revenue.CaptureAsync(from, through, token)
            : await revenue.ReadAsync(manifestId.Value, from, through, token);
        return new("revenue", saved.Amount.ToString(CultureInfo.InvariantCulture), saved.BaseCurrency,
            saved.ManifestId, saved.CapturedAt, saved.ExpiresAt, saved.SourceCount);
    }

    /// <summary>Open receivables at the inclusive as-of date (REQ_F4117.6.3).</summary>
    /// <remarks>FI computes saved invoice principal less committed credit and settlement allocation.
    /// Passing manifestId reauthorises the exact saved FI set; omit it for a new capture.</remarks>
    [HttpGet("open-ar")]
    [RequirePermission(ReportingPermissions.DashboardView)]
    [RequirePermission("AR.OPEN_REPORT.VIEW")]
    [ProducesResponseType<DashboardFinanceCard>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<DashboardFinanceCard> OpenAr([FromQuery] DateOnly asOf,
        [FromQuery] long? manifestId, CancellationToken token)
    {
        var saved = manifestId is null
            ? await openAr.CaptureAsync(asOf, token)
            : await openAr.ReadAsync(manifestId.Value, asOf, token);
        return new("openAr", saved.Amount.ToString(CultureInfo.InvariantCulture), saved.BaseCurrency,
            saved.ManifestId, saved.CapturedAt, saved.ExpiresAt,
            checked(saved.PrincipalCount + saved.AppliedCount));
    }
}

public sealed record DashboardFinanceCard(string Key, string Amount, string Currency,
    long ManifestId, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, int SourceCount);
