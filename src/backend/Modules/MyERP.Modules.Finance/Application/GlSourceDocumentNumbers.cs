using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// 已保存 GL 來源鍵（模組＋類型＋ID）的顯示用單號：按擁有模組分組，經各模組實作的
/// <see cref="IReportDocumentNumberSource"/> 取得（FI 自己的單據讀 FI 資料表；SD／PUR 等由擁有模組回答），
/// FI 不讀其他模組的資料表。找不到（期初資金、示範傳票、已不存在的單據）的鍵不在結果中，畫面改顯示來源類型名稱。
/// 只解析目前公司；單號僅供顯示，不作任何過帳判斷。
/// </summary>
public sealed class GlSourceDocumentNumbers(MyErpDbContext db, IEnumerable<IReportDocumentNumberSource> sources)
{
    public async Task<IReadOnlyDictionary<ReportDocumentRef, string>> GetAsync(
        IEnumerable<ReportDocumentRef> documents, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var result = new Dictionary<ReportDocumentRef, string>();
        if (db.CurrentCompanyId is not { } companyId || companyId <= 0) return result;
        var wanted = documents.Where(x => x.SourceId > 0).Distinct().ToArray();
        if (wanted.Length == 0) return result;
        foreach (var source in sources)
        {
            var own = wanted.Where(x => x.SourceModule == source.SourceModule).ToArray();
            if (own.Length == 0) continue;
            foreach (var (key, number) in await source.GetDocumentNumbersAsync(companyId, own, token))
                if (own.Contains(key) && !string.IsNullOrWhiteSpace(number)) result[key] = number;
        }
        return result;
    }
}
