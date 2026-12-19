# INV 追溯警告核實（WU-DOC-P1-TRACE-INV）

基準為隔離 DocGen 的 17 條 INV `TRACE_GAP` 及 1 條 `MISSING_SUBFUNCTION`（0 Error／610 Warning）。逐條比對 `requirements.md`、`data-structure.md`、`ui-spec.md`、`test-plan.md` 與已交付程式碼。「保留」表示 DocGen 的資料表、介面、測試三欄齊全規則不適用於該需求，不能虛構連結。

| REQ_F4115 | 原缺口 | 核實結果 |
|---|---|---|
| 22.6 | 表、介面 | `ExternalInventoryPostingService.PostSalesReturnInboundAsync` 讀原 `SALES_OUTBOUND` 異動並以 `SALES_RETURN` 寫 In 異動；補 REQ_DS43.135。銷退不傳批序號（ADR-184 第 6 點），不連追蹤表。介面保留：只供 SD 在呼叫端交易內使用，無 HTTP；SD 銷退畫面追溯 SD 需求。INV-SRET-001～005。 |
| 22.7 | 表、介面 | `PostPurchaseReturnAsync` 讀原 `PURCHASE_INBOUND` 異動及 `inv_stock_movement_tracking`（批號／序號），以 `PURCHASE_RETURN` 寫 Out 異動與追蹤；補 REQ_DS43.135、142、143、144。介面保留，理由同 22.6（PUR 007c4 驗 HTTP）。INV-PRET-001～007。 |
| 22.3 | 介面 | WU-INV-006 已交付的 5.1 結存分頁：`StockQueryService.BalancesAsync` 由不可改寫的 `inv_stock_movement` 按物料／倉庫／儲位即時加總；補 REQ_IO_A5.1.1、5.1.9。結清。 |
| 29.1 | 子功能、表、介面、測試 | 補 5.29 Inventory Demo Number Rules 子功能表；test-plan 表頭原為中文，DocGen 不能辨認，改為標準表頭後 INV-NRSEED-001 可追溯。種子經 SYS 契約寫入 `sys_number_rule`，補 SYS REQ_DS43.95 關聯。介面保留：只由 `--seed` CLI 執行。 |
| 21.1 | 表、介面 | 模組載入與權限目錄（架構測試 INV-BASE-001～003）；無專用表與畫面，保留。 |
| 21.2 | 表、介面 | 通用單據狀態機領域規則（INV-BASE-002）；各單據表與審批畫面已按其業務需求追溯，保留。 |
| 21.3 | 介面 | 伺服器端 MD 引用驗證與共享鎖（`inv_reference`，INV-REF-001～003）；無獨立畫面，保留。 |
| 22.1、22.2 | 介面 | 過帳基礎服務（INV-LED-001～008），由各單據核准流程呼叫，無獨立畫面，保留。 |
| 22.4、22.5 | 介面 | INV 對 PUR／SD 的過帳邊界；需求本身寫明單據與核准介面由來源模組另列，保留（INV-XMOD-001～006）。 |
| 20.1～20.3 | 表 | 共用選擇框只讀 MD 物料／倉庫／儲位（經 MD 契約），INV 無持久化資料，保留；INV-SEL-001～006。 |
| 28.1～28.3 | 表、介面 | WU-INV-020d 只完成設計；reader、manifest 表、HTTP 屬 WU-INV-020a（TODO），未交付，保留。 |

REQ_DS43.135／142／143／144／95 只追加關聯，表結構不變，版本未調整。本次沒有新增功能、資料表或測試。隔離 DocGen 復核為 0 Error／608 Warning：INV `TRACE_GAP` 17→16（22.3 結清；22.6、22.7、29.1 只剩介面），5.29 `MISSING_SUBFUNCTION` 結清。17 條均已有 test-plan 案例（28.x 為 TODO 狀態）；未連 SQL，未重新驗證 schema，正式產出未改。
