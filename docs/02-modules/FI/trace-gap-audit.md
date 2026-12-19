# FI 追溯警告核實（WU-DOC-P1-FI-BOUNDARY-A，6.1～6.5）

日期：2026-12-19T10:13:32+08:00。基準是隔離 DocGen 報告（0 Error／554 Warning）中 FI 6.1～6.10 的 72 條 `TRACE_GAP`，以及 FI 全部 114 條 `MISSING_SUBFUNCTION`。本輪完成 6.1～6.5（Sales Collection、Other Collection、Purchase Payment、Other Payment、Collection Write-off）。同一批表裏的 6.6 測試行一併轉換；6.6～6.10 的其餘缺口留給下一輪。只改文件，沒有改程式、資料表或測試。

結果：隔離 DocGen 0 Error／395 Warning；DocGen 測試 22/22。6.1～6.10 的 `TRACE_GAP` 由 72 條降到 27 條。6.1～6.5 只剩 4 條，都是確實沒有 FI 介面，見下文。

## 子功能名稱（114 條全部結清）

`requirements.md` 開頭新增 `SRS sub-function index`，列 6.1～6.20。6.1～6.6 沿用 BlueWhale Accounting 的名稱（reference-notes 第 5 節）。6.7～6.20 是 MyERP 新增的子功能，名稱取自最初定義該組 REQ_F 的設計節（WU-FI-000d～015d、WU-BI-001d）。需求文字與版本都不變。6.11～6.20 的名稱也在這次一併補上，下一輪（BOUNDARY-B）不用再補。

## 測試追溯：51 個表改為標準表頭

原因與 BI 相同：FI test-plan 只有一個表用 `Test Case ID`＋`Related REQ_F`。其他表的需求欄叫 `Requirement`、`需求`、`相關需求`、`Trace`、`追溯`，或者根本沒有需求欄，所以 DocGen 不計入。

轉換規則：

- 需求欄改名為 `Related REQ_F`，範圍逐條展開（例如 `REQ_F4116.1.1–6,5.1–6`、`2.2～.6`、`4.1–4.6`、`3.2–3,6`）。
- BR、ADR、REQ_DS 及括號內的設計情境 ID 移到情境欄，寫成「（追溯：…）」。
- 只有 `REQ_IO_A` 的列，按 `ui-spec.md` 該項目的 `Related REQ_F` 換算（例如 `REQ_IO_A6.9.3` → 3.4、3.5；`REQ_IO_A6.16.*` → 6.2），原 REQ_IO 文字保留在情境欄。
- 只有 BR 的列寫 `-`，不推定需求。
- 沒有需求欄的 005 系列表在最後加 `Related REQ_F`。值取自 requirements.md 中引用該工作單元的需求，或者該表驗證的驗收條件。
- 測試 ID、情境、層級、結果不變。ID 是「—」的「不適用」說明列，只清空 ID 格，讓 DocGen 不把它當成測試案例。

| 表（test-plan 節） | 測試 | 加上的 Related REQ_F |
|---|---|---|
| 005a2a 收款科目對照表 | FI-COLL-MAP-001～005 | 1.7 |
| 005a2b 收款過帳服務 | FI-COLL-POST-U01～008、MD-FUND-ID-001 | 1.4 |
| 005a2c 收款核銷過帳服務 | FI-COLL-WO-U01～008 | 5.4 |
| 005a2d 收款科目 API | FI-COLL-MAP-U01～ARCH | 1.8 |
| 005a2e 資金帳戶使用檢查 | FI-FUND-USAGE-001～004 | 1.9 |
| 005a3 並行、回滾、鎖逾時 | FI-COLL-RACE-001～007 | 1.4、5.4 |
| 005a2f 介面 6.25 | FI-COLL-MAP-UI-001～REAL-005 | 1.10 |
| 005b1／005b2 草稿 | FI-COLL-DOC、FI-COLL-SDOC 001～009 | 1.2、1.3、1.6／5.2、5.3、5.6 |
| 005b3a／005b3b 送審、撤回、核准過帳 | FI-COLL-WF、FI-COLL-SWF 001～009 | 1.4、1.5、1.11／5.4、5.5、5.7 |
| 005b4a／005b4b HTTP | FI-COLL-HTTP、FI-COLL-SHTTP 001～009 | 1.12／5.8 |
| 005c1、005c2a、005c2b1、005c2b2 畫面與未結應收 | FI-COLL-UI、FI-COLL-OPEN、FI-SETL-UI | 1.13、5.9、5.10、5.11 |
| 005c3a、005c3b1 種子單號與真實 API | FI-COLL-NRSEED、FI-COLL-REAL | 1.14、1.13、5.11 |
| 005d（混合 TODO／Pass） | FI-AR-COLL-001～028 | 原欄展開 |
| 006a2、006a4a、006a4b、006a4d、006b1、006b2、006c1～c3 | FI-AP-PAY-*、FI-PP-*、FI-PSET-UI-* | 原欄展開，REQ_IO 換算 |
| 007a3、007a4、007b1、007b2a、007b2b、007c1～c4 | FI-OC-* | 原欄展開 |
| 008a3、008a4、008b1～b3b、008c1～c6 | FI-OP-* | 原欄展開，REQ_IO 換算 |

沒有轉換的表：

- 006a3（FI-AP-SETTLE-DRAFT-007 在表內出現兩次）、006b3（FI-AP-LIST-004 在表內出現兩次）、008c7（重用 008c2／008c6 的 FI-OP-UI-011／012／037）：轉換會產生 `DUPLICATE_ID` Error。
- 006a4c：只有 BR／ADR，沒有 REQ_F。
- 005a1：ID 欄是測試方法名稱。
- 全是 TODO 的設計表（006d、007d、008d）。

## 資料表追溯（只追加關聯，結構與版本不變）

每項都有程式依據：工作流程把駁回寫到單據表（`CollectionReceiptWorkflow`、`CollectionSettlementWorkflow`、`OtherCollectionWorkflow`、`OtherPaymentWorkflow`、`PurchasePaymentWorkflow`、`PurchasePaymentSettlementWorkflow` 都設 `Rejected`）；`FinanceFundAccountUsage` 讀 `ar_collection_receipt.bank_account_id`；`OpenReceivableQueryService` 讀 `PostedReceivable`；`FinanceNumberRuleSeeds` 經 SYS 種子契約寫入號碼規則。

| 資料表 | 加上 |
|---|---|
| ar_collection_receipt_doc（REQ_DS43.199） | 1.4、1.5、1.6、1.11、1.12、1.13 |
| ar_collection_receipt（.195） | 1.9、1.11 |
| gl_sales_collection_account_map（.198） | 1.8、1.10 |
| ar_collection_settlement_doc（.200） | 5.4、5.5、5.7、5.8、5.10、5.11 |
| ar_collection_settlement_doc_line（.201） | 5.8、5.11 |
| ar_posted_receivable（.178） | 5.9 |
| SYS sys_number_rule（.95） | 1.14 |
| ap_purchase_payment_doc（.217） | 3.4、3.5 |
| gl_purchase_payment_account_map（.241） | 3.8 |
| ar_other_collection_doc（.218）／gl_other_collection_account_map（.243） | 2.4、2.5／2.7 |
| ap_other_payment_doc（.219）／gl_other_payment_account_map（.221） | 4.4、4.5／4.7 |
| ap_payment_settlement_doc（.239） | 6.4、6.5 |

## 介面追溯

- 介面 6.25（Sales Collection Account Map）已交付，但只寫在 ui-spec 敘述裏，沒有 DocGen 表。現補介面表與 `REQ_IO_A6.25.1～4`，內容取自同節已有的敘述（關聯 1.7、1.8、1.10），對應測試 FI-COLL-MAP-UI／REAL。6.23、6.24 有同樣的缺口，屬 6.8／6.9，留給下一輪。
- 介面 6.34 加關聯 3.7：該畫面維護 3.7 定義的付款科目。
- 介面 6.29 與 `REQ_IO_A6.29.6`（核銷明細面板，含分配行）加關聯 5.1。

## 保留的 4 條（6.1～6.5）

| 需求 | 缺 | 理由 |
|---|---|---|
| REQ_F4116.1.9 | 介面 | 這是禁止刪除仍被使用的資金帳戶，在 MD 資金帳戶畫面觸發；FI 沒有自己的介面。 |
| REQ_F4116.1.14 | 介面 | Development 種子單號規則，沒有畫面。 |
| REQ_F4116.2.5、REQ_F4116.4.5 | 介面 | 駁回在 SYS 審批畫面操作。FI 的 6.4／6.6、6.10／6.12 只顯示 Rejected 狀態與可再編輯，沒有駁回操作，不虛構關聯。 |

## 下一輪（6.6～6.10，餘 23 條）

- 6.6：6.3、6.6 缺測試（006a3 的表內 ID 重複，要先決定怎樣處理，不能直接改 ID）；6.3～6.6 缺介面要核對 6.15／6.16。
- 6.7～6.10：000d／001／002／003／004 系列測試表轉換；介面 6.23（8.4）、6.24（9.4）補 DocGen 表與項目；8.5、8.6、9.5、9.6 缺資料表要按程式核實。
