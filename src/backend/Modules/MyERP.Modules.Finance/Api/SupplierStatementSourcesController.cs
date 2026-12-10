using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>FI-owned accounting source for a supplier statement (ADR-260). BI presentation uses the same FI contract.</summary>
[ApiController]
[Route("api/v1/ap/supplier-statement-sources")]
[Produces("application/json")]
[Tags("FI - Supplier statement source")]
public sealed class SupplierStatementSourcesController(IFinanceSupplierStatementSource source) : ControllerBase
{
    /// <summary>Capture one verified Posted movement set in a SQL Snapshot and return its first page.</summary>
    /// <remarks>Requires company-wide AP.STATEMENT.VIEW. The inclusive range is 1–366 days.
    /// The returned manifest is bound to the current actor and grant and expires after ten minutes.</remarks>
    [HttpPost]
    [RequirePermission(FiSupplierStatementOwner.ViewPermission)]
    [ProducesResponseType<FinanceSupplierStatementPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FinanceSupplierStatementPage> Capture([FromBody] CaptureSupplierStatementRequest request,
        CancellationToken token) => source.CaptureAsync(request.SupplierId, request.From, request.Through, token);

    /// <summary>Read a page from the immutable saved set after rechecking the current FI grant and supplier.</summary>
    [HttpGet("{manifestId:long}")]
    [RequirePermission(FiSupplierStatementOwner.ViewPermission)]
    [ProducesResponseType<FinanceSupplierStatementPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FinanceSupplierStatementPage> Read(long manifestId, [FromQuery] long supplierId,
        [FromQuery] DateOnly from, [FromQuery] DateOnly through,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken token = default) =>
        source.ReadAsync(manifestId, supplierId, from, through, page, pageSize, token);
}

public sealed record CaptureSupplierStatementRequest(long SupplierId, DateOnly From, DateOnly Through);
