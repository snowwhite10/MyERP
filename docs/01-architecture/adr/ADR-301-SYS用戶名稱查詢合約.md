# ADR-301：SYS 用戶名稱查詢合約

日期：2026-12-29
狀態：Accepted
工作單元：人手指示（SDS 截圖檢查後處理高優先：採購畫面顯示內部 ID）

## 背景

採購請購單清單（介面 3.8）的請購人欄與篩選只顯示用戶 ID（例如「1」）。PUR 不可直接讀 SYS 用戶表（ADR-003），而 System.Contracts 先前沒有供其他模組查用戶名稱的介面；審批歷史只在 SYS 模組內部用 `SystemQueries.UsernamesAsync` 批次取名稱。

## 決定

1. System.Contracts 新增 `IUserNameLookup.UsernamesAsync(userIds)`：一次批次查詢，回傳 ID → 帳號名稱；已停用或已刪除的用戶仍回傳名稱，讓歷史單據可讀；不存在的 ID 不在結果內；空集合不查資料庫。
2. SYS 以 `UserNameLookup` 實作，沿用審批歷史的同一查詢，必須在公司上下文內呼叫（沒有公司時回 403）。
3. 呼叫端只可傳入自己已授權單據上的用戶 ID，不提供列舉或搜尋用戶的能力。
4. PUR 引用 System.Contracts：請購單清單與明細回傳 `requesterName`；新增 `GET /api/v1/pur/requisitions/requester-options`（PUR.REQUISITION.VIEW），只列出用戶可見請購單上出現過的請購人，供篩選下拉使用。名稱查不到時前端顯示 `#id`。

## 影響

- 其他模組要顯示單據上的用戶時，應改用此合約，而不是各自查詢或只顯示 ID。
- PUR 專案加入 System.Contracts 引用後，`System.` 在 PUR 內可能解析到 `MyERP.Modules.System` 命名空間，需要時寫 `global::System`。
- CSV 匯出仍輸出請購人 ID（欄名「Requester ID」），不受影響。
