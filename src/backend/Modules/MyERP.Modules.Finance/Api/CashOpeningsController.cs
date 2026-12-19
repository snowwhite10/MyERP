using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// FI-owned opening claims (REQ_F4116.12.1–2). Draft and Rejected claims do not certify a
/// balance. Submission and final SYS approval are delivered together with atomic GL posting.
/// </summary>
[ApiController]
[Route("api/v1/cm/cash-openings")]
[Produces("application/json")]
[Tags("FI - Cash openings")]
public sealed class CashOpeningsController(FiCashOpeningDraftService drafts) : ControllerBase
{
    /// <summary>Read one current-company opening claim by its MD fund-account ID.</summary>
    /// <remarks>Returns 404 when the account is missing, belongs to another company, or has no
    /// claim. A Draft, Pending or Rejected result is not a certified balance.</remarks>
    [HttpGet("{fundAccountId:long}")]
    [RequirePermission(FiCashOpeningDraftService.ViewPermission)]
    [ProducesResponseType<FiCashOpeningDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<FiCashOpeningDetail> Get(long fundAccountId, CancellationToken token) =>
        drafts.GetAsync(fundAccountId, token);

    /// <summary>Create the one permanent Draft claim for a current-company fund account.</summary>
    /// <remarks>400 validates date/amount; 404 hides foreign-company or missing MD accounts;
    /// 409 means the permanent claim already exists; 422 means inactive/unmapped/non-base-currency
    /// account, missing company base currency, or historical posted cash lines. No GL is posted.</remarks>
    [HttpPost]
    [RequirePermission(FiCashOpeningDraftService.CreatePermission)]
    [ProducesResponseType<FiCashOpeningDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<FiCashOpeningDetail>> Create(FiCashOpeningInput request,
        CancellationToken token)
    {
        var saved = await drafts.CreateAsync(request, token);
        return CreatedAtAction(nameof(Get), new { fundAccountId = saved.FundAccountId }, saved);
    }

    /// <summary>Replace a current-version Draft or Rejected claim; Rejected returns to Draft.</summary>
    /// <remarks>409 is a stale version. Pending and Posted are immutable (422). MD and historical
    /// cash-line checks are repeated. The account identity cannot change.</remarks>
    [HttpPut("{fundAccountId:long}")]
    [RequirePermission(FiCashOpeningDraftService.EditPermission)]
    [ProducesResponseType<FiCashOpeningDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<FiCashOpeningDetail> Update(long fundAccountId, FiCashOpeningUpdate request,
        CancellationToken token) => drafts.UpdateAsync(fundAccountId, request, token);
}
