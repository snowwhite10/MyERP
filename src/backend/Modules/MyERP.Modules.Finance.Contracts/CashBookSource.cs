namespace MyERP.Modules.Finance.Contracts;

/// <summary>
/// One cash book request. <see cref="ContinuationToken"/> is null for a fresh first page (FI takes a new SQL Snapshot
/// and freezes it); continuations repeat the same account, range and page size and only read the frozen set.
/// </summary>
public sealed record FinanceCashBookQuery(long FundAccountId, DateOnly From, DateOnly Through, int PageSize,
    string? ContinuationToken);

/// <summary>One verified cash-side movement in a frozen cash book, with its GL source identity and running balance.</summary>
public sealed record FinanceCashBookLine(long JournalLineId, long JournalId, DateOnly BusinessDate,
    DateTime PostedAt, string SourceModule, string SourceType, long SourceId, string AccountCode, decimal Debit,
    decimal Credit, decimal RunningBalance)
{
    /// <summary>顯示用來源單號：FI 不填；BI 報表經擁有模組的單號埠補上，找不到時為 null（畫面改顯示來源類型）。</summary>
    public string? DocumentNo { get; init; }
}

/// <summary>
/// One page of a frozen fund-account cash book. Totals always describe the whole frozen range, never the page.
/// <see cref="NextToken"/> is null on the last page; <see cref="ExpiresAt"/> is when the frozen set stops serving
/// continuations (the caller must then start a new first page explicitly).
/// </summary>
public sealed record FinanceCashBookPage(long CompanyId, long FundAccountId, string FundAccountCode,
    string FundAccountName, bool FundAccountActive, string BaseCurrency, DateOnly From, DateOnly Through,
    DateOnly OpeningEffectiveDate, decimal Opening, decimal Debits, decimal Credits, decimal Closing,
    int PageNumber, int PageSize, int TotalRows, IReadOnlyList<FinanceCashBookLine> Lines, string? NextToken,
    DateTimeOffset ExpiresAt);

/// <summary>
/// BI and other modules read FI's certified fund-account cash book through this contract only (no FI table access).
/// FI re-checks <c>CM.CASH_BOOK.VIEW</c> with company scope and MD account visibility on every page; an account
/// without Posted opening evidence or with mismatched GL evidence is a named 422, never a zero balance.
/// </summary>
public interface IFinanceCashBookSource
{
    Task<FinanceCashBookPage> ReadPageAsync(FinanceCashBookQuery query, CancellationToken cancellationToken = default);
}
