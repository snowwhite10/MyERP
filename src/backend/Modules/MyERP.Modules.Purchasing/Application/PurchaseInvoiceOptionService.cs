using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>介面 4.20／4.21 可開票採購單選項；供應商代碼／名稱來自 MD 已保存引用（停用仍顯示）。</summary>
public sealed record PurchaseInvoiceOrderOption(long Id, string DocumentNo, DateOnly? BusinessDate, long SupplierId,
    string? SupplierCode, string? SupplierName, string Currency, int InvoiceableLineCount);

/// <summary>
/// 一個已過帳收貨行的可開票快照（BR-PUR-037）：<c>InvoiceableQuantity</c> = 已收 − 已退 − 待退預留 − 已開票 − 比對預留
/// （最低 0）。可修訂的 Draft／Rejected 發票沒有比對預留，所以修訂頁也用同一數值。<c>UnitPrice</c>／<c>TaxRatePercent</c>
/// 為訂單保存價稅（MATCH 的比較基準）。數值僅供參考，保存與 MATCH 仍在鎖內重驗。
/// </summary>
public sealed record PurchaseInvoiceOrderLineOption(long ReceiptId, string ReceiptDocumentNo, DateOnly ReceiptDate,
    long ReceiptLineId, int ReceiptLineNumber, long PurchaseOrderLineId, int OrderLineNumber, long MaterialId,
    string? MaterialCode, string? MaterialName, decimal UnitPrice, decimal TaxRatePercent, decimal ReceivedQuantity,
    decimal PostedReturned, decimal PendingReturnReserved, decimal PostedInvoiced, decimal MatchedReserved,
    decimal InvoiceableQuantity);

public sealed record PurchaseInvoiceOrderLines(PurchaseInvoiceOrderOption Order,
    IReadOnlyList<PurchaseInvoiceOrderLineOption> Lines);

/// <summary>
/// WU-PUR-008c2a（ADR-236）：發票建立／修訂表單選項。發票沒有分支／部門／負責人，寫入只接受全公司範圍，所以選項同樣只給
/// 全公司範圍的 PUR.INVOICE.CREATE 或 EDIT（不需 ORDER／RECEIPT.VIEW、MD.VIEW）。來源與草稿保存相同：目前公司未刪、
/// Approved 採購單的已過帳收貨行。
/// </summary>
public sealed class PurchaseInvoiceOptionService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, ISupplierSelectionOptions suppliers, IInventorySelectionOptions inventory)
{
    public const string InvalidSource = "PUR.INVOICE.INVALID_SOURCE_IDENTITY";
    private const int MaxLines = 1000;

    public async Task<PagedResult<PurchaseInvoiceOrderOption>> OrdersAsync(PagedRequest request,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();
        if (request.Sort is not null)
            throw new RequestValidationException("sort", "Order options use a fixed order.");
        var companyId = await RequireAsync(token);
        var invoiceable = PostedLines(companyId).Where(x => x.Line.PostedReceived - x.Line.PostedReturned -
            x.Line.PendingReturnReserved - x.Line.PostedInvoiced - x.Line.MatchedReserved > 0);
        var query = ApprovedOrders(companyId).Where(o => invoiceable.Any(x => x.Receipt.PurchaseOrderId == o.Id));
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(o => o.DocumentNo!.Contains(keyword));
        }
        var count = await query.LongCountAsync(token);
        var rows = await query.OrderByDescending(o => o.BusinessDate).ThenByDescending(o => o.Id)
            .Skip(request.Skip).Take(request.PageSize)
            .Select(o => new
            {
                o.Id, o.DocumentNo, o.BusinessDate, o.SupplierId, o.Currency,
                Lines = invoiceable.Count(x => x.Receipt.PurchaseOrderId == o.Id)
            }).ToListAsync(token);
        var names = await SuppliersAsync(rows.Select(x => x.SupplierId), token);
        var items = rows.Select(x => Option(x.Id, x.DocumentNo!, x.BusinessDate, x.SupplierId, x.Currency, x.Lines,
            names)).ToList();
        return PagedResult.Create(items, request, count);
    }

    /// <summary>
    /// Every Posted receipt line of the order (including those with nothing left to invoice, so a revision form can
    /// still show saved lines), receipt date then receipt then line order, max 1000.
    /// </summary>
    public async Task<PurchaseInvoiceOrderLines> LinesAsync(long purchaseOrderId, CancellationToken token = default)
    {
        if (purchaseOrderId <= 0)
            throw new RequestValidationException("purchaseOrderId", "Purchase order ID must be positive.");
        var companyId = await RequireAsync(token);
        var order = await ApprovedOrders(companyId).SingleOrDefaultAsync(o => o.Id == purchaseOrderId, token)
            ?? throw new BusinessRuleException(InvalidSource,
                "Only an approved purchase order of the current company can be invoiced.");
        var rows = await (from x in PostedLines(companyId)
                join o in db.Set<PurchaseOrderSourceLine>().AsNoTracking()
                    on new { x.Line.CompanyId, Id = x.Line.PurchaseOrderLineId } equals new { o.CompanyId, o.Id }
                where x.Receipt.PurchaseOrderId == order.Id
                orderby x.Receipt.BusinessDate, x.Receipt.Id, x.Line.LineNo
                select new { x.Line, x.Receipt, OrderLine = o })
            .Take(MaxLines).ToArrayAsync(token);
        var saved = await inventory.SavedAsync(rows.Select(x => x.Line.MaterialId).Distinct().ToArray(), [], [], token);
        var materials = saved.Items.ToDictionary(x => x.Id);
        var names = await SuppliersAsync([order.SupplierId], token);
        var lines = rows.Select(x =>
        {
            var l = x.Line;
            var material = materials.GetValueOrDefault(l.MaterialId);
            var invoiceable = Math.Max(0m, l.PostedReceived - l.PostedReturned - l.PendingReturnReserved -
                l.PostedInvoiced - l.MatchedReserved);
            return new PurchaseInvoiceOrderLineOption(l.PurchaseReceiptId, x.Receipt.DocumentNo!,
                x.Receipt.BusinessDate!.Value, l.Id, l.LineNo, x.OrderLine.Id, x.OrderLine.LineNo, l.MaterialId,
                material?.Code, material?.Name, x.OrderLine.UnitPrice, x.OrderLine.TaxRatePercent, l.PostedReceived,
                l.PostedReturned, l.PendingReturnReserved, l.PostedInvoiced, l.MatchedReserved, invoiceable);
        }).ToArray();
        return new(Option(order.Id, order.DocumentNo!, order.BusinessDate, order.SupplierId, order.Currency,
            lines.Count(x => x.InvoiceableQuantity > 0), names), lines);
    }

    private IQueryable<PurchaseOrderSource> ApprovedOrders(long companyId) =>
        db.Set<PurchaseOrderSource>().AsNoTracking()
            .Where(o => o.CompanyId == companyId && o.Status == "Approved" && o.DocumentNo != null);

    // Member-init (not a positional record) so EF can compose filters and counts over the projection.
    private sealed class PostedLine
    {
        public required PurchaseReceiptSourceLine Line { get; init; }
        public required PurchaseReceiptSource Receipt { get; init; }
    }

    /// <summary>Same source predicate as the draft save: lines of Posted, numbered receipts.</summary>
    private IQueryable<PostedLine> PostedLines(long companyId) =>
        from l in db.Set<PurchaseReceiptSourceLine>().AsNoTracking()
        join r in db.Set<PurchaseReceiptSource>().AsNoTracking()
            on new { l.CompanyId, Id = l.PurchaseReceiptId } equals new { r.CompanyId, r.Id }
        where l.CompanyId == companyId && r.Status == "Posted" && r.DocumentNo != null && r.BusinessDate != null
        select new PostedLine { Line = l, Receipt = r };

    private static PurchaseInvoiceOrderOption Option(long id, string documentNo, DateOnly? businessDate,
        long supplierId, string currency, int lines, IReadOnlyDictionary<long, SupplierSelectionOption> names)
    {
        var supplier = names.GetValueOrDefault(supplierId);
        return new(id, documentNo, businessDate, supplierId, supplier?.Code, supplier?.Name, currency, lines);
    }

    private async Task<IReadOnlyDictionary<long, SupplierSelectionOption>> SuppliersAsync(IEnumerable<long> ids,
        CancellationToken token)
    {
        var distinct = ids.Distinct().ToArray();
        return distinct.Length == 0 ? new Dictionary<long, SupplierSelectionOption>()
            : (await suppliers.SavedAsync(distinct, token)).ToDictionary(x => x.Id);
    }

    private async Task<long> RequireAsync(CancellationToken token)
    {
        var companyId = access.RequireCompanyId();
        var user = await authorization.GetAsync(token);
        if (user is null || user.CompanyId != companyId ||
            (user.FilterFor(PurchasingPermissions.InvoiceCreate)?.EffectiveScope != DataScope.Company &&
             user.FilterFor(PurchasingPermissions.InvoiceEdit)?.EffectiveScope != DataScope.Company))
            throw new ForbiddenException("COMMON.PERMISSION.DENIED",
                "Company-wide invoice create or edit permission is required.");
        return companyId;
    }
}
