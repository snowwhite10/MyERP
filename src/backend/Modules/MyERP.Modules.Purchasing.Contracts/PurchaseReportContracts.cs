namespace MyERP.Modules.Purchasing.Contracts;

/// <summary>
/// WU-BI-002a1（REQ_F4117.1.1、ADR-240）：採購訂單追蹤報表篩選。業務日期含首尾、必填且最多 366 天；
/// 供應商／物料 ID 須為正；<see cref="OpenOnly"/> 只列 Approved 且未結量 &gt; 0 的行。排序固定，不接受 sort。
/// </summary>
public sealed record PurchaseOrderTrackingQuery
{
    public const int MaxDays = 366;
    public DateOnly? From { get; init; }
    public DateOnly? Through { get; init; }
    public long? SupplierId { get; init; }
    public long? MaterialId { get; init; }
    public bool OpenOnly { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Sort { get; init; }
}

/// <summary>
/// 一個已承諾（Approved／Cancelled）採購訂單行的追蹤。<see cref="PostedReceived"/> 只含已過帳收貨，
/// <see cref="PostedReturned"/> 為已過帳退貨（不重開可收量，PUR 語意），<see cref="PendingReceipt"/> 為待審收貨保留量、不計入已收；
/// <see cref="OpenQuantity"/> = 訂購 − 已過帳收貨，取消行為 0。代碼／名稱來自 MD 已保存引用（停用仍顯示，已刪為 null）。
/// </summary>
public sealed record PurchaseOrderTrackingRow(long OrderId, string? DocumentNo, DateOnly BusinessDate, string Status,
    long SupplierId, string? SupplierCode, string? SupplierName, string Currency, long LineId, int LineNo,
    long MaterialId, string? MaterialCode, string? MaterialName, decimal OrderedQuantity, decimal PostedReceived,
    decimal PostedReturned, decimal PendingReceipt, decimal OpenQuantity, decimal? OriginalGross);

/// <summary>全部合格行（非目前頁）的計數。數量跨物料單位，不做加總。</summary>
public sealed record PurchaseOrderTrackingTotals(int LineCount, int OpenLineCount, int CancelledLineCount);

/// <summary>同一 SQL 快照讀出的報表頁；<see cref="GeneratedAt"/> 為讀取時刻（UTC+8 本地時間）。</summary>
public sealed record PurchaseOrderTrackingReport(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, PurchaseOrderTrackingTotals Totals, IReadOnlyList<PurchaseOrderTrackingRow> Items);

/// <summary>PUR 擁有者報表來源：套目前公司、PUR.REPORT.VIEW 與資料範圍；BI（WU-BI-002c）只經此介面讀取。</summary>
public interface IPurchaseReportSource
{
    Task<PurchaseOrderTrackingReport> ReadOrderTrackingAsync(PurchaseOrderTrackingQuery query, CancellationToken token);
}
