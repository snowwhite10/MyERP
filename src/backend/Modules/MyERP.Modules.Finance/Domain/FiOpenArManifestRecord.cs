namespace MyERP.Modules.Finance.Domain;

/// <summary>Immutable FI capture of one authorised as-of receivable source set.</summary>
public sealed class FiOpenArManifestRecord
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
    public string BaseCurrency { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int PrincipalCount { get; set; }
    public int AllocationCount { get; set; }
}
