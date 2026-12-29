using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>One permanent opening claim per company fund account. Only Posted certifies a balance.</summary>
public sealed class FiCashOpening : BusinessEntity
{
    public long FundAccountId { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string BaseCurrency { get; set; } = "";
    public decimal Amount { get; set; }
    /// <summary>MD equity account (scalar ID) credited/debited against the fund ledger; null only for a zero opening.</summary>
    public long? OffsetAccountId { get; set; }
    public FiCashOpeningStatus Status { get; set; } = FiCashOpeningStatus.Draft;
    public long? ApprovalInstanceId { get; set; }
    public int? ApprovalInstanceVersion { get; set; }
    public long? GlSourceKeyId { get; set; }
    public long? GlJournalId { get; set; }
}

/// <summary>Sent to API clients by name; the page decides its actions from the name.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<FiCashOpeningStatus>))]
public enum FiCashOpeningStatus { Draft, Pending, Rejected, Posted }
