namespace MyERP.Modules.Sales.Domain;

/// <summary>One immutable SD movement fact captured under a report manifest.</summary>
public sealed class SalesReportMovementRowRecord
{
    public long Id { get; set; }
    public long CompanyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public int Version { get; set; } = 1;
    public long ManifestId { get; set; }
    public int Ordinal { get; set; }
    public string SourceType { get; set; } = "";
    public long SourceLineId { get; set; }
    public long ItemId { get; set; }
    public long CustomerId { get; set; }
    public string Currency { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal? OriginalNet { get; set; }
    public decimal? OriginalTax { get; set; }
    public decimal? OriginalGross { get; set; }
    public string RowJson { get; set; } = "";
    public string RowSha256 { get; set; } = "";
}
