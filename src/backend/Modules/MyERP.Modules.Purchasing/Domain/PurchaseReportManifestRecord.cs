namespace MyERP.Modules.Purchasing.Domain;

/// <summary>Owner-persisted complete tracking rows. Issuance is handled by the report service after commit.</summary>
public sealed class PurchaseReportManifestRecord
{
    public long Id { get; set; }
    public long CompanyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public int Version { get; set; } = 1;
    public string ActorScopeDigest { get; set; } = "";
    public string ReportKind { get; set; } = "";
    public DateOnly FromDate { get; set; }
    public DateOnly ThroughDate { get; set; }
    public long? PartnerId { get; set; }
    public long? ItemId { get; set; }
    public bool OpenOnly { get; set; }
    public int PageSize { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string RowsJson { get; set; } = "";
    public string RowsSha256 { get; set; } = "";
    public int TotalCount { get; set; }
    public int OpenCount { get; set; }
    public int CancelledCount { get; set; }
}
