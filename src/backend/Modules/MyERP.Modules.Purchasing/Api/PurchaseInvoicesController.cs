using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Application;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;
using MyERP.Shared.Paging;

namespace MyERP.Modules.Purchasing.Api;

/// <summary>Purchase invoice drafts backed by locked PUR order and receipt sources.</summary>
[ApiController]
[Route("api/v1/pur/invoices")]
[Produces("application/json")]
[Tags("PUR - Invoices")]
public sealed class PurchaseInvoicesController(PurchaseInvoiceDraftMutationService drafts,
    PurchaseInvoiceMatchService matches, PurchaseInvoiceResolveService resolutions,
    PurchaseInvoiceQueryService queries, PurchaseInvoicePostService posts,
    PurchaseInvoiceOptionService options) : ControllerBase
{
    /// <summary>
    /// Approved, non-deleted purchase orders of the current company with at least one Posted receipt line that can
    /// still be invoiced (received − returned − pending returns − invoiced − matched &gt; 0), newest business date
    /// first. Keyword matches the order number.
    /// </summary>
    /// <remarks>Requires a company-wide PUR.INVOICE.CREATE or EDIT grant (no ORDER/RECEIPT/MD view permission);
    /// narrower grants return 403. Supplier code/name come from saved MD references (inactive suppliers still shown);
    /// <c>sort</c> is not accepted.</remarks>
    [HttpGet("order-options")]
    [RequireAnyPermission(PurchasingPermissions.InvoiceCreate, PurchasingPermissions.InvoiceEdit)]
    [ProducesResponseType<PagedResult<PurchaseInvoiceOrderOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PurchaseInvoiceOrderOption>> OrderOptions([FromQuery] PagedRequest request,
        CancellationToken token) => options.OrdersAsync(request, token);

    /// <summary>
    /// Every Posted receipt line of one approved order with receipt number/date, order line number, item code/name,
    /// the saved order unit price and tax rate, received／returned／pending／invoiced／matched quantity and the
    /// invoiceable quantity (max 1000 lines).
    /// </summary>
    /// <remarks>Requires a company-wide PUR.INVOICE.CREATE or EDIT grant. Lines with nothing left to invoice are
    /// included so a revision form can show saved lines. Values are advisory: saving and MATCH recheck them under the
    /// supplier lock. Unknown, other-company, deleted or non-Approved orders return 422
    /// <c>PUR.INVOICE.INVALID_SOURCE_IDENTITY</c>.</remarks>
    [HttpGet("order-options/{purchaseOrderId:long}/lines")]
    [RequireAnyPermission(PurchasingPermissions.InvoiceCreate, PurchasingPermissions.InvoiceEdit)]
    [ProducesResponseType<PurchaseInvoiceOrderLines>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseInvoiceOrderLines> OrderLines(long purchaseOrderId, CancellationToken token) =>
        options.LinesAsync(purchaseOrderId, token);

    /// <summary>Read one saved invoice for the revision form.</summary>
    /// <remarks>Requires a company-wide PUR.INVOICE.EDIT grant (VIEW is not needed). Returns the same body as the
    /// detail read for any status; PUT still accepts only Draft or Rejected invoices. Missing, deleted or
    /// other-company invoices return 404.</remarks>
    [HttpGet("{id:long}/edit")]
    [RequirePermission(PurchasingPermissions.InvoiceEdit)]
    [ProducesResponseType<PurchaseInvoiceDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchaseInvoiceDetail> GetForEdit(long id, CancellationToken token) =>
        queries.GetForEditAsync(id, token);

    /// <summary>List current-company purchase invoices with stable paging.</summary>
    /// <remarks>Requires PUR.INVOICE.VIEW with company data scope. Keyword matches the supplier invoice
    /// number; filters are business date range, status, supplier and purchase order. Sort is one of
    /// businessDate (default descending), supplierInvoiceNumber or totalGross; ID breaks ties.</remarks>
    [HttpGet]
    [RequirePermission(PurchasingPermissions.InvoiceView)]
    [ProducesResponseType<PagedResult<PurchaseInvoiceSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PurchaseInvoiceSummary>> List([FromQuery] PurchaseInvoiceQuery query,
        CancellationToken token) => queries.ListAsync(query, token);

    /// <summary>
    /// Download every saved line of the filtered invoices as UTF-8 CSV (with BOM). Requires PUR.INVOICE.EXPORT
    /// with company data scope; filters and sort match the list, paging is ignored. Headers and status follow
    /// Accept-Language (zh-Hant / zh-Hans / en). More than 10,000 lines returns 422 PUR.INVOICE.EXPORT_LIMIT
    /// before any output. X-Export-Row-Count carries the written line count (0 = header only).
    /// </summary>
    [HttpGet("export")]
    [RequirePermission(PurchasingPermissions.InvoiceExport)]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task Export([FromQuery] PurchaseInvoiceQuery query, CancellationToken token)
    {
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        await queries.ExportAsync(query, language, Response.Body, count =>
        {
            Response.ContentType = "text/csv; charset=utf-8";
            Response.Headers.ContentDisposition = "attachment; filename=\"purchase-invoices.csv\"";
            Response.Headers["X-Export-Row-Count"] = count.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
            Response.Headers.ContentLanguage = language;
            return Task.CompletedTask;
        }, token: token);
    }

    /// <summary>Read one invoice with saved lines, status, version and difference decision history.</summary>
    /// <remarks>Requires PUR.INVOICE.VIEW with company data scope. Missing, deleted or other-company
    /// invoices return 404. Resolutions are ordered by the resolved invoice version and line number.</remarks>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchasingPermissions.InvoiceView)]
    [ProducesResponseType<PurchaseInvoiceDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchaseInvoiceDetail> Get(long id, CancellationToken token) => queries.GetAsync(id, token);

    /// <summary>Create one Draft invoice from an Approved order and Posted receipt lines.</summary>
    /// <remarks>Requires PUR.INVOICE.CREATE with company data scope. The server rechecks every source and
    /// amount under the supplier transaction lock. Duplicate supplier numbers return 409; invalid sources
    /// return 422. A successful response contains the SQL IDENTITY and persisted version.</remarks>
    [HttpPost]
    [RequirePermission(PurchasingPermissions.InvoiceCreate)]
    [ProducesResponseType<PurchaseInvoiceDraftSaved>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PurchaseInvoiceDraftSaved>> Create([FromBody] PurchaseInvoiceDraftInput? input,
        CancellationToken token)
    {
        var result = await drafts.CreateAsync(input, token);
        return Created($"/api/v1/pur/invoices/{result.Id}", result);
    }

    /// <summary>Replace an active Draft using its saved version.</summary>
    /// <remarks>Requires PUR.INVOICE.EDIT with company data scope. Missing or cross-company IDs return 404;
    /// a stale version returns 409. The supplier, order and currency identity cannot change.</remarks>
    [HttpPut("{id:long}")]
    [RequirePermission(PurchasingPermissions.InvoiceEdit)]
    [ProducesResponseType<PurchaseInvoiceDraftSaved>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchaseInvoiceDraftSaved> Edit(long id, [FromQuery] int version,
        [FromBody] PurchaseInvoiceDraftInput? input, CancellationToken token) =>
        drafts.EditAsync(id, version, input, token);

    /// <summary>Match a saved draft with current approved order and posted receipt quantities.</summary>
    /// <remarks>Reserves receipt quantities atomically. Returns 409 for a stale version and 422 for
    /// invalid sources, insufficient quantity, or an ineligible invoice state.</remarks>
    [HttpPost("{id:long}/match")]
    [RequirePermission(PurchasingPermissions.InvoiceMatch)]
    [ProducesResponseType<PurchaseInvoiceMatchSaved>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseInvoiceMatchSaved> Match(long id, [FromQuery] int version,
        CancellationToken token) => matches.MatchAsync(id, version, token);

    /// <summary>Accept or reject each price/tax difference of a disputed invoice.</summary>
    /// <remarks>Requires PUR.INVOICE.RESOLVE with company data scope. Every differing line needs exactly
    /// one Accept/Reject decision with a 1-500 character reason. Accepting all lines returns Matched and
    /// keeps the receipt reservation; any rejection returns Draft and releases it. Returns 409 for a stale
    /// version and 422 for an invalid decision set, invoice state, source, or quantity.</remarks>
    [HttpPost("{id:long}/resolve")]
    [RequirePermission(PurchasingPermissions.InvoiceResolve)]
    [ProducesResponseType<PurchaseInvoiceResolveSaved>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseInvoiceResolveSaved> Resolve(long id, [FromQuery] int version,
        [FromBody] PurchaseInvoiceResolveInput? input, CancellationToken token) =>
        resolutions.ResolveAsync(id, version, input, token);

    /// <summary>Post a Matched invoice to FI accounts payable and the general ledger.</summary>
    /// <remarks>Requires PUR.INVOICE.POST with company data scope. In one transaction the server rechecks the
    /// saved order, receipts, accepted differences and the order exchange-rate snapshot, asks FI to post the
    /// payable and journal, moves the receipt reservation to invoiced quantity and marks the invoice Posted
    /// with the FI IDs. Repeating the request for a Posted invoice (with the posted or the current version)
    /// returns the saved result with replayed=true and writes nothing. Returns 400 for a non-positive version,
    /// 404 for a missing or other-company invoice, 409 for a stale version, a busy invoice lock or an FI
    /// conflict, 422 for an ineligible status, invalid sources, a missing rate snapshot, or an FI refusal
    /// (for example a missing account mapping), and 500 when FI fails; nothing is saved on any error.</remarks>
    [HttpPost("{id:long}/post")]
    [RequirePermission(PurchasingPermissions.InvoicePost)]
    [ProducesResponseType<PurchaseInvoicePostSaved>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<PurchaseInvoicePostSaved> Post(long id, [FromQuery] int version, CancellationToken token) =>
        posts.PostAsync(id, version, token);
}
