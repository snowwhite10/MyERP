# ADR-287：BI 現金銀行報表 CSV 匯出（介面 7.17）

日期：2026-12-19T15:37:01+08:00
狀態：Accepted
工作單元：WU-FI-010b2

## 背景

ADR-286 的 BI 現金銀行報表頁只能分頁查看。FI `IFinanceCashBookSource.ReadPageAsync`（ADR-285）沒有「重開已凍結集合第一頁」的 token：第一頁不帶 token 就凍結新截點，`nextToken` 綁定頁大小（畫面用 50），所以匯出無法沿用畫面的凍結集合從第一頁讀起。對帳單匯出（ADR-261）有 manifestId 可重讀，現金簿沒有。

## 決定

1. **端點** `GET /api/v1/bi/reports/cash-book/export?fundAccountId&from&through`，需要 `BI.CASH_BOOK.VIEW`＋新權限 `BI.CASH_BOOK.EXPORT`＋FI `CM.CASH_BOOK.VIEW`。`BI.CASH_BOOK.EXPORT` 屬 BI 模組 EXPORT，種子角色規則自動授予 MANAGER（BI 全部），FINANCE／VIEWER 不自動取得。
2. **自己的凍結截點**：匯出以頁大小 200 呼叫 FI 第一頁（新截點，同一套 FI 授權、MD 可見性、422 規則），再沿 `nextToken` 讀到最後一頁。不新增 FI 契約、不讀 FI 表。
3. **一致性**：沿用 `FrozenReportExport.CollectAsync`（ADR-267）——每頁頁碼、總行數、指紋（公司、帳戶、幣別、期間、期初生效日、期初／借貸合計／期末、`expiresAt`）必須相同，行數符合，最後一頁才無 token；另加總借、貸與最後結餘（無行時為期初）須等於 FI 合計與期末。不符 422 `BI.REPORT.SOURCE_INCONSISTENT`；超過 10,000 行 422 `BI.REPORT.EXPORT_TOO_LARGE`（FI 凍結上限也是 10,000，通常先回 `FI.CASH_BOOK.TOO_MANY_ROWS`）。所有拒絕都在寫出任何位元組之前。
4. **檔案**：UTF-8 BOM；表頭、列類型三語（Accept-Language，zh-Hant 預設）；日期 ISO、金額 invariant；FI／MD 文字欄經 `CsvExportWriter.Cell` 公式安全。列：表頭、期初（from、期初）、每筆異動（日期、過帳時間、傳票、來源模組／類型／ID、總帳科目、借、貸、結餘）、期末（through、整段借貸合計、期末）；每列帶資金帳戶代碼與本位幣。標頭 `X-Export-Row-Count`＝異動筆數（檔案資料列＝筆數＋2）、`X-Cash-Book-Closing`＝匯出截點期末、`Content-Language`。完成前寫 `Export` 安全稽核（report=cash-book、rowCount、from、through；不含 token 與內容）。
5. **前端**：「匯出 CSV」在有畫面結果時才可按；無權限時按鈕停用並顯示原因文字（`aria-describedby`）。只有標頭合法且檔案資料列＝筆數＋2 才下載；否則「檔案不完整」錯誤。匯出期末與畫面期末不同時以警告（不是成功）說明檔案用了較新的截點並建議重新查詢。422／403／404 沿用頁面具名訊息；匯出途中 409 只提示重試，不清除畫面頁。

## 不採用

- 新增 FI 端「以既有凍結集合重讀」契約：需要改 FI token 綁定與 manifest 讀取，第一期衝刺不值得；畫面與檔案差異已以期末比對與警告揭示。

## 影響

- 第一期 §14 衝刺模式：未新增測試、未跑全量；7.17 Playwright 模擬 API 截圖（en 亮暗：正常、空期間、OPENING_MISSING、409、500）屬新 E2E，留待第二期（backlog WU-FI-010b3）。
