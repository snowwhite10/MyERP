namespace MyERP.Modules.Finance.Contracts;

/// <summary>One immutable FI movement in a saved supplier statement: a Posted payable (Charge) or a
/// Posted payment write-off allocation (Allocation). Unapplied payments are not AP movements.</summary>
public sealed record FinanceSupplierStatementLine(long LineId, DateOnly BusinessDate,
    DateTime PostingTime, long PostingSequence, string MovementKind, string SourceModule,
    long SourceId, long JournalId, decimal SignedAmount, decimal RunningBalance)
{
    /// <summary>顯示用來源單號：FI 不填；BI 報表經擁有模組的單號埠補上，找不到時為 null（畫面改顯示來源類型）。</summary>
    public string? DocumentNo { get; init; }
}

/// <summary>A page and totals from one committed, reauthorised FI supplier statement capture.</summary>
public sealed record FinanceSupplierStatementPage(long ManifestId, DateOnly From, DateOnly Through,
    string BaseCurrency, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt,
    decimal Opening, decimal Charges, decimal Allocations, decimal Closing,
    int TotalLines, int Page, int PageSize, IReadOnlyList<FinanceSupplierStatementLine> Lines);

/// <summary>BI reads FI-owned supplier statement evidence without querying accounting tables.</summary>
public interface IFinanceSupplierStatementSource
{
    Task<FinanceSupplierStatementPage> CaptureAsync(long supplierId, DateOnly from,
        DateOnly through, CancellationToken cancellationToken = default);

    Task<FinanceSupplierStatementPage> ReadAsync(long manifestId, long supplierId,
        DateOnly from, DateOnly through, int page, int pageSize,
        CancellationToken cancellationToken = default);
}
