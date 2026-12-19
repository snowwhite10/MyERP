# PUR 追溯警告核實（WU-DOC-P1-TRACE-PUR）

基準為隔離 DocGen 的 21 條 PUR `TRACE_GAP`（0 Error／608 Warning）。逐條比對 `requirements.md`、`data-structure.md`、`test-plan.md` 與 `MyERP.Modules.Purchasing` 已交付程式碼。21 條的介面均已有 REQ_IO_A；缺口全部是資料表或測試的追溯欄格式問題，不是缺少交付物。

## 原因

1. **測試**：test-plan 大部分表格用中文表頭（`ID｜類別｜情境…｜層級｜需求｜結果`），DocGen 只認 `Test Case ID`＋`Related REQ_F`，所以已存在的 PUR 測試不被計入。
2. **資料表**：007c2 退貨三表及 008a32 發票兩表的追溯欄名為「追溯」，且退貨表用 `REQ_F4114.7.1～3` 範圍寫法，DocGen 不能解析。其餘表只列了建表當時的需求，漏了後來交付的查看、修訂、核准、過帳等動作。

## 測試追溯：改為標準表頭的 17 個表

只改表頭欄名，並在需求欄把 `～` 範圍展開、`—` 改為 `-`（DocGen 只把 `-` 視為無），使需求欄只剩合法 REQ_F；PUR-PO-EDIT-006 的 `BR-PUR-022` 移入情境欄末。測試 ID、情境、層級、結果都不變。混有 BR、REQ_IO、REQ_DS 或 ADR 編號的其他表沒有改，以免產生 `UNKNOWN_REQ_F` Error。只選以已執行（PASS）案例為主的切片表，個別 TODO 列（PUR-MATCH-017、U60）保留原狀態；006d 採購單設計情境表（多列 TODO）不改。

| 表（test-plan 節） | 測試 | 結清的需求 |
|---|---|---|
| WU-PUR-008c2b 介面 4.20／4.21 發票建立／修訂 | PUR-INV-UI-020～027 | 8.1（UI-027）、8.2 |
| WU-PUR-008a24 Draft 修訂保存離線預檢 | PUR-MATCH-U97～U100、017 | 8.3 |
| WU-PUR-008a5 價稅差異逐行決定離線預檢 | PUR-MATCH-U20～U24 | 8.4 |
| WU-PUR-008a9 POST 離線整單預檢 | PUR-MATCH-U39～U44 | 8.5 |
| WU-PUR-008a13 供應商發票號重複離線判定 | PUR-MATCH-U57～U60 | 8.6 |
| WU-PUR-007e1 介面 4.4 收貨列表／詳情／CSV／列印 | PUR-RECV-UI-001～009 | 2.1 |
| WU-PUR-007e3a 收貨表單選項 API | PUR-RECV-OPT-001～009 | 2.3 |
| WU-PUR-007a9 收貨 SUBMIT 預留與 SYS 駁回釋回 | PUR-RECV-SUB-001～010（005、008 範圍展開） | 2.3、2.4、2.5 |
| WU-PUR-007e2 介面 4.4 收貨詳情 SUBMIT／DELETE | PUR-RECV-UI-010～016 | 2.4、2.6 |
| WU-PUR-007e4 介面 4.16 退貨列表／詳情＋SUBMIT／DELETE | PUR-RET-UI-001～015 | 7.1、7.3 |
| WU-PUR-007c5 退貨 LIST／CSV | PUR-RET-LST-001～005、U01～U03 | 7.1 |
| WU-PUR-007e5b 介面 4.17／4.18 退貨建立／修訂表單 | PUR-RET-UI-016～020、023 | 7.2 |
| WU-PUR-006a2 人工 CREATE／READ | PUR-PO-CREATE-001～005、PUR-PO-READ-001 | 1.1、1.2 |
| WU-PUR-006a3 EDIT 整組修訂 | PUR-PO-EDIT-001～007 | 1.3 |
| WU-PUR-006b1 SUBMIT、聚合消耗與零步驟核准 | PUR-PO-SUB-001～007 | 1.4 |
| WU-PUR-006b2 SYS 最終決定處理器 | PUR-PO-DEC-001～005 | 1.4、1.5 |
| WU-PUR-006c1 採購單 DELETE 軟刪 | PUR-PO-DEL-001～005、DEL-HTTP-001 | 1.5、1.6 |

## 資料表追溯（只追加關聯，表結構與版本不變）

| 需求 | 補的 REQ_DS43 | 程式碼證據 |
|---|---|---|
| 7.1～7.3 | 223、224、225 | 退貨表欄名改 `Related REQ_F`，範圍展開；`PurchaseReturnQueryService`／`DraftService`／`SubmissionService` 讀寫三表（詳情含批序號）。 |
| 8.1 | 184、185、212 | `PurchaseInvoiceQueryService` 讀發票表頭、行與解決記錄。 |
| 8.5 | 184、185、212、211 | `PurchaseInvoicePostService` 讀發票、行、解決記錄，更新狀態並增加收貨行 `PostedInvoiced`。 |
| 2.1、2.3 | 188、211、222 | `PurchaseReceiptQueryService` 列表／詳情；詳情與修訂經 `PurchaseReceiptTracking` 讀寫擷取。 |
| 2.4、2.5、2.6 | 188、211；2.5 另 187 | SUBMIT 預留／過帳改收貨及收貨行；駁回釋回訂單行待審量；DELETE 軟刪表頭。 |
| 1.1、1.3、1.4 | 186、187 | `PurchaseOrderQueryService`、`DraftService`、`SubmissionService`。 |
| 1.4、1.5 | 162 | SUBMIT 增加、駁回經 `PurchaseOrderRequisitionRelease` 釋回請購行已轉量。 |
| 1.5 | 186 | `PurchaseOrderApprovalResultHandler` 更新訂單狀態。 |
| 6.1 | 163、164、166、167、168 | `QuotationComparisonService` 讀詢價及其行、供應商報價、當前修訂與報價行。 |

## 結果

隔離 DocGen 復核為 0 Error／587 Warning：PUR `TRACE_GAP` 21→0。沒有新增功能、資料表或測試；未連 SQL，未重新驗證 schema，正式產出 `docs/99-output/` 未改。PUR test-plan 其餘中文表頭表格仍未被 DocGen 計入，但它們對應的需求現在已有其他標準表可追溯，不影響警告；全面統一表頭列第二期文件整理，不在第一期做。
