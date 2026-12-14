using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>FI purchase credit Draft entry. Approval and posting are separate work.</summary>
[ApiController]
[Route("api/v1/ap/purchase-credits")]
[Produces("application/json")]
[Tags("FI - Purchase credits")]
public sealed class PurchaseCreditsController(PurchaseCreditDraftService drafts,
    PurchaseCreditSubmissionService workflow) : ControllerBase
{
    /// <summary>Read a current-company purchase credit and its saved allocation lines.</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchaseCreditDraftService.ViewPermission)]
    [ProducesResponseType<PurchaseCreditDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchaseCreditDraftDetail> Get(long id, CancellationToken token) => drafts.GetAsync(id, token);

    /// <summary>Create a Draft in company base currency; GL and AP balances stay unchanged.</summary>
    [HttpPost]
    [RequirePermission(PurchaseCreditDraftService.CreatePermission)]
    [ProducesResponseType<PurchaseCreditDraftDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PurchaseCreditDraftDetail>> Create(PurchaseCreditDraftInput request,
        CancellationToken token)
    {
        var saved = await drafts.CreateAsync(request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    /// <summary>Replace all allocation lines of a current-version Draft or Rejected credit.</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(PurchaseCreditDraftService.EditPermission)]
    [ProducesResponseType<PurchaseCreditDraftDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseCreditDraftDetail> Replace(long id, PurchaseCreditDraftUpdateRequest request,
        CancellationToken token) => drafts.ReplaceAsync(id, request.Version,
            new(request.SupplierId, request.BusinessDate, request.TotalAmount, request.Lines, request.Remark), token);

    /// <summary>Soft delete a current-version Draft or Rejected credit and reserve its document number.</summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(PurchaseCreditDraftService.DeletePermission)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(long id, [FromQuery] int version, CancellationToken token)
    {
        await drafts.DeleteAsync(id, version, token);
        return NoContent();
    }

    /// <summary>Submit a Draft or Rejected credit. A zero-step approval posts GL and AP in this transaction.</summary>
    [HttpPost("{id:long}/submit")]
    [RequirePermission(PurchaseCreditDraftService.SubmitPermission)]
    [ProducesResponseType<PurchaseCreditWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseCreditWorkflowResult> Submit(long id, PurchaseCreditVersionRequest request,
        CancellationToken token) => workflow.SubmitAsync(id, request.Version, token);

    /// <summary>Cancel a Pending round and return the credit to Draft without ledger effects.</summary>
    [HttpPost("{id:long}/withdraw")]
    [RequirePermission(PurchaseCreditDraftService.SubmitPermission)]
    [ProducesResponseType<PurchaseCreditWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseCreditWorkflowResult> Withdraw(long id, PurchaseCreditVersionRequest request,
        CancellationToken token) => workflow.WithdrawAsync(id, request.Version, token);
}

public sealed record PurchaseCreditVersionRequest(int Version);

public sealed record PurchaseCreditDraftUpdateRequest(int Version, long SupplierId, DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal TotalAmount, IReadOnlyList<PurchaseCreditAllocation> Lines, string? Remark);
