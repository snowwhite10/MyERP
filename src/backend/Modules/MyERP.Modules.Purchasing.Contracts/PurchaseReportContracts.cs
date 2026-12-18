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
    public string? ContinuationToken { get; init; }
    public string? SourceSetToken { get; init; }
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
    int Page, int PageSize, PurchaseOrderTrackingTotals Totals, IReadOnlyList<PurchaseOrderTrackingRow> Items,
    string? NextToken = null, string? SourceSetToken = null);

/// <summary>PUR 擁有者報表來源：套目前公司、PUR.REPORT.VIEW 與資料範圍；BI（WU-BI-002c）只經此介面讀取。</summary>
public interface IPurchaseReportSource
{
    Task<PurchaseOrderTrackingReport> ReadOrderTrackingAsync(PurchaseOrderTrackingQuery query, CancellationToken token);
    Task<PurchaseDetailReport> ReadPurchaseDetailAsync(PurchaseMovementQuery query, CancellationToken token);
    Task<PurchaseSummaryReport<PurchaseProductSummaryRow>> ReadSummaryByProductAsync(PurchaseMovementQuery query,
        CancellationToken token);
    Task<PurchaseSummaryReport<PurchaseSupplierSummaryRow>> ReadSummaryBySupplierAsync(PurchaseMovementQuery query,
        CancellationToken token);
}

/// <summary>
/// WU-BI-002a2（REQ_F4117.1.2～4、ADR-241）：採購明細與匯總篩選。每個來源以自身業務日期（含首尾、必填、最多 366 天）篩選；
/// 供應商／物料 ID 須為正；排序固定，不接受 sort。
/// </summary>
public sealed record PurchaseMovementQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? Through { get; init; }
    public long? SupplierId { get; init; }
    public long? MaterialId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Sort { get; init; }
    public string? ContinuationToken { get; init; }
    public string? SourceSetToken { get; init; }
}

/// <summary>明細來源種類：Approved 訂單行、已過帳收貨行、已過帳退貨行。</summary>
public static class PurchaseMovementSourceTypes
{
    public const string Order = "Order";
    public const string Receipt = "Receipt";
    public const string Return = "Return";
}

/// <summary>
/// 一個採購來源行，每個保存來源只出現一次。<see cref="DocumentId"/>／<see cref="LineId"/> 是該來源（訂單／收貨／退貨）自身的不可變 ID；
/// <see cref="OrderLineId"/> 為來源訂單行，<see cref="ReceiptLineId"/> 為收貨行（訂單列為 null）。數量為物料基本單位；
/// <see cref="UnitPrice"/> 為訂單行保存單價；保存金額（原幣）只在訂單列，收貨／退貨列為 null（PUR 不為收貨／退貨保存商業金額）。
/// </summary>
public sealed record PurchaseDetailRow(string SourceType, long DocumentId, string? DocumentNo, DateOnly BusinessDate,
    string Status, long LineId, int LineNo, long OrderId, long OrderLineId, long? ReceiptLineId, long SupplierId,
    string? SupplierCode, string? SupplierName, string Currency, long MaterialId, string? MaterialCode,
    string? MaterialName, decimal Quantity, decimal UnitPrice, decimal? OriginalNet, decimal? OriginalTax,
    decimal? OriginalGross);

/// <summary>按幣別分開的訂單保存金額全集合計（不跨幣別相加）。</summary>
public sealed record PurchaseCurrencyTotal(string Currency, decimal OrderedNet, decimal OrderedTax, decimal OrderedGross);

/// <summary>全部合格來源（非目前頁）的計數與按幣別訂單金額；明細與兩個匯總使用同一合計，可互相對帳。</summary>
public sealed record PurchaseMovementTotals(int OrderLineCount, int ReceiptLineCount, int ReturnLineCount,
    IReadOnlyList<PurchaseCurrencyTotal> Currencies);

public sealed record PurchaseDetailReport(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, PurchaseMovementTotals Totals, IReadOnlyList<PurchaseDetailRow> Items,
    string? NextToken = null, string? SourceSetToken = null);

/// <summary>按物料＋幣別匯總（物料決定基本單位）；訂購／已過帳收貨／已過帳退貨數量分開，退貨不抵減收貨。</summary>
public sealed record PurchaseProductSummaryRow(long MaterialId, string? MaterialCode, string? MaterialName,
    string Currency, int OrderLineCount, int ReceiptLineCount, int ReturnLineCount, decimal OrderedQuantity,
    decimal PostedReceivedQuantity, decimal PostedReturnedQuantity, decimal OrderedNet, decimal OrderedTax,
    decimal OrderedGross);

/// <summary>按供應商＋幣別匯總；數量跨物料單位，不加總。停用供應商以保存代碼名稱顯示。</summary>
public sealed record PurchaseSupplierSummaryRow(long SupplierId, string? SupplierCode, string? SupplierName,
    string Currency, int OrderLineCount, int ReceiptLineCount, int ReturnLineCount, decimal OrderedNet,
    decimal OrderedTax, decimal OrderedGross);

/// <summary><see cref="TotalCount"/> 為分組數；<see cref="Totals"/> 與同篩選的明細合計相同。</summary>
public sealed record PurchaseSummaryReport<TRow>(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, PurchaseMovementTotals Totals, IReadOnlyList<TRow> Items,
    string? NextToken = null, string? SourceSetToken = null);
