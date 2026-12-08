using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>Current-company acquisition account mapping, maintained by asset class.</summary>
[ApiController]
[Route("api/v1/fa/asset-account-maps")]
[Produces("application/json")]
[Tags("FI - Fixed asset account map")]
public sealed class FixedAssetAccountMapController(FixedAssetAccountMapService maps) : ControllerBase
{
    /// <summary>Read the mapping for a visible MD asset class; an unconfigured class has version zero.</summary>
    [HttpGet("{assetClassId:long}")]
    [RequirePermission(FixedAssetAccountMapService.ViewPermission)]
    [ProducesResponseType<FixedAssetAccountMapDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<FixedAssetAccountMapDetail> Get(long assetClassId, CancellationToken token) =>
        maps.GetAsync(assetClassId, token);

    /// <summary>Save active postable MD Asset and Liability account IDs with optimistic version checking.</summary>
    [HttpPut("{assetClassId:long}")]
    [RequirePermission(FixedAssetAccountMapService.EditPermission)]
    [ProducesResponseType<FixedAssetAccountMapDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FixedAssetAccountMapDetail> Save(long assetClassId, FixedAssetAccountMapInput request,
        CancellationToken token) => maps.SaveAsync(assetClassId, request, token);
}
