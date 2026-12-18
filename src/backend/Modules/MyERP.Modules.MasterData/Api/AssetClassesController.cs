using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Domain;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Paging;

namespace MyERP.Modules.MasterData.Api;

public sealed record AssetClassResponse(long Id, string Code, string Name, bool IsActive, int Version);
public sealed record CreateAssetClassRequest(string Code, string Name);
public sealed record UpdateAssetClassRequest(string Name, bool IsActive, int Version);

/// <summary>Company-scoped fixed asset classes used by FI asset cards.</summary>
[ApiController]
[Route("api/v1/md/asset-classes")]
[Produces("application/json")]
[Tags("MD - Asset Classes")]
public sealed class AssetClassesController(AssetClassService classes) : ControllerBase
{
    /// <summary>List live classes in the authorised company, including inactive classes.</summary>
    [HttpGet]
    [RequirePermission(MasterDataPermissions.AssetClassView)]
    [ProducesResponseType<PagedResult<AssetClassResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<AssetClassResponse>> List([FromQuery] PagedRequest request, CancellationToken token)
    {
        var page = await classes.ListAsync(request, token);
        return new PagedResult<AssetClassResponse>([.. page.Items.Select(Map)], page.Page, page.PageSize, page.TotalCount);
    }

    /// <summary>Create a class with a permanent company-scoped code.</summary>
    [HttpPost]
    [RequirePermission(MasterDataPermissions.AssetClassCreate)]
    [ProducesResponseType<AssetClassResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssetClassResponse>> Create(CreateAssetClassRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return StatusCode(StatusCodes.Status201Created, Map(await classes.CreateAsync(request.Code, request.Name, token)));
    }

    /// <summary>Change the name or active state with an expected version; the code is immutable.</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(MasterDataPermissions.AssetClassEdit)]
    [ProducesResponseType<AssetClassResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<AssetClassResponse> Update(long id, UpdateAssetClassRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Map(await classes.UpdateAsync(id, request.Name, request.IsActive, request.Version, token));
    }

    private static AssetClassResponse Map(AssetClass entity) =>
        new(entity.Id, entity.Code, entity.Name, entity.IsActive, entity.Version);
}
