namespace MyERP.Modules.Finance.Contracts;

/// <summary>One immutable FI movement in a saved customer statement.</summary>
public sealed record FinanceCustomerStatementLine(long LineId, DateOnly BusinessDate,
    DateTime PostingTime, long PostingSequence, string MovementKind, string SourceModule,
    long SourceId, long JournalId, decimal SignedAmount, decimal RunningBalance);

/// <summary>A page and totals from one committed, reauthorised FI statement capture.</summary>
public sealed record FinanceCustomerStatementPage(long ManifestId, DateOnly From, DateOnly Through,
    string BaseCurrency, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt,
    decimal Opening, decimal Charges, decimal Credits, decimal Allocations, decimal Closing,
    int TotalLines, int Page, int PageSize, IReadOnlyList<FinanceCustomerStatementLine> Lines);

/// <summary>BI reads FI-owned statement evidence without querying accounting tables.</summary>
public interface IFinanceCustomerStatementSource
{
    Task<FinanceCustomerStatementPage> CaptureAsync(long customerId, DateOnly from,
        DateOnly through, CancellationToken cancellationToken = default);

    Task<FinanceCustomerStatementPage> ReadAsync(long manifestId, long customerId,
        DateOnly from, DateOnly through, int page, int pageSize,
        CancellationToken cancellationToken = default);
}
