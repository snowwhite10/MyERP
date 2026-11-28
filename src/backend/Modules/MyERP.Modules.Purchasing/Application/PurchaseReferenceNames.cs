using MyERP.Modules.MasterData.Contracts;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>Saved MD display references for one page or one document; missing (deleted／other-company) IDs are absent.</summary>
public sealed record PurchaseSavedNames(IReadOnlyDictionary<long, SupplierSelectionOption> Suppliers,
    IReadOnlyDictionary<long, InventorySelectionOption> Items, IReadOnlyDictionary<long, InventorySelectionOption> Warehouses)
{
    public (string? Code, string? Name) Supplier(long id) =>
        Suppliers.TryGetValue(id, out var x) ? (x.Code, x.Name) : (null, null);

    public (string? Code, string? Name) Item(long id) => Items.TryGetValue(id, out var x) ? (x.Code, x.Name) : (null, null);

    public (string? Code, string? Name) Warehouse(long id) =>
        Warehouses.TryGetValue(id, out var x) ? (x.Code, x.Name) : (null, null);
}

/// <summary>
/// WU-PUR-007e7a（ADR-233）：收貨／退貨列表與詳情的供應商、物料、倉庫代碼·名稱，只經 MD Contracts 讀取已保存單據引用
/// （目前公司、未刪、含停用），每次最多一次供應商與一次物料／倉庫批次查詢，無 N+1；呼叫端只可傳入已授權單據上的 ID。
/// </summary>
public sealed class PurchaseReferenceNames(ISupplierSelectionOptions suppliers, IInventorySelectionOptions inventory)
{
    public async Task<PurchaseSavedNames> LoadAsync(IEnumerable<long> supplierIds, IEnumerable<long> itemIds,
        IEnumerable<long> warehouseIds, CancellationToken token)
    {
        var supplierKeys = supplierIds.Distinct().ToArray();
        var itemKeys = itemIds.Distinct().ToArray();
        var warehouseKeys = warehouseIds.Distinct().ToArray();
        var savedSuppliers = supplierKeys.Length == 0 ? []
            : await suppliers.SavedAsync(supplierKeys, token);
        var saved = itemKeys.Length == 0 && warehouseKeys.Length == 0
            ? new InventorySavedReferences([], [], [])
            : await inventory.SavedAsync(itemKeys, warehouseKeys, [], token);
        return new(savedSuppliers.ToDictionary(x => x.Id), saved.Items.ToDictionary(x => x.Id),
            saved.Warehouses.ToDictionary(x => x.Id));
    }
}
