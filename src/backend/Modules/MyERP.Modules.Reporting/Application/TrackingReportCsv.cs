using System.Globalization;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Export;

namespace MyERP.Modules.Reporting.Application;

/// <summary>Three-language, formula-safe order tracking rows. Quantities retain saved decimal precision.</summary>
public static class TrackingReportCsv
{
    private static readonly string[] PurchaseEn = ["Order no", "Order ID", "Date", "Status", "Line no", "Supplier code", "Supplier name", "Material code", "Material name", "Currency", "Ordered", "Posted received", "Posted returned", "Pending receipt", "Open", "Original gross"];
    private static readonly string[] PurchaseHant = ["訂單號", "訂單 ID", "日期", "狀態", "行號", "供應商代碼", "供應商名稱", "物料代碼", "物料名稱", "幣別", "訂購", "已過帳收貨", "已過帳退貨", "待審收貨", "未結", "原幣含稅金額"];
    private static readonly string[] PurchaseHans = ["订单号", "订单 ID", "日期", "状态", "行号", "供应商代码", "供应商名称", "物料代码", "物料名称", "币别", "订购", "已过账收货", "已过账退货", "待审收货", "未结", "原币含税金额"];
    private static readonly string[] SalesEn = ["Order no", "Order ID", "Date", "Status", "Line no", "Customer code", "Customer name", "Item code", "Item name", "Currency", "Ordered", "Posted delivered", "Posted returned", "Pending delivery", "Posted invoiced", "Open", "Original gross"];
    private static readonly string[] SalesHant = ["訂單號", "訂單 ID", "日期", "狀態", "行號", "客戶代碼", "客戶名稱", "商品代碼", "商品名稱", "幣別", "訂購", "已過帳出貨", "已過帳退貨", "待審出貨", "已過帳開票", "未結", "原幣含稅金額"];
    private static readonly string[] SalesHans = ["订单号", "订单 ID", "日期", "状态", "行号", "客户代码", "客户名称", "商品代码", "商品名称", "币别", "订购", "已过账出货", "已过账退货", "待审出货", "已过账开票", "未结", "原币含税金额"];

    public static string Header(bool sales, string language) => string.Join(',', ((sales, language) switch
    {
        (true, "en") => SalesEn, (true, "zh-Hans") => SalesHans, (true, _) => SalesHant,
        (false, "en") => PurchaseEn, (false, "zh-Hans") => PurchaseHans, _ => PurchaseHant
    }).Select(CsvExportWriter.Cell));

    private static string Status(string value, string language) => value switch
    {
        "Approved" => language switch { "en" => "Approved", "zh-Hans" => "已批准", _ => "已核准" },
        "Cancelled" => language switch { "en" => "Cancelled", "zh-Hans" => "已取消", _ => "已取消" },
        _ => CsvExportWriter.Cell(value)
    };

    public static string Purchase(PurchaseOrderTrackingRow r, string language)
    {
        var inv = CultureInfo.InvariantCulture;
        return string.Join(',', CsvExportWriter.Cell(r.DocumentNo), r.OrderId.ToString(inv),
            r.BusinessDate.ToString("yyyy-MM-dd", inv), Status(r.Status, language), r.LineNo.ToString(inv),
            CsvExportWriter.Cell(r.SupplierCode), CsvExportWriter.Cell(r.SupplierName),
            CsvExportWriter.Cell(r.MaterialCode), CsvExportWriter.Cell(r.MaterialName), CsvExportWriter.Cell(r.Currency),
            r.OrderedQuantity.ToString(inv), r.PostedReceived.ToString(inv), r.PostedReturned.ToString(inv),
            r.PendingReceipt.ToString(inv), r.OpenQuantity.ToString(inv), r.OriginalGross?.ToString(inv) ?? "");
    }

    public static string Sales(SalesOrderTrackingRow r, string language)
    {
        var inv = CultureInfo.InvariantCulture;
        return string.Join(',', CsvExportWriter.Cell(r.DocumentNo), r.OrderId.ToString(inv),
            r.BusinessDate.ToString("yyyy-MM-dd", inv), Status(r.Status, language), r.LineNo.ToString(inv),
            CsvExportWriter.Cell(r.CustomerCode), CsvExportWriter.Cell(r.CustomerName),
            CsvExportWriter.Cell(r.ItemCode), CsvExportWriter.Cell(r.ItemName), CsvExportWriter.Cell(r.Currency),
            r.OrderedQuantity.ToString(inv), r.PostedDelivered.ToString(inv), r.PostedReturned.ToString(inv),
            r.PendingDelivery.ToString(inv), r.PostedInvoiced.ToString(inv), r.OpenQuantity.ToString(inv),
            r.OriginalGross.ToString(inv));
    }
}
