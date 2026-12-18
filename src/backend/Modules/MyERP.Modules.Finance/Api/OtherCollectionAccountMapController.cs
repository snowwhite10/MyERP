using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// Current-company other collection income account map (WU-FI-007b2b, REQ_F4116.2.7, BR-FI-052): one row per MD income
/// category, naming the MD revenue account an other collection of that category credits. Rows are never deleted, so the
/// resource has only list and per-category create-or-update. The row version is the GL <c>FI/OtherCollection</c> mapping
/// version; changing it does not alter already Posted other collections.
/// </summary>
[ApiController]
[Route("api/v1/gl/other-collection-account-map")]
[Produces("application/json")]
[Tags("FI - GL other collection account map")]
public sealed class OtherCollectionAccountMapController(OtherCollectionAccountMapService maps) : ControllerBase
{
    /// <summary>
    /// List every income category of the current company (inactive included, expense excluded, by code) with its mapped
    /// account and current MD label; an unconfigured category is configured=false, version 0, incomeAccount null.
    /// <c>incomeAccount.isUsable</c> false means posting would be rejected (account inactive, not a leaf or not Revenue).
    /// </summary>
    [HttpGet]
    [RequirePermission(OtherCollectionAccountMapService.ViewPermission)]
    [ProducesResponseType<OtherCollectionAccountMapList>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<OtherCollectionAccountMapList> List(CancellationToken token) => maps.ListAsync(token);

    /// <summary>
    /// Create (version 0) or update (saved version) one category's income account by MD account code. The same account
    /// returns changed=false without a new version. 400 names each invalid field; 404
    /// FI.OTHER_COLLECTION_MAP.CATEGORY_NOT_FOUND for an unknown, deleted or other-company category; 422
    /// FI.OTHER_COLLECTION_MAP.CATEGORY_INVALID for an expense category; 422 FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID with
    /// <c>reason</c> MD.ACCOUNT.NOT_FOUND／INACTIVE／NOT_POSTABLE or FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT (AR control,
    /// unapplied collection clearing, bank or any non Revenue account) and <c>field</c> incomeAccountCode; 409
    /// FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT for a stale version.
    /// </summary>
    [HttpPut("{incomeCategoryId:long}")]
    [RequirePermission(OtherCollectionAccountMapService.EditPermission)]
    [ProducesResponseType<OtherCollectionAccountMapWriteResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<OtherCollectionAccountMapWriteResult> Save(long incomeCategoryId, OtherCollectionAccountMapInput request,
        CancellationToken token) => maps.SaveAsync(incomeCategoryId, request, token);
}
