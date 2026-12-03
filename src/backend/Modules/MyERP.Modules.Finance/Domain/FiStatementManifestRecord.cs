namespace MyERP.Modules.Finance.Domain;

/// <summary>Immutable FI-owned customer statement source set; lines are saved in RowsJson.</summary>
public sealed class FiStatementManifestRecord
{
    public long Id { get; set; }
    public long CompanyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public int Version { get; set; } = 1;
    public long PartnerId { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ThroughDate { get; set; }
    public string BaseCurrency { get; set; } = "";
    public string ActorScopeDigest { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int LineCount { get; set; }
}
