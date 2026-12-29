# BI 追溯警告核實（WU-DOC-P1-TRACE-BI）

基準是隔離 DocGen 報告中 BI 的 34 條 `TRACE_GAP`（0 Error／569 Warning）。逐條比對 `requirements.md`、`ui-spec.md`、`test-plan.md`、負責模組（PUR、SD、INV、FI）的 `data-structure.md`，以及 `MyERP.Modules.Reporting`／`Purchasing`／`Sales`／`Finance` 已交付的程式碼。15 條結清，都屬追溯欄格式或漏了關聯；餘下 19 條是真的未交付或沒有已執行測試，保留，不虛構。

## 原因

1. **測試**：BI test-plan 沒有一個表用 DocGen 標準表頭（`Test Case ID`＋`Related REQ_F`）。各表用 `ID`＋`Requirement`／`需求`，或根本沒有需求欄（需求只寫在節標題），所以 DocGen 不計入。
2. **資料表（4.1～4.3）**：INV 的 `inv_report_manifest`（REQ_DS43.143）已列 4.1～4.3，但該表的表頭是 `Related Function`，DocGen 不認。
3. **資料表（1.5、2.5、5.2～5.7）**：BI 沒有自己的資料表，報表固定來源由負責模組保存。追蹤報表 CSV（ADR-281）、FI 明細報表（ADR-271／274）、對帳單（ADR-261）用的 manifest 表都沒有列對應的 BI 需求。

## 測試追溯：改為標準表頭的 31 個已執行表

只改表頭欄名；需求欄裏的範圍展開成逐條 REQ_F（例如 `REQ_F4116.2.2–4` 展開為 2.2、2.3、2.4，`REQ_F4116.1.1–2.4` 展開為 1.1～1.4、2.1～2.4，`6.1/.3` 展開為 6.1、6.3）。原本沒有需求欄的表在最後加 `Related REQ_F` 欄，值取自節標題列明的需求。測試 ID、情境、層級、狀態都不變；狀態仍是 TODO 的列照樣顯示 TODO。

| 表（test-plan 節） | 測試 | 結清的需求 |
|---|---|---|
| WU-BI-002a4p2b 有界擷取（加欄） | BI-SD-PERF-010～016 | 2.2～2.4 |
| WU-BI-002c5 銷售明細 BI 路由（加欄） | BI-SD-FACADE-002a～e | 2.2～2.4 |
| WU-BI-002c3 銷售追蹤 BI 路由（加欄） | BI-SD-BI-001～007 | 2.1 |
| WU-BI-002c2 採購明細 BI 路由（加欄） | BI-PUR-BI-002～008 | 1.2～1.4 |
| WU-BI-002a4p1 掃描記憶體（兩表，加欄） | BI-SD-PERF-001～007、BI-SD-FREEZE-014～018 | 2.2～2.4 |
| WU-BI-002a5d2／002a5d1 SD 追蹤固定來源 | BI-SD-FREEZE-001～013 | 2.1 |
| WU-BI-002b1 INV 固定來源 | BI-INV-FREEZE-001～008 | 4.1～4.3 |
| WU-BI-003 系列儀表板 KPI（六表，其中一表加欄） | BI-KPI-FI-UI-001～008、BI-SD-KPI-U01～U09、BI-KPI-INV-001～008、BI-FI-AR-001～008、BI-FI-REVENUE-002～006、BI-KPI-FI-001～005 | 6.1～6.4 |
| WU-BI-002a1／002a4／002a5a～c 負責模組讀取 | BI-PUR-TRACK-001、BI-SD-MOVE-001～007、BI-OPS-CURSOR-001～007、BI-PUR-FREEZE-001～006、BI-PUR-MOVE-FREEZE-001～005 | 1.1～1.4、2.1～2.4 |
| WU-FI-009b1～b3 對帳單 | BI-STMT-001～009、BI-STMT-UI-001～012、BI-SSTMT-UI-001～BI-SSTMT-REAL-002 | 5.4、5.5 |
| WU-BI-002c6a～c 固定 CSV（加欄） | BI-PUR-EXP、BI-SD-EXP、BI-INV-EXP 各 001～011／012 | 1.2～1.4、2.2～2.4、4.1～4.3 |
| WU-BI-002c7a～c、c7e1、c7e2 報表頁（加欄） | BI-PUR-UI、BI-SD-UI、BI-INV-UI 001～016，BI-POT-UI、BI-SOT-UI 001～013 | 1.1～1.4、2.1～2.4、4.1～4.3 |

沒有改的表：

- WU-BI-002c1（BI-PUR-BI-001～006）與 WU-BI-002a4p2a（BI-SD-PERF-008～011）：ID 與 002c2、002a4p2b 的表重複，轉換會產生 `DUPLICATE_ID` Error；1.1、2.2～2.4 已由其他表追溯。
- WU-BI-002a4p2c：ID 欄是 `BI-SD-PERF-016/020` 這類組合引用，屬回歸對照表。
- WU-BI-002a2：沒有 ID 欄。
- 設計表（000d、001d、002d、003d 的 BI-KPI-001～017、004d）：全是 TODO 的計劃情境。
- WU-BI-002c6d 追蹤 CSV（BI-TRACK-EXP-001～008）：2026-12-25 WU-BI-002c6d-T 已全部補測試（DONE），見下文 1.5、2.5。

全面統一表頭及測試 ID 去重列第二期文件整理。

## 資料表追溯（只追加關聯，結構與版本不變）

| 需求 | 修改 | 程式碼證據 |
|---|---|---|
| 4.1～4.3 | INV `data-structure.md` BI 庫存報表節的表頭 `Related Function` 改為 `Related REQ_F`（內容不變） | WU-BI-002b1 `inv_report_manifest` 保存庫存報表固定來源。 |
| 1.5 | PUR REQ_DS43.141 `pur_report_manifest` 加 1.5 | `ReportingPurchaseReportsController.PurchaseOrderTrackingExport` 以 sourceSetToken 經 `ReadOrderTrackingAsync` 逐頁讀 PUR 已保存的追蹤集（`PurchaseTrackingManifestStore`）。 |
| 2.5 | SD REQ_DS43.142 `sal_report_manifest` 加 2.5 | `ReportingSalesReportsController` 的 `sales-order-tracking/export` 同樣逐頁讀 SD 已保存的追蹤集。 |
| 5.2、5.3、5.6、5.7 | FI REQ_DS43.159 `ar_report_manifest` 加四條 | `FiApDetailReportService`、AR 明細與 `FiOtherIncomeExpenseReportService` 以 `FiReportKind.ArDetail/ApDetail/OtherIncomeExpense` 在同一表保存 manifest，供續頁與固定匯出使用。 |
| 5.4、5.5 | FI REQ_DS43.148 `ar_statement_manifest` 加兩條 | `FiCustomerStatementOwner`／`FiSupplierStatementOwner` 保存對帳單 manifest，BI 對帳單路由與 CSV 都讀它（ADR-261）。 |

## 保留的 19 條

| 需求 | 缺 | 理由 |
|---|---|---|
| 3.1～3.5 | 資料表、介面、測試 | PP 模組未實作，生產報表沒有負責模組的來源。 |
| 5.1 | 資料表、介面、測試 | 現金銀行報表已移第二期（backlog 7.5）。 |
| 7.1～7.5 | 資料表、介面、測試 | 比較、鑽取、排程只有設計（WU-BI-004d），未交付。 |
| 5.2、5.3、5.6、5.7 | 測試 | WU-BI-001c 已交付頁面（介面 6.13、6.14、6.17），頁面測試已由 WU-BI-001c-T（2026-12-25）補上：BI-FIN-UI-001～017、BI-FIN-REAL-001～004；FI 負責模組的測試（FI-RPT-*、FI-RPT-AP-*）追溯到 REQ_F4115.13.x，表頭也不是標準格式，留給 FI 追溯單元處理。BI-FIN-001～031 仍是 TODO 設計情境。 |
| 1.5、2.5 | 測試 | 已結清：WU-BI-002c6d-T（2026-12-25）補 BI-TRACK-EXP-001～008 單元、整合、前端單元與 E2E 測試。 |
| 6.2、6.4 | 介面 | SD／INV 只交付了負責模組的固定來源；儀表板（介面 6.18）目前只有 FI 的兩張卡，核准訂單數和低庫存兩張卡未交付。 |

## 結果

隔離 DocGen 復核：0 Error／554 Warning，BI `TRACE_GAP` 從 34 降到 19。DocGen 測試 22/22。沒有新增功能、資料表或測試；未連 SQL，正式產出 `docs/99-output/` 未改。

## 2026-12-29 復核（重編號後）

- 測試表欄名：WU-BI-001c-T 財務報表頁和 WU-BI-002c6d 追蹤凍結 CSV 兩張表原本用 `ID`／`Requirement`，或沒有需求欄，DocGen 不會讀，已完成的測試因此沒算到。改為 `Test Case ID`／`Related REQ_F`，並把 `4.2–3` 這類範圍展開成完整 ID。合併列 BI-FIN-REAL-001～003 依真實 API 規格拆為 001 應付、002 應收、003 其他收支。結清 REQ_F4116.4.2、4.3、4.6、4.7、1.5、2.5，以及 FI 的 REQ_F4115.13.3。
- REQ_F4116.4.1：現金銀行報表的清單存在 `ar_report_manifest`（CashBook 類），補 REQ_DS43.159。2026-12-29 已補測試（test-plan「Cash & Bank Report」BI-CB-*），測試缺口結清。
- 介面 6.12 與 REQ_IO_A6.12.6：現金異動表就是 REQ_F4115.12.1 讀出的 FI 現金明細，補上這條連結。舊結論的理由是「BI 介面未交付」，已不成立。
- REQ_F4116.5.3、5.4：儀表板的核准訂單數和低庫存卡片仍未交付，保留。
