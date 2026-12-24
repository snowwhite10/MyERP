# INV 庫存需求

## WU-INV-020d 已過帳異動歷史 reader 設計

| Sub-function No. | Sub-function |
|---|---|
| 5.16 | Posted Movement Snapshot Reader |

| Requirement ID | Version | Description | Author | Acceptance criteria |
|---|---|---|---|---|
| REQ_F4115.16.1 | 1.0 | System should enable authorized consumers to read a fixed set of posted inventory movements and reversals. | Developer | INV 對同公司物料、倉庫及含頭尾業務日期的範圍發出已提交 cursor；每行含原異動 ID、來源類型／ID／行號、方向、六位基本單位數量、業務日期、過帳時間、明確沖回原異動關聯。草稿、待審、未提交與取消但未過帳的單據不入集合；完整空集合須顯式證明。 |
| REQ_F4115.16.2 | 1.0 | System should enable authorized consumers to replay every page of a posted movement cursor. | Developer | 首頁固化成員、值、排序、總行數與摘要後才發 cursor；相同篩選／cursor 至少 90 天回相同資料，並發新增、倒填、沖回不改舊頁。每頁重驗公司／物料／倉庫資料範圍，失效或證據缺失回明確不可用原因，絕不可默默讀最新資料。 |
| REQ_F4115.16.3 | 1.0 | System should enable authorized consumers to identify corrected inventory history without changing an earlier cursor. | Developer | 已過帳異動不可 UPDATE／DELETE；更正、沖回以新的已過帳來源追加，保存原異動與沖回來源關聯，且只在較後 cursor 出現。新舊版本可分別重放，INV 不將現存量或暫估估值當歷史行。 |

本單元只固定後續 WU-INV-020a 的驗收契約；沒有 reader、資料表、HTTP 或前端實作，以上驗收狀態均為 TODO。來源 consumer 為 SCM，依 INV Application 契約讀取，不直接讀 INV 表。

## WU-INV-012 拆卸入庫（ADR-069；012d 設計、012a 草稿、012b 審批、012c 前端）

| Sub-function No. | Sub-function |
|---|---|
| 5.5 | Product Disassembly |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.5.1 | 1.0 | System should enable user to view records of product disassembly. | Developer | `INV.DISASSEMBLY.VIEW` 只讀目前公司，依單號、日期、狀態及成品穩定分頁；詳情顯示已保存來源成品、目的組件、權重、批序號、過帳成本及 SYS 審批歷史；他公司 ID 回 404，列印與安全 CSV 僅使用已保存資料。 |
| REQ_F4115.5.2 | 1.0 | System should enable user to create records of product disassembly. | Developer | `INV.DISASSEMBLY.CREATE` 建立不預扣庫存的草稿；恰一個成品耗用行與 1–999 個組件產出行、總行數至多 1000，正數六位基本單位數量及正數六位分攤權重；MD 引用同公司且啟用，來源成品不得同時作組件；PP BOM 不必存在。 |
| REQ_F4115.5.3 | 1.0 | System should enable user to edit records of product disassembly. | Developer | `INV.DISASSEMBLY.EDIT` 以版本整組替換草稿或駁回單的表頭、來源、產出、權重及批序號；駁回修訂回草稿並保留歷史；版本衝突 409，待審／已過帳不可改。 |
| REQ_F4115.5.4 | 1.0 | System should enable user to approve requests of product disassembly. | Developer | `INV.DISASSEMBLY.SUBMIT` 驗證完整批序號並送 SYS；最終核准於同一交易完成成品 Out、全部組件 In、Posted 及審批決定；核准時鎖定成品可靠移動平均，以保存權重按四位行值分配成本，最後行承接尾差，六位組件入庫單價必須能重算行值；不足、成本未知／溢位／不可表示、引用失效或批序號衝突全部回滾；重複核准不得重複過帳。 |
| REQ_F4115.5.5 | 1.0 | System should enable user to reject requests of product disassembly. | Developer | SYS 審批人可駁回待審拆卸單並保存意見及歷史；不寫異動，修訂後才能再送審。 |
| REQ_F4115.5.6 | 1.0 | System should enable user to delete records of product disassembly. | Developer | `INV.DISASSEMBLY.DELETE` 僅依版本軟刪草稿；待審、未修訂駁回及已過帳不可刪，保留單號與稽核。 |

本節為 Product Disassembly REQ_F4115.5.1–6。追溯 ADR-069、BR-INV-058～062、REQ_DS43.74–76、REQ_IO_A5.11.1–5.13.4、INV-DIS-001～016；真實啟動 smoke 仍依賴 WU-P0-015／016。

## WU-INV-017d 庫存報表設計（ADR-068；實作待 017a–c）

| Sub-function No. | Sub-function |
|---|---|
| 5.15 | Inventory Movement Report |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.15.1 | 1.0 | System should enable user to view opening, inbound, outbound and closing stock quantities for a business date range. | Developer | `INV.REPORT.VIEW` 只讀目前公司已過帳異動；按物料／倉庫／儲位及日期區間篩選，期初為開始日前淨額、期間入出分列、期末為期初加期間入減期間出；六位基本單位精度，負期末標異常，依鍵穩定分頁並顯示同次快照的總數與查詢時間；不得寫異動帳或把數量解讀為金額。 |
| REQ_F4115.15.2 | 1.0 | System should enable user to export the complete filtered inventory movement report. | Developer | 同時有 `INV.REPORT.VIEW`／`INV.REPORT.EXPORT` 才能在單一資料庫快照匯出目前公司與篩選條件的全部結果；UTF-8 BOM CSV 安全處理公式字首，回應可取消；超伺服器列數上限 422 並說明縮小範圍，不產生截斷檔；空結果明示 0 行。 |
| REQ_F4115.15.3 | 1.0 | System should enable user to export complete lot or serial movement history for an authorized tracking number. | Developer | 同時有 `INV.TRACKING.VIEW`／`INV.TRACKING.EXPORT` 才可匯出目前公司已保存批號或序號的完整異動；不受詳情頁最近 1000 筆限制；含來源、日期、方向、位置、數量，按過帳時間／異動 ID 穩定排序；同樣有快照、CSV 安全、取消與列數上限。 |

此處增加 MyERP 子功能 5.27；不改 REQ_F4115.1.1–2 或 5.24.5–6 的既有分頁畫面契約。設計追溯：ADR-068、REQ_DS43.51／144、BR-INV-055～057、REQ_IO_A5.25.1–6、INV-RPT-001～014。017d 只固定驗收範圍，不宣稱 API 或匯出已可用。

## WU-INV-013 安全庫存（ADR-067；013d／013a／013b 完成）

| Sub-function No. | Sub-function |
|---|---|
| 5.14 | Safety Stock |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.14.1 | 1.0 | System should enable user to maintain safety stock thresholds by item and warehouse. | Developer | `INV.SAFETY_STOCK.EDIT` 可為目前公司的啟用物料與倉庫設定唯一、正數且最多六位小數的基本單位門檻；建立重複有效鍵回 409，已軟刪鍵可恢復；修改或刪除需版本，舊版本回 409；任何操作不得寫庫存異動。 |
| REQ_F4115.14.2 | 1.0 | System should enable user to view low stock against saved safety thresholds. | Developer | `INV.SAFETY_STOCK.VIEW` 只列目前公司有門檻的物料／倉庫，聚合所有儲位已過帳現存量；包含零結存；現存量小於門檻才標低量，等於門檻不標；可按關鍵字、倉庫、低量狀態篩選並穩定分頁，總數在篩選後計算；他公司資料不可見。 |
| REQ_F4115.14.3 | 1.0 | System should enable user to review a suggested replenishment quantity without changing inventory. | Developer | 低量行顯示 `threshold - onHand` 的六位基本單位「建議補足」數量，非低量為 0；已停用物料／倉庫的歷史門檻仍可檢視並顯示停用原因，但不可再編輯至無效引用；查詢與提示不建立採購單、不寫異動或保證稍後仍有相同庫存。 |

013d 固定設計與 INV-SAF-001～014 測試情境；013a 完成資料庫、受權 CRUD、低量查詢、MD 受權排序／搜尋契約及真實 SQL／HTTP 後端驗收；013b 完成三語亮暗頁、受權選擇、低量提示、錯誤與 Playwright 驗收。追溯 REQ_DS43.73、REQ_IO_A5.24.1–8、INV-SAF-001～015。此為追加的子功能。

## WU-INV-011d 組裝入庫設計（ADR-066；後端與前端待實作）

| Sub-function No. | Sub-function |
|---|---|
| 5.4 | Product Assembly |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.4.1 | 1.0 | System should enable user to view records of product assembly. | Developer | `INV.ASSEMBLY.VIEW` 可分頁篩選目前公司單號、日期、狀態與成品；詳情顯示已保存成品、耗料、批序號及 SYS 審批狀態；其他公司 ID 回 404；列印與安全 CSV 只讀已保存資料。 |
| REQ_F4115.4.2 | 1.0 | System should enable user to create records of product assembly. | Developer | `INV.ASSEMBLY.CREATE` 建立不改庫存的草稿；恰一個成品、1–999 個耗料行，總行數不逾 1000；基本單位數量正數、六位精度；物料／倉庫／儲位由 MD guard 核對同公司且啟用；成品與耗料物料不得相同。PP BOM 不屬必填。 |
| REQ_F4115.4.3 | 1.0 | System should enable user to edit records of product assembly. | Developer | `INV.ASSEMBLY.EDIT` 以版本整組替換草稿或已駁回單的表頭、成品、耗料及批序號；駁回修訂回草稿；版本衝突 409；待審及已過帳不可改。 |
| REQ_F4115.4.4 | 1.0 | System should enable user to approve requests of product assembly. | Developer | `INV.ASSEMBLY.SUBMIT` 驗證完整批序號並送 SYS；最終核准在同一交易將全部耗料 Out、成品 In 及狀態 Posted 一起提交。耗料不足、批序號衝突、無可靠成本或成本溢位時全部回滾；成品入庫成本來自耗料估值，不能由前端指定；重複核准不得重複過帳。 |
| REQ_F4115.4.5 | 1.0 | System should enable user to reject requests of product assembly. | Developer | SYS 審批人可駁回待審組裝單，保存意見與歷史；無庫存異動，修訂後才可再送審。 |
| REQ_F4115.4.6 | 1.0 | System should enable user to delete records of product assembly. | Developer | `INV.ASSEMBLY.DELETE` 僅依版本軟刪除草稿；待審、駁回未修訂及已過帳不能刪除，保留單號與稽核記錄。 |

本節為 Product Assembly REQ_F4115.4.1–6。設計追溯：ADR-066、BR-INV-047～051、REQ_DS43.70–72、REQ_IO_A5.8.1–5.10.4、INV-ASM-001～017。011a 已完成草稿 CRUD、查詢、權限與批序號保存；011b1 已完成估值／過帳共用交易鎖；011b2 已完成送審、最終核准、成本轉移與真實 SQL／HTTP 驗收。011c 已接入三語亮暗列表、建立／編輯、已保存引用、列印／安全 CSV 及主要模擬 E2E；完整畫面／錯誤／人手啟動驗收仍按 test-plan 的部分通過項補齊後才結案。

## WU-INV-015d PUR／SD 過帳邊界（設計；ADR-064）

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.10.4 | 1.0 | System should enable approved purchase inbound documents to post inventory receipts exactly once. | Developer | PUR 已保存且經 SYS 最終核准的單據，於同一公司、同一交易以固定來源 `PURCHASE_INBOUND` 寫入全部 In 異動；數量為基本單位、批序號完整、單價為保存的成本快照；核准／過帳任一步失敗全數回滾；相同內容重送不重複入庫，內容改變回 409。 |
| REQ_F4115.10.5 | 1.0 | System should enable approved sales outbound documents to post inventory issues exactly once. | Developer | SD 已保存且經 SYS 最終核准的單據，於同一公司、同一交易以固定來源 `SALES_OUTBOUND` 寫入全部 Out 異動；出庫成本為 null；逐結存鍵及批序號檢查可用量，並發不得超賣；失敗全數回滾；相同來源與內容重送不重複出庫，差異回 409。 |

這兩項只定義 INV 的過帳結果與跨模組驗收；PUR／SD 單據 CRUD、權限和核准介面須由來源模組另列需求。追溯 `REQ_DS43.51`（異動帳）及 `REQ_DS43.58–60`（批序號）；測試 INV-XMOD-001～006。015a 已提供 `IExternalInventoryPostingService` 並驗證 INV 側真實 SQL；015b（2026-11-30）已由 PUR 收貨／退貨與 SD 出貨的真實 SYS／HTTP／SQL 測試驗收（INV-XMOD-001～006 全部通過）。

## WU-INV-014d 庫存估值（設計；ADR-063）

| Sub-function No. | Sub-function |
|---|---|
| 5.13 | Inventory Valuation |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.13.1 | 1.0 | System should enable user to view provisional inventory valuation for an item. | Developer | 僅 `INV.VALUATION.VIEW` 可查目前公司物料，依截止過帳時間回期末六位數量、四位金額、平均成本與估值狀態；資料來自不可變異動帳，移動加權平均按 `posted_at, id`；結果標示暫估。 |
| REQ_F4115.13.2 | 1.0 | System should enable user to identify inventory without a reliable unit cost. | Developer | 盤盈或其他無成本入庫在無已知池值時回 `Unpriced`、未定價數量及空金額；零成本明確輸入屬已知成本；不足、調撥不配對與溢位拒絕，不能回虛構零值。 |
| REQ_F4115.13.3 | 1.0 | System should enable user to review valuation calculations without changing posted movements. | Developer | 調撥兩腿於公司物料成本池價值中性；出庫逐行四位取整、池清空帶走尾差；估值不 UPDATE／DELETE 異動帳，FI 不以暫估報表直接過帳。 |

014d 只固定設計與測試案例；014a 實作 SQL 與內部契約，014b 實作公開 API 與介面。成本調整及 FI 期間封存另由後續 backlog 工作單元交付。

## WU-INV-010 盤點（010d 設計；010a 後端；010b 介面）

| Sub-function No. | Sub-function |
|---|---|
| 5.7 | Stocktake |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.7.1 | 1.0 | System should enable user to create records of stocktake. | Developer | `INV.STOCKTAKE.CREATE` 以 1–20 個倉庫、0–50 個物料類別（含下層）、0–500 個物料為範圍，在交易內取 `INV.STOCKTAKE` 單號並寫入快照：每個結存大於 0 的「物料＋倉庫＋儲位」一行帳面數量，批序號物料再按號碼記錄帳面，同時保存快照時間與最大異動 ID；超過 5,000 行或 20,000 個批序號回 422；範圍內的物料＋倉庫已在其他未結盤點單時回 422 `INV.STOCKTAKE.SCOPE_IN_USE`；建立不寫異動。 |
| REQ_F4115.7.2 | 1.0 | System should enable user to generate inventory profit/loss reports. | Developer | `INV.STOCKTAKE.VIEW` 可取得單據的差異報告：每行帳面、實盤、差異（實盤 − 帳面）與類型 Gain／Loss／Match／Uncounted，以及盤盈、盤虧總數量與行數；可只列有差異的行；只讀已保存資料，前端可列印與匯出防公式注入的 UTF-8 CSV；金額待估值單元。 |
| REQ_F4115.7.3 | 1.0 | System should enable user to view records of stocktake. | Developer | `INV.STOCKTAKE.VIEW` 只可分頁查目前公司的盤點單，按單號／備註、日期、狀態篩選；詳情按行號顯示倉庫、儲位、物料、帳面、實盤、批序號、重盤標記與最新 SYS 審批狀態；其他公司 ID 回 404。 |
| REQ_F4115.7.4 | 1.0 | System should enable user to edit records of stocktake. | Developer | `INV.STOCKTAKE.EDIT` 以版本整組保存草稿或已駁回單的日期、備註與實盤數量（0 至六位小數，序號 0／1），可新增範圍內倉庫的實地找到行（帳面 0）；駁回修訂回草稿且保留審批歷史；可重新快照：更新帳面、保留實盤、帳面有變的行標記重盤、加入新鍵、移除帳面 0 且未盤的鍵；版本衝突 409；待審或已過帳不得修改。 |
| REQ_F4115.7.5 | 1.0 | System should enable user to approve requests of stocktake. | Developer | `INV.STOCKTAKE.SUBMIT` 送審時每行與每個批序號都須已盤（否則 422 `COUNT_MISSING`），並重算範圍內現存量及檢查快照後異動，任一不符回 422 `INV.STOCKTAKE.SNAPSHOT_STALE` 且列出變動鍵；SYS 最終核准與 Posted 同交易，按行把批序號正差異合計為 `In`、負差異合計為 `Out`（來源 `STOCKTAKE`，成本空），差異 0 不寫異動；盤虧導致負結存或批序號不足時全部回滾；重複決定不重複異動。 |
| REQ_F4115.7.6 | 1.0 | System should enable user to reject requests of stocktake. | Developer | SYS 審批人可駁回待審盤點單，保留意見與歷史，單據轉 Rejected，無任何異動；修訂後才可再送審，範圍仍保持互斥。 |
| REQ_F4115.7.7 | 1.0 | System should enable user to delete records of stocktake. | Developer | `INV.STOCKTAKE.DELETE` 僅可依版本軟刪除草稿，保留單號與稽核資訊，並釋放範圍互斥；待審、駁回未修訂或已過帳不能刪除。 |

REQ_F4115.7.1 的對象是 stocktake（不是 inventory transfer）；7.3–7.7 依 ADR-002 規則 3 追加。快照、過期偵測與盈虧過帳見 ADR-062。設計追溯：REQ_DS43.67–69、REQ_IO_A5.17.1–5.17.11、REQ_IO_A5.22.1–5.22.5、INV-STK-001～011。

## WU-INV-009 庫存調撥（009d 設計；009a 後端；009b 介面）

| Sub-function No. | Sub-function |
|---|---|
| 5.6 | Inventory Transfer |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.6.1 | 1.0 | System should enable user to view records of inventory transfer. | Developer | `INV.TRANSFER.VIEW` 只可分頁查目前公司的單據，按單號／備註、日期、狀態篩選；詳情按行號顯示來源／目的倉庫與儲位、數量、批序號及最新 SYS 審批狀態；其他公司 ID 回 404；列印及篩選 CSV 須有 VIEW。 |
| REQ_F4115.6.2 | 1.0 | System should enable user to create records of inventory transfer. | Developer | `INV.TRANSFER.CREATE` 在交易內取號建立草稿，1–1000 行；每行同一物料由來源結存鍵移到不同的目的結存鍵，數量正數且最多六位小數；兩側 MD 引用有效且屬目前公司，儲位屬相應倉庫；草稿不寫庫存異動，可暫缺批序號。 |
| REQ_F4115.6.3 | 1.0 | System should enable user to edit records of inventory transfer. | Developer | `INV.TRANSFER.EDIT` 以版本整組替換草稿或已駁回的日期、備註與明細；版本衝突回 409；駁回修訂回草稿且保留審批歷史；待審或已過帳不得修改。 |
| REQ_F4115.6.4 | 1.0 | System should enable user to approve requests of inventory transfer. | Developer | `INV.TRANSFER.SUBMIT` 送 SYS 工作流；最終核准與狀態變為 Posted、每行相同數量的來源 Out／目的 In 在同一交易完成，總量及每批序號守恆；來源不足或批序號不可用時全部回滾；併發爭同一來源庫存只一方成功；重複決定／過帳不重複異動。 |
| REQ_F4115.6.5 | 1.0 | System should enable user to reject requests of inventory transfer. | Developer | SYS 審批人可駁回待審單據，保留意見與歷史、單據轉 Rejected，無任何庫存異動；修訂後才可再送審。 |
| REQ_F4115.6.6 | 1.0 | System should enable user to delete records of inventory transfer. | Developer | `INV.TRANSFER.DELETE` 僅可依版本軟刪除草稿，保留單號與稽核資訊；待審、駁回未修訂或已過帳不能刪除。 |

調撥出入雙向異動與批序號配對見 ADR-061；資料及 API 已於 009a 實作，三語介面與列印／匯出已於 009b 實作。設計追溯：REQ_DS43.64–66、REQ_IO_A5.14.1–5.16.4、INV-TRF-001～009。

## WU-INV-008 批號與序號追蹤（008a MD 追蹤方式；008b 後端；008c 介面）

| Sub-function No. | Sub-function |
|---|---|
| 5.12 | Lot and Serial Tracking |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.12.1 | 1.0 | System should enable lot-tracked items to record lot numbers with optional manufacture and expiry dates when stock is received. | Developer | 物料追蹤方式為 `Lot` 時，入庫每行須帶批號，合計等於數量，否則 422 `INV.TRACKING.REQUIRED`；批號 1–50 字元、去除前後空白、同公司同物料不分大小寫唯一；首次入庫建立批號；之後同批號入庫省略日期則沿用、提供不同日期回 422 `INV.LOT.ATTRIBUTE_MISMATCH`；有效期限不得早於生產日期（400）。 |
| REQ_F4115.12.2 | 1.0 | System should enable serial-tracked items to record one serial number per base unit when stock is received. | Developer | 物料追蹤方式為 `Serial` 時數量必須為整數，每個序號數量 1（400）；序號 1–100 字元、同公司同物料不分大小寫唯一；序號在公司任何倉庫仍有結存時入庫回 409 `INV.SERIAL.IN_STOCK`；出庫後可再入庫；兩個連線並發入庫同一序號只一方成功。 |
| REQ_F4115.12.3 | 1.0 | System should check lot and serial availability at the issuing warehouse and location before stock is issued. | Developer | 出庫批號在該物料＋倉庫＋儲位不足回 422 `INV.LOT.INSUFFICIENT`；序號不在該結存鍵回 422 `INV.SERIAL.NOT_AVAILABLE`；整張來源全部或全不過帳；結存一律由只增不改的批序號明細即時加總。 |
| REQ_F4115.12.4 | 1.0 | System should require lot or serial numbers that match the item tracking mode on inventory documents. | Developer | 不追蹤（`None`）的物料帶批序號、批號物料帶序號或反之回 400；其他入庫／其他出庫草稿可暫缺批序號，送審時不完整回 422 `INV.TRACKING.REQUIRED`；期初預覽逐行回報 `INV.TRACKING.REQUIRED`／`INV.TRACKING.MODE_MISMATCH`；同一來源同物料同方向序號不得重複；明細與單據一起保存並於核准／提交時轉為過帳批序號；冪等重放比較包含批序號。 |
| REQ_F4115.12.5 | 1.0 | System should enable user to query lots and serial numbers with their on-hand status. | Developer | 有 `INV.TRACKING.VIEW` 才可查詢；批號列表含生產日期、有效期限與全公司結存，序號列表含是否在庫；可依物料、關鍵字、只列在庫篩選並分頁；跨公司不可見。 |
| REQ_F4115.12.6 | 1.0 | System should enable user to trace a lot or serial number to its current locations and movement history. | Developer | 追溯回傳各倉庫／儲位非零結存與異動歷史（來源類型、來源 ID、行號、業務日期、方向、倉庫、儲位、數量），新到舊最多 1000 筆並標示是否截斷；其他公司或不存在回 404 `INV.LOT.NOT_FOUND`／`INV.SERIAL.NOT_FOUND`。 |

008a 已在 MD 物料主檔提供 `tracking_mode`（REQ_F4118.3.7）。008b 已實作資料表、過帳契約、其他入庫／其他出庫／期初的批序號採集與核對、追溯 API 及真實 SQL／HTTP 驗收（INV-LOT-001～015）；008c 提供各單據頁的批序號輸入與追溯三語頁（ADR-060）。

## WU-INV-007 物料期初庫存（007a API；007b 介面）

| Sub-function No. | Sub-function |
|---|---|
| 5.11 | Product Initial Stock |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.11.1 | 1.0 | System should enable user to view records of product initial stock. | Developer | 有 `INV.OPENING_STOCK.VIEW` 才可查目前公司批次；可依啟用日期範圍、物料、倉庫（同時指定時須同一明細）、關鍵字分頁；詳情按行號列出明細；跨公司 404。 |
| REQ_F4115.11.2 | 1.0 | System should enable user to preview product initial stock before submitting. | Developer | 有 `INV.OPENING_STOCK.CREATE`；格式錯誤回 400 欄位路徑；逐行回報 MD 物料／倉庫／儲位不存在或停用、批次內重複、結存鍵已有期初、啟用日期晚於既有異動；回傳每行金額及合計；不寫任何資料或引用。 |
| REQ_F4115.11.3 | 1.0 | System should enable user to submit product initial stock with warehouse, location, quantity and unit cost. | Developer | 啟用日期不晚於今天；基本單位數量正數、單價非負，最多六位小數，金額明細行取四位；最多 1000 行；任一行有錯回 422 `INV.OPENING_STOCK.HAS_ERRORS` 且無部分保存；成功時同交易保存批次並以 `OPENING_STOCK` 入庫過帳。 |
| REQ_F4115.11.4 | 1.0 | System should enable product initial stock submissions to be idempotent and posted once per balance key. | Developer | 相同 `requestKey` 相同內容重送回原批次且不再入庫；內容不同回 409；同公司每個物料＋倉庫＋儲位只能有一筆期初，並發提交只一方成功；資料庫唯一索引作最後防線。 |

007a 已實作資料、API 與真實 SQL／HTTP 驗收；007b 已提供三語介面（介面 5.19 列表／詳情、5.22 批次輸入；預覽逐行錯誤、冪等重送、列印／匯出），父單元結案（ADR-059）。期初不經 SYS 審批，沒有修改或刪除，更正以其他入庫／出庫處理。

## WU-INV-006 庫存查詢（006a API；006b 介面）

| Sub-function No. | Sub-function |
|---|---|
| 5.1 | Inventory Query |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.1.1 | 1.0 | System should enable user to view current stock balances. | Developer | 有 `INV.INVENTORY.VIEW` 才可依目前公司查看；依物料、倉庫、可選儲位篩選與分頁；數量從不可改寫異動帳按基本單位精度即時加總，零結存不列；排序穩定。006b 提供三語頁與篩選匯出。 |
| REQ_F4115.1.2 | 1.0 | System should enable user to view inventory movement details. | Developer | 有 `INV.MOVEMENT.VIEW` 才可依目前公司查看；依物料、倉庫、儲位、業務日期、方向篩選與分頁；按業務日期與 ID 穩定排序，保留來源、數量、代碼快照，不洩漏其他公司。006b 提供三語頁與篩選匯出。 |

006a 只涵蓋 API 與真實 SQL 驗收；006b 完成介面及匯出後才關閉父工作單元（ADR-058）。2026-10-13 006b 完成介面 4.4.1.5.1（REQ_IO_A5.1.1–11），INV-QRY-004 驗收三語、暗色、權限分頁、列印與防公式注入 CSV。

## WU-INV-001 模組基線

| Sub-function No. | Sub-function |
|---|---|
| 5.9 | Inventory Foundation |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.9.1 | 1.0 | System should enable authorized users to access company-scoped inventory capabilities. | Developer | INV 與 Contracts 組件由組合根載入；權限目錄僅宣告 `INV.` 前綴；無公司或跨公司不能改變單據狀態；實際資料 API 在後續單元提供。 |
| REQ_F4115.9.2 | 1.0 | System should enable inventory documents to follow controlled approval and posting states. | Developer | 草稿只能送審或作廢；待審只可核准或拒絕；核准後才能過帳；重複或跨公司狀態轉換拒絕；已過帳不可改寫。 |
| REQ_F4115.9.3 | 1.1 | System should enable inventory writes to reference valid company master data. | Developer | 寫入物料、倉庫與可選儲位時，必須驗證同公司、未刪除且啟用，儲位屬該倉庫；從驗證到保存持有與 MD 刪除互斥的共享鎖；已被庫存引用者不可刪除；兩種提交順序無懸空引用。 |

變更記錄：2026-10-13 WU-INV-002 將 REQ_F4115.9.3 提升至 1.1，加入兩種並發提交順序的驗收條件。

庫存異動帳、數量精度與負庫存規則見 ADR-051、ADR-053。

## WU-INV-003 庫存異動帳與結存

| Sub-function No. | Sub-function |
|---|---|
| 5.10 | Inventory Posting Foundation |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.10.1 | 1.0 | System should enable authorized inventory workflows to post approved source documents exactly once. | Developer | 同公司來源類型與 ID 首次過帳追加全部異動；相同內容重送回原 ID，內容不同回 409；來源行號加方向唯一；驗證物料、倉庫、儲位並持有 MD 引用鎖。來源核准由呼叫方單據服務在同一交易檢查。 |
| REQ_F4115.10.2 | 1.0 | System should enable inventory workflows to post receipts and issues atomically without negative stock. | Developer | 基本單位數量為正且最多六位小數；同交易出入庫全成或全退；同結存鍵並發出庫序列化，低於零時拒絕且不留下引用或異動。 |
| REQ_F4115.10.3 | 1.0 | System should enable inventory workflows to query company-scoped on-hand balances derived from immutable movements. | Developer | 依物料、倉庫、儲位即時計算；無異動為零；跨公司不可見；資料庫拒絕已過帳異動 UPDATE／DELETE，沖回須另發來源單據。公開列表頁與 HTTP 查詢留 WU-INV-006。 |

## WU-INV-004 其他入庫（004a 後端已實作；004b 介面、列印／匯出待實作）

| Sub-function No. | Sub-function |
|---|---|
| 5.2 | Other Inbound |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.2.1 | 1.0 | System should enable user to view records of other inbound. | Developer | 只列目前公司單據；可按單號、日期、狀態篩選並分頁；詳情包含明細及審批狀態；有查看權限才可讀取或匯出。 |
| REQ_F4115.2.2 | 1.0 | System should enable user to create records of other inbound. | Developer | 建立時在交易內取 `INV.OTHER_RECEIPT` 單號；至少一行，同公司有效物料／倉庫／儲位，基本單位正數數量最多六位小數；草稿不產生異動帳。 |
| REQ_F4115.2.3 | 1.0 | System should enable user to edit records of other inbound. | Developer | 只有草稿可編輯日期、備註及整組明細；版本衝突回 409；送審後禁止改寫，駁回後可修訂再送審。 |
| REQ_F4115.2.4 | 1.0 | System should enable user to approve requests of other inbound. | Developer | 草稿透過 SYS 工作流送審；最終核准與單據狀態、一次性入庫過帳在同一交易，重複決定不得重複入庫；列印／匯出內容以已保存單據為準。 |
| REQ_F4115.2.5 | 1.0 | System should enable user to reject requests of other inbound. | Developer | SYS 審批人可駁回待審單據；單據標為駁回，不寫異動帳，保留歷史與意見；可重新編輯及送審。 |
| REQ_F4115.2.6 | 1.0 | System should enable user to delete records of other inbound. | Developer | 只有草稿可刪除並保留稽核所需的軟刪除資訊；待審、已核准、已過帳不得刪除；已過帳沖回須另開反向單據。 |

補充範圍：三語建立／查看／編輯介面、列印與 Excel 匯出屬 WU-INV-004b（ADR-055）。2026-10-13 WU-INV-004a 完成後端：上述驗收中與資料、權限、單號、SYS 審批及過帳有關的部分已由 INV-REC-001～005 驗證；介面、列印與匯出驗收待 INV-REC-006。駁回單據須先修訂（回草稿）才可再送審或刪除。

## WU-INV-005 其他出庫（005a 後端；005b 前端）

| Sub-function No. | Sub-function |
|---|---|
| 5.3 | Other Outbound |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.3.1 | 1.0 | System should enable user to view records of other outbound. | Developer | 只列目前公司；單號／備註、日期、狀態分頁篩選；詳情有明細及審批狀態；列印／匯出需要 VIEW。 |
| REQ_F4115.3.2 | 1.0 | System should enable user to create records of other outbound. | Developer | 交易內取 `INV.OTHER_ISSUE` 單號；至少一行，同公司有效物料／倉庫／儲位，正數六位基本單位數量；草稿不扣庫存。 |
| REQ_F4115.3.3 | 1.0 | System should enable user to edit records of other outbound. | Developer | 草稿或駁回後可整組替換明細，駁回修訂回草稿；版本衝突 409；待審及已過帳不可改。 |
| REQ_F4115.3.4 | 1.0 | System should enable user to approve requests of other outbound. | Developer | SYS 最終核准與出庫異動在同一交易；庫存不足或主檔失效時全數回滾；同結存鍵並發不可超賣；重送不重複扣庫存。 |
| REQ_F4115.3.5 | 1.0 | System should enable user to reject requests of other outbound. | Developer | SYS 駁回保留歷史，不寫異動；先修訂才可再送審。 |
| REQ_F4115.3.6 | 1.0 | System should enable user to delete records of other outbound. | Developer | 只有草稿可軟刪除，單號不重用；已過帳以新反向單據沖回。 |

005a 已實作資料、API 與過帳；005b 已實作三語介面 5.5–5.7、列印、CSV 匯出及 E2E。出庫單價與金額均標示為估算，只用於審批門檻；異動帳成本由 WU-INV-014 的估值流程處理（ADR-057）。庫存不足時後端保留草稿，前端顯示本地化錯誤並保留可修訂操作。
# WU-INV-016d 共用選擇資料介面（016a／016b 待實作）

| Sub-function No. | Sub-function |
|---|---|
| 5.8 | Select Data |

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.8.1 | 1.0 | System should enable user to select an item for an authorized inventory document. | Developer | 只持相應 INV 單據 CREATE／EDIT 權限的使用者可搜尋目前公司啟用物料的代碼與名稱，穩定分頁；沒有 MD.ITEM.VIEW 仍可使用；沒有 INV 表單權限回 403。選取回 ID，保存仍按 MD guard 驗證。 |
| REQ_F4115.8.2 | 1.0 | System should enable user to select a warehouse and its storage location for an authorized inventory document. | Developer | 倉庫及儲位只列目前公司啟用、未刪除資料；儲位須屬選定倉庫，換倉庫清空舊儲位；非法或他公司倉庫不能列儲位；按代碼／名稱搜尋並分頁。 |
| REQ_F4115.8.3 | 1.0 | System should enable user to confirm or cancel selection without changing the document until saved. | Developer | 共用對話框支援三語、亮暗主題、鍵盤搜尋、取消／Esc 不變更、確認回傳選項；切換公司或父倉庫時舊查詢不可覆寫新選項。既有單據停用引用可顯示但不可再選，後端仍決定提交是否合法。 |

設計依 ADR-065。016d 只固定需求與驗收，測試狀態見 INV-SEL-001–006；016a／016b 實作前不可標為通過。

## WU-SD-008a3 SD 銷退入庫（ADR-188）

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.10.6 | 1.0 | System should enable approved sales returns to post inventory receipts at the original issue cost exactly once. | Developer | SD 銷退於呼叫端交易內以固定來源 `SALES_RETURN` 寫入全部 In 異動；每行引用同公司 `SALES_OUTBOUND` 出庫異動、物料相同、同一原出庫的本次合計不超過原數量，否則整單 422 並帶行號；單位成本為原出庫前移動平均（按 (posted_at,id) 排序，六位小數），原出庫成本不明時為 null；(公司, 來源, 銷退 ID, 行號) 冪等，相同快照重放回原異動，不同快照 409；呼叫端回滾則無異動。 |

追溯 BR-SD-045、BR-INV-070；`REQ_DS43.51`（異動帳）不變，新增 SP `usp_inv_movement_issue_cost`。測試 INV-SRET-001～005。批序號物料銷退待後續工作單元（ADR-184 第 6 點）。

## WU-PUR-007c1 PUR 採購退貨出庫（ADR-223）

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4115.10.7 | 1.0 | System should enable approved purchase returns to post inventory issues against the original purchase receipt exactly once. | Developer | PUR 退貨於呼叫端交易內以固定來源 `PURCHASE_RETURN` 寫入全部 Out 異動（不帶成本，按移動平均離池）；每行引用同公司 `PURCHASE_INBOUND` 入庫異動、物料相同，同一原入庫的本次合計及每個批號合計不超過原入庫，序號須曾在原入庫，否則整單 422 並帶行號；目前位置結存與批序號可用量不足 422；回傳每行原入庫單位成本作退貨成本；(公司, 來源, 退貨 ID, 行號) 冪等，相同快照重放回原異動，不同快照 409；呼叫端回滾則無異動。 |

追溯 BR-PUR-030、BR-PUR-033、BR-INV-071；`REQ_DS43.51`（異動帳）與 SP 不變。測試 INV-PRET-001～007。

## WU-INV-NRSEED INV 示範單號規則（ADR-238）

Development-only function: it supports the Development environment and is not part of the product requirement set, so it has no SRS number and is not published in the SRS, SDS or requirements workbook (ADR-297).

| Internal function | Name |
|---|---|
| DEV-INVNUM | Inventory Demo Number Rules |

| Internal ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| DEV-INVNUM-1 | 1.0 | System should provide demo number rules for inventory documents so a seeded Development database can create them without manual setup. | Developer | INV 經 SYS 種子契約宣告 `INV.TRANSFER` TF、`INV.STOCKTAKE` ST、`INV.ASSEMBLY` AS、`INV.DISASSEMBLY` DA、`INV.OTHER_RECEIPT` OR、`INV.OTHER_ISSUE` OI，年月＋4 位、每月重設；每間種子公司一條、啟用；可經單號產生服務取號（交易回滾不佔號）；重跑不新增、不覆蓋用戶已修改或停用的規則。 |

追溯 BR-INV-073、ADR-135／238。測試 INV-NRSEED-001（`NumberRuleSeedTests`）。
