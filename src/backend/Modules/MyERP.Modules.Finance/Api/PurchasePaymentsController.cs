using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Paging;

namespace MyERP.Modules.Finance.Api;

/// <summary>Purchase payment Draft commands plus submit/withdraw of the <c>AP.PAYMENT</c> workflow; the final SYS
/// approval posts it in the same transaction (WU-FI-006b1). AP allocation is the separate write-off workflow.</summary>
[ApiController]
[Route("api/v1/ap/purchase-payments")]
[Produces("application/json")]
[Tags("FI - Purchase payments")]
public sealed class PurchasePaymentsController(PurchasePaymentQueryService queries, PurchasePaymentDraftService drafts,
    PurchasePaymentSubmissionService workflow) : ControllerBase
{
    /// <summary>List current-company purchase payments (deleted ones excluded) with stable pagination.</summary>
    /// <remarks>Filters: status (Draft/Pending/Rejected/Approved/Posted), supplierId, bankAccountId, from/to (inclusive
    /// business dates), unappliedOnly (Posted with committed unapplied amount above zero), keyword (≤ 50; document number
    /// or bank reference). Sort: one of businessDate (default descending), documentNo, amount. <c>unappliedAmount</c> and
    /// <c>journalId</c> are null until Posted. 400 lists every invalid filter.</remarks>
    [HttpGet]
    [RequirePermission(PurchasePaymentDraftService.ViewPermission)]
    [ProducesResponseType<PagedResult<PurchasePaymentSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PagedResult<PurchasePaymentSummary>> List([FromQuery] PurchasePaymentQuery request,
        CancellationToken token) => queries.ListPaymentsAsync(request, token);

    /// <summary>Read a current-company payment; deleted and other-company IDs return 404.</summary>
    /// <remarks><c>unappliedAmount</c> (committed amount not yet written off) and <c>journalId</c> (payment posting
    /// journal) come from the same posting source as the list and are null until Posted.</remarks>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchasePaymentDraftService.ViewPermission)]
    [ProducesResponseType<PurchasePaymentDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchasePaymentDraftDetail> Get(long id, CancellationToken token) => drafts.GetAsync(id, token);

    /// <summary>Create a Draft in the company base currency, without GL or AP balance changes.</summary>
    [HttpPost]
    [RequirePermission(PurchasePaymentDraftService.CreatePermission)]
    [ProducesResponseType<PurchasePaymentDraftDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PurchasePaymentDraftDetail>> Create(PurchasePaymentDraftInput request,
        CancellationToken token)
    {
        var saved = await drafts.CreateAsync(request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    /// <summary>Replace a current-version Draft or Rejected payment; Rejected returns to Draft.</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(PurchasePaymentDraftService.EditPermission)]
    [ProducesResponseType<PurchasePaymentDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchasePaymentDraftDetail> Replace(long id, PurchasePaymentDraftUpdateRequest request,
        CancellationToken token) => drafts.ReplaceAsync(id, request.Version,
            new(request.SupplierId, request.BankAccountId, request.BankReference, request.BusinessDate,
                request.Amount, request.Remark), token);

    /// <summary>Soft delete a current-version Draft or Rejected payment, retaining its document number.</summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(PurchasePaymentDraftService.DeletePermission)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(long id, [FromQuery] int version, CancellationToken token)
    {
        await drafts.DeleteAsync(id, version, token);
        return NoContent();
    }

    /// <summary>Submit a current-version Draft or Rejected payment to SYS. Returns Pending, or Posted with the posting
    /// result (journal, unapplied amount) when SYS approves at once (no applicable step). Supplier, fund account and
    /// base currency are re-validated (404/422) before SYS is called; on an immediate approval every posting rejection
    /// keeps its FI.PURCHASE_PAYMENT_POSTING.* code (404/409/422) and nothing is saved. Posting creates an unapplied
    /// payment only; open AP changes when a payment write-off is approved.</summary>
    [HttpPost("{id:long}/submit")]
    [RequirePermission(PurchasePaymentDraftService.SubmitPermission)]
    [ProducesResponseType<PurchasePaymentWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchasePaymentWorkflowResult> Submit(long id, PurchasePaymentVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.SubmitAsync(id, request.Version, token);
    }

    /// <summary>Withdraw a current-version Pending payment: SYS cancels the round and the payment returns to Draft.
    /// Any other status is 422 FI.PURCHASE_PAYMENT.INVALID_STATUS.</summary>
    [HttpPost("{id:long}/withdraw")]
    [RequirePermission(PurchasePaymentDraftService.SubmitPermission)]
    [ProducesResponseType<PurchasePaymentWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchasePaymentWorkflowResult> Withdraw(long id, PurchasePaymentVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.WithdrawAsync(id, request.Version, token);
    }
}

/// <summary>The purchase payment version last read by the client.</summary>
public sealed record PurchasePaymentVersionRequest(int Version);

public sealed record PurchasePaymentDraftUpdateRequest(int Version, long SupplierId, long BankAccountId,
    string? BankReference, DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Amount, string? Remark);
