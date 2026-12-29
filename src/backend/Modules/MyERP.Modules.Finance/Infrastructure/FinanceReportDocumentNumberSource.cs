using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>
/// FI 回答 BI 顯示用單號埠：GL 來源類型（現金帳、對帳單等報表列保存的 FI 來源）對應 FI 自己的單據單號。
/// 期初資金（CashOpening）沒有單號，不在結果中，畫面改顯示來源類型名稱。只讀指定公司的單據。
/// </summary>
internal sealed class FinanceReportDocumentNumberSource(MyErpDbContext db) : IReportDocumentNumberSource
{
    public string SourceModule => FinanceModuleContracts.ModuleCode;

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
                CollectionReceipt.SalesCollectionType => await ReadAsync<CollectionReceiptDocument>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                CollectionSettlement.CollectionWriteOffType => await ReadAsync<CollectionSettlementDocument>(companyId,
                    ids, x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                OtherCollectionSource.CollectionType => await ReadAsync<OtherCollectionDocument>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                OtherPaymentSource.PaymentType => await ReadAsync<OtherPaymentDocument>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                PurchasePaymentSource.PaymentType => await ReadAsync<PurchasePaymentDocument>(companyId, ids,
                    x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                PurchasePaymentSettlement.SettlementType => await ReadAsync<PurchasePaymentSettlementDocument>(
                    companyId, ids, x => new DocumentNumber(x.Id, x.DocumentNo), cancellationToken),
                "PurchaseCredit" => await ReadAsync<PurchaseCreditDocument>(companyId, ids,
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
