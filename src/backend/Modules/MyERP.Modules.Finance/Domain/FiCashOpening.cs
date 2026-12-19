using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>One permanent opening claim per company fund account. Only Posted certifies a balance.</summary>
public sealed class FiCashOpening : BusinessEntity
{
    public long FundAccountId { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string BaseCurrency { get; set; } = "";
    public decimal Amount { get; set; }
    public FiCashOpeningStatus Status { get; set; } = FiCashOpeningStatus.Draft;
    public long? ApprovalInstanceId { get; set; }
    public int? ApprovalInstanceVersion { get; set; }
    public long? GlSourceKeyId { get; set; }
    public long? GlJournalId { get; set; }
}

public enum FiCashOpeningStatus { Draft, Pending, Rejected, Posted }
