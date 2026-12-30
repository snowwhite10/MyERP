# INV 介面規格

WU-INV-020d 只定義供 SCM 使用的內部唯讀 Application 契約，無新增頁面、對話框、REQ_IO_A 或 UI 已交付項；SCM 畫面須在其實作單元顯示 `Complete`／`Unavailable`、截止與具體原因，不能把 reader 錯誤顯示成零異動。

## WU-INV-012d 拆卸入庫介面（待 012c 實作）

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.11 | Product Disassembly View Interface | `/inv/disassemblies` | REQ_F4114.5.1, REQ_F4114.5.4, REQ_F4114.5.5, REQ_F4114.5.6 | `INV.DISASSEMBLY.VIEW` |
| 4.12 | Product Disassembly Create Interface | `/inv/disassemblies/new` | REQ_F4114.5.2, REQ_F4114.5.4 | `INV.DISASSEMBLY.CREATE` |
| 4.13 | Product Disassembly Edit Interface | `/inv/disassemblies/:id/edit` | REQ_F4114.5.3, REQ_F4114.5.4 | `INV.DISASSEMBLY.EDIT` |

介面編號固定為 5.12 View、5.13 Create、5.14 Edit。三語、亮暗模式；禁用動作顯示缺權或狀態原因；成功提示只在實際保存／過帳後顯示，錯誤顯示欄位／行原因、5xx traceId。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.11.1 | Filters (Input) | Search number, date, state and finished item on server pages. | Find disassemblies. | Text / date / ID | Current company | None | Developer | REQ_F4114.5.1 |
| REQ_IO_A4.11.2 | Disassembly List (Table) | Show number, date, consumed item, quantity, status and version. | Open saved records. | Paged table | VIEW | REQ_IO_A4.11.1 | Developer | REQ_F4114.5.1 |
| REQ_IO_A4.11.3 | Saved Detail (Panel) | Show source, outputs, allocation, tracking, posted cost and approval history. | Review actual outcome. | Panel | VIEW | REQ_IO_A4.11.2 | Developer | REQ_F4114.5.1, REQ_F4114.5.5 |
| REQ_IO_A4.11.4 | Submit / Delete (Button) | Submit or confirm draft deletion with state and permission reasons. | Control lifecycle. | Button | SUBMIT / DELETE; draft | REQ_IO_A4.11.2 | Developer | REQ_F4114.5.4, REQ_F4114.5.6 |
| REQ_IO_A4.11.5 | Print / Export (Button) | Print saved detail or export all filtered pages to formula-safe UTF-8 CSV. The print has the company header, with the logo and stamp when switched on. | Keep review records. | Button | VIEW | REQ_IO_A4.11.2 | Developer | REQ_F4114.5.1 |
| REQ_IO_A4.12.1 | Business Date / Remark (Input) | Set date and optional note. | Describe disassembly. | Date / text | Remark ≤ 1000 | None | Developer | REQ_F4114.5.2 |
| REQ_IO_A4.12.2 | Finished Source (Select) | Choose active item, source warehouse/location and tracking. | Identify consumed stock. | MD IDs / tracking | Current company | REQ_IO_A4.18.1 | Developer | REQ_F4114.5.2 |
| REQ_IO_A4.12.3 | Finished Quantity (Input) | Enter positive base-unit quantity. | Define consumption. | Decimal(19,6) | > 0 | REQ_IO_A4.12.2 | Developer | REQ_F4114.5.2 |
| REQ_IO_A4.12.4 | Component Outputs (Table) | Enter destination items, locations, quantities, tracking and allocation weights; while empty, a hint explains how to add components. | Define outputs and cost basis. | Paged select / decimal | 1–999 rows; positive six-place values | REQ_IO_A4.18.1 | Developer | REQ_F4114.5.2 |
| REQ_IO_A4.12.5 | Save Draft (Button) | Save snapshot without changing stock. | Prepare approval. | Button | CREATE | REQ_IO_A4.12.1 | Developer | REQ_F4114.5.2 |
| REQ_IO_A4.13.1 | Business Date / Remark (Input) | Revise a draft or rejected header. | Correct date and note. | Date / text | Editable state | None | Developer | REQ_F4114.5.3 |
| REQ_IO_A4.13.2 | Finished Source (Input) | Revise consumed item, position, quantity and tracking. | Correct consumption. | IDs / decimal / text | Positive; current company | REQ_IO_A4.13.1 | Developer | REQ_F4114.5.3 |
| REQ_IO_A4.13.3 | Component Outputs (Table) | Revise destination keys, quantities, weights and tracking. | Correct output allocation. | IDs / decimal / text | 1–999 rows | REQ_IO_A4.13.1 | Developer | REQ_F4114.5.3 |
| REQ_IO_A4.13.4 | Save Revision (Button) | Save full replacement with version; rejected document returns to draft. | Preserve one consistent snapshot. | Button | EDIT | REQ_IO_A4.13.2 | Developer | REQ_F4114.5.3 |

## WU-INV-017d 進出存報表介面（ADR-068；待 017b 實作）

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.25 | Inventory Movement Report View Interface | `/inv/reports/stock-flow` | REQ_F4114.15.1, REQ_F4114.15.2 | `INV.REPORT.VIEW`；匯出另需 `INV.REPORT.EXPORT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.25.1 | Date Range (Date Picker) | Select inclusive business dates. | Define opening and period flows. | Two dates | From ≤ to | None | Developer | REQ_F4114.15.1 |
| REQ_IO_A4.25.2 | Item / Warehouse / Location (Dropdown) | Narrow the current company stock keys through authorized selectors. | Limit report scope. | Optional IDs | Current company | REQ_IO_A4.25.1 | Developer | REQ_F4114.15.1 |
| REQ_IO_A4.25.3 | Run Report (Button) | Request one server page and display its query time. | Show a clearly timed snapshot. | Button | VIEW; valid dates | REQ_IO_A4.25.1 | Developer | REQ_F4114.15.1 |
| REQ_IO_A4.25.4 | Stock Flow (Table) | Show opening, inbound, outbound and closing quantities (exact, without trailing zeros, with digit grouping) with a negative warning and total rows. | Explain stock movement per key. | Paged table | Current company | REQ_IO_A4.25.3 | Developer | REQ_F4114.15.1 |
| REQ_IO_A4.25.5 | Export CSV (Button) | Download all filtered rows from one server snapshot and show the actual row count or limit reason. | Obtain complete spreadsheet-safe data. | CSV download | VIEW + EXPORT | REQ_IO_A4.25.4 | Developer | REQ_F4114.15.2 |
| REQ_IO_A4.25.6 | Snapshot and Error Notice (Label) | Show query time, empty result, 400/403/422/500 and network errors with traceId for 5xx. | Prevent stale or misleading results. | Localized text | Three languages | REQ_IO_A4.25.3 | Developer | REQ_F4114.15.1, REQ_F4114.15.2 |

既有 5.23 Lot and Serial Trace Interface 增加完整歷史「匯出 CSV」動作，另需 `INV.TRACKING.EXPORT`，對應 REQ_F4114.15.3；該動作不得把畫面最近 1000 筆當成全部歷史。亮暗三語截圖存於 `tests/qa/INV/screenshots/5.23-*`。5.27 的空資料、無結果、無權限、驗證錯誤、伺服器錯誤及超上限要各有清楚提示；只有真正產出檔案才顯示下載完成。


## WU-INV-013 安全庫存介面（013b 已實作及審查）

查詢狀態同步 URL（WU-INV-SAFETY-UX-P3，2026-12-19）：`keyword`（去空白、最多 100 字）、`warehouseId`、`lowOnly=true`、`sort`（`itemCode` 預設不寫入，另有 `-itemCode`／`shortage`／`-shortage`）、`page`、`pageSize`（預設 1／20 不寫入）。按查詢、改篩選或換頁新增瀏覽紀錄，上一頁／下一頁還原並重新載入；首次載入以取代方式正規化 URL。無效值（非正整數 ID、非清單內每頁筆數、未知排序）退回預設。深連結只有倉庫 ID 時先顯示 `#ID`，再由庫存選項 API 或查詢結果補上代碼與名稱。切換公司照舊清除篩選並回第 1 頁。搜尋框 placeholder 以省略號結尾（`inv.safety.keywordPlaceholder`），aria-label 不變。搜尋框最多輸入 100 字，與 URL 上限一致；要求的頁碼超出結果範圍但仍有資料時，自動改開最後一頁並以取代方式更新 URL，不顯示「沒有符合」（WU-INV-SAFETY-UX-P3-T，2026-12-25）。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.24 | Safety Stock View Interface | `/inv/safety-stock` | REQ_F4114.14.1, REQ_F4114.14.2, REQ_F4114.14.3 | `INV.SAFETY_STOCK.VIEW`；編輯操作另需 EDIT |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.24.1 | Filters (Input) | Search item code/name and warehouse; optionally show only low stock. | Narrow company thresholds. | Text / MD selector / checkbox | Authorized company | None | Developer | REQ_F4114.14.2 |
| REQ_IO_A4.24.2 | Threshold List (Table) | Show item, warehouse, saved minimum, on-hand, low status, suggested quantity, inactive references and query time. | Explain each warning. | Server-paged table | VIEW | REQ_IO_A4.24.1 | Developer | REQ_F4114.14.2, REQ_F4114.14.3 |
| REQ_IO_A4.24.3 | Add Threshold (Button) | Open a form for an active item and warehouse. | Configure a new minimum. | Button | EDIT | REQ_IO_A4.24.2 | Developer | REQ_F4114.14.1 |
| REQ_IO_A4.24.4 | Item / Warehouse (Dropdown) | Select authorized active references through paged INV selectors. | Choose one stock scope. | MD IDs | Current company | REQ_IO_A4.18.1 | Developer | REQ_F4114.14.1 |
| REQ_IO_A4.24.5 | Minimum Quantity (Input) | Enter positive base-unit quantity with at most six decimals. | Set the warning boundary. | Decimal(19,6) | > 0 | REQ_IO_A4.24.4 | Developer | REQ_F4114.14.1 |
| REQ_IO_A4.24.6 | Save / Edit (Button) | Submit create or version-checked update and show a result matching actual changes. | Persist threshold. | Button | EDIT; active references | REQ_IO_A4.24.5 | Developer | REQ_F4114.14.1 |
| REQ_IO_A4.24.7 | Remove (Button) | Confirm version-checked soft deletion with reason when disabled. | Stop future low-stock alerts. | Button | EDIT | REQ_IO_A4.24.2 | Developer | REQ_F4114.14.1 |
| REQ_IO_A4.24.8 | Replenishment Hint (Label) | State that shortage is a suggestion as of query time and does not create a purchase order. | Prevent misleading action expectations. | Localized text | Low rows only | REQ_IO_A4.24.2 | Developer | REQ_F4114.14.3 |

介面支援繁中／簡中／英文與亮暗模式。無門檻、篩選無結果、無權限顯示不同空狀態；409 版本衝突提示重新整理，422 停用引用指明物料或倉庫，5xx 含 traceId，逾時顯示可重試；停用按鈕說明原因。資料變更為 0 筆時不可顯示成功。

## WU-INV-011d／011c 組裝入庫介面（011c 進行中）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 4.8 | Product Assembly View Interface | REQ_F4114.4.1, REQ_F4114.4.4, REQ_F4114.4.5, REQ_F4114.4.6 |
| 4.9 | Product Assembly Create Interface | REQ_F4114.4.2, REQ_F4114.4.4 |
| 4.10 | Product Assembly Edit Interface | REQ_F4114.4.3, REQ_F4114.4.4 |

介面編號固定為 5.9 View、5.10 Create、5.11 Edit，三份生成文件共用此清單。介面三語、亮暗模式；唯讀權限只能查看，不顯示可操作按鈕。停用按鈕須提示缺權或狀態原因；5.10／5.11 日期及成品、耗料的物料／倉庫／數量有必填標示，保存驗證在欄旁顯示原因並聚焦首錯，不送無效資料；API 拒絕顯示欄位／行原因，5xx 顯示 traceId。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.8.1 | Filters (Input) | Search number, date, status and finished item on server pages. | Find assemblies. | Text / date / ID | Current company | None | Developer | REQ_F4114.4.1 |
| REQ_IO_A4.8.2 | Assembly List (Table) | Show document number, date, finished item, quantity, status and version. | Open saved records. | Paged table | VIEW | REQ_IO_A4.8.1 | Developer | REQ_F4114.4.1 |
| REQ_IO_A4.8.3 | Assembly Detail (Panel) | Show saved finished and component lines, tracking, costs and approval history. | Review the actual posted result. | Panel | VIEW | REQ_IO_A4.8.2 | Developer | REQ_F4114.4.1 |
| REQ_IO_A4.8.4 | Submit / Delete (Button) | Submit draft or confirm draft deletion; show state and permission reasons when disabled. | Control document lifecycle. | Button | SUBMIT / DELETE, draft only | REQ_IO_A4.8.2 | Developer | REQ_F4114.4.4, REQ_F4114.4.6 |
| REQ_IO_A4.8.5 | Print / Export (Button) | Print saved detail or export all filtered pages as formula-safe UTF-8 CSV. The print has the company header, with the logo and stamp when switched on. | Keep review records. | Button | VIEW | REQ_IO_A4.8.2 | Developer | REQ_F4114.4.1 |
| REQ_IO_A4.9.1 | Business Date / Remark (Input) | Set assembly date and optional remark. | Describe assembly work. | Date / text | Valid date; remark ≤ 1000 | None | Developer | REQ_F4114.4.2 |
| REQ_IO_A4.9.2 | Finished Item / Destination (Select) | Choose active finished item, warehouse and optional location through authorized paged selector. | Set the receipt key. | MD IDs | Current company | REQ_IO_A4.18.1 | Developer | REQ_F4114.4.2 |
| REQ_IO_A4.9.3 | Finished Quantity / Tracking (Input) | Enter positive six-place base quantity and lot or serial numbers. | Define output. | Decimal / text | Tracking matches quantity | REQ_IO_A4.9.2 | Developer | REQ_F4114.4.2 |
| REQ_IO_A4.9.4 | Components (Table) | Enter 1–999 component items, source warehouse/location, quantity and tracking; while empty, a hint explains how to add components. | Define actual consumption. | Paged select / decimal / text | Total ≤ 1000 lines | REQ_IO_A4.18.1 | Developer | REQ_F4114.4.2 |
| REQ_IO_A4.9.5 | Save Draft (Button) | Save entered snapshot without changing stock. | Prepare approval. | Button | CREATE | REQ_IO_A4.9.1 | Developer | REQ_F4114.4.2 |
| REQ_IO_A4.10.1 | Business Date / Remark (Input) | Revise a draft or rejected assembly. | Correct header. | Date / text | Editable state | None | Developer | REQ_F4114.4.3 |
| REQ_IO_A4.10.2 | Finished Line (Input) | Revise item, destination, quantity and tracking. | Correct output. | IDs / decimal / text | Positive; current company | REQ_IO_A4.10.1 | Developer | REQ_F4114.4.3 |
| REQ_IO_A4.10.3 | Component Lines (Table) | Revise component source keys, quantities and tracking. | Correct consumption. | IDs / decimal / text | 1–999 lines | REQ_IO_A4.10.1 | Developer | REQ_F4114.4.3 |
| REQ_IO_A4.10.4 | Save Revision (Button) | Save full replacement with version; rejected document returns to draft. | Preserve a consistent snapshot. | Button | EDIT | REQ_IO_A4.10.2 | Developer | REQ_F4114.4.3 |

## WU-INV-016d Select Data Interface（設計；016b1 前端選項入口、016b2b1 停用引用顯示契約完成，016b2b2–b4 表單接入待實作）

介面 4.4.1.4.18 的名稱固定為 `Select Data Interface`；以共用彈窗在 INV 建立／編輯頁呈現物料、倉庫、儲位三種模式，不建立獨立導航路由。開啟按鈕由所在表單 CREATE／EDIT 權限保護，選項查詢亦由 INV 表單權限保護。彈窗沿用 `erp-select-dialog` 的搜尋、伺服器分頁、確認與取消；三語及暗色用共用 token。實際選擇只更新草稿，保存仍由服務端驗證。既有停用引用需在表單顯示但不進入新選項。

WU-INV-018 QA 補充：選擇框分別提示沒有可選資料、搜尋無結果及載入失敗；失敗不顯示舊選項，500 顯示 traceId。選取後取消不改父表單，確認後才套用草稿。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.18 | Select Data Interface | INV 單據建立／編輯頁的彈窗 | REQ_F4114.8.1, REQ_F4114.8.2, REQ_F4114.8.3 | 所在單據 CREATE／EDIT；選項 API 同權限 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.18.1 | Data Type (Label) | Show Item, Warehouse or Storage Location mode and current warehouse for location mode. | Identify the selection context. | Localized text | Three modes | None | Developer | REQ_F4114.8.1, REQ_F4114.8.2 |
| REQ_IO_A4.18.2 | Keyword (Input) | Search code or name and reset to first page. | Find master data without loading every row. | Text | Trimmed; server paging | REQ_IO_A4.18.1 | Developer | REQ_F4114.8.1, REQ_F4114.8.2 |
| REQ_IO_A4.18.3 | Options (Table) | Show active company options with code and name; location rows belong to selected warehouse. | Choose an eligible ID. | Paged table | Stable code/ID order | REQ_IO_A4.18.2 | Developer | REQ_F4114.8.1, REQ_F4114.8.2 |
| REQ_IO_A4.18.4 | Select (Checkbox) | Mark a row; document lines use one choice at a time. | Stage a selection. | Row ID | Current result or retained selection | REQ_IO_A4.18.3 | Developer | REQ_F4114.8.3 |
| REQ_IO_A4.18.5 | Confirm (Button) | Return the selected ID to the parent draft; location is cleared if warehouse changes. | Apply selection before document save. | Button | Requires selection | REQ_IO_A4.18.4 | Developer | REQ_F4114.8.2, REQ_F4114.8.3 |
| REQ_IO_A4.18.6 | Cancel (Button) | Close without changing the parent draft; Esc has the same result. | Avoid accidental edits. | Button | Always available | None | Developer | REQ_F4114.8.3 |

## WU-INV-015d PUR／SD 核准介面邊界

5.8 Sales Outbound (Approval) 與 5.19 Purchase Inbound (Approval) 保留介面編號，現階段不分配 INV `REQ_IO_A`：兩個操作畫面要由 SD／PUR 實際單據或 SYS 待審任務提供，使用來源模組權限，不建立可直接呼叫 INV 過帳的頁面。來源模組設計時須將畫面欄位與截圖追溯至這兩個介面；015b 完成前狀態維持未開始。

## WU-INV-014d 估值介面設計（014b 實作）

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.23 | Inventory Valuation View Interface | `/inv/valuations` | REQ_F4114.13.1, REQ_F4114.13.2, REQ_F4114.13.3 | `INV.VALUATION.VIEW` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.23.1 | Item (Select) | Select a company item through the INV valuation options backed by the MD read-only contract; only valuation permission is required. | Choose the cost pool. | MD ID | Positive ID | None | Developer | REQ_F4114.13.1 |
| REQ_IO_A4.23.2 | Posting Cutoff (Date Time Picker) | Set an optional posting time cutoff. | Review a provisional historical value. | Local UTC+8 date and time | Valid datetime | REQ_IO_A4.23.1 | Developer | REQ_F4114.13.1 |
| REQ_IO_A4.23.3 | Valuation Result (Panel) | Show quantity without trailing zeros, value rounded to two decimals, average unit cost rounded to four decimals, movement count, cutoff time (yyyy-MM-dd HH:mm) and provisional status. | Review the moving average result. | Decimal / status | Value is blank when Unpriced | REQ_IO_A4.23.1 | Developer | REQ_F4114.13.1, REQ_F4114.13.3 |
| REQ_IO_A4.23.4 | Unpriced Warning (Label) | Show the unpriced quantity and why value is unavailable. | Prevent treating an unknown cost as zero. | Text / decimal(19,6) | Visible when Unpriced | REQ_IO_A4.23.3 | Developer | REQ_F4114.13.2 |

014b 頁面需三語、暗色及按權限顯示；結果固定標「暫估」，不作 FI 已過帳值。無權限者不得進入路由。

## WU-INV-010b 盤點介面（已實作）

4.4.1.4.17 Stocktake Create Interface 由範圍查詢與實盤表格組成。
- 「查詢」按鈕建立快照草稿，網址改為 `/inv/stocktakes/:id/count`，同一元件繼續作為實盤頁；草稿與駁回修訂也用此頁。
- 列表、詳情與盈虧差異報告是 MyERP 新增的 5.24 Stocktake View Interface（ADR-062；5.21–5.23 為期初及批序號擴充介面）。
- 三語與暗色沿用 INV 單據頁；倉庫、類別、物料、儲位名稱由 MD API 取得。
- 實盤數量保持六位十進位文字，差異即時顯示；盤虧以負號表示。重盤行顯示提示，實地新增行可在保存前移除。
- 送審若回 `SNAPSHOT_STALE`，列出變動鍵，並提供「重新快照」按鈕。
- 列表按單號／備註、業務日期及狀態篩選，以 API 分頁；草稿可按版本送審或確認後刪除。詳情顯示 MD 名稱、審批狀態、差異合計及逐批序號，可只列有盈虧異動的行；列印報告及按目前篩選逐頁取完的 UTF-8 CSV 只讀已保存資料，文字欄防公式注入。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.17 | Stocktake Create Interface | `/inv/stocktakes/new`、`/inv/stocktakes/:id/count` | REQ_F4114.7.1, REQ_F4114.7.4, REQ_F4114.7.5 | 建立需 `INV.STOCKTAKE.CREATE`；實盤需 EDIT；送審按鈕需 SUBMIT |
| 4.22 | Stocktake View Interface | `/inv/stocktakes` | REQ_F4114.7.2, REQ_F4114.7.3, REQ_F4114.7.5, REQ_F4114.7.6, REQ_F4114.7.7 | `INV.STOCKTAKE.VIEW`；操作另需 SUBMIT／DELETE |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.17.1 | Warehouse (Select) | Open the paged Select Data Interface for multiple warehouses and show confirmed choices. | Choose one or more warehouses to count. | MD IDs | 1–20 active company warehouses | REQ_IO_A4.18.1 | Developer | REQ_F4114.7.1, REQ_F4114.8.2 |
| REQ_IO_A4.17.2 | Category (Select) | Select labelled "Category". | Limit the count to item categories and their children. | MD IDs | 0–50 categories | None | Developer | REQ_F4114.7.1 |
| REQ_IO_A4.17.3 | Item (Select) | Open the paged Select Data Interface for multiple items and show confirmed choices. | Limit the count to selected items. | MD IDs | 0–500 items | REQ_IO_A4.18.1 | Developer | REQ_F4114.7.1, REQ_F4114.8.1 |
| REQ_IO_A4.17.4 | Search (Button) | Button labeled "Search". | Create the stocktake draft and snapshot of book quantities. | Button | CREATE; up to 5,000 lines | REQ_IO_A4.17.1 | Developer | REQ_F4114.7.1 |
| REQ_IO_A4.17.5 | Stocktaking Inventory (Input) | Input with header "Stock Taking Inventory" in the stocktake table. | Enter the counted quantity of each line, lot or serial. | Decimal(19,6) | ≥ 0; serial 0 or 1 | REQ_IO_A4.17.4 | Developer | REQ_F4114.7.4 |
| REQ_IO_A4.17.6 | Remarks (Input) | Input labelled "Remarks" in the stocktake header. | Enter remarks of the stocktake. | Text | 0–1000 characters | None | Developer | REQ_F4114.7.1, REQ_F4114.7.4 |
| REQ_IO_A4.17.7 | Generate Inventory Gain and Loss Document (Button) | Save counts and submit the stocktake for approval. | Post gains and losses after final approval. | Button | SUBMIT; all lines counted | REQ_IO_A4.17.5 | Developer | REQ_F4114.7.5 |
| REQ_IO_A4.17.8 | Business Date (Date Picker) | Set the stocktake business date. | Date the gain and loss movements. | Date | Not later than today | None | Developer | REQ_F4114.7.1 |
| REQ_IO_A4.17.9 | Add Found Line (Button) | Add an item, warehouse and location found on site with zero book quantity. | Record unbooked stock. | Button / MD IDs | Warehouse in scope, active item | REQ_IO_A4.17.5 | Developer | REQ_F4114.7.4 |
| REQ_IO_A4.17.10 | Save Counts / Fill Uncounted (Button) | Save counts with version, or fill uncounted lines with book quantity. | Keep counting progress. | Button | EDIT | REQ_IO_A4.17.5 | Developer | REQ_F4114.7.4 |
| REQ_IO_A4.17.11 | Refresh Snapshot (Button) | Re-read book quantities, keep counts and flag changed lines. | Resolve a stale snapshot. | Button | EDIT; draft only | REQ_IO_A4.17.4 | Developer | REQ_F4114.7.4 |
| REQ_IO_A4.22.1 | Filters (Input) | Filter by document number or remark, date range and status. | Find stocktakes. | Text / date / status | From ≤ To | None | Developer | REQ_F4114.7.3 |
| REQ_IO_A4.22.2 | Stocktake List (Table) | Show paged company stocktakes with line and counted counts; open detail to inspect approval state. | Review records. | Table | VIEW; server paging | REQ_IO_A4.22.1 | Developer | REQ_F4114.7.3 |
| REQ_IO_A4.22.3 | Gain and Loss Report (Panel) | Show MD item, warehouse and location names, book, counted, net difference, gain/loss quantities and type per line, plus each lot or serial and full-document totals. | Review inventory profit and loss. | Panel | VIEW; difference-only toggle (gain/loss at tracking granularity) | REQ_IO_A4.22.2 | Developer | REQ_F4114.7.2 |
| REQ_IO_A4.22.4 | Submit / Delete (Button) | Submit a draft or delete a draft with confirmation. | Control lifecycle. | Button | SUBMIT / DELETE | REQ_IO_A4.22.2 | Developer | REQ_F4114.7.5, REQ_F4114.7.7 |
| REQ_IO_A4.22.5 | Print / Export (Button) | Print the gain and loss report or fetch every page under current filters for UTF-8 CSV with spreadsheet formula neutralization. The print has the company header, with the logo and stamp when switched on. | Keep stocktake records. | Button | VIEW | REQ_IO_A4.22.3 | Developer | REQ_F4114.7.2 |

## WU-INV-009b 庫存調撥介面（已實作）

實作：`transfer-page.ts`（5.16）、`transfer-form.ts`（5.15／5.17）、`transfer.service.ts`；選單「庫存調撥」（`INV.TRANSFER.VIEW`）。表單在儲存前阻擋來源與目的結存鍵完全相同（即時提示）；已輸入的批序號須與數量相符，空白則留待送審由後端檢查。列表篩選依 API 契約為單號／備註關鍵字、日期區間、狀態（API 不提供物料／倉庫篩選，需要時另開單元）。詳情只為有指定儲位的倉庫查詢儲位名稱。CSV 檔名 `inventory-transfers.csv`，逐行列出兩側 ID 與批序號，文字以單引號中和公式。

MyERP 介面次序固定 4.4.1.4.14 建立、5.16 查看、5.17 編輯。路由 `/inv/transfers/new`、`/inv/transfers`、`/inv/transfers/:id/edit`；三語及暗色模式沿用 INV 單據頁。MD API 提供物料、兩側倉庫／儲位名稱，兩側儲位選項各按所選倉庫過濾。數量保持六位十進位文字，批序號依物料追蹤方式輸入，送審前顯示必填與合計錯誤；批序號原樣從來源轉到目的，不提供目的端改號欄位。列表以 API 分頁，列印與防公式注入 CSV 只使用已保存單據並依目前篩選逐頁取完。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.14 | Inventory Transfer Create Interface | `/inv/transfers/new` | REQ_F4114.6.2 | `INV.TRANSFER.CREATE` |
| 4.15 | Inventory Transfer View Interface | `/inv/transfers` | REQ_F4114.6.1, REQ_F4114.6.4, REQ_F4114.6.5, REQ_F4114.6.6 | `INV.TRANSFER.VIEW`；操作另需 SUBMIT／DELETE |
| 4.16 | Inventory Transfer Edit Interface | `/inv/transfers/:id/edit` | REQ_F4114.6.3 | `INV.TRANSFER.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.14.1 | Business Date (Date Picker) | Set transfer business date. | Date both movements. | Date | Valid business date | None | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.14.2 | Item (Dropdown) | Select an active company item per line. | Identify stock. | MD ID | Active item | None | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.14.3 | Source Warehouse / Location (Dropdown) | Select the issuing warehouse and optional bin. | Set source balance key. | MD IDs | Current company, active | REQ_IO_A4.14.2 | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.14.4 | Destination Warehouse / Location (Dropdown) | Select a different receiving balance key. | Set destination. | MD IDs | Different key, active | REQ_IO_A4.14.3 | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.14.5 | Quantity / Tracking (Input) | Enter six-decimal base quantity and source lot or serial numbers. | Transfer exact tracked units. | Decimal(19,6) / text | Positive; tracking total equals quantity | REQ_IO_A4.14.2 | Developer | REQ_F4114.6.2, REQ_F4114.6.4 |
| REQ_IO_A4.14.6 | Save Draft (Button) | Validate and save without changing stock. | Prepare approval. | Button | CREATE | REQ_IO_A4.14.1 | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.14.7 | Remark (Input) | Optional remark of the transfer. | Record the reason or reference. | Text | 0–500 characters | None | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.14.8 | Add / Remove Line (Button) | Adds a blank transfer line or removes one. | Record several items in one document. | Button | At least one line remains | None | Developer | REQ_F4114.6.2 |
| REQ_IO_A4.15.1 | Filters (Input) | Filter by document number, date and status. | Find transfers. | Text / date / status | From ≤ To | None | Developer | REQ_F4114.6.1 |
| REQ_IO_A4.15.2 | Transfer List (Table) | Show paged company transfers, quantity and approval state. | Review records. | Table | VIEW | REQ_IO_A4.15.1 | Developer | REQ_F4114.6.1 |
| REQ_IO_A4.15.3 | Detail (Panel) | Show stored lines, both locations, tracking and approval. | Inspect movement pair. | Panel | VIEW | REQ_IO_A4.15.2 | Developer | REQ_F4114.6.1 |
| REQ_IO_A4.15.4 | Submit / Delete (Button) | Submit a draft or delete a draft with confirmation. | Control lifecycle. | Button | SUBMIT / DELETE | REQ_IO_A4.15.2 | Developer | REQ_F4114.6.4, REQ_F4114.6.6 |
| REQ_IO_A4.15.5 | Print / Export (Button) | Print detail or export filtered records to safe UTF-8 CSV. The print has the company header, with the logo and stamp when switched on. | Keep transfer records. | Button | VIEW | REQ_IO_A4.15.2 | Developer | REQ_F4114.6.1 |
| REQ_IO_A4.16.1 | Business Date / Remark (Input) | Revise a draft or rejected transfer. | Correct header. | Date / text | Editable status | None | Developer | REQ_F4114.6.3 |
| REQ_IO_A4.16.2 | Source / Destination (Dropdown) | Revise both balance keys per line. | Correct route. | MD IDs | Different active keys | REQ_IO_A4.16.1 | Developer | REQ_F4114.6.3 |
| REQ_IO_A4.16.3 | Quantity / Tracking (Input) | Revise quantity and matching lot or serial list. | Correct moved units. | Decimal(19,6) / text | Tracking total equals quantity at submit | REQ_IO_A4.16.2 | Developer | REQ_F4114.6.3 |
| REQ_IO_A4.16.4 | Save Revision (Button) | Replace draft lines with version check. | Persist correction. | Button | EDIT | REQ_IO_A4.16.1 | Developer | REQ_F4114.6.3 |

WU-INV-FORM-REMOVE-P3：5.15／5.17 轉倉與 5.22 期初明細的移除按鈕加 `remove-line` 類別，取消內距與省略號截斷，`×` 在 40px 欄內完整顯示（與 5.5／5.7 其他出庫一致）。

WU-INV-006a 無新介面；006b 完成 4.4.1.4.1 Inventory View Interface。API 回應使用 MD ID 及過帳時代碼快照，頁面按權限顯示結存／異動分頁。

WU-INV-018 的 5.1 QA：無篩選零資料與套用篩選無結果使用不同空狀態；500 顯示可回報的 traceId 並清除舊表格，重試會清除錯誤；日期倒置顯示原因且不送查詢。未選倉庫時停用儲位選擇並說明原因。畫面僅唯讀，沒有成功、部分成功或略過提示。

## WU-INV-007b 物料期初庫存介面

本節為 Product Initial Stock 介面。列表路由 `/inv/opening-stocks`（庫存選單「期初庫存」），批次輸入 `/inv/opening-stocks/new`。物料、倉庫、儲位以 MD API 選擇（只列啟用）並顯示「代碼 · 名稱」。每個批次進入頁面時以 `crypto.randomUUID()` 產生 `requestKey`；網絡失敗重試沿用同一鍵（伺服器 200 `replayed` 視為成功）；409 `REQUEST_CONFLICT` 換新鍵並要求重新預覽；422 `HAS_ERRORS` 自動重新預覽顯示逐行錯誤。任何修改都使預覽失效，只有預覽零錯誤且內容未變才可提交。列表列印單批明細，CSV 依目前篩選逐頁取得全部批次並防公式注入（ADR-056）。批次提交即過帳，無修改／刪除。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.19 | Product Initial Stock View Interface | `/inv/opening-stocks` | REQ_F4114.11.1 | `INV.OPENING_STOCK.VIEW`；新增按鈕另需 CREATE |
| 4.20 | Product Initial Stock Create Interface | `/inv/opening-stocks/new` | REQ_F4114.11.2, REQ_F4114.11.3, REQ_F4114.11.4 | `INV.OPENING_STOCK.CREATE` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.19.1 | Opening Date Range (Date Picker) | Filter batches by opening date inclusively. | Narrow results. | Date | From ≤ To | None | Developer | REQ_F4114.11.1 |
| REQ_IO_A4.19.2 | Item / Warehouse (Dropdown) | Filter batches containing the MD item or warehouse. | Narrow results. | ID | Current company | None | Developer | REQ_F4114.11.1 |
| REQ_IO_A4.19.3 | Keyword (Textbox) | Match remark or request key. | Find a batch. | Text | Partial match | None | Developer | REQ_F4114.11.1 |
| REQ_IO_A4.19.4 | Batch List (Table) | Paged batches with lines, quantity, amount, remark and posted time (yyyy-MM-dd HH:mm). | Review opening stock. | Table | Authorized company | REQ_IO_A4.19.1 | Developer | REQ_F4114.11.1 |
| REQ_IO_A4.19.5 | Batch Detail (Panel) | Lines by line number with MD names, quantity, unit cost and amount. | Inspect a batch. | Table | Authorized company | REQ_IO_A4.19.4 | Developer | REQ_F4114.11.1 |
| REQ_IO_A4.19.6 | Print / Export (Button) | Print one batch; export filtered batches as formula-safe UTF-8 CSV. The print has the company header, with the logo and stamp when switched on. | Keep records. | Button | Authorized | REQ_IO_A4.19.4 | Developer | REQ_F4114.11.1 |
| REQ_IO_A4.20.1 | Opening Date (Date Picker) | Date the opening balance takes effect. | Set start of stock history. | Date | ≤ today; ≤ earliest movement | None | Developer | REQ_F4114.11.2, REQ_F4114.11.3 |
| REQ_IO_A4.20.2 | Item / Warehouse / Location (Dropdown) | Active MD references per line; location limited to the warehouse. | Identify balance key. | ID | Active, current company | REQ_IO_A4.20.1 | Developer | REQ_F4114.11.3 |
| REQ_IO_A4.20.3 | Quantity / Unit Cost (Textbox) | Base-unit quantity and unit cost. | Value opening stock. | Decimal(6) | Quantity > 0; cost ≥ 0 | REQ_IO_A4.20.2 | Developer | REQ_F4114.11.3 |
| REQ_IO_A4.20.4 | Preview (Button) | Validate without saving; show per-line trilingual errors and totals. | Catch errors before posting. | Button | CREATE | REQ_IO_A4.20.1 | Developer | REQ_F4114.11.2 |
| REQ_IO_A4.20.5 | Submit (Button) | Post a clean, unchanged preview once; retry reuses the batch request key. | Post opening stock idempotently. | Button | Clean preview | REQ_IO_A4.20.4 | Developer | REQ_F4114.11.3, REQ_F4114.11.4 |

## WU-INV-006b 庫存查詢介面

路由 `/inv/stock-query`；任一查看權限可進入，結存與異動分頁各按自己的權限顯示。物料、倉庫、儲位名稱由 MD API 取得；同公司篩選、分頁與日期／方向查詢由 INV API 執行。列印及供 Excel 開啟的 UTF-8 CSV 按目前分頁以外的完整篩選結果逐頁擷取，CSV 文字欄位防公式注入（ADR-056）。

查詢狀態同步 URL（WU-INV-QRY-URL，2026-12-19）：頁籤 `tab=movements`（結存為預設不寫入）、`itemId`、`warehouseId`、`locationId`、異動頁籤專用的 `from`／`to`／`direction`，以及 `page`、`pageSize`（預設 1／20 不寫入）。按查詢、切換頁籤或換頁時新增瀏覽紀錄，上一頁／下一頁還原查詢並重新載入；首次載入與切換公司以取代方式正規化 URL。無效值（非正整數 ID、非清單內每頁筆數、無權限頁籤、非 YYYY-MM-DD 日期、起始日晚於截止日、未選倉庫的儲位）退回預設，不呼叫錯誤查詢。切換公司仍清除物料／倉庫／儲位篩選並回第 1 頁。不存在的日期（例如 2 月 30 日）同樣視為無效值。已輸入倒置日期但未查詢時，換頁或重按異動頁籤與按查詢一樣會被拒絕：提示並聚焦截止日，保留輸入、原頁及 URL，不送出查詢（WU-INV-QRY-URL-T，2026-12-25）。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.1 | Inventory View Interface | `/inv/stock-query` | REQ_F4114.1.1, REQ_F4114.1.2 | `INV.INVENTORY.VIEW` 或 `INV.MOVEMENT.VIEW`；分頁各自授權 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.1.1 | Balance Tab (Button) | Show current on-hand balance. | Inspect stock. | Button | INVENTORY.VIEW | None | Developer | REQ_F4114.1.1, REQ_F4114.10.3 |
| REQ_IO_A4.1.2 | Movement Tab (Button) | Show posted movement history. | Trace stock changes. | Button | MOVEMENT.VIEW | None | Developer | REQ_F4114.1.2 |
| REQ_IO_A4.1.3 | Item (Dropdown) | Filter by MD item. | Narrow results. | ID | Current company | None | Developer | REQ_F4114.1.1, REQ_F4114.1.2 |
| REQ_IO_A4.1.4 | Warehouse (Dropdown) | Filter by MD warehouse. | Narrow results. | ID | Current company | None | Developer | REQ_F4114.1.1, REQ_F4114.1.2 |
| REQ_IO_A4.1.5 | Location (Dropdown) | Filter by warehouse location. | Narrow results. | ID | Selected warehouse | REQ_IO_A4.1.4 | Developer | REQ_F4114.1.1, REQ_F4114.1.2 |
| REQ_IO_A4.1.6 | Date Range (Date Picker) | Filter movement business dates inclusively. | Limit history. | Date | From ≤ To | REQ_IO_A4.1.2 | Developer | REQ_F4114.1.2 |
| REQ_IO_A4.1.7 | Direction (Dropdown) | Filter inward or outward movements. | Limit history. | In / Out | Posted directions | REQ_IO_A4.1.2 | Developer | REQ_F4114.1.2 |
| REQ_IO_A4.1.8 | Search (Button) | Apply selected filters. | Refresh result. | Button | Authorized | REQ_IO_A4.1.3 | Developer | REQ_F4114.1.1, REQ_F4114.1.2 |
| REQ_IO_A4.1.9 | Stock Results (Table) | Show paged balances or movement details with MD names. | Inspect company stock. | Table | Authorized company | REQ_IO_A4.1.1, REQ_IO_A4.1.2 | Developer | REQ_F4114.1.1, REQ_F4114.1.2, REQ_F4114.10.3 |
| REQ_IO_A4.1.10 | Print (Button) | Print all filtered rows. The print has the company header, with the logo and stamp when switched on. | Produce stock register. | Button | Authorized | REQ_IO_A4.1.9 | Developer | REQ_F4114.1.1, REQ_F4114.1.2 |
| REQ_IO_A4.1.11 | Export (Button) | Download safe CSV for Excel. | Analyze filtered stock. | Button | Authorized | REQ_IO_A4.1.9 | Developer | REQ_F4114.1.1, REQ_F4114.1.2 |

WU-INV-001 無使用者頁面；前端在 WU-INV-004 起隨業務單據加入三語、暗色模式、路由權限與 Playwright 驗收。庫存查詢介面由 WU-INV-006 實作，期初庫存介面 4.4.1.7.14 由 WU-INV-007 實作。

## WU-INV-004 其他入庫介面（WU-INV-004b 實作）

介面次序固定為 4.4.1.4.2 建立、5.3 查看、5.4 編輯。三頁均須三語、暗色模式與鍵盤可操作，無權限時隱藏操作。

前端 lazy 路由為 `/inv/other-receipts`、`/new`、`/:id/edit`，各自以 VIEW／CREATE／EDIT 守衛。列表以 API 分頁，支援關鍵字、日期及狀態篩選；草稿列可送審與刪除，駁回列可修訂；查看明細和列印需 VIEW。物料、倉庫、儲位選項與名稱由 MD API 取得，表單按倉庫載入儲位。六位小數的數量與單價在提交前檢查。列印與匯出格式見 ADR-056。

列表篩選欄顯示可見標籤；迄日早於起日時在欄旁提示並聚焦迄日，不送出查詢。空資料、篩選無結果與讀取失敗各有獨立提示；讀取失敗清空舊列與明細，伺服器錯誤顯示 traceId。詳情關閉按鈕提供可讀名稱。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.2 | Other Inbound Create Interface | `/inv/other-receipts/new` | REQ_F4114.2.2 | `INV.OTHER_RECEIPT.CREATE` |
| 4.3 | Other Inbound View Interface | `/inv/other-receipts` | REQ_F4114.2.1, REQ_F4114.2.4, REQ_F4114.2.5, REQ_F4114.2.6 | `INV.OTHER_RECEIPT.VIEW`；操作另需 SUBMIT／DELETE |
| 4.4 | Other Inbound Edit Interface | `/inv/other-receipts/:id/edit` | REQ_F4114.2.3 | `INV.OTHER_RECEIPT.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.2.1 | Business Date (Date Picker) | Receipt business date. | Set posting date. | Date | Valid business date | None | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.2 | Warehouse (Dropdown) | Select a company warehouse. | Choose receipt destination. | ID | Active warehouse | None | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.3 | Item (Dropdown) | Select a company item for each row. | Identify stock. | ID | Active item | None | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.4 | Location (Dropdown) | Select a warehouse location when required. | Identify stock bin. | ID | Active location in warehouse | REQ_IO_A4.2.2 | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.5 | Quantity (Input) | Enter basic-unit receipt quantity. | Increase stock after approval. | Decimal (19,6) | > 0 | REQ_IO_A4.2.3 | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.6 | Unit Cost (Input) | Enter non-negative receipt cost. | Capture cost basis. | Decimal (19,6) | >= 0 | REQ_IO_A4.2.3 | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.7 | Save Draft (Button) | Save without posting stock. | Create receipt draft. | Button | Authorized | REQ_IO_A4.2.1 | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.3.1 | Receipt List (Table) | Company-scoped paged receipts. | View records and state. | Table | Current company | None | Developer | REQ_F4114.2.1 |
| REQ_IO_A4.3.2 | Submit (Button) | Submit draft for SYS approval. | Start approval. | Button | Draft only | REQ_IO_A4.3.1 | Developer | REQ_F4114.2.4 |
| REQ_IO_A4.3.3 | Print (Button) | Print saved receipt. The print has the company header, with the logo and stamp when switched on. | Produce document copy. | Button | Authorized | REQ_IO_A4.3.1 | Developer | REQ_F4114.2.1 |
| REQ_IO_A4.3.4 | Export (Button) | Export filtered records. | Share receipt register. | Button | Authorized | REQ_IO_A4.3.1 | Developer | REQ_F4114.2.1 |
| REQ_IO_A4.3.5 | Delete (Button) | Soft-delete a draft. | Withdraw unused receipt. | Button | Draft only | REQ_IO_A4.3.1 | Developer | REQ_F4114.2.6 |
| REQ_IO_A4.3.6 | Filters (Input / Dropdown) | Filters saved receipts and searches or resets the list. | Find a saved receipt. | Text / date / status | Current company | REQ_IO_A4.3.1 | Developer | REQ_F4114.2.1 |
| REQ_IO_A4.3.7 | Saved Detail (Panel) | Shows the saved receipt with its lines, status and approval history. | Inspect the saved receipt. | Panel | VIEW permission | REQ_IO_A4.3.1 | Developer | REQ_F4114.2.1 |
| REQ_IO_A4.4.1 | Receipt Lines (Table) | Replace all draft lines and show validation. | Revise item, quantity and cost. | Table | Draft only | REQ_IO_A4.2.3 | Developer | REQ_F4114.2.3 |
| REQ_IO_A4.4.2 | Save Changes (Button) | Save with version check. | Prevent lost updates. | Button | Draft only | REQ_IO_A4.4.1 | Developer | REQ_F4114.2.3 |

5.2／5.4 已修改草稿時返回列表或關閉頁面須提示未存變更；取消離開要保留欄值。保存失敗保留草稿，5xx 錯誤提示包含 traceId。

WU-INV-REC-FORM-ATTR：5.2／5.4 輸入欄固定 `name`（`businessDate`、`remark`、明細 `quantity-<列序>`、`unitCost-<列序>`）及 `autocomplete="off"`，避免瀏覽器以舊輸入自動填寫；數量與單價另加 `spellcheck="false"`。

## WU-INV-005b 其他出庫介面（已實作）

介面次序固定為 5.5 建立、5.6 查看、5.7 編輯；路由 `/inv/other-issues/new`、`/inv/other-issues`、`/inv/other-issues/:id/edit`。三語、暗色模式、權限守衛、MD 名稱及列印／CSV 匯出沿用其他入庫模式；提交時後端可能因庫存不足回 422，須保留草稿內容並顯示本地化錯誤。單價顯示為「估算單價」，不可暗示已入帳成本。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.5 | Other Outbound Create Interface | `/inv/other-issues/new` | REQ_F4114.3.2 | `INV.OTHER_ISSUE.CREATE` |
| 4.6 | Other Outbound View Interface | `/inv/other-issues` | REQ_F4114.3.1, REQ_F4114.3.4, REQ_F4114.3.5, REQ_F4114.3.6 | `INV.OTHER_ISSUE.VIEW`；操作另需 SUBMIT／DELETE |
| 4.7 | Other Outbound Edit Interface | `/inv/other-issues/:id/edit` | REQ_F4114.3.3 | `INV.OTHER_ISSUE.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.5.1 | Business Date (Date Picker) | Required issue business date; an invalid save shows a field-level reason and focuses the first invalid control. | Set posting date. | Date | Valid business date | None | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.2 | Warehouse (Dropdown) | Select company warehouse. | Identify source warehouse. | ID | Active warehouse | None | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.3 | Item (Dropdown) | Select company item. | Identify stock. | ID | Active item | None | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.4 | Location (Dropdown) | Select source location when required. | Identify stock bin. | ID | Active location | REQ_IO_A4.5.2 | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.5 | Quantity (Input) | Enter basic-unit issue quantity. | Decrease stock after approval. | Decimal (19,6) | > 0 | REQ_IO_A4.5.3 | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.6 | Estimated Unit Cost (Input) | Enter non-negative approval estimate. | Calculate approval threshold. | Decimal (19,6) | >= 0 | REQ_IO_A4.5.3 | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.7 | Save Draft (Button) | Save without posting stock; invalid values stay on the form, and unsaved navigation requires confirmation. | Create issue draft. | Button | Authorized | REQ_IO_A4.5.1 | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.6.1 | Issue List (Table) | Company-scoped paged issues. | View records. | Table | Current company | None | Developer | REQ_F4114.3.1 |
| REQ_IO_A4.6.2 | Submit (Button) | Submit draft to SYS. | Start approval. | Button | Draft only | REQ_IO_A4.6.1 | Developer | REQ_F4114.3.4 |
| REQ_IO_A4.6.3 | Print (Button) | Print saved issue. The print has the company header, with the logo and stamp when switched on. | Produce document copy. | Button | Authorized | REQ_IO_A4.6.1 | Developer | REQ_F4114.3.1 |
| REQ_IO_A4.6.4 | Export (Button) | Export filtered issues. | Share issue register. | Button | Authorized | REQ_IO_A4.6.1 | Developer | REQ_F4114.3.1 |
| REQ_IO_A4.6.5 | Delete (Button) | Soft-delete draft. | Withdraw unused issue. | Button | Draft only | REQ_IO_A4.6.1 | Developer | REQ_F4114.3.6 |
| REQ_IO_A4.6.6 | Filters (Input / Dropdown) | Filters saved issues and searches or resets the list. | Find a saved issue. | Text / date / status | Current company | REQ_IO_A4.6.1 | Developer | REQ_F4114.3.1 |
| REQ_IO_A4.6.7 | Saved Detail (Panel) | Shows the saved issue with its lines, status and approval history. | Inspect the saved issue. | Panel | VIEW permission | REQ_IO_A4.6.1 | Developer | REQ_F4114.3.1 |
| REQ_IO_A4.7.1 | Issue Lines (Table) | Replace all draft lines. | Revise item and quantity. | Table | Draft or rejected | REQ_IO_A4.5.3 | Developer | REQ_F4114.3.3 |
| REQ_IO_A4.7.2 | Save Changes (Button) | Save with version check; invalid values stay on the form, and unsaved navigation requires confirmation. | Prevent lost updates. | Button | Draft or rejected | REQ_IO_A4.7.1 | Developer | REQ_F4114.3.3 |

WU-INV-018 的 5.6 QA：未篩選零資料、篩選無結果與讀取失敗分別提示；列表 500 顯示 traceId 並清除舊列及詳情。日期倒置在迄日欄旁顯示原因、聚焦並停止查詢。搜尋、起日、迄日及狀態有可見標籤，詳情關閉按鈕有可讀名稱。其餘提交、刪除、詳情及網絡錯誤狀態仍待 QA。

WU-INV-ISS-FORM-ATTR：5.5／5.7 輸入欄固定 `name`（`businessDate`、`remark`、明細 `quantity-<列序>`、`unitCost-<列序>`）及 `autocomplete="off"`，避免瀏覽器以舊輸入自動填寫；數量與估算單價另加 `spellcheck="false"`。

WU-INV-018 的 5.7 QA：正常編輯圖使用啟用的已存物料與倉庫，停用的已存引用另列狀態；缺日期或數量時在欄旁顯示原因並聚焦首錯。改正後清除舊錯誤，未存離開先確認，取消後保留表單內容。亮暗圖已審；409／422／500、網絡與權限狀態仍待 QA。

## WU-INV-008c 批號／序號輸入及追溯

物料 `trackingMode` 決定輸入區：`Lot` 可逐列輸入批號、數量，入庫可填生產日期及有效期限；`Serial` 用多行貼上，每行一個序號，數量固定 1。三種單據提交前以基本單位六位小數檢查合計，期初預覽同樣檢查。追溯列表使用伺服器分頁，明細顯示目前位置及最近最多 1000 筆異動，截斷時顯示提示。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 4.21 | Lot and Serial Trace Interface | `/inv/tracking` | REQ_F4114.12.5, REQ_F4114.12.6 | `INV.TRACKING.VIEW` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A4.2.8 | Lot or Serial (Input) | Capture receipt tracking entries and optional lot dates. | Track inbound stock. | Lot rows or serial lines | Sum equals line quantity | REQ_IO_A4.2.5 | Developer | REQ_F4114.12.1, REQ_F4114.12.2, REQ_F4114.12.4 |
| REQ_IO_A4.2.9 | Remark (Input) | Optional remark of the receipt. | Record the reason or reference. | Text | 0–500 characters | None | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.2.10 | Add / Remove Line (Button) | Adds a blank receipt line or removes one. | Record several items in one document. | Button | At least one line remains | None | Developer | REQ_F4114.2.2 |
| REQ_IO_A4.5.8 | Lot or Serial (Input) | Select numbers at the issue location. | Validate outbound tracking. | Lot rows or serial lines | Sum equals line quantity | REQ_IO_A4.5.5 | Developer | REQ_F4114.12.3, REQ_F4114.12.4 |
| REQ_IO_A4.5.9 | Remark (Input) | Optional remark of the issue. | Record the reason or reference. | Text | 0–500 characters | None | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.5.10 | Add / Remove Line (Button) | Adds a blank issue line or removes one. | Record several items in one document. | Button | At least one line remains | None | Developer | REQ_F4114.3.2 |
| REQ_IO_A4.20.6 | Lot or Serial (Input) | Capture opening stock tracking entries. | Establish tracked opening stock. | Lot rows or serial lines | Sum equals line quantity | None | Developer | REQ_F4114.12.1, REQ_F4114.12.2, REQ_F4114.12.4 |
| REQ_IO_A4.20.7 | Remark (Input) | Optional remark of the opening stock. | Record the reason or reference. | Text | 0–500 characters | None | Developer | REQ_F4114.11.3 |
| REQ_IO_A4.20.8 | Add / Remove Line (Button) | Adds a blank opening stock line or removes one. | Record several items in one document. | Button | At least one line remains | None | Developer | REQ_F4114.11.3 |
| REQ_IO_A4.21.1 | Tracking Type (Button) | Switch between lot and serial lists. | Select tracking type. | Button | Lot / Serial | None | Developer | REQ_F4114.12.5 |
| REQ_IO_A4.21.2 | Item (Dropdown) | Filter by company item. | Narrow trace results. | ID | Current company | None | Developer | REQ_F4114.12.5 |
| REQ_IO_A4.21.3 | Number Search (Input) | Filter lot or serial number. | Find tracking number. | Text | Up to 100 characters | None | Developer | REQ_F4114.12.5 |
| REQ_IO_A4.21.4 | In Stock Only (Checkbox) | Exclude fully issued numbers. | Show current stock. | Boolean | True / false | None | Developer | REQ_F4114.12.5 |
| REQ_IO_A4.21.5 | Tracking Results (Table) | Show paged lot or serial records. | Inspect on-hand status. | Table | Current company | REQ_IO_A4.21.1 | Developer | REQ_F4114.12.5 |
| REQ_IO_A4.21.6 | Trace Detail (Table) | Show current locations and movement history with truncation warning. | Trace provenance. | Table | Most recent 1000 movements | REQ_IO_A4.21.5 | Developer | REQ_F4114.12.6 |
| REQ_IO_A4.21.7 | Export Complete History (Button) | Download the authorized number's entire history from the server. | Export beyond the on-screen 1000-row preview. | Safe CSV | TRACKING.VIEW + TRACKING.EXPORT | REQ_IO_A4.21.6 | Developer | REQ_F4114.15.3 |

5.23 的列表、選項與明細請求若回 500，畫面顯示本地化錯誤與 traceId；重新查詢成功時清除舊 traceId。列表讀取失敗不宣稱成功或改寫資料，明細讀取失敗仍保留已載入的列表供重試。
