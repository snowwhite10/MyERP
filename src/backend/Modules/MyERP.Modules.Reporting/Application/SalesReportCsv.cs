using MyERP.Shared.Export;

namespace MyERP.Modules.Reporting.Application;

/// <summary>Which SD movement view a frozen export writes.</summary>
public enum SalesExportView
{
    Detail,
    ByProduct,
    ByClient
}

/// <summary>
/// BI sales report CSV wording in zh-Hant (default) / zh-Hans / en (MASTER_PROMPT 9.1, ADR-268). Titles, the four SD
/// source types and the total rows follow the request language with the SD screens' terms; dates stay ISO and numbers
/// invariant. Unknown SD source types are written as their formula-safe code.
/// </summary>
public static class SalesReportCsv
{
    private static readonly string[] DetailHant =
    [
        "來源類型", "單號", "單據 ID", "業務日期", "行號", "客戶代碼", "客戶名稱", "物料代碼", "物料名稱", "數量", "幣別",
        "未稅金額", "稅額", "含稅金額"
    ];

    private static readonly string[] DetailHans =
    [
        "来源类型", "单号", "单据 ID", "业务日期", "行号", "客户代码", "客户名称", "物料代码", "物料名称", "数量", "币别",
        "未税金额", "税额", "含税金额"
    ];

    private static readonly string[] DetailEn =
    [
        "Source type", "Document no", "Document ID", "Business date", "Line no", "Customer code", "Customer name",
        "Item code", "Item name", "Quantity", "Currency", "Original net", "Original tax", "Original gross"
    ];

    private static readonly string[] AmountsHant =
    [
        "訂購未稅金額", "訂購稅額", "訂購含稅金額", "退貨未稅金額", "退貨稅額", "退貨含稅金額", "發票未稅金額", "發票稅額",
        "發票含稅金額"
    ];

    private static readonly string[] AmountsHans =
    [
        "订购未税金额", "订购税额", "订购含税金额", "退货未税金额", "退货税额", "退货含税金额", "发票未税金额", "发票税额",
        "发票含税金额"
    ];

    private static readonly string[] AmountsEn =
    [
        "Ordered net", "Ordered tax", "Ordered gross", "Returned net", "Returned tax", "Returned gross",
        "Invoiced net", "Invoiced tax", "Invoiced gross"
    ];

    private static readonly string[] CountsHant = ["訂單行數", "出庫行數", "退貨行數", "發票行數"];
    private static readonly string[] CountsHans = ["订单行数", "出库行数", "退货行数", "发票行数"];
    private static readonly string[] CountsEn = ["Order lines", "Outbound lines", "Return lines", "Invoice lines"];

    private static readonly string[] ProductHant =
    [
        "物料代碼", "物料名稱", "幣別", .. CountsHant, "訂購數量", "已過帳出庫數量", "已過帳退貨數量", "已過帳開票數量",
        .. AmountsHant
    ];

    private static readonly string[] ProductHans =
    [
        "物料代码", "物料名称", "币别", .. CountsHans, "订购数量", "已过账出库数量", "已过账退货数量", "已过账开票数量",
        .. AmountsHans
    ];

    private static readonly string[] ProductEn =
    [
        "Item code", "Item name", "Currency", .. CountsEn, "Ordered quantity", "Posted outbound quantity",
        "Posted returned quantity", "Posted invoiced quantity", .. AmountsEn
    ];

    private static readonly string[] ClientHant = ["客戶代碼", "客戶名稱", "幣別", .. CountsHant, .. AmountsHant];
    private static readonly string[] ClientHans = ["客户代码", "客户名称", "币别", .. CountsHans, .. AmountsHans];
    private static readonly string[] ClientEn = ["Customer code", "Customer name", "Currency", .. CountsEn, .. AmountsEn];

    public static IReadOnlyList<string> Headers(SalesExportView view, string language) => (view, language) switch
    {
        (SalesExportView.Detail, "zh-Hans") => DetailHans,
        (SalesExportView.Detail, "en") => DetailEn,
        (SalesExportView.Detail, _) => DetailHant,
        (SalesExportView.ByProduct, "zh-Hans") => ProductHans,
        (SalesExportView.ByProduct, "en") => ProductEn,
        (SalesExportView.ByProduct, _) => ProductHant,
        (_, "zh-Hans") => ClientHans,
        (_, "en") => ClientEn,
        _ => ClientHant
    };

    public static string HeaderLine(SalesExportView view, string language) =>
        string.Join(',', Headers(view, language).Select(CsvExportWriter.Cell));

    /// <summary>First cell of each summary per-currency total row (ordered, returned and invoiced amounts together).</summary>
    public static string TotalText(string language) => language switch
    {
        "zh-Hans" => "合计",
        "en" => "Total",
        _ => "合計"
    };

    /// <summary>Detail has one amount triple, so each currency gets an ordered, a returned and an invoiced total row.</summary>
    public static string OrderedTotalText(string language) => language switch
    {
        "zh-Hans" => "订购合计",
        "en" => "Ordered total",
        _ => "訂購合計"
    };

    public static string ReturnedTotalText(string language) => language switch
    {
        "zh-Hans" => "退货合计",
        "en" => "Returned total",
        _ => "退貨合計"
    };

    public static string InvoicedTotalText(string language) => language switch
    {
        "zh-Hans" => "发票合计",
        "en" => "Invoiced total",
        _ => "發票合計"
    };

    /// <summary>Same wording as the SD menu; detail rows are Approved orders and Posted outbound/return/invoice lines.
    /// The result is already a safe CSV cell.</summary>
    public static string SourceTypeCell(string sourceType, string language) => (sourceType, language) switch
    {
        ("Order", "en") => "Sales order",
        ("Order", "zh-Hans") => "销售订单",
        ("Order", _) => "銷售訂單",
        ("Delivery", "en") => "Sales outbound",
        ("Delivery", "zh-Hans") => "销售出库",
        ("Delivery", _) => "銷售出庫",
        ("Return", "en") => "Sales return",
        ("Return", "zh-Hans") => "销售退货",
        ("Return", _) => "銷售退貨",
        ("Invoice", "en") => "Sales invoice",
        ("Invoice", "zh-Hans") => "销售发票",
        ("Invoice", _) => "銷售發票",
        _ => CsvExportWriter.Cell(sourceType)
    };
}
