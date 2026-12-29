using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Application;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Domain;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Inventory.Infrastructure;

/// <summary>
/// INV 回答 BI 顯示用單號埠：INV 異動帳自有來源類型對應 INV 單據單號。期初庫存批次沒有單號，不在結果中
/// （畫面改顯示來源類型名稱）；PUR／SD 外部來源由各自模組回答。只讀指定公司的單據。
/// </summary>
internal sealed class InventoryReportDocumentNumberSource(MyErpDbContext db) : IReportDocumentNumberSource
{
    public string SourceModule => InventoryModuleContracts.ModuleCode;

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
                OtherReceiptService.SourceType => await ReadAsync<OtherReceipt>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                OtherIssueService.SourceType => await ReadAsync<OtherIssue>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                TransferService.SourceType => await ReadAsync<Transfer>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                StocktakeService.SourceType => await ReadAsync<Stocktake>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                AssemblyService.SourceType => await ReadAsync<Assembly>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                DisassemblyService.SourceType => await ReadAsync<Disassembly>(companyId, ids,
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
