namespace MyERP.Modules.Finance.Contracts;

/// <summary>One FI-owned Posted other source in a single authorised SQL Snapshot capture.</summary>
public sealed record FinanceOtherSourceLine(DateOnly BusinessDate, DateTimeOffset PostingTime,
    string Kind, long SourceId, string DocumentReference, long CategoryId, string CategoryLabel,
    string AccountCode, string AccountName, long JournalId, string BaseCurrency,
    decimal GrossBase, decimal SignedBase);

/// <summary>Complete one-request source set. BI must use FI's durable manifest before offering continuation or export.</summary>
public sealed record FinanceOtherSourceSnapshot(long CompanyId, DateOnly From, DateOnly Through,
    string BaseCurrency, string? KindFilter, IReadOnlyList<FinanceOtherSourceLine> Lines,
    decimal Income, decimal Expense, decimal Net, int IncomeCount, int ExpenseCount);

/// <summary>BI reads FI-owned other income and expense facts without querying FI tables.</summary>
public interface IFinanceOtherIncomeExpenseSource
{
    Task<FinanceOtherSourceSnapshot> ReadSnapshotAsync(DateOnly from, DateOnly through,
        string? kindFilter = null, CancellationToken cancellationToken = default);
}
