# SD 追溯警告核實（WU-DOC-P1-TRACE-SD）

基準為隔離 DocGen 的 18 條 SD `TRACE_GAP`（0 Error／587 Warning）。逐條比對 `requirements.md`、`data-structure.md`、`ui-spec.md`、`test-plan.md` 與 `MyERP.Modules.Sales` 已交付程式碼。18 條全部有已執行的測試，缺口是追溯欄格式問題；另有 3 條只缺資料表或介面項目的關聯，依程式碼補上。沒有缺交付物。

## 原因

1. **測試（18 條）**：SD test-plan 只有一個表用標準表頭（WU-SD-004a2b6，`Test Case ID`＋`Related REQ_F`，結清 3.4）。其餘表用 `ID`＋`REQ_F`／`Requirement`／`Related`／`需求`，或根本沒有需求欄，DocGen 不計入。
2. **資料表（2.5、2.6）**：`sal_order`（REQ_DS43.172）只列建表時的檢視、建立、修訂、核准，漏了後來交付的駁回與刪除／取消。
3. **介面（2.5、3.5）**：駁回在 SYS 審批畫面執行，SD 畫面只顯示結果；SD 介面項目沒有把「已駁回」狀態篩選及審批歷程連到駁回需求。

## 測試追溯：改為標準表頭的 22 個表

只改表頭欄名，在需求欄把 `REQ_F4112.1.1–1.3`、`REQ_F4112.1.1/3` 等範圍展開為逐條 REQ_F；BR、ADR、REQ_DS 編號移到情境欄末（英文表寫 `Trace: …`，中文表寫「（追溯：…）」），使需求欄只剩合法 REQ_F。原本沒有需求欄的表在最後加 `Related REQ_F` 欄。測試 ID、情境、層級、結果都不變。三個退貨表中 ID 為「—」的「不適用」說明列改為空白 ID（DocGen 略過），否則重複 ID 會產生 Error。

| 表（test-plan 節） | 測試 | 結清的需求 |
|---|---|---|
| WU-SD-002b2 唯讀回歸 | SD-QUOTE-UI-009～013 | 1.1 |
| WU-SD-002b1 唯讀畫面 | SD-QUOTE-UI-001～008 | 1.1、1.3 |
| WU-SD-002b4 建立頁 | SD-QUOTE-UI-014～023 | 1.2 |
| WU-SD-002b5 修訂頁 | SD-QUOTE-EDIT-001～013 | 1.2 |
| WU-SD-002a 送審 | SD-QUOTE-021～029 | 1.3 |
| WU-SD-003c2 訂單檢視 | SD-ORDER-UI-001～009、036、037 | 2.1 |
| WU-SD-003c5c/003c7 訂單 QA | SD-ORDER-QA-001 | 2.1、2.2、2.3 |
| WU-SD-003c4 訂單修訂（加欄） | SD-ORDER-EDIT-001～014 | 2.3 |
| WU-SD-003b2 送審／取消 HTTP | SD-ORDER-HTTP-001～004 | 2.4、2.6 |
| WU-SD-003b3 競態與重送（7/7 已執行） | SD-ORDER-HTTP-005～007 | 2.3、2.4、2.5、2.6、3.4 |
| WU-SD-004a2b12 出貨 HTTP | SD-DEL-HTTP-001～004 | 3.1、3.2、3.3、3.6 |
| WU-SD-004b2 異動 ID 與 SYS 核准 | SD-DEL-020（movement part）、SD-DEL-MODEL-002、SD-DEL-HTTP-006 | 3.4、3.5、3.6 |
| WU-SD-005a1／a2／a3 定價離線 | SD-PRICE-U15～U22 | 4.1 |
| WU-SD-007a2／007a3a 發票 ISSUE（加欄） | SD-INVOICE-U01～U10、ISSUE-001～006、POST-001～006 | 5.1 |
| WU-SD-006b3／006b2 信用檢查與最終覆核（加欄） | SD-CREDIT-U16、CHECK-HTTP-001～004、SYS-APPROVAL-OVR-001、SD-CREDIT-OVR-004～005 | 6.1 |
| WU-SD-008a5a／008a5b／008a6 退貨（加欄） | SD-RETURN-POST-001～005、APPROVE-001～004、HTTP-001～005、U01 | 7.1 |

未改的表：WU-SD-003c3 建立表單（SD-ORDER-UI-008、009 與訂單檢視表重複 ID，轉換會產生 `DUPLICATE_ID` Error；2.2 改由 SD-ORDER-QA-001 追溯），價格規則 API 表（005a8～a10，一個 ID 分多列），發票清單／來源表（`(updated)` 列重複），以及計劃中（planned）的 002d、003d、005d～009d 情境表。全面統一表頭及測試 ID 去重列第二期文件整理。

## 資料表與介面追溯（只追加關聯，結構與版本不變）

| 需求 | 補的關聯 | 程式碼證據 |
|---|---|---|
| 2.5 | REQ_DS43.172 `sal_order` | `SalesOrderApprovalResultHandler` 收到 SYS 駁回時把訂單改為 Rejected（不保留信用、不釋放其他資料）。 |
| 2.6 | REQ_DS43.172 `sal_order` | `SalesOrderDraftCommandService.DeleteAsync` 按版本軟刪 Draft；`SalesOrderCancellationService` 把已核准未出貨訂單改為 Cancelled。 |
| 2.5 | REQ_IO_A2.4.3、2.4.7 | 訂單檢視的 Rejected 狀態篩選及含駁回意見的審批歷程。 |
| 3.5 | REQ_IO_A2.7.3、2.7.8 | 出貨檢視的 Rejected 狀態篩選及審批歷程；`SalesDeliveryApprovalResultHandler` 駁回時 Pending → Rejected 並釋回預留。 |

## 結果

隔離 DocGen 復核為 0 Error／569 Warning：SD `TRACE_GAP` 18→0。DocGen 測試 22/22。沒有新增功能、資料表或測試；未連 SQL，正式產出 `docs/99-output/` 未改。
