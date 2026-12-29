namespace MyERP.Modules.Sales.Domain;

/// <summary>Immutable, actor-bound SD approved-order KPI source set (REQ_F4116.5.3).</summary>
public sealed class SalesApprovedOrderManifestRecord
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
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int SourceCount { get; set; }
    public int ApprovedCount { get; set; }
}
