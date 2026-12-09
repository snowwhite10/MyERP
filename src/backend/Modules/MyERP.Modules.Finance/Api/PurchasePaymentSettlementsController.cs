using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Paging;

namespace MyERP.Modules.Finance.Api;

/// <summary>Purchase payment write-off Draft commands (WU-FI-006a3) plus submit/withdraw of the <c>AP.SETTLEMENT</c>
/// workflow; the final SYS approval posts it in the same transaction (WU-FI-006b2).</summary>
[ApiController]
[Route("api/v1/ap/payment-settlements")]
[Produces("application/json")]
[Tags("FI - Purchase payment write-offs")]
public sealed class PurchasePaymentSettlementsController(PurchasePaymentQueryService queries,
    PurchasePaymentSettlementDraftService drafts,
    PurchasePaymentSettlementSubmissionService workflow) : ControllerBase
{
    /// <summary>List current-company payment write-offs (deleted ones excluded) with stable pagination.</summary>
    /// <remarks>Filters: status (Draft/Pending/Rejected/Approved/Posted), supplierId, paymentId, from/to (inclusive
    /// business dates), keyword (≤ 50; write-off or payment document number). Sort: one of businessDate (default
    /// descending), documentNo, totalAmount. <c>journalId</c> is null until Posted. 400 lists every invalid filter.</remarks>
    [HttpGet]
    [RequirePermission(PurchasePaymentSettlementDraftService.ViewPermission)]
    [ProducesResponseType<PagedResult<PurchasePaymentSettlementSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PagedResult<PurchasePaymentSettlementSummary>> List([FromQuery] PurchasePaymentSettlementQuery request,
        CancellationToken token) => queries.ListSettlementsAsync(request, token);

    /// <summary>Read a current-company write-off with lines; deleted and other-company IDs return 404.</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchasePaymentSettlementDraftService.ViewPermission)]
    [ProducesResponseType<PurchasePaymentSettlementDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchasePaymentSettlementDraftDetail> Get(long id, CancellationToken token) =>
        drafts.GetAsync(id, token);

    /// <summary>
    /// Create a Draft against one Posted payment and 1–1000 Posted payables of the same supplier; no GL, payment or AP
    /// balance changes. Invalid lines return 422 with <c>lineErrors</c>.
    /// </summary>
    [HttpPost]
    [RequirePermission(PurchasePaymentSettlementDraftService.CreatePermission)]
    [ProducesResponseType<PurchasePaymentSettlementDraftDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PurchasePaymentSettlementDraftDetail>> Create(
        PurchasePaymentSettlementDraftInput request, CancellationToken token)
    {
        var saved = await drafts.CreateAsync(request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    /// <summary>Replace a current-version Draft or Rejected write-off and all its lines; Rejected returns to Draft.</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(PurchasePaymentSettlementDraftService.EditPermission)]
    [ProducesResponseType<PurchasePaymentSettlementDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchasePaymentSettlementDraftDetail> Replace(long id, PurchasePaymentSettlementUpdateRequest request,
        CancellationToken token) => drafts.ReplaceAsync(id, request.Version,
            new(request.PaymentId, request.BusinessDate, request.Lines, request.Remark), token);

    /// <summary>Soft delete a current-version Draft or Rejected write-off, retaining its number and lines.</summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(PurchasePaymentSettlementDraftService.DeletePermission)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(long id, [FromQuery] int version, CancellationToken token)
    {
        await drafts.DeleteAsync(id, version, token);
        return NoContent();
    }

    /// <summary>
    /// Submit a current-version Draft or Rejected write-off to SYS. The Draft checks are re-run first (payment, unapplied
    /// amount, every line; 422 with <c>lineErrors</c>) before SYS is called. Returns Pending, or Posted with the posting
    /// result (journal, payment unapplied amount, allocations with each payable's open amount) when SYS approves at once;
    /// on an immediate approval every posting rejection keeps its FI.PAYMENT_WRITEOFF_POSTING.* code and nothing is saved.
    /// </summary>
    [HttpPost("{id:long}/submit")]
    [RequirePermission(PurchasePaymentSettlementDraftService.SubmitPermission)]
    [ProducesResponseType<PurchasePaymentSettlementWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchasePaymentSettlementWorkflowResult> Submit(long id, PurchasePaymentSettlementVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.SubmitAsync(id, request.Version, token);
    }

    /// <summary>Withdraw a current-version Pending write-off: SYS cancels the round and the write-off returns to Draft.
    /// Any other status is 422 FI.PAYMENT_SETTLEMENT.INVALID_STATUS.</summary>
    [HttpPost("{id:long}/withdraw")]
    [RequirePermission(PurchasePaymentSettlementDraftService.SubmitPermission)]
    [ProducesResponseType<PurchasePaymentSettlementWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchasePaymentSettlementWorkflowResult> Withdraw(long id,
        PurchasePaymentSettlementVersionRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.WithdrawAsync(id, request.Version, token);
    }
}

/// <summary>The write-off version last read by the client.</summary>
public sealed record PurchasePaymentSettlementVersionRequest(int Version);

public sealed record PurchasePaymentSettlementUpdateRequest(int Version, long PaymentId, DateOnly BusinessDate,
    IReadOnlyList<PurchasePaymentSettlementLineInput>? Lines, string? Remark);
