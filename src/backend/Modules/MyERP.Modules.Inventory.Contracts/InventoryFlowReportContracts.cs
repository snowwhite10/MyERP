namespace MyERP.Modules.Inventory.Contracts;

/// <summary>
/// WU-BI-002b2（REQ_F4116.3.1～3，ADR-263）：INV 進出存報表查詢。日期按業務日期含頭尾，最長 366 天；
/// 篩選為正數 ID；排序固定。首頁（無 token）在單一 SQL Snapshot 保存完整 Posted 流水來源集合；
/// <see cref="ContinuationToken"/> 續讀同一視圖下一頁，<see cref="SourceSetToken"/> 以同一集合開另一視圖第一頁。
/// </summary>
public sealed record InventoryFlowReportQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? Through { get; init; }
    public long? ItemId { get; init; }
    public long? WarehouseId { get; init; }
    public long? LocationId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Sort { get; init; }
    public string? ContinuationToken { get; init; }
    public string? SourceSetToken { get; init; }
}

/// <summary>同一保存集合的全集合計：來源列（含期初）、期內異動、入／出筆數、結存鍵與負結存鍵數。
/// 不同物料的基本單位不同，故全集不加總數量；數量見各列。</summary>
public sealed record InventoryFlowTotals(int SourceRowCount, int OpeningRowCount, int MovementCount,
    int InboundCount, int OutboundCount, int BalanceRowCount, int NegativeClosingCount);

/// <summary>每筆期內 Posted 異動一列；調撥兩腿各自一列。Direction 為 <c>In</c> 或 <c>Out</c>。</summary>
public sealed record InventoryFlowDetailRow(long MovementId, string SourceType, long SourceId, int SourceLineNo,
    string Direction, long ItemId, long WarehouseId, long? LocationId, decimal Quantity, DateOnly BusinessDate,
    DateTime PostedAt)
{
    /// <summary>顯示用來源單號：INV 不填；BI 報表經擁有模組（INV／PUR／SD）的單號埠補上，找不到時為 null。</summary>
    public string? DocumentNo { get; init; }
}

/// <summary>物料＋倉庫＋儲位結存：期初＋入－出＝期末（基本單位數量，不代表金額）。</summary>
public sealed record InventoryBalanceRow(long ItemId, long WarehouseId, long? LocationId, decimal OpeningQuantity,
    decimal InboundQuantity, decimal OutboundQuantity, decimal ClosingQuantity, bool NegativeClosing);

/// <summary>同一期內明細按物料＋倉庫＋儲位＋方向分組。</summary>
public sealed record InventoryFlowSummaryRow(long ItemId, long WarehouseId, long? LocationId, string Direction,
    int MovementCount, decimal Quantity);

public sealed record InventoryFlowReport<T>(DateOnly From, DateOnly Through, DateTimeOffset QueriedAt,
    DateTimeOffset ExpiresAt, int TotalCount, int Page, int PageSize, InventoryFlowTotals Totals,
    IReadOnlyList<T> Items, string? NextToken, string SourceSetToken);

/// <summary>INV 擁有者報表來源；每次呼叫重驗目前公司的 INV.REPORT.VIEW 與公司資料範圍。</summary>
public interface IInventoryFlowReportSource
{
    Task<InventoryFlowReport<InventoryFlowDetailRow>> ReadDetailAsync(InventoryFlowReportQuery query,
        CancellationToken cancellationToken = default);
    Task<InventoryFlowReport<InventoryBalanceRow>> ReadBalanceAsync(InventoryFlowReportQuery query,
        CancellationToken cancellationToken = default);
    Task<InventoryFlowReport<InventoryFlowSummaryRow>> ReadSummaryAsync(InventoryFlowReportQuery query,
        CancellationToken cancellationToken = default);
}
