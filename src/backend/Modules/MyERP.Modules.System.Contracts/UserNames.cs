namespace MyERP.Modules.System.Contracts;

/// <summary>
/// 其他模組顯示單據上保存的用戶 ID（例如請購人）時，經此介面向 SYS 取得帳號名稱，不直接讀 SYS 用戶表（ADR-003）。
/// 已停用或已刪除的用戶仍返回名稱，讓歷史單據保持可讀；不存在的 ID 不在結果內。呼叫端只可傳入已授權單據上的 ID。
/// </summary>
public interface IUserNameLookup
{
    /// <summary>一次批次查詢；空集合不查資料庫。</summary>
    Task<IReadOnlyDictionary<long, string>> UsernamesAsync(IReadOnlyCollection<long> userIds,
        CancellationToken cancellationToken = default);
}
