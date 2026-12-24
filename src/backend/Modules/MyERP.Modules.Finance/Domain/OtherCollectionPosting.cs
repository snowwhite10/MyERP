using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>
/// Permanent Posted source of an other (non-invoice) collection (WU-FI-007a2, REQ_DS43.157, BR-FI-054/056).
/// The row snapshots the saved Draft (category, bank/reference, date, amount) and the FI mapping used at posting
/// (income account ID and mapping version). It is never updated or deleted and keeps the deposit reference
/// reserved even when the Draft row is later soft deleted. It creates no AR receivable, allocation or unapplied cash (BR-FI-055).
/// </summary>
public sealed class OtherCollectionSource : BusinessEntity
{
    public const string CollectionType = "OtherCollection";
    public string SourceType { get; set; } = CollectionType;
    public long SourceId { get; set; }
    public int SourceVersion { get; set; }
    public string Fingerprint { get; set; } = "";
    public long GlJournalId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public long IncomeCategoryId { get; set; }
    public string? IncomeCategoryLabel { get; set; }
    public long IncomeAccountId { get; set; }
    public int MappingVersion { get; set; }
    public long BankAccountId { get; set; }
    public string BankReference { get; set; } = "";
    public string BaseCurrency { get; set; } = "";
    public decimal Amount { get; set; }
}

/// <summary>
/// FI-owned map from an MD income category to the MD income account credited by an other collection
/// (WU-FI-007a2, REQ_DS43.158, BR-FI-052). One row per company/category; the row version is the mapping version.
/// MD category and account are scalar IDs (no cross-module FK); the posting service validates the account
/// through the MD public contract and rejects AR control and unapplied-cash clearing accounts.
/// </summary>
public sealed class OtherCollectionAccountMapping : BusinessEntity
{
    public long IncomeCategoryId { get; set; }
    public long IncomeAccountId { get; set; }
}
