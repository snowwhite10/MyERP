using MyERP.Shared.Export;

namespace MyERP.Modules.Reporting.Application;

/// <summary>Which PUR movement view a frozen export writes.</summary>
public enum PurchaseExportView
{
    Detail,
    ByProduct,
    BySupplier
}

/// <summary>
/// BI purchase report CSV wording in zh-Hant (default) / zh-Hans / en (MASTER_PROMPT 9.1, ADR-267). Titles, source
/// types, statuses and the per-currency total row follow the request language; dates stay ISO and numbers invariant.
/// Unknown PUR codes are written as their formula-safe code.
/// </summary>
public static class PurchaseReportCsv
{
    private static readonly string[] DetailHant =
    [
        "來源類型", "單號", "單據 ID", "業務日期", "狀態", "行號", "供應商代碼", "供應商名稱", "物料代碼", "物料名稱",
        "數量", "單價", "幣別", "未稅金額", "稅額", "含稅金額"
    ];

    private static readonly string[] DetailHans =
    [
        "来源类型", "单号", "单据 ID", "业务日期", "状态", "行号", "供应商代码", "供应商名称", "物料代码", "物料名称",
        "数量", "单价", "币别", "未税金额", "税额", "含税金额"
    ];

    private static readonly string[] DetailEn =
    [
        "Source type", "Document no", "Document ID", "Business date", "Status", "Line no", "Supplier code",
        "Supplier name", "Material code", "Material name", "Quantity", "Unit price", "Currency", "Original net",
        "Original tax", "Original gross"
    ];

    private static readonly string[] ProductHant =
    [
        "物料代碼", "物料名稱", "幣別", "訂單行數", "收貨行數", "退貨行數", "訂購數量", "已過帳收貨數量", "已過帳退貨數量",
        "訂購未稅金額", "訂購稅額", "訂購含稅金額"
    ];

    private static readonly string[] ProductHans =
    [
        "物料代码", "物料名称", "币别", "订单行数", "收货行数", "退货行数", "订购数量", "已过账收货数量", "已过账退货数量",
        "订购未税金额", "订购税额", "订购含税金额"
    ];

    private static readonly string[] ProductEn =
    [
        "Material code", "Material name", "Currency", "Order lines", "Receipt lines", "Return lines",
        "Ordered quantity", "Posted received quantity", "Posted returned quantity", "Ordered net", "Ordered tax",
        "Ordered gross"
    ];

    private static readonly string[] SupplierHant =
        ["供應商代碼", "供應商名稱", "幣別", "訂單行數", "收貨行數", "退貨行數", "訂購未稅金額", "訂購稅額", "訂購含稅金額"];

    private static readonly string[] SupplierHans =
        ["供应商代码", "供应商名称", "币别", "订单行数", "收货行数", "退货行数", "订购未税金额", "订购税额", "订购含税金额"];

    private static readonly string[] SupplierEn =
    [
        "Supplier code", "Supplier name", "Currency", "Order lines", "Receipt lines", "Return lines", "Ordered net",
        "Ordered tax", "Ordered gross"
    ];

    public static IReadOnlyList<string> Headers(PurchaseExportView view, string language) => (view, language) switch
    {
        (PurchaseExportView.Detail, "zh-Hans") => DetailHans,
        (PurchaseExportView.Detail, "en") => DetailEn,
        (PurchaseExportView.Detail, _) => DetailHant,
        (PurchaseExportView.ByProduct, "zh-Hans") => ProductHans,
        (PurchaseExportView.ByProduct, "en") => ProductEn,
        (PurchaseExportView.ByProduct, _) => ProductHant,
        (_, "zh-Hans") => SupplierHans,
        (_, "en") => SupplierEn,
        _ => SupplierHant
    };

    public static string HeaderLine(PurchaseExportView view, string language) =>
        string.Join(',', Headers(view, language).Select(CsvExportWriter.Cell));

    /// <summary>First cell of each per-currency total row.</summary>
    public static string TotalText(string language) => language switch
    {
        "zh-Hans" => "合计",
        "en" => "Total",
        _ => "合計"
    };

    /// <summary>Same wording as the PUR documents; the result is already a safe CSV cell.</summary>
    public static string SourceTypeCell(string sourceType, string language) => (sourceType, language) switch
    {
        ("Order", "en") => "Purchase order",
        ("Order", "zh-Hans") => "采购订单",
        ("Order", _) => "採購訂單",
        ("Receipt", "en") => "Receipt",
        ("Receipt", "zh-Hans") => "收货",
        ("Receipt", _) => "收貨",
        ("Return", "en") => "Return",
        ("Return", "zh-Hans") => "退货",
        ("Return", _) => "退貨",
        _ => CsvExportWriter.Cell(sourceType)
    };

    /// <summary>Detail rows are Approved orders or Posted receipts/returns; anything else keeps its safe code.</summary>
    public static string StatusCell(string status, string language) => (status, language) switch
    {
        ("Approved", "en") => "Approved",
        ("Approved", "zh-Hans") => "已核准",
        ("Approved", _) => "已核准",
        ("Posted", "en") => "Posted",
        ("Posted", "zh-Hans") => "已过账",
        ("Posted", _) => "已過帳",
        _ => CsvExportWriter.Cell(status)
    };
}
