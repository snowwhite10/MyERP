namespace MyERP.Modules.MasterData.Contracts;

/// <summary>已保存單據引用的稅率 ID 的顯示資料：稅別代碼、名稱與該稅率百分比。</summary>
public sealed record TaxRateCodeReference(long RateId, string Code, string Name, decimal RatePercent);

/// <summary>
/// 其他模組顯示單據上保存的稅率 ID（例如 PUR 報價行、比價）時，經此介面批次取得稅別代碼，不直接讀 MD 稅率表。
/// 只按 ID 查目前公司；已停用稅別或已刪除稅率仍返回，讓歷史單據保持可讀；他公司或不存在的 ID 不在結果內。
/// 不提供列表或搜尋，呼叫端只可傳入已授權單據上的 ID。
/// </summary>
public interface ITaxRateCodeLookup
{
    /// <summary>一次批次查詢；空集合不查資料庫。</summary>
    Task<IReadOnlyDictionary<long, TaxRateCodeReference>> CodesAsync(IReadOnlyCollection<long> rateIds,
        CancellationToken token = default);
}
