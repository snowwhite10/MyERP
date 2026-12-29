# ADR-302：MD 稅率代碼查詢合約

日期：2026-12-29
狀態：Accepted
工作單元：人手指示（處理採購畫面剩餘的內部 ID）

## 背景

採購報價（介面 3.14）與報價比較（介面 3.15）的稅率欄只保存稅率 ID，畫面顯示「#2」。報價上下文雖有稅率選項，但只給有 PUR.QUOTATION.QUOTE 權限的用戶，且只含目前有效的稅率；比較頁沒有任何稅率代碼來源。PUR 不可直接讀 MD 稅率表（ADR-003），MasterData.Contracts 先前只有標示給銷售使用的選項介面。

## 決定

1. MasterData.Contracts 新增 `ITaxRateCodeLookup.CodesAsync(rateIds)`，回傳稅率 ID → `TaxRateCodeReference(RateId, Code, Name, RatePercent)`。
2. 只按 ID 批次查目前公司，公司條件明確寫在查詢內；已停用稅別與已刪除稅率仍返回，讓歷史單據可讀；他公司或不存在的 ID 不在結果內；空集合不查資料庫；沒有公司上下文時回 403 `COMMON.COMPANY.ACCESS_DENIED`。
3. 不提供列表或搜尋，呼叫端只可傳入自己已授權單據上的稅率 ID。
4. PUR 報價明細行回傳 `taxRateCode`，比較的每個報價回傳 `taxRateCode`；查不到時前端顯示 `#id`。

## 影響

- 與 ADR-301（SYS 用戶名稱查詢）同一模式：其他模組要顯示單據上保存的稅率時，改用此合約。
- `QuotationComparisonService` 以選用建構參數接收此介面，`RfqAwardService` 內手動建構的路徑不受影響。
