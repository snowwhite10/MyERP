namespace MyERP.Modules.Inventory.Domain;

/// <summary>完整 Posted 流水來源集合；只供 INV 報表擁有者讀取，不是業務異動帳。</summary>
public sealed class InventoryReportManifestRecord
{
    public long Id { get; set; }
    public long CompanyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public int Version { get; set; } = 1;
    public string ActorScopeDigest { get; set; } = "";
    public DateOnly FromDate { get; set; }
    public DateOnly ThroughDate { get; set; }
    public long? ItemId { get; set; }
    public long? WarehouseId { get; set; }
    public long? LocationId { get; set; }
    public int PageSize { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int TotalCount { get; set; }
}
