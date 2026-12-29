using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Paging;
using MyERP.Shared.Time;

namespace MyERP.Modules.Purchasing.Api;

public sealed record RfqSavedOptions(IReadOnlyList<InventorySelectionOption> Items,
    IReadOnlyList<SupplierSelectionOption> Suppliers, IReadOnlyList<RfqSourceOption> Sources);
/// <summary>報價頁的詢價上下文；DocumentNo 供標題顯示詢價單號。</summary>
public sealed record QuotationRfqContext(long Id, string Status,
    IReadOnlyList<RfqLineDetail> Lines, IReadOnlyList<RfqInvitationDetail> Invitations, string? DocumentNo = null);
public sealed record QuotationContext(QuotationRfqContext Rfq,
    IReadOnlyList<QuotationCurrencyOption> Currencies, IReadOnlyList<QuotationTaxRateOption> TaxRates);

/// <summary>REQ_F4113.4.1：受權詢價列表與已保存詳情。</summary>
[ApiController]
[Route("api/v1/pur/rfqs")]
[Produces("application/json")]
[Tags("PUR - RFQs")]
public sealed class RfqsController(RfqQueryService queries, RfqDraftService drafts,
    QuotationQueryService quotations, QuotationMutationService quotationMutations,
    QuotationComparisonService comparisons, RfqAwardService awards,
    RfqConversionService conversions,
    IInventorySelectionOptions itemOptions, ISupplierSelectionOptions supplierOptions,
    IQuotationSelectionOptions quotationOptions, IClock clock) : ControllerBase
{
    /// <summary>Only saved RFQ lines and invitations plus currently valid company choices for QUOTE users.</summary>
    [HttpGet("{id:long}/quotation-context")]
    [RequirePermission(PurchasingPermissions.QuotationQuote)]
    [ProducesResponseType<QuotationContext>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<QuotationContext> GetQuotationContext(long id, [FromQuery] DateOnly? quoteDate,
        CancellationToken token)
    {
        var rfq = await queries.GetForQuoteAsync(id, token);
        // default(DateOnly?) 是 null，必須比較已提供的值本身，才會拒絕 0001-01-01。
        if (quoteDate is { } requested && requested == DateOnly.MinValue)
            throw new MyERP.Shared.Errors.RequestValidationException("quoteDate", "Quote date is required.");
        var options = await quotationOptions.GetAsync(quoteDate ?? DateOnly.FromDateTime(clock.LocalNow), token);
        return new QuotationContext(new QuotationRfqContext(rfq.Id, rfq.Status.ToString(),
            rfq.Lines, rfq.Invitations, rfq.DocumentNo), options.Currencies, options.TaxRates);
    }

    /// <summary>CREATE／EDIT 專用的目前公司啟用物料選項。</summary>
    [HttpGet("item-options")]
    [RequireAnyPermission(PurchasingPermissions.RfqCreate, PurchasingPermissions.RfqEdit)]
    [ProducesResponseType<PagedResult<InventorySelectionOption>>(StatusCodes.Status200OK)]
    public Task<PagedResult<InventorySelectionOption>> ItemOptions([FromQuery] PagedRequest request,
        CancellationToken token) => itemOptions.ItemsAsync(request, token);

    /// <summary>CREATE／EDIT 專用的目前公司已核准、啟用供應商選項。</summary>
    [HttpGet("supplier-options")]
    [RequireAnyPermission(PurchasingPermissions.RfqCreate, PurchasingPermissions.RfqEdit)]
    [ProducesResponseType<PagedResult<SupplierSelectionOption>>(StatusCodes.Status200OK)]
    public Task<PagedResult<SupplierSelectionOption>> SupplierOptions([FromQuery] PagedRequest request,
        CancellationToken token) => supplierOptions.ApprovedAsync(request, token);

    /// <summary>目前公司已核准且仍有未轉量的請購行，依單號與行號穩定分頁。</summary>
    [HttpGet("source-options")]
    [RequireAnyPermission(PurchasingPermissions.RfqCreate, PurchasingPermissions.RfqEdit)]
    [ProducesResponseType<PagedResult<RfqSourceOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<RfqSourceOption>> SourceOptions([FromQuery] PagedRequest request,
        [FromQuery] long? itemId, CancellationToken token) => queries.SourceOptionsAsync(request, itemId, token);

    /// <summary>先驗 EDIT 公司及資料範圍，再讀已保存物料與供應商識別。</summary>
    [HttpGet("{id:long}/saved-options")]
    [RequirePermission(PurchasingPermissions.RfqEdit)]
    [ProducesResponseType<RfqSavedOptions>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RfqSavedOptions> SavedOptions(long id, CancellationToken token)
    {
        var detail = await queries.GetForEditAsync(id, token);
        var items = await itemOptions.SavedAsync(detail.Lines.Select(x => x.ItemId).ToArray(), [], [], token);
        var suppliers = await supplierOptions.SavedAsync(detail.Invitations.Select(x => x.SupplierId).ToArray(), token);
        var sources = await queries.SavedSourcesAsync(detail.Lines.Where(x => x.RequisitionLineId.HasValue)
            .Select(x => x.RequisitionLineId!.Value).ToArray(), token);
        return new RfqSavedOptions(items.Items, suppliers, sources);
    }

    /// <summary>供只有 EDIT 權限的用戶讀取其範圍內草稿與版本。</summary>
    [HttpGet("{id:long}/edit")]
    [RequirePermission(PurchasingPermissions.RfqEdit)]
    [ProducesResponseType<RfqDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<RfqDetail> GetForEdit(long id, CancellationToken token) => queries.GetForEditAsync(id, token);
    /// <summary>REQ_F4113.6.2：讀取目前詢價版本及不可變決標快照，限比價可見範圍。</summary>
    [HttpGet("{id:long}/award-context")]
    [RequirePermission(PurchasingPermissions.RfqCompare)]
    [ProducesResponseType<RfqAwardContext>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<RfqAwardContext> GetAwardContext(long id, CancellationToken token) =>
        queries.GetAwardContextAsync(id, token);
    /// <summary>REQ_F4113.6.2：按詢價版本逐行決標，保存當日價格、稅率、匯率及理由快照。</summary>
    [HttpPost("{id:long}/awards")]
    [RequirePermission(PurchasingPermissions.RfqAward)]
    [ProducesResponseType<RfqAwardResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RfqAwardResult>> Award(long id, [FromBody] RfqAwardInput input,
        CancellationToken token) => StatusCode(StatusCodes.Status201Created,
            await awards.AwardAsync(id, input, token));

    /// <summary>REQ_F4113.6.3：將指定決標行原子轉為一張採購單草稿。</summary>
    [HttpPost("{id:long}/orders")]
    [RequirePermission(PurchasingPermissions.RfqConvert)]
    [ProducesResponseType<RfqConversionResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RfqConversionResult>> Convert(long id,
        [FromBody] RfqConversionInput input, CancellationToken token) =>
        StatusCode(StatusCodes.Status201Created, await conversions.ConvertAsync(id, input, token));

    /// <summary>逐行按本位幣含稅成本排序；缺率、撤回及過期保留明確不可比原因。</summary>
    [HttpGet("{id:long}/comparison")]
    [RequirePermission(PurchasingPermissions.RfqCompare)]
    [ProducesResponseType<QuotationComparison>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<QuotationComparison> Compare(long id, CancellationToken token) =>
        comparisons.GetAsync(id, token);

    /// <summary>單號、業務日期、狀態及請購來源篩選；公司及資料範圍在 SQL 分頁前套用。</summary>
    [HttpGet]
    [RequirePermission(PurchasingPermissions.RfqView)]
    [ProducesResponseType<PagedResult<RfqSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<RfqSummary>> List([FromQuery] RfqQuery request,
        CancellationToken token) => queries.ListAsync(request, token);

    /// <summary>保存的行、邀請、版本與發送快照；他公司或資料範圍外回 404。</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(PurchasingPermissions.RfqView)]
    [ProducesResponseType<RfqDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<RfqDetail> Get(long id, CancellationToken token) => queries.GetAsync(id, token);

    /// <summary>受權報價列表；按詢價歸屬過濾，包含撤回報價及目前修訂摘要。</summary>
    [HttpGet("{id:long}/quotations")]
    [RequirePermission(PurchasingPermissions.QuotationView)]
    [ProducesResponseType<PagedResult<QuotationSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PagedResult<QuotationSummary>> ListQuotations(long id,
        [FromQuery] QuotationQuery request, CancellationToken token) =>
        quotations.ListAsync(id, request, token);

    /// <summary>報價供應商篩選選項：只列本詢價邀請的供應商代碼·名稱快照；報價檢視權限即可，先檢查詢價可見範圍。</summary>
    [HttpGet("{id:long}/quotations/supplier-options")]
    [RequirePermission(PurchasingPermissions.QuotationView)]
    [ProducesResponseType<IReadOnlyList<QuotationSupplierOption>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<QuotationSupplierOption>> QuotationSupplierOptions(long id, CancellationToken token) =>
        quotations.SupplierOptionsAsync(id, token);

    /// <summary>單一報價的全部不可變修訂與逐行價格；先檢查詢價可見範圍。</summary>
    [HttpGet("{id:long}/quotations/{quotationId:long}")]
    [RequirePermission(PurchasingPermissions.QuotationView)]
    [ProducesResponseType<QuotationDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<QuotationDetail> GetQuotation(long id, long quotationId,
        CancellationToken token) => quotations.GetAsync(id, quotationId, token);

    /// <summary>REQ_F4113.5.2：受邀供應商逐行首版報價，驗目前有效的 MD 幣別與稅率。</summary>
    [HttpPost("{id:long}/quotations")]
    [RequirePermission(PurchasingPermissions.QuotationQuote)]
    [ProducesResponseType<QuotationDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<QuotationDetail>> CreateQuotation(long id,
        [FromBody] QuotationInput input, CancellationToken token)
    {
        var result = await quotationMutations.CreateAsync(id, input, token);
        return CreatedAtAction(nameof(GetQuotation), new { id, quotationId = result.Id }, result);
    }

    /// <summary>REQ_F4113.5.3：以目前版本建立新修訂，保留全部舊版。</summary>
    [HttpPost("{id:long}/quotations/{quotationId:long}/revisions")]
    [RequirePermission(PurchasingPermissions.QuotationQuote)]
    [ProducesResponseType<QuotationDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<QuotationDetail> ReviseQuotation(long id, long quotationId,
        [FromQuery] int version, [FromBody] QuotationInput input, CancellationToken token) =>
        quotationMutations.ReviseAsync(id, quotationId, version, input, token);

    /// <summary>REQ_F4113.5.4：撤回未決標的有效報價；歷史修訂保持可查。</summary>
    [HttpPost("{id:long}/quotations/{quotationId:long}/withdraw")]
    [RequirePermission(PurchasingPermissions.QuotationQuote)]
    [ProducesResponseType<QuotationDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<QuotationDetail> WithdrawQuotation(long id, long quotationId,
        [FromQuery] int version, CancellationToken token) =>
        quotationMutations.WithdrawAsync(id, quotationId, version, token);

    /// <summary>建立詢價草稿；公司、歸屬及單號由伺服器決定，整單同交易保存。</summary>
    [HttpPost]
    [RequirePermission(PurchasingPermissions.RfqCreate)]
    [ProducesResponseType<RfqDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RfqDetail>> Create([FromBody] RfqInput input, CancellationToken token)
    {
        var result = await drafts.CreateAsync(input, token);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    /// <summary>按版本整組替換草稿行及受邀供應商。</summary>
    [HttpPut("{id:long}")]
    [RequirePermission(PurchasingPermissions.RfqEdit)]
    [ProducesResponseType<RfqDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<RfqDetail> Update(long id, [FromQuery] int version, [FromBody] RfqInput input,
        CancellationToken token) => drafts.UpdateAsync(id, version, input, token);

    /// <summary>按版本軟刪未發送草稿，已發單號不會重用。</summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(PurchasingPermissions.RfqDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(long id, [FromQuery] int version, CancellationToken token)
    {
        await drafts.DeleteAsync(id, version, token);
        return NoContent();
    }

    /// <summary>重驗物料、請購來源及供應商，原子保存發送時間和供應商識別快照。</summary>
    [HttpPost("{id:long}/send")]
    [RequirePermission(PurchasingPermissions.RfqSend)]
    [ProducesResponseType<RfqDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<RfqDetail> Send(long id, [FromQuery] int version, CancellationToken token) =>
        drafts.SendAsync(id, version, token);

    /// <summary>只關閉已發送詢價，保留邀請快照及歷史。</summary>
    [HttpPost("{id:long}/close")]
    [RequirePermission(PurchasingPermissions.RfqClose)]
    [ProducesResponseType<RfqDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<RfqDetail> Close(long id, [FromQuery] int version, CancellationToken token) =>
        drafts.CloseAsync(id, version, token);
}
