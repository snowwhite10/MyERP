using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>介面 4.5／4.6 可收貨採購單選項；供應商代碼／名稱來自 MD 已保存引用（停用仍顯示）。</summary>
public sealed record PurchaseReceiptOrderOption(long Id, string DocumentNo, DateOnly? BusinessDate, long SupplierId,
    string? SupplierCode, string? SupplierName, string Currency, int ReceivableLineCount);

/// <summary>
/// 採購單行的可收量快照：<c>AvailableQuantity</c> = 核准量 − 已入庫 − 待審預留；<c>UnitCost</c> 為保存時會採用的
/// 本位幣未稅單位成本（缺成本為 null，保存會回 COST_UNAVAILABLE）。數值僅供參考，保存與送審仍在鎖內重驗。
/// </summary>
public sealed record PurchaseReceiptOrderLineOption(long Id, int LineNo, long MaterialId, string? MaterialCode,
    string? MaterialName, string TrackingMode, decimal OrderedQuantity, decimal PostedReceived,
    decimal PendingReserved, decimal AvailableQuantity, decimal? UnitCost);

public sealed record PurchaseReceiptOrderLines(PurchaseReceiptOrderOption Order,
    IReadOnlyList<PurchaseReceiptOrderLineOption> Lines);

/// <summary>
/// WU-PUR-007e3a：收貨建立／修訂表單選項。只需 PUR.RECEIPT.CREATE 或 EDIT（不需 PUR.ORDER.VIEW、MD.VIEW）；
/// 與草稿保存相同，來源為目前公司未刪、已核准的採購單，不套採購單資料範圍。
/// </summary>
public sealed class PurchaseReceiptOptionService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, ISupplierSelectionOptions suppliers, IInventorySelectionOptions inventory)
{
    public async Task<PagedResult<PurchaseReceiptOrderOption>> OrdersAsync(PagedRequest request,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();
        if (request.Sort is not null)
            throw new RequestValidationException("sort", "Order options use a fixed order.");
        var companyId = await RequireAsync(token);
        var receivable = db.Set<PurchaseOrderSourceLine>().AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.Quantity - l.PostedReceived - l.PendingReceiptReserved > 0);
        var query = db.Set<PurchaseOrderSource>().AsNoTracking()
            .Where(o => o.CompanyId == companyId && o.Status == "Approved" && o.DocumentNo != null &&
                receivable.Any(l => l.PurchaseOrderId == o.Id));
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
                Lines = receivable.Count(l => l.PurchaseOrderId == o.Id)
            }).ToListAsync(token);
        var names = await SuppliersAsync(rows.Select(x => x.SupplierId), token);
        var items = rows.Select(x => Option(x.Id, x.DocumentNo!, x.BusinessDate, x.SupplierId, x.Currency, x.Lines,
            names)).ToList();
        return PagedResult.Create(items, request, count);
    }

    public async Task<PurchaseReceiptOrderLines> LinesAsync(long purchaseOrderId, CancellationToken token = default)
    {
        if (purchaseOrderId <= 0)
            throw new RequestValidationException("purchaseOrderId", "Purchase order ID must be positive.");
        var companyId = await RequireAsync(token);
        var order = await db.Set<PurchaseOrderSource>().AsNoTracking()
            .SingleOrDefaultAsync(o => o.CompanyId == companyId && o.Id == purchaseOrderId, token);
        if (order is null || order.Status != "Approved" || order.DocumentNo is null)
            throw new BusinessRuleException("PUR.RECEIPT.INVALID_SOURCE",
                "Only an approved purchase order of the current company can be received.");
        var lines = await db.Set<PurchaseOrderSourceLine>().AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.PurchaseOrderId == order.Id)
            .OrderBy(l => l.LineNo).ThenBy(l => l.Id).ToListAsync(token);
        var materials = (await inventory.SavedAsync(lines.Select(x => x.MaterialId).Distinct().ToArray(), [], [], token))
            .Items.ToDictionary(x => x.Id);
        var names = await SuppliersAsync([order.SupplierId], token);
        var available = lines.Select(Available).ToArray();
        return new(Option(order.Id, order.DocumentNo, order.BusinessDate, order.SupplierId, order.Currency,
                available.Count(x => x > 0), names),
            lines.Select((l, i) =>
            {
                var material = materials.GetValueOrDefault(l.MaterialId);
                return new PurchaseReceiptOrderLineOption(l.Id, l.LineNo, l.MaterialId, material?.Code, material?.Name,
                    material?.TrackingMode ?? "None", l.Quantity, l.PostedReceived, l.PendingReceiptReserved,
                    available[i], PurchaseReceiptCost.UnitCost(l.BaseNet, l.Quantity));
            }).ToArray());
    }

    /// <summary>Active warehouses as receipt destinations; saving revalidates the warehouse.</summary>
    public async Task<PagedResult<InventorySelectionOption>> WarehousesAsync(PagedRequest request,
        CancellationToken token = default)
    {
        await RequireAsync(token);
        return await inventory.WarehousesAsync(request, token);
    }

    private static decimal Available(PurchaseOrderSourceLine line) =>
        Math.Max(0m, line.Quantity - line.PostedReceived - line.PendingReceiptReserved);

    private static PurchaseReceiptOrderOption Option(long id, string documentNo, DateOnly? businessDate, long supplierId,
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
            (user.FilterFor(PurchasingPermissions.ReceiptCreate) is null &&
             user.FilterFor(PurchasingPermissions.ReceiptEdit) is null))
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Receipt create or edit permission is required.");
        return companyId;
    }
}

/// <summary>Base-currency net unit cost snapshot used by receipt drafts (BR-PUR-043b).</summary>
public static class PurchaseReceiptCost
{
    private const decimal Limit = 10_000_000_000_000m;

    /// <summary>Null when the order line has no saved base net, a non-positive quantity, or the cost overflows SQL precision.</summary>
    public static decimal? UnitCost(decimal? baseNet, decimal quantity)
    {
        if (baseNet is not { } net || quantity <= 0 || net < 0) return null;
        try
        {
            var cost = decimal.Round(net / quantity, 6, MidpointRounding.AwayFromZero);
            return cost >= Limit ? null : cost;
        }
        catch (OverflowException) { return null; }
    }
}
