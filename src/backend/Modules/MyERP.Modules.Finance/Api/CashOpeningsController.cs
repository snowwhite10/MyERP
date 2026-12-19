using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Approvals;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// FI-owned opening claims (REQ_F4116.12.1–2). Draft and Rejected claims do not certify a
/// balance. Submission and final SYS approval post GL and the cash-book line atomically (ADR-283).
/// </summary>
[ApiController]
[Route("api/v1/cm/cash-openings")]
[Produces("application/json")]
[Tags("FI - Cash openings")]
public sealed class CashOpeningsController(FiCashOpeningDraftService drafts, FiCashOpeningSubmissionService workflow,
    IApprovalHistoryReader history)
    : ControllerBase
{
    /// <summary>Read one current-company opening claim by its MD fund-account ID.</summary>
    /// <remarks>Returns 404 when the account is missing, belongs to another company, or has no
    /// claim. A Draft, Pending or Rejected result is not a certified balance. Includes every SYS
    /// approval round of the claim, newest first.</remarks>
    [HttpGet("{fundAccountId:long}")]
    [RequirePermission(FiCashOpeningDraftService.ViewPermission)]
    [ProducesResponseType<FiCashOpeningDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<FiCashOpeningDetail> Get(long fundAccountId, CancellationToken token)
    {
        var detail = await drafts.GetAsync(fundAccountId, token);
        return detail with { ApprovalHistory = await history.GetHistoryAsync(
            FiCashOpeningSubmissionService.DocumentType, detail.Id, token) };
    }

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

    /// <summary>Submit a current-version Draft or Rejected opening to SYS approval.</summary>
    /// <remarks>Returns Pending, or Posted when SYS approves at once (no applicable step): a nonzero opening then
    /// posts its balanced GL journal and cash-book line in the same transaction; zero posts nothing. MD account, base
    /// currency, equity offset account and cash history are re-checked first (422); stale version 409; any posting
    /// rejection keeps its GL/FI code and nothing is saved.</remarks>
    [HttpPost("{fundAccountId:long}/submit")]
    [RequirePermission(FiCashOpeningSubmissionService.SubmitPermission)]
    [ProducesResponseType<FiCashOpeningWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FiCashOpeningWorkflowResult> Submit(long fundAccountId, FiCashOpeningVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.SubmitAsync(fundAccountId, request.Version, token);
    }

    /// <summary>Withdraw a current-version Pending opening: SYS cancels the round and the opening returns to Draft.</summary>
    /// <remarks>Any other status is 422 FI.CASH_OPENING.INVALID_STATUS; stale version 409.</remarks>
    [HttpPost("{fundAccountId:long}/withdraw")]
    [RequirePermission(FiCashOpeningSubmissionService.SubmitPermission)]
    [ProducesResponseType<FiCashOpeningWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<FiCashOpeningWorkflowResult> Withdraw(long fundAccountId, FiCashOpeningVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.WithdrawAsync(fundAccountId, request.Version, token);
    }
}
