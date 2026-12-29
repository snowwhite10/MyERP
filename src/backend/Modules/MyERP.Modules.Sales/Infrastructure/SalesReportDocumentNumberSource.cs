using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Sales.Infrastructure;

/// <summary>
/// SD 回答 BI 顯示用單號埠：FI 保存的 SD 來源（Invoice／Return）與 INV 異動帳的 SD 來源
/// （SALES_OUTBOUND＝出貨單、SALES_RETURN＝銷退單）對應 SD 自己的單號。只讀指定公司的單據。
/// </summary>
internal sealed class SalesReportDocumentNumberSource(MyErpDbContext db) : IReportDocumentNumberSource
{
    public const string InvoiceType = "Invoice";
    public const string ReturnType = "Return";

    public string SourceModule => SalesModuleContracts.ModuleCode;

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
                InvoiceType => await ReadAsync<SalesInvoice>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                ReturnType or ExternalInventorySourceTypes.SalesReturn => await ReadAsync<SalesReturn>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                ExternalInventorySourceTypes.SalesOutbound => await ReadAsync<SalesDelivery>(companyId, ids,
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
