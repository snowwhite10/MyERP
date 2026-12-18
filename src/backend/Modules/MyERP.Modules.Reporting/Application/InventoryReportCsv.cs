using MyERP.Shared.Export;

namespace MyERP.Modules.Reporting.Application;

/// <summary>Which INV flow view a frozen export writes.</summary>
public enum InventoryExportView
{
    Detail,
    Balance,
    Summary
}

/// <summary>
/// BI inventory report CSV wording in zh-Hant (default) / zh-Hans / en (MASTER_PROMPT 9.1, ADR-269). Titles, INV
/// source types, directions and the negative-closing flag follow the request language; dates stay ISO and base-unit
/// quantities invariant. The INV contract carries item/warehouse/location IDs only, so the file does too. Unknown
/// source types or directions are written as their formula-safe code.
/// </summary>
public static class InventoryReportCsv
{
    private static readonly string[] DetailHant =
        ["來源類型", "異動 ID", "來源單據 ID", "來源行號", "方向", "物料 ID", "倉庫 ID", "儲位 ID", "數量", "業務日期", "過帳時間"];

    private static readonly string[] DetailHans =
        ["来源类型", "异动 ID", "来源单据 ID", "来源行号", "方向", "物料 ID", "仓库 ID", "储位 ID", "数量", "业务日期", "过账时间"];

    private static readonly string[] DetailEn =
    [
        "Source type", "Movement ID", "Source ID", "Source line no", "Direction", "Item ID", "Warehouse ID",
        "Location ID", "Quantity", "Business date", "Posted at"
    ];

    private static readonly string[] BalanceHant =
        ["物料 ID", "倉庫 ID", "儲位 ID", "期初數量", "入庫數量", "出庫數量", "期末數量", "負結存"];

    private static readonly string[] BalanceHans =
        ["物料 ID", "仓库 ID", "储位 ID", "期初数量", "入库数量", "出库数量", "期末数量", "负结存"];

    private static readonly string[] BalanceEn =
    [
        "Item ID", "Warehouse ID", "Location ID", "Opening quantity", "Inbound quantity", "Outbound quantity",
        "Closing quantity", "Negative closing"
    ];

    private static readonly string[] SummaryHant = ["物料 ID", "倉庫 ID", "儲位 ID", "方向", "異動筆數", "數量"];
    private static readonly string[] SummaryHans = ["物料 ID", "仓库 ID", "储位 ID", "方向", "异动笔数", "数量"];
    private static readonly string[] SummaryEn =
        ["Item ID", "Warehouse ID", "Location ID", "Direction", "Movement count", "Quantity"];

    public static IReadOnlyList<string> Headers(InventoryExportView view, string language) => (view, language) switch
    {
        (InventoryExportView.Detail, "zh-Hans") => DetailHans,
        (InventoryExportView.Detail, "en") => DetailEn,
        (InventoryExportView.Detail, _) => DetailHant,
        (InventoryExportView.Balance, "zh-Hans") => BalanceHans,
        (InventoryExportView.Balance, "en") => BalanceEn,
        (InventoryExportView.Balance, _) => BalanceHant,
        (_, "zh-Hans") => SummaryHans,
        (_, "en") => SummaryEn,
        _ => SummaryHant
    };

    public static string HeaderLine(InventoryExportView view, string language) =>
        string.Join(',', Headers(view, language).Select(CsvExportWriter.Cell));

    /// <summary>INV ledger source types (internal documents and PUR/SD postings). Result is a safe CSV cell.</summary>
    public static string SourceTypeCell(string sourceType, string language) => (sourceType, language) switch
    {
        ("PURCHASE_INBOUND", "en") => "Purchase receipt",
        ("PURCHASE_INBOUND", "zh-Hans") => "采购收货",
        ("PURCHASE_INBOUND", _) => "採購收貨",
        ("PURCHASE_RETURN", "en") => "Purchase return",
        ("PURCHASE_RETURN", "zh-Hans") => "采购退货",
        ("PURCHASE_RETURN", _) => "採購退貨",
        ("SALES_OUTBOUND", "en") => "Sales outbound",
        ("SALES_OUTBOUND", "zh-Hans") => "销售出库",
        ("SALES_OUTBOUND", _) => "銷售出庫",
        ("SALES_RETURN", "en") => "Sales return",
        ("SALES_RETURN", "zh-Hans") => "销售退货",
        ("SALES_RETURN", _) => "銷售退貨",
        ("OPENING_STOCK", "en") => "Opening stock",
        ("OPENING_STOCK", "zh-Hans") => "期初库存",
        ("OPENING_STOCK", _) => "期初庫存",
        ("OTHER_RECEIPT", "en") => "Other receipt",
        ("OTHER_RECEIPT", "zh-Hans") => "其他入库",
        ("OTHER_RECEIPT", _) => "其他入庫",
        ("OTHER_ISSUE", "en") => "Other issue",
        ("OTHER_ISSUE", "zh-Hans") => "其他出库",
        ("OTHER_ISSUE", _) => "其他出庫",
        ("TRANSFER", "en") => "Stock transfer",
        ("TRANSFER", "zh-Hans") => "库存调拨",
        ("TRANSFER", _) => "庫存調撥",
        ("STOCKTAKE", "en") => "Stocktake",
        ("STOCKTAKE", "zh-Hans") => "盘点",
        ("STOCKTAKE", _) => "盤點",
        ("ASSEMBLY", "en") => "Assembly",
        ("ASSEMBLY", "zh-Hans") => "组装",
        ("ASSEMBLY", _) => "組裝",
        ("DISASSEMBLY", "en") => "Disassembly",
        ("DISASSEMBLY", _) => "拆卸",
        _ => CsvExportWriter.Cell(sourceType)
    };

    /// <summary>INV direction <c>In</c>/<c>Out</c>; result is a safe CSV cell.</summary>
    public static string DirectionCell(string direction, string language) => (direction, language) switch
    {
        ("In", "en") => "In",
        ("In", "zh-Hans") => "入库",
        ("In", _) => "入庫",
        ("Out", "en") => "Out",
        ("Out", "zh-Hans") => "出库",
        ("Out", _) => "出庫",
        _ => CsvExportWriter.Cell(direction)
    };

    /// <summary>Negative-closing flag.</summary>
    public static string YesNo(bool value, string language) => (value, language) switch
    {
        (true, "en") => "Yes",
        (false, "en") => "No",
        (true, _) => "是",
        _ => "否"
    };
}
