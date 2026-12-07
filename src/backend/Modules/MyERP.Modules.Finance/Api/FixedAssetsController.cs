using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>Fixed asset acquisition Draft. Capitalisation is performed only by SYS final approval.</summary>
[ApiController]
[Route("api/v1/fa/assets")]
[Produces("application/json")]
[Tags("FI - Fixed assets")]
public sealed class FixedAssetsController(FixedAssetDraftService drafts) : ControllerBase
{
    /// <summary>Read a current-company acquisition card.</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(FixedAssetDraftService.ViewPermission)]
    [ProducesResponseType<FixedAssetDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<FixedAssetDraftDetail> Get(long id, CancellationToken token) => drafts.GetAsync(id, token);

    /// <summary>Create a Draft without GL effect; errors identify every invalid field.</summary>
    [HttpPost]
    [RequirePermission(FixedAssetDraftService.CreatePermission)]
    [ProducesResponseType<FixedAssetDraftDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<FixedAssetDraftDetail>> Create(FixedAssetDraftRequest request, CancellationToken token)
    {
        var saved = await drafts.CreateAsync(request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    /// <summary>Replace a current-version Draft or Rejected card; its code stays reserved.</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(FixedAssetDraftService.EditPermission)]
    [ProducesResponseType<FixedAssetDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FixedAssetDraftDetail> Replace(long id, FixedAssetDraftReplaceRequest request, CancellationToken token) =>
        drafts.ReplaceAsync(id, request.Version, request.Draft, token);
}

public sealed record FixedAssetDraftReplaceRequest(int Version, FixedAssetDraftRequest Draft);
