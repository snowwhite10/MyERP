# ADR-286：BI 現金銀行報表門面與頁面（介面 7.17）

日期：2026-12-19T15:27:16+08:00
狀態：Accepted
工作單元：WU-FI-010b1

## 背景

WU-FI-010b（BI 現金銀行報表，REQ_F4117.5.1、介面 4.4.1.7.17）預估超過一輪，依 MASTER_PROMPT 第 1 節先在 backlog 拆為 010b1（BI HTTP＋三語亮暗頁面）與 010b2（匯出＋Playwright QA）。FI 已在 ADR-285 交付 `IFinanceCashBookSource.ReadPageAsync`：第一頁凍結一個 SQL Snapshot 截點 10 分鐘，續頁只能用順向 `nextToken`，每頁重查 `CM.CASH_BOOK.VIEW`、MD 帳戶可見性與本位幣。

## 決定

1. **BI 門面**：`GET /api/v1/bi/reports/cash-book`（`ReportingCashBookController`），參數與 FI 相同（`fundAccountId`、`from`、`through`、`pageSize` 預設 50／1–200、`continuationToken`），原樣回傳 `FinanceCashBookPage`。需要 BI 新權限 `BI.CASH_BOOK.VIEW` 與 FI `CM.CASH_BOOK.VIEW`（與對帳單 ADR-261 同樣「BI 頁面授權＋FI 來源授權」兩道）。BI 不做額外驗證、不讀 FI／GL／MD 表、不自行計算結餘；400/403/404/409/422 全由 FI 拋出，經共用 ProblemDetails 原樣傳回。
2. **角色**：`BI.CASH_BOOK.VIEW` 屬 BI 模組 VIEW，種子角色規則自動授予 MANAGER（BI 全部）、FINANCE／VIEWER（全部 VIEW）；不改種子代碼。
3. **頁面** `/bi/cash-book`（選單「現金銀行報表」，雙權限守衛）：
   - 資金帳戶用共用選擇視窗（MD `/api/v1/md/fund-accounts`，顯示代碼、名稱、類型、狀態；停用帳戶仍可查歷史）；日期 1–366 天，前端先驗，不發請求。
   - 摘要：帳戶（停用加註）、期間、本位幣、期初生效日、凍結至（`expiresAt`，伺服器時區原樣）、期初、收入（借方）、支出（貸方）、期末、行數；另以文字說明「財務帳面結餘，不是銀行對帳單結餘」（REQ_F4117.5.1 驗收）。
   - 分頁：FI token 只向前，因此頁面在記憶體保存已讀頁；「下一頁」先用快取、否則送 `nextToken`；「上一頁」只顯示同一截點已讀頁，不重新凍結。頁數 = ceil(totalRows / pageSize)。
   - 409：清除所有已讀頁並顯示「重新查詢」按鈕，按下才以同條件重新凍結（新截點），不靜默換截點。
   - 422 依 FI 具名代碼各有訊息（`OPENING_MISSING`、`BEFORE_OPENING`、`UNSUPPORTED_CURRENCY`、`BASE_CURRENCY_MISSING`、`TOO_MANY_ROWS`、`OVERFLOW`、`SOURCE_INCOMPLETE`，未知代碼歸 incomplete）；失敗時不顯示任何金額，絕不以零代替未知期初。
   - 404 帳戶不在目前公司；403 共用無權限訊息；5xx 帶追蹤碼。公司或權限變更即清空畫面。
   - 金額以精確小數文字處理（`parseJsonWithDecimalText`），借貸為零的格留白，負結餘紅字；表格容器內橫向捲動。
4. 第一期 §14 衝刺模式：本單元不新增測試；匯出（export token／CSV）與 Playwright 截圖 QA（myerp-ux-review、web-design-guidelines）在 010b2。

## 影響

- 新權限碼 `BI.CASH_BOOK.VIEW`；匯出權限 `BI.CASH_BOOK.EXPORT` 由 010b2 隨匯出端點加入。
- BI-FIN-001、006～016、019～020 的 BI 側測試仍 TODO（第二期）。
