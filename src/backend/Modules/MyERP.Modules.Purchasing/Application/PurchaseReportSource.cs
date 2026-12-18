using MyERP.Modules.Purchasing.Contracts;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>PUR 擁有者報表來源（ADR-240／241）：BI 與 PUR 報表 API 只經此 Contracts 介面讀取。</summary>
public sealed class PurchaseReportSource(PurchaseOrderTrackingReportService tracking,
    PurchaseMovementReportService movements) : IPurchaseReportSource
{
    public Task<PurchaseOrderTrackingReport> ReadOrderTrackingAsync(PurchaseOrderTrackingQuery query,
        CancellationToken token) => tracking.ReadOrderTrackingAsync(query, token);

    public Task<PurchaseDetailReport> ReadPurchaseDetailAsync(PurchaseMovementQuery query, CancellationToken token) =>
        movements.ReadDetailAsync(query, token);

    public Task<PurchaseSummaryReport<PurchaseProductSummaryRow>> ReadSummaryByProductAsync(
        PurchaseMovementQuery query, CancellationToken token) => movements.ReadByProductAsync(query, token);

    public Task<PurchaseSummaryReport<PurchaseSupplierSummaryRow>> ReadSummaryBySupplierAsync(
        PurchaseMovementQuery query, CancellationToken token) => movements.ReadBySupplierAsync(query, token);
}
