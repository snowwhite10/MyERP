using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>Purchase payment Draft commands. Approval and AP allocation are separate workflows.</summary>
[ApiController]
[Route("api/v1/ap/purchase-payments")]
[Produces("application/json")]
[Tags("FI - Purchase payments")]
public sealed class PurchasePaymentsController(PurchasePaymentDraftService drafts) : ControllerBase
{
    /// <summary>Read a current-company payment; deleted and other-company IDs return 404.</summary>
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
}

public sealed record PurchasePaymentDraftUpdateRequest(int Version, long SupplierId, long BankAccountId,
    string? BankReference, DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Amount, string? Remark);
