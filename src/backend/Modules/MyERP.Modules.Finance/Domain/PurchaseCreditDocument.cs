using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>FI purchase credit Draft. Posting creates separate permanent evidence in WU-FI-003e3.</summary>
public sealed class PurchaseCreditDocument : BusinessEntity, ISoftDeletable
{
    public required string DocumentNo { get; set; }
    public long SupplierId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public required string Currency { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
    public PurchaseCreditDocumentStatus Status { get; set; } = PurchaseCreditDocumentStatus.Draft;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}

/// <summary>One payable allocation, saved in ascending payable ID order.</summary>
public sealed class PurchaseCreditDocumentLine : BusinessEntity
{
    public long CreditDocumentId { get; set; }
    public int LineNo { get; set; }
    public long PayableId { get; set; }
    public decimal Amount { get; set; }
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<PurchaseCreditDocumentStatus>))]
public enum PurchaseCreditDocumentStatus { Draft, Pending, Rejected, Approved, Posted }
