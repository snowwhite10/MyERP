namespace MyERP.Modules.Inventory.Contracts;

/// <summary>An INV-owned saved as-of count of item/warehouse keys below a positive threshold.</summary>
public sealed record InventoryLowStockSnapshot(long ManifestId, DateOnly AsOf, long? WarehouseId,
    DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, int LowCount, int ThresholdCount);

public interface IInventoryLowStockSource
{
    Task<InventoryLowStockSnapshot> CaptureAsync(DateOnly asOf, long? warehouseId,
        CancellationToken cancellationToken = default);
    Task<InventoryLowStockSnapshot> ReadAsync(long manifestId, DateOnly asOf, long? warehouseId,
        CancellationToken cancellationToken = default);
}
