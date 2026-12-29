using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Application;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;
using MyERP.Shared.Paging;

namespace MyERP.Modules.Purchasing.Api;

/// <summary>REQ_F4113.1.2：人工採購單草稿入口。</summary>
[ApiController]
[Route("api/v1/pur/purchase-orders")]
[Produces("application/json")]
[Tags("PUR - Purchase Orders")]
public sealed class PurchaseOrdersController(PurchaseOrderDraftService drafts,
    PurchaseOrderQueryService queries, PurchaseOrderSubmissionService submissions,
    PurchaseOrderLifecycleService lifecycle, IApprovalHistoryReader history, PurchaseOrderOptionService options,
    ISupplierSelectionOptions supplierOptions, IInventorySelectionOptions itemOptions,
    IQuotationSelectionOptions selectionOptions) : ControllerBase
{
    /// <summary>按單號、業務日、供應商、狀態及請購來源篩選 VIEW 範圍內的保存採購單；以 ID 穩定排序分頁。</summary>
    [HttpGet]
    [RequirePermission(PurchasingPermissions.OrderView)]
    [ProducesResponseType<PagedResult<PurchaseOrderSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PurchaseOrderSummary>> List([FromQuery] PurchaseOrderQuery query, CancellationToken token) =>
        queries.ListAsync(query, token);

    /// <summary>匯出 VIEW 範圍內所有符合篩選的保存行；另需 PUR.ORDER.EXPORT。最多 10000 行，超限 422 且不輸出部分檔。</summary>
    /// <remarks>與列表使用相同篩選及排序，忽略分頁。CSV 使用 UTF-8 BOM、CRLF 與公式防護；
    /// X-Export-Row-Count 是實際輸出行數，0 表示只有表頭。列印請重新請求 GET /{id}。</remarks>
    [HttpGet("export")]
    [RequirePermission(PurchasingPermissions.OrderExport)]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task Export([FromQuery] PurchaseOrderQuery query, CancellationToken token)
    {
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        await queries.ExportAsync(query, language, Response.Body, count =>
        {
            Response.ContentType = "text/csv; charset=utf-8";
            Response.Headers.ContentDisposition = "attachment; filename=\"purchase-orders.csv\"";
            Response.Headers["X-Export-Row-Count"] = count.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
            Response.Headers.ContentLanguage = language;
            return Task.CompletedTask;
        }, token: token);
    }

    /// <summary>CREATE／EDIT 專用的目前公司已核准、啟用供應商選項；不需 MD.VIEW。</summary>
    [HttpGet("supplier-options")]
    [RequireAnyPermission(PurchasingPermissions.OrderCreate, PurchasingPermissions.OrderEdit)]
    [ProducesResponseType<PagedResult<SupplierSelectionOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<SupplierSelectionOption>> SupplierOptions([FromQuery] PagedRequest request,
        CancellationToken token) => supplierOptions.ApprovedAsync(request, token);

    /// <summary>CREATE／EDIT 專用的目前公司啟用物料選項；不需 MD.VIEW。</summary>
    [HttpGet("item-options")]
    [RequireAnyPermission(PurchasingPermissions.OrderCreate, PurchasingPermissions.OrderEdit)]
    [ProducesResponseType<PagedResult<InventorySelectionOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<InventorySelectionOption>> ItemOptions([FromQuery] PagedRequest request,
        CancellationToken token) => itemOptions.ItemsAsync(request, token);

    /// <summary>
    /// CREATE／EDIT 專用：目前公司啟用幣別及 <paramref name="businessDate"/> 當日有效的非銷項稅率。
    /// 日期必填；保存時仍以同一日期重驗。
    /// </summary>
    [HttpGet("create-context")]
    [RequireAnyPermission(PurchasingPermissions.OrderCreate, PurchasingPermissions.OrderEdit)]
    [ProducesResponseType<PurchaseOrderCreateContext>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<PurchaseOrderCreateContext> CreateContext([FromQuery] DateOnly? businessDate,
        CancellationToken token)
    {
        if (businessDate is not { } date || date == DateOnly.MinValue)
            throw new RequestValidationException("businessDate", "Business date is required.");
        var options = await selectionOptions.GetAsync(date, token);
        return new PurchaseOrderCreateContext(date, options.Currencies, options.TaxRates);
    }

    /// <summary>CREATE／EDIT 專用：目前公司已核准且仍有餘量的請購行（原量／已轉量／餘量），可按物料及單號篩選。</summary>
    [HttpGet("requisition-options")]
    [RequireAnyPermission(PurchasingPermissions.OrderCreate, PurchasingPermissions.OrderEdit)]
    [ProducesResponseType<PagedResult<PurchaseOrderRequisitionOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PurchaseOrderRequisitionOption>> RequisitionOptions([FromQuery] PagedRequest request,
        [FromQuery] long? itemId, CancellationToken token) => options.RequisitionOptionsAsync(request, itemId, token);

    /// <summary>
    /// 列表「請購行」篩選選項：VIEW 即可；只返回該資料範圍內採購單已引用的請購行（請購單號·行號·物料），關鍵字比對請購單號。
    /// </summary>
    [HttpGet("requisition-line-options")]
    [RequirePermission(PurchasingPermissions.OrderView)]
    [ProducesResponseType<PagedResult<PurchaseOrderRequisitionLineOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PurchaseOrderRequisitionLineOption>> RequisitionLineOptions([FromQuery] PagedRequest request,
        CancellationToken token) => queries.RequisitionLineOptionsAsync(request, token);

    /// <summary>讀取 VIEW 範圍內的保存行、詢價與決標來源、請購原量／已轉量／餘量及 SYS 歷次審批；先驗單據範圍。</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchasingPermissions.OrderView)]
    [ProducesResponseType<PurchaseOrderReadDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<PurchaseOrderReadDetail> Get(long id, CancellationToken token)
    {
        var detail = await queries.GetAsync(id, token);
        return detail with { ApprovalHistory = await history.GetHistoryAsync(
            PurchaseOrderSubmissionService.DocumentType, detail.Id, token) };
    }

    /// <summary>只有 EDIT 權限者可讀其動作範圍內的保存資料；不要求 VIEW 權限。</summary>
    [HttpGet("{id:long}/edit")]
    [RequirePermission(PurchasingPermissions.OrderEdit)]
    [ProducesResponseType<PurchaseOrderReadDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PurchaseOrderReadDetail> GetForEdit(long id, CancellationToken token) =>
        queries.GetForEditAsync(id, token);

    /// <summary>在目前公司建立人工草稿；SYS 發號、MD 引用及保存行整單提交。</summary>
    [HttpPost]
    [RequirePermission(PurchasingPermissions.OrderCreate)]
    [ProducesResponseType<PurchaseOrderDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PurchaseOrderDetail>> Create([FromBody] PurchaseOrderInput input,
        CancellationToken token)
    {
        var detail = await drafts.CreateAsync(input, token);
        return StatusCode(StatusCodes.Status201Created, detail);
    }

    /// <summary>
    /// 以 <paramref name="version"/> 樂觀鎖整組修訂 EDIT 範圍內的 Draft；版本不符 409、非 Draft 或修改決標行 422，
    /// 範圍外 404。請購已轉量不變，單號保持不變。
    /// </summary>
    [HttpPut("{id:long}")]
    [RequirePermission(PurchasingPermissions.OrderEdit)]
    [ProducesResponseType<PurchaseOrderDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseOrderDetail> Update(long id, [FromQuery] int version,
        [FromBody] PurchaseOrderInput input, CancellationToken token) =>
        drafts.UpdateAsync(id, version, input, token);

    /// <summary>
    /// 以 body 的 <c>version</c> 送審 SUBMIT 範圍內的 Draft：同一交易按已保存行聚合並消耗請購餘量、建立 SYS 審批實例；
    /// 零步驟流程立即 Approved。版本不符 409；非 Draft、空單、來源無效（<c>lineNos</c>）或餘量不足（<c>shortages</c>）
    /// 422，皆零變更。範圍外或他公司 404。
    /// </summary>
    [HttpPost("{id:long}/submit")]
    [RequirePermission(PurchasingPermissions.OrderSubmit)]
    [ProducesResponseType<PurchaseOrderSubmissionResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseOrderSubmissionResult> Submit(long id, [FromBody] PurchaseOrderSubmitInput input,
        CancellationToken token) => submissions.SubmitAsync(id, input.Version, token);

    /// <summary>
    /// 以 <paramref name="version"/> 軟刪 DELETE 範圍內未提交的 Draft 或已駁回訂單；請購已轉量不變，單號、保存行與決標
    /// 來源永久保留且不重用。版本不符 409；待審、已核准或已取消 422（核准單改用 CANCEL）；範圍外、他公司或已刪 404。
    /// </summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(PurchasingPermissions.OrderDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(long id, [FromQuery] int version, CancellationToken token)
    {
        await lifecycle.DeleteAsync(id, version, token);
        return NoContent();
    }

    /// <summary>
    /// 以 body 的 <c>version</c> 取消 CANCEL 範圍內、尚無收貨的已核准訂單，必填 <c>reason</c>（1～500 字）：同一交易釋回
    /// 一次請購已轉量、狀態改 Cancelled 並保存原因；SYS 審批、單號、保存行與決標來源保留，決標行不可重轉。原因無效 400；
    /// 版本不符 409；非已核准 422 <c>PUR.ORDER.NOT_CANCELLABLE</c>；已有收貨 422 <c>PUR.ORDER.HAS_RECEIPTS</c>；
    /// 範圍外、他公司或已刪 404。
    /// </summary>
    [HttpPost("{id:long}/cancel")]
    [RequirePermission(PurchasingPermissions.OrderCancel)]
    [ProducesResponseType<PurchaseOrderCancelResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchaseOrderCancelResult> Cancel(long id, [FromBody] PurchaseOrderCancelInput input,
        CancellationToken token) => lifecycle.CancelAsync(id, input, token);
}

/// <summary>SUBMIT 請求：目前保存版本。</summary>
public sealed record PurchaseOrderSubmitInput(int Version);

/// <summary>介面 3.2／3.3 表頭與行選項：查詢日期、啟用幣別及當日有效進項稅率。</summary>
public sealed record PurchaseOrderCreateContext(DateOnly BusinessDate,
    IReadOnlyList<QuotationCurrencyOption> Currencies, IReadOnlyList<QuotationTaxRateOption> TaxRates);
