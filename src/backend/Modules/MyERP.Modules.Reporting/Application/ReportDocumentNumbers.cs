using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Security;

namespace MyERP.Modules.Reporting.Application;

/// <summary>
/// BI 報表列的顯示單號：把一頁列的來源（模組＋類型＋ID）按擁有模組分組，經各模組實作的
/// <see cref="IReportDocumentNumberSource"/> 取得單號（BI 不讀其他模組資料表）。只解析目前公司；
/// 找不到的來源不在結果中，畫面改顯示來源類型名稱。單號只供顯示，不影響金額、排序或合計。
/// </summary>
public sealed class ReportDocumentNumbers(IEnumerable<IReportDocumentNumberSource> sources, ICurrentCompany company)
{
    public async Task<IReadOnlyDictionary<ReportDocumentRef, string>> ResolveAsync(
        IEnumerable<ReportDocumentRef> documents, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<ReportDocumentRef, string>();
        if (company.CompanyId is not { } companyId || companyId <= 0) return result;
        var wanted = documents.Where(x => x.SourceId > 0 && !string.IsNullOrEmpty(x.SourceModule)
            && !string.IsNullOrEmpty(x.SourceType)).Distinct().ToArray();
        if (wanted.Length == 0) return result;
        foreach (var source in sources)
        {
            var own = wanted.Where(x => x.SourceModule == source.SourceModule).ToArray();
            if (own.Length == 0) continue;
            var numbers = await source.GetDocumentNumbersAsync(companyId, own, cancellationToken);
            foreach (var (key, number) in numbers)
                if (own.Contains(key) && !string.IsNullOrWhiteSpace(number)) result[key] = number;
        }
        return result;
    }

    /// <summary>
    /// INV 異動帳的來源類型屬於哪個擁有模組：收貨／採購退貨屬 PUR、出貨／銷退屬 SD，其餘為 INV 自有單據。
    /// </summary>
    public static string InventorySourceModule(string sourceType) => sourceType switch
    {
        "PURCHASE_INBOUND" or "PURCHASE_RETURN" => "PUR",
        "SALES_OUTBOUND" or "SALES_RETURN" => "SD",
        _ => "INV"
    };

    /// <summary>客戶對帳單列只保存模組與異動種類：SD 發票（Charge）、SD 銷退（Credit）、FI 收款沖銷（Allocation）。</summary>
    public static string? CustomerStatementSourceType(string sourceModule, string movementKind) =>
        (sourceModule, movementKind) switch
        {
            ("SD", "Charge") => "Invoice",
            ("SD", "Credit") => "Return",
            ("FI", "Allocation") => "CollectionWriteOff",
            _ => null
        };

    /// <summary>供應商對帳單列：PUR 採購發票（Charge）、FI 付款沖銷（Allocation）。</summary>
    public static string? SupplierStatementSourceType(string sourceModule, string movementKind) =>
        (sourceModule, movementKind) switch
        {
            ("PUR", "Charge") => "PurchaseInvoice",
            ("FI", "Allocation") => "PaymentWriteOff",
            _ => null
        };
}
