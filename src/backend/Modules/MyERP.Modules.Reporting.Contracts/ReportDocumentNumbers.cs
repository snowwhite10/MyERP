namespace MyERP.Modules.Reporting.Contracts;

/// <summary>
/// 報表列指向的一張來源單據：擁有模組代碼（FI／SD／PUR／INV）、來源類型（GL 或 INV 異動帳保存的類型字串）與單據 ID。
/// </summary>
public sealed record ReportDocumentRef(string SourceModule, string SourceType, long SourceId);

/// <summary>
/// BI 定義、由擁有模組實作的顯示用單號埠：BI 報表列只保存來源類型＋ID 時，經此取得擁有模組自己的單號，
/// BI 不讀其他模組的資料表。只回傳指定公司、本模組認得的單據；不認得、不存在或他公司的 ID 不在結果中
/// （畫面改顯示來源類型名稱）。單號僅供顯示，不作任何業務判斷。
/// </summary>
public interface IReportDocumentNumberSource
{
    /// <summary>本實作負責的模組代碼，與 <see cref="ReportDocumentRef.SourceModule"/> 比對。</summary>
    string SourceModule { get; }

    Task<IReadOnlyDictionary<ReportDocumentRef, string>> GetDocumentNumbersAsync(long companyId,
        IReadOnlyCollection<ReportDocumentRef> documents, CancellationToken cancellationToken = default);
}
