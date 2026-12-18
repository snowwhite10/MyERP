namespace MyERP.Modules.Finance.Domain;

/// <summary>Immutable FI-owned capture of committed sales revenue sources for one authorised interval.</summary>
public sealed class FiRevenueManifestRecord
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
    public string BaseCurrency { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int TotalCount { get; set; }
}
