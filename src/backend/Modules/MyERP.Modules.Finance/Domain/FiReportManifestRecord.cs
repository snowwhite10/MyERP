namespace MyERP.Modules.Finance.Domain;

/// <summary>
/// Immutable saved FI report manifest (ADR-271, BR-FI-130／131): the ADR-094 manifest (binding, cutoff, ordered member
/// IDs, content digest, full-set totals, expiry) plus the complete report rows it describes, so a continuation or
/// export re-reads the saved rows instead of re-querying sources. <see cref="PayloadSha256"/> covers both JSON payloads.
/// </summary>
public sealed class FiReportManifestRecord
{
    public long Id { get; set; }
    public long CompanyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public int Version { get; set; } = 1;
    public FiReportKind ReportKind { get; set; }
    public string ActorScopeDigest { get; set; } = "";
    public long? PartnerId { get; set; }
    public DateOnly? AsOfDate { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ThroughDate { get; set; }
    public OtherIncomeExpenseKind? KindFilter { get; set; }
    public string Currency { get; set; } = "";
    public int PageSize { get; set; }
    public long CutoffSequence { get; set; }
    public string ContentDigest { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public int MemberCount { get; set; }
    public string ManifestJson { get; set; } = "";
    public string ReportJson { get; set; } = "";
    public string PayloadSha256 { get; set; } = "";
}
