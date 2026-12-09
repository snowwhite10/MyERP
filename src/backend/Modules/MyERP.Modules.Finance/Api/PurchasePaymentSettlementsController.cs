using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>Purchase payment write-off Draft commands (WU-FI-006a3). Approval and posting are separate workflows.</summary>
[ApiController]
[Route("api/v1/ap/payment-settlements")]
[Produces("application/json")]
[Tags("FI - Purchase payment write-offs")]
public sealed class PurchasePaymentSettlementsController(PurchasePaymentSettlementDraftService drafts) : ControllerBase
{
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
}

public sealed record PurchasePaymentSettlementUpdateRequest(int Version, long PaymentId, DateOnly BusinessDate,
    IReadOnlyList<PurchasePaymentSettlementLineInput>? Lines, string? Remark);
