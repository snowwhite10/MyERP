using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Paging;

namespace MyERP.Modules.Finance.Api;

/// <summary>Committed purchase invoice payable sources, scoped to the current company (WU-FI-003c1, ADR-239).</summary>
[ApiController]
[Route("api/v1/ap/purchase-sources")]
[Produces("application/json")]
[Tags("FI - Purchase payable sources")]
public sealed class PurchaseSourcesController(PurchaseSourceReadService reads) : ControllerBase
{
    /// <summary>List committed sources, optionally filtered by supplier, PUR invoice ID, inclusive business dates
    /// and open payable; sort by one of <c>businessDate</c> (default descending) or <c>id</c>.</summary>
    [HttpGet]
    [RequirePermission(PurchaseSourceReadService.ViewPermission)]
    [ProducesResponseType<PagedResult<PurchaseSourceSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PurchaseSourceSummary>> List([FromQuery] PurchaseSourceQuery query,
        CancellationToken token) => reads.ListAsync(query, token);

    /// <summary>Read saved amount components, exchange rate, GL journal ID and the posted payable (original and
    /// open). Absent or other-company IDs return 404 <c>FI.PURCHASE_SOURCE.NOT_FOUND</c>.</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchaseSourceReadService.ViewPermission)]
    [ProducesResponseType<PurchaseSourceDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchaseSourceDetail> Get(long id, CancellationToken token) => reads.GetAsync(id, token);

    /// <summary>Resolve a committed PUR invoice payable by its stable source key after a timeout or replay;
    /// an uncommitted key returns 404.</summary>
    [HttpGet("by-key/{sourceType}/{sourceId:long}")]
    [RequirePermission(PurchaseSourceReadService.ViewPermission)]
    [ProducesResponseType<PurchaseSourceDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchaseSourceDetail> GetByKey(PurchaseSourceType sourceType, long sourceId,
        CancellationToken token) => reads.GetByKeyAsync(sourceType, sourceId, token);
}
