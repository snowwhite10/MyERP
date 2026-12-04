using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>FI-owned accounting source for a customer statement. BI presentation uses the same FI contract.</summary>
[ApiController]
[Route("api/v1/ar/customer-statement-sources")]
[Produces("application/json")]
[Tags("FI - Customer statement source")]
public sealed class CustomerStatementSourcesController(IFinanceCustomerStatementSource source) : ControllerBase
{
    /// <summary>Capture one verified Posted movement set in a SQL Snapshot and return its first page.</summary>
    /// <remarks>Requires company-wide AR.STATEMENT.VIEW. The inclusive range is 1–366 days.
    /// The returned manifest is bound to the current actor and grant and expires after ten minutes.</remarks>
    [HttpPost]
    [RequirePermission(FiCustomerStatementOwner.ViewPermission)]
    [ProducesResponseType<FinanceCustomerStatementPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FinanceCustomerStatementPage> Capture([FromBody] CaptureCustomerStatementRequest request,
        CancellationToken token) => source.CaptureAsync(request.CustomerId, request.From, request.Through, token);

    /// <summary>Read a page from the immutable saved set after rechecking the current FI grant and customer.</summary>
    [HttpGet("{manifestId:long}")]
    [RequirePermission(FiCustomerStatementOwner.ViewPermission)]
    [ProducesResponseType<FinanceCustomerStatementPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FinanceCustomerStatementPage> Read(long manifestId, [FromQuery] long customerId,
        [FromQuery] DateOnly from, [FromQuery] DateOnly through,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken token = default) =>
        source.ReadAsync(manifestId, customerId, from, through, page, pageSize, token);
}

public sealed record CaptureCustomerStatementRequest(long CustomerId, DateOnly From, DateOnly Through);
