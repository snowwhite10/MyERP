namespace MyERP.Modules.Inventory.Domain;

/// <summary>Immutable, actor-bound INV threshold and Posted movement source set.</summary>
public sealed class InventoryLowStockManifestRecord
{
    public long Id { get; set; }
    public long CompanyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public int Version { get; set; } = 1;
    public string ActorScopeDigest { get; set; } = "";
    public DateOnly AsOfDate { get; set; }
    public long? WarehouseId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int ThresholdCount { get; set; }
    public int MovementCount { get; set; }
    public int LowCount { get; set; }
}
