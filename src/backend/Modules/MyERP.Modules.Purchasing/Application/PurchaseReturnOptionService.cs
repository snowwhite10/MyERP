using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>介面 4.17／4.18 可退貨採購單選項；供應商代碼／名稱來自 MD 已保存引用（停用仍顯示）。</summary>
public sealed record PurchaseReturnOrderOption(long Id, string DocumentNo, DateOnly? BusinessDate, long SupplierId,
    string? SupplierCode, string? SupplierName, string Currency, int ReturnableLineCount);

/// <summary>
/// 一個已過帳收貨行的可退快照：<c>ReturnableQuantity</c> = 已收 − 已退 − 待退預留（草稿保存的上限）；
/// <c>UninvoicedReturnable</c> 另扣已開票與比對預留（送審上限，BR-PUR-041）。<c>UnitCost</c> 為收貨本位幣單位成本
/// （過帳時改用 INV 原入庫成本）。數值僅供參考，保存與送審仍在鎖內重驗。
/// </summary>
public sealed record PurchaseReturnOrderLineOption(long ReceiptId, string ReceiptDocumentNo, DateOnly ReceiptDate,
    long ReceiptLineId, int ReceiptLineNumber, long MaterialId, string? MaterialCode, string? MaterialName,
    string TrackingMode, long WarehouseId, string? WarehouseCode, string? WarehouseName, decimal ReceivedQuantity,
    decimal PostedReturned, decimal PendingReturnReserved, decimal InvoicedOrMatched, decimal ReturnableQuantity,
    decimal UninvoicedReturnable, decimal UnitCost, IReadOnlyList<PurchaseReturnTrackingRead> Tracking);

public sealed record PurchaseReturnOrderLines(PurchaseReturnOrderOption Order,
    IReadOnlyList<PurchaseReturnOrderLineOption> Lines);

/// <summary>
/// WU-PUR-007e5a（ADR-231）：退貨建立／修訂表單選項。只需 PUR.RETURN.CREATE 或 EDIT（不需 ORDER／RECEIPT.VIEW、MD.VIEW）；
/// 與草稿保存相同，來源為目前公司未刪採購單的已過帳收貨行，不套採購單或收貨資料範圍。
/// </summary>
public sealed class PurchaseReturnOptionService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, ISupplierSelectionOptions suppliers, IInventorySelectionOptions inventory)
{
    public async Task<PagedResult<PurchaseReturnOrderOption>> OrdersAsync(PagedRequest request,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();
        if (request.Sort is not null)
            throw new RequestValidationException("sort", "Order options use a fixed order.");
        var companyId = await RequireAsync(token);
        var returnable = PostedLines(companyId)
            .Where(x => x.Line.PostedReceived - x.Line.PostedReturned - x.Line.PendingReturnReserved > 0);
        var query = db.Set<PurchaseOrderSource>().AsNoTracking()
            .Where(o => o.CompanyId == companyId && o.DocumentNo != null &&
                returnable.Any(x => x.Receipt.PurchaseOrderId == o.Id));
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
                Lines = returnable.Count(x => x.Receipt.PurchaseOrderId == o.Id)
            }).ToListAsync(token);
        var names = await SuppliersAsync(rows.Select(x => x.SupplierId), token);
        var items = rows.Select(x => Option(x.Id, x.DocumentNo!, x.BusinessDate, x.SupplierId, x.Currency, x.Lines,
            names)).ToList();
        return PagedResult.Create(items, request, count);
    }

    /// <summary>
    /// Every Posted receipt line of the order (including those with nothing left to return, so a revision form can still
    /// show saved lines), receipt date then receipt then line order, max <see cref="PurchaseReturnDraftInput.MaxLines"/>.
    /// </summary>
    public async Task<PurchaseReturnOrderLines> LinesAsync(long purchaseOrderId, CancellationToken token = default)
    {
        if (purchaseOrderId <= 0)
            throw new RequestValidationException("purchaseOrderId", "Purchase order ID must be positive.");
        var companyId = await RequireAsync(token);
        var order = await db.Set<PurchaseOrderSource>().AsNoTracking()
            .SingleOrDefaultAsync(o => o.CompanyId == companyId && o.Id == purchaseOrderId, token);
        if (order?.DocumentNo is null)
            throw new BusinessRuleException(PurchaseReturnDraftService.InvalidSource,
                "Only a purchase order of the current company can be returned.");
        var rows = await PostedLines(companyId).Where(x => x.Receipt.PurchaseOrderId == order.Id)
            .OrderBy(x => x.Receipt.BusinessDate).ThenBy(x => x.Receipt.Id).ThenBy(x => x.Line.LineNo)
            .Take(PurchaseReturnDraftInput.MaxLines).ToArrayAsync(token);
        var lineIds = rows.Select(x => x.Line.Id).ToArray();
        var tracking = (await db.Set<PurchaseReceiptLineTracking>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && lineIds.Contains(x.LineId)).ToArrayAsync(token))
            .GroupBy(x => x.LineId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.SeqNo)
                .Select((t, i) => new PurchaseReturnTrackingRead(i + 1, t.LotNo, t.SerialNo, t.Quantity)).ToArray());
        var saved = await inventory.SavedAsync(rows.Select(x => x.Line.MaterialId).Distinct().ToArray(),
            rows.Select(x => x.Line.WarehouseId!.Value).Distinct().ToArray(), [], token);
        var materials = saved.Items.ToDictionary(x => x.Id);
        var warehouses = saved.Warehouses.ToDictionary(x => x.Id);
        var names = await SuppliersAsync([order.SupplierId], token);
        var lines = rows.Select(x =>
        {
            var l = x.Line;
            var material = materials.GetValueOrDefault(l.MaterialId);
            var warehouse = warehouses.GetValueOrDefault(l.WarehouseId!.Value);
            var returnable = Math.Max(0m, l.PostedReceived - l.PostedReturned - l.PendingReturnReserved);
            var invoiced = l.PostedInvoiced + l.MatchedReserved;
            return new PurchaseReturnOrderLineOption(l.PurchaseReceiptId, x.Receipt.DocumentNo!,
                x.Receipt.BusinessDate!.Value, l.Id, l.LineNo, l.MaterialId, material?.Code, material?.Name,
                material?.TrackingMode ?? "None", l.WarehouseId.Value, warehouse?.Code, warehouse?.Name,
                l.PostedReceived, l.PostedReturned, l.PendingReturnReserved, invoiced, returnable,
                Math.Max(0m, returnable - invoiced), l.UnitCost!.Value, tracking.GetValueOrDefault(l.Id, []));
        }).ToArray();
        return new(Option(order.Id, order.DocumentNo, order.BusinessDate, order.SupplierId, order.Currency,
            lines.Count(x => x.ReturnableQuantity > 0), names), lines);
    }

    /// <summary>Active warehouses a return may issue from; saving revalidates the warehouse.</summary>
    public async Task<PagedResult<InventorySelectionOption>> WarehousesAsync(PagedRequest request,
        CancellationToken token = default)
    {
        await RequireAsync(token);
        return await inventory.WarehousesAsync(request, token);
    }

    // Member-init (not a positional record) so EF can compose filters and counts over the projection.
    private sealed class PostedLine
    {
        public required PurchaseReceiptSourceLine Line { get; init; }
        public required PurchaseReceiptSource Receipt { get; init; }
    }

    /// <summary>Same source predicate as the draft save: valid lines of Posted, numbered receipts.</summary>
    private IQueryable<PostedLine> PostedLines(long companyId) =>
        from l in db.Set<PurchaseReceiptSourceLine>().AsNoTracking()
        join r in db.Set<PurchaseReceiptSource>().AsNoTracking()
            on new { l.CompanyId, Id = l.PurchaseReceiptId } equals new { r.CompanyId, r.Id }
        where l.CompanyId == companyId && r.Status == "Posted" && r.DocumentNo != null && r.BusinessDate != null
            && l.Quantity != null && l.WarehouseId != null && l.UnitCost != null
        select new PostedLine { Line = l, Receipt = r };

    private static PurchaseReturnOrderOption Option(long id, string documentNo, DateOnly? businessDate, long supplierId,
        string currency, int lines, IReadOnlyDictionary<long, SupplierSelectionOption> names)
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
            (user.FilterFor(PurchasingPermissions.ReturnCreate) is null &&
             user.FilterFor(PurchasingPermissions.ReturnEdit) is null))
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Return create or edit permission is required.");
        return companyId;
    }
}
