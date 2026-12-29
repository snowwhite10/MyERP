using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Purchasing.Infrastructure;

/// <summary>
/// PUR 回答 BI 顯示用單號埠：FI 保存的 PUR 來源（PurchaseInvoice＝供應商發票號碼）與 INV 異動帳的 PUR 來源
/// （PURCHASE_INBOUND＝收貨單、PURCHASE_RETURN＝退貨單）對應 PUR 自己的單號。只讀指定公司的單據。
/// </summary>
internal sealed class PurchaseReportDocumentNumberSource(MyErpDbContext db) : IReportDocumentNumberSource
{
    public const string PurchaseInvoiceType = "PurchaseInvoice";

    public string SourceModule => PurchasingModuleContracts.ModuleCode;

    public async Task<IReadOnlyDictionary<ReportDocumentRef, string>> GetDocumentNumbersAsync(long companyId,
        IReadOnlyCollection<ReportDocumentRef> documents, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var result = new Dictionary<ReportDocumentRef, string>();
        if (companyId <= 0 || db.CurrentCompanyId != companyId) return result;
        foreach (var group in documents.Where(x => x.SourceModule == SourceModule && x.SourceId > 0)
                     .GroupBy(x => x.SourceType, StringComparer.Ordinal))
        {
            var ids = group.Select(x => x.SourceId).Distinct().ToArray();
            var numbers = group.Key switch
            {
                PurchaseInvoiceType => await ReadAsync<PurchaseInvoice>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.SupplierInvoiceNumber), cancellationToken),
                ExternalInventorySourceTypes.PurchaseInbound => await ReadAsync<PurchaseReceiptSource>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                ExternalInventorySourceTypes.PurchaseReturn => await ReadAsync<PurchaseReturn>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                _ => []
            };
            foreach (var row in numbers.Where(x => !string.IsNullOrWhiteSpace(x.Number)))
                result[new ReportDocumentRef(SourceModule, group.Key, row.Id)] = row.Number!;
        }
        return result;
    }

    private Task<List<DocumentNumber>> ReadAsync<T>(long companyId, long[] ids,
        Expression<Func<T, DocumentNumber>> select, CancellationToken cancellationToken) where T : BusinessEntity =>
        db.Set<T>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && ids.Contains(x.Id)).Select(select).ToListAsync(cancellationToken);

    private sealed record DocumentNumber(long Id, string? Number);
}
