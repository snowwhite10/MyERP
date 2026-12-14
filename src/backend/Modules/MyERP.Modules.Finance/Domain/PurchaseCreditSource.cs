using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>Immutable FI evidence created only when a purchase credit posts.</summary>
public sealed class PurchaseCreditSource : BusinessEntity
{
    public long DocumentId { get; set; }
    public int DocumentVersion { get; set; }
    public long SupplierId { get; set; }
    public long GlJournalId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public string Currency { get; set; } = "";
    public decimal TotalBaseAmount { get; set; }
    public string Fingerprint { get; set; } = "";
}

/// <summary>Immutable reduction of one FI posted payable by a posted purchase credit.</summary>
public sealed class PurchaseCreditAllocationSource : BusinessEntity
{
    public long SourceId { get; set; }
    public long PayableId { get; set; }
    public decimal BaseAmount { get; set; }
}
