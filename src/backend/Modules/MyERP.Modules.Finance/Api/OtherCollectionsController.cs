using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Paging;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// Other collections (REQ_F4116.2.1–2.6, WU-FI-007b2a; BR-FI-051–058): non-AR earned income received into a company
/// fund account. The document has no customer, invoice or receivable target and never creates an AR receivable,
/// allocation, unapplied cash or credit exposure. It is saved as Draft in the company base currency without GL effect;
/// submit enters the SYS <c>AR.OTHER_COLLECTION</c> workflow and the final SYS approval posts it in the same
/// transaction (debit the fund account's ledger, credit the mapped income account, one cash-book debit line). Approve
/// and reject are SYS routes (<c>/api/v1/sys/approvals/{id}/approve|reject</c>); there is no public posting route.
/// Company, currency, number, status, actor, journal and income account are server-derived.
/// </summary>
[ApiController]
[Route("api/v1/ar/other-collections")]
[Produces("application/json")]
[Tags("FI - Other collections")]
public sealed class OtherCollectionsController(OtherCollectionQueryService queries,
    OtherCollectionDocumentService documents, OtherCollectionSubmissionService workflow) : ControllerBase
{
    /// <summary>List current-company other collections (deleted ones excluded) with stable pagination.</summary>
    /// <remarks>Filters: status (Draft/Pending/Rejected/Approved/Posted), incomeCategoryId, bankAccountId, from/to
    /// (inclusive business dates), keyword (≤ 50; document number, deposit reference or payer). Sort: one of
    /// businessDate (default descending), documentNo, amount. <c>journalId</c> is null until Posted. 400 lists every
    /// invalid filter.</remarks>
    [HttpGet]
    [RequirePermission(OtherCollectionDocumentService.ViewPermission)]
    [ProducesResponseType<PagedResult<OtherCollectionSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PagedResult<OtherCollectionSummary>> List([FromQuery] OtherCollectionQuery request,
        CancellationToken token) => queries.ListAsync(request, token);

    /// <summary>Read one other collection; a deleted or other-company id is 404 FI.OTHER_COLLECTION.NOT_FOUND. A Posted
    /// collection includes the committed GL journal id.</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(OtherCollectionDocumentService.ViewPermission)]
    [ProducesResponseType<OtherCollectionDocumentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<OtherCollectionDocumentDetail> Get(long id, CancellationToken token) =>
        documents.GetAsync(id, token);

    /// <summary>Save a Draft other collection. 400 lists every invalid field; 409
    /// FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE when the fund account already has the deposit reference (live Draft
    /// or Posted source, case-insensitive); 422 for a missing/inactive/expense category, a missing/inactive fund
    /// account, a fund account not in the base currency, a missing base currency, or a missing SYS number rule
    /// (SYS.NUMBER_RULE.NOT_CONFIGURED).</summary>
    [HttpPost]
    [RequirePermission(OtherCollectionDocumentService.CreatePermission)]
    [ProducesResponseType<OtherCollectionDocumentDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<OtherCollectionDocumentDetail>> Create(OtherCollectionDocumentInput request,
        CancellationToken token)
    {
        var saved = await documents.CreateAsync(request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    /// <summary>Replace a current-version Draft or Rejected other collection; a Rejected one returns to Draft. Stale
    /// version is 409 COMMON.CONCURRENCY.CONFLICT; Pending/Approved/Posted is 422 FI.OTHER_COLLECTION.INVALID_STATUS.
    /// Same 400/409/422 field and reference rules as create.</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(OtherCollectionDocumentService.EditPermission)]
    [ProducesResponseType<OtherCollectionDocumentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<OtherCollectionDocumentDetail> Update(long id, OtherCollectionUpdateRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return documents.ReplaceAsync(id, request.Version, new(request.PayerDescription, request.IncomeCategoryId,
            request.BankAccountId, request.BankReference, request.BusinessDate, request.Amount, request.Remark), token);
    }

    /// <summary>Soft delete a current-version Draft or Rejected other collection; the number stays used and the
    /// deposit reference is released. Same 404/409/422 rules as update.</summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(OtherCollectionDocumentService.DeletePermission)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Delete(long id, [FromQuery] int version, CancellationToken token)
    {
        await documents.DeleteAsync(id, version, token);
        return NoContent();
    }

    /// <summary>Submit a current-version Draft or Rejected other collection to SYS. Returns Pending, or Posted with the
    /// posting result when SYS approves at once (no applicable step). MD category / fund account / base currency are
    /// re-validated (422) before SYS is called; on an immediate approval every posting rejection keeps its
    /// FI.OTHER_COLLECTION_POSTING.* code (404/409/422) and nothing is saved.</summary>
    [HttpPost("{id:long}/submit")]
    [RequirePermission(OtherCollectionDocumentService.SubmitPermission)]
    [ProducesResponseType<OtherCollectionWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<OtherCollectionWorkflowResult> Submit(long id, OtherCollectionVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.SubmitAsync(id, request.Version, token);
    }

    /// <summary>Withdraw a current-version Pending other collection: SYS cancels the round and the collection returns
    /// to Draft. Any other status is 422 FI.OTHER_COLLECTION.INVALID_STATUS.</summary>
    [HttpPost("{id:long}/withdraw")]
    [RequirePermission(OtherCollectionDocumentService.SubmitPermission)]
    [ProducesResponseType<OtherCollectionWorkflowResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<OtherCollectionWorkflowResult> Withdraw(long id, OtherCollectionVersionRequest request,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        return workflow.WithdrawAsync(id, request.Version, token);
    }
}

/// <summary>Replacement other collection fields plus the version last read by the client.</summary>
public sealed record OtherCollectionUpdateRequest(int Version, string? PayerDescription, long IncomeCategoryId,
    long BankAccountId, string? BankReference, DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)] decimal Amount,
    string? Remark);

public sealed record OtherCollectionVersionRequest(int Version);
