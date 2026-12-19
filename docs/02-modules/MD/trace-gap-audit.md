# MD 追溯警告核實（WU-DOC-P1-TRACE-MD）

基準為隔離 DocGen 的 10 條 MD `TRACE_GAP`（0 Error／612 Warning）。逐條比對 `requirements.md`、`data-structure.md`、`ui-spec.md`、`test-plan.md` 與已交付程式碼。「保留」表示 DocGen 的資料表、介面、測試三欄齊全規則不適用於該需求，不能虛構連結。

| REQ_F411 | 原缺口 | 核實結果 |
|---|---|---|
| 8.1.7 | 表 | 客戶匯入在 `PartnerImportServices` 新增 `md_customer`，並可建預設 `md_customer_contact`、`md_customer_address`；補 REQ_DS43.106／.128／.129。介面 8.5、既有匯入測試。 |
| 8.2.7 | 表 | 供應商匯入新增 `md_supplier`，可建預設 `md_supplier_contact`（供應商沒有地址表）；補 REQ_DS43.108／.130。分類只作查找，不連分類表。 |
| 8.34.1 | 表、介面 | `/md` 主檔入口是靜態標題與說明頁（`master-data-home.ts`），只受 `MD.MASTER.VIEW` 守衛；無資料表，也沒有 BlueWhale 編號介面項目，保留；MD-BASE-001～003。 |
| 8.3.8 | 表、介面、測試 | 換算證據 reader 只完成設計（WU-MD-028d），實作、收據表與 MD-CONV-EV-001～022 仍屬 WU-MD-028a（TODO，需真實 SQL）；屬未交付，保留，不補連結。 |
| 8.36.5 | 介面 | `ICurrencyLookup` 與 `GET /exchange-rates/lookup` 供其他模組呼叫；前端沒有頁面使用該端點，保留；MD-CUR-003／004。 |
| 8.39.5 | 介面 | `IChartOfAccounts` 跨模組契約，保留；MD-ACC-003／004／008。 |
| 8.14.5 | 介面 | `ISettlementMethodLookup` 跨模組契約，保留；MD-PAY-001。 |
| 8.5.5 | 介面 | `IFundAccountLookup` 跨模組契約，保留；MD-FUND-002。 |
| 8.12.5 | 介面 | `IIncomeExpenseCategoryLookup` 跨模組契約，保留；MD-FUND-001。 |
| 8.7.5 | 介面 | `IProcessLookup` 跨模組契約，保留；MD-PROC-003。 |

本次只補既有表可直接支持的關聯，沒有新增功能、資料表或測試。隔離 DocGen 復核為 0 Error／610 Warning，MD `TRACE_GAP` 10→8（8.1.7、8.2.7 結清）。除 8.3.8（未交付，測試列 WU-MD-028a）外，其餘 9 條均已有 test-plan 案例。其餘警告保持可見，待 DocGen 能把非持久化／非互動需求建模為可審核的不適用欄位時處理。本輪沒有連 SQL，故沒有重新驗證 schema；正式產出未改。
