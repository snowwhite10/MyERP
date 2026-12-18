using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>Saved fund identity of one Posted cash-side GL line. No balance is stored here.</summary>
public sealed class FiCashBookLine : BusinessEntity
{
    public long FundAccountId { get; set; }
    public long GlAccountId { get; set; }
    public long JournalId { get; set; }
    public long JournalLineId { get; set; }
    public long SourceKeyId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTime PostedAt { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string BaseCurrency { get; set; } = "";
}
