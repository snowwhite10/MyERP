using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>
/// FI purchase payment write-off Draft (ap_payment_settlement_doc, WU-FI-006a3; REQ_F4116.6.2–3/6.6, BR-FI-044/049).
/// <see cref="PaymentId"/> is the FI purchase payment document ID of a Posted payment (<c>ap_payment_source.source_id</c>);
/// the supplier is taken from that Posted payment. Base currency only; header total equals the line sum. Final approval
/// (WU-FI-006a4/b) writes the permanent <see cref="PurchasePaymentSettlement"/> keyed by this row's ID. Soft delete only for
/// Draft/Rejected; lines are retained.
/// </summary>
public sealed class PurchasePaymentSettlementDocument : BusinessEntity, ISoftDeletable
{
    public required string DocumentNo { get; set; }
    public long SupplierId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public required string Currency { get; set; }
    public long PaymentId { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
    public PurchasePaymentSettlementDocumentStatus Status { get; set; } = PurchasePaymentSettlementDocumentStatus.Draft;
    public string? CustomFields { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}

/// <summary>
/// One allocation line (ap_payment_settlement_doc_line). One line per FI posted payable per document, numbered 1..n in
/// ascending payable ID order; the whole set is replaced on a Draft edit.
/// </summary>
public sealed class PurchasePaymentSettlementDocumentLine : BusinessEntity
{
    public long SettlementDocumentId { get; set; }
    public int LineNo { get; set; }
    public long PayableId { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>Saved write-off state; serialized by name in API responses (WU-FI-006b2).</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<PurchasePaymentSettlementDocumentStatus>))]
public enum PurchasePaymentSettlementDocumentStatus { Draft, Pending, Rejected, Approved, Posted }
