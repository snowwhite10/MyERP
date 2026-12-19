# INV 資料結構

## WU-BI-003a4 low-stock KPI fixed source

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.231 | 1.0 | inv_low_stock_manifest | This table stores one immutable authorised as-of low-stock threshold and Posted movement source set with its digest and counts. | Developer | REQ_F4117.6.4 |

The manifest has an identity primary key, company/actor/audit/version fields, actor scope digest, as-of date, optional warehouse filter, expiry, JSON source rows, SHA-256, threshold count, movement count and low count. CHECK constraints reject invalid owner, audit, warehouse, JSON and counts. An UPDATE/DELETE trigger prevents rewriting captured evidence. `(company_id, expires_at)` supports company-bound reads and expiry cleanup. The JSON includes every live positive threshold and each eligible Posted movement for those keys at the SQL Snapshot cutoff; no mutable balance table is stored. `inv_safety_stock_threshold` (REQ_DS43.157) and `inv_stock_movement` (REQ_DS43.135) remain INV-owned sources, with no cross-module foreign keys.

```mermaid
erDiagram
    INV_SAFETY_STOCK_THRESHOLD }o..o{ INV_LOW_STOCK_MANIFEST : captured_as
    INV_STOCK_MOVEMENT }o..o{ INV_LOW_STOCK_MANIFEST : captured_as
```

## WU-INV-020d 未落地的證據持久化設計

現有 `inv_stock_movement`（REQ_DS43.135）和追蹤表（REQ_DS43.144）是唯一已過帳數量來源；既有進出存 SNAPSHOT 只覆蓋一個 SQL 查詢／匯出，無法讓隔開的 HTTP／Application 頁面重放 90 天。WU-INV-020a 須以 migration 建 INV 擁有的不可變 cursor manifest 與逐行投影／沖回關聯，或證明等價的可持久化版本化方案；須有 `(company_id,cursor_id,ordinal)` 唯一鍵、到期索引、逐行來源鍵唯一約束及關聯原異動鍵，並可向下還原。`company_id`、movement FK／索引與最少 90 天保留規則由實作時定稿；跨模組只存 ID，不建 FK。此設計不先分配 REQ_DS43，因尚未決定實際資料表。

```mermaid
erDiagram
    INV_STOCK_MOVEMENT ||--o{ INV_POSTED_SNAPSHOT_ROW : frozen_as
    INV_POSTED_SNAPSHOT_MANIFEST ||--o{ INV_POSTED_SNAPSHOT_ROW : contains
    INV_STOCK_MOVEMENT ||--o{ INV_MOVEMENT_REVERSAL_LINK : reversed_by
```

圖中 `INV_POSTED_SNAPSHOT_*`／`INV_MOVEMENT_REVERSAL_LINK` 是待實作概念名稱，**尚非資料庫表**。manifest 在單一一致性快照中取得所有匹配異動與沖回關聯後持久化，提交成功才發 cursor；不可用僅在記憶體中的 SQL SNAPSHOT 交易跨 90 天保留。清理不得早於 cursor `expiresAt`，已發行 cursor 的部分行不能被單獨清除。批序號明細不重複形成數量行。

## WU-INV-012d／012a 拆卸入庫資料結構（ADR-069；`Inventory_DisassemblyDraft`）

以下三表已由 012a 的可回退 migration 建立，REQ_DS43 編號與 012d 的預留一致：

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.158 | 1.0 | inv_disassembly | This table stores company-scoped disassembly headers, document status and posting time. | Developer | REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.6 |
| REQ_DS43.159 | 1.0 | inv_disassembly_line | This table stores the finished source and component destinations with allocation weight and posted unit cost. | Developer | REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4 |
| REQ_DS43.160 | 1.0 | inv_disassembly_line_tracking | This table stores selected lot or serial quantities for each disassembly line. | Developer | REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4 |

三表均用 `id bigint identity`、`company_id`、建立／更新審計欄位與 `version`；只有表頭有軟刪欄位。表頭含 `document_no varchar(30)`、`business_date date`、`status varchar(30)`、`remark nvarchar(1000)`、`posted_at datetime2(6) NULL`；永久唯一 `(company_id,document_no)`，列表索引 `(company_id,business_date,id)` 及 `(company_id,status,id)`。單號由 SYS `INV.DISASSEMBLY` 規則在建立交易內取得。

行含 `disassembly_id`、`line_no`、`role varchar(20)`（Finished／Component）、`item_id`、`warehouse_id`、`location_id NULL`、`quantity decimal(19,6)`、`allocation_weight decimal(19,6) NULL`、`posted_unit_cost decimal(19,6) NULL`。Finished 權重為 null；Component 權重正數。`(company_id,disassembly_id,line_no)` 唯一，Finished 角色有篩選唯一索引，至少一個 Component 在應用交易驗證；`(company_id,disassembly_id)` 複合 FK，`(company_id,item_id,warehouse_id)` 供引用查詢。MD ID 不建跨模組 FK。Component 的六位單價在核准交易內保存，出庫 Finished 鎖定平均單價只存單據行，異動帳出庫單價為 null。

追蹤行含 `line_id`、`seq_no`、`lot_no nvarchar(50) NULL`、`serial_no nvarchar(100) NULL`、`quantity decimal(19,6)`，號碼擇一；`(company_id,line_id)` 複合 FK、`(company_id,line_id,seq_no)` 唯一，重複號碼由索引及應用檢查。過帳仍使用既有 `inv_stock_movement`（REQ_DS43.135）及批序號表（REQ_DS43.142–144），不存可修改結存。

```mermaid
erDiagram
    INV_DISASSEMBLY ||--|{ INV_DISASSEMBLY_LINE : contains
    INV_DISASSEMBLY_LINE ||--o{ INV_DISASSEMBLY_LINE_TRACKING : tracks
    INV_DISASSEMBLY ||--o{ INV_STOCK_MOVEMENT : posts
```

012a 建立草稿 API 與三表；審批、成本與過帳仍由 012b 實作。表頭的 Posted 狀態與行成本欄位為 012b 保留。

## WU-INV-017d 進出存與批序號報表資料來源（ADR-068）

進出存讀取既有不可改寫 `inv_stock_movement`（REQ_DS43.135）；批序號完整歷史另讀 `inv_stock_movement_tracking`（REQ_DS43.144）。兩表均有 `company_id`，依既有異動／追蹤關聯取數；本設計不新增表、不可修改庫存彙總或跨模組 FK。進出存依業務日期分組數量，與 ADR-063 依過帳時間計算的估值口徑分開。017a 已用 migration 啟用 SQL Server SNAPSHOT 隔離並建立 `ix_inv_stock_movement_flow_report(company_id,business_date,item_id,warehouse_id,location_id) INCLUDE(direction,quantity)`；公司與業務日期用於範圍讀取，其餘鍵與包含欄位覆蓋分組加總，避免逐行回表。017c 量測後把既有 `ix_inv_stock_movement_tracking_company_id_movement_id(company_id,movement_id)` 改成 `INCLUDE(lot_id,serial_id,quantity)`，使追溯查詢由異動帳排序時可在索引上直接篩批序號；migration `Inventory_TrackingExportCoveringIndex` 可向下還原。

```mermaid
erDiagram
    INV_STOCK_MOVEMENT ||--o{ INV_STOCK_MOVEMENT_TRACKING : records
    INV_STOCK_MOVEMENT {
        bigint id PK
        bigint company_id
        bigint item_id
        bigint warehouse_id
        bigint location_id
        date business_date
        decimal quantity
    }
    INV_STOCK_MOVEMENT_TRACKING {
        bigint id PK
        bigint company_id
        bigint movement_id FK
        decimal quantity
    }
```

追溯 `REQ_F4115.27.1–3` 至現有 REQ_DS43.135／144；沒有新增 REQ_DS43 編號。匯出在同一查詢快照內完成，不持久化報表檔或結果表。

2026-10-18T05:08:55+08:00 追溯更新：REQ_DS43.135／144 的 Version 由 1.0 增至 1.1，僅追加 REQ_F4115.27.1–3 的關聯；表結構、欄位與既有關聯均未更動。

## WU-INV-013d／013a 安全庫存門檻（migration 已建立）

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.157 | 1.0 | inv_safety_stock_threshold | This table stores one company item and warehouse minimum stock quantity and its audit history. | Developer | REQ_F4115.26.1, REQ_F4115.26.2, REQ_F4115.26.3 |

`id bigint identity` 主鍵；`company_id`、`created_at/by`、`updated_at/by`、`version`、`is_deleted`、`deleted_at/by` 沿用業務表規範。`item_id bigint`、`warehouse_id bigint` 只存 MD ID，不建跨模組 FK；`minimum_quantity decimal(19,6)` 須大於零。永久唯一索引 `(company_id, item_id, warehouse_id)`，使軟刪鍵恢復同一筆；查詢索引 `(company_id, warehouse_id, item_id, id)` 供倉庫篩選；`(company_id, id)` INCLUDE `is_deleted, item_id, warehouse_id` 供代碼排序分批掃描。物料、倉庫索引同時滿足兩個跨模組 ID 的查詢需求。現存量由 `inv_stock_movement`（REQ_DS43.135）依公司、物料、倉庫加總所有儲位與方向，不持久化於門檻表。

`Inventory_SafetyStockThreshold` 與 `Inventory_SafetyStockPagingIndex` migration 已建立；保存含 `deleted_by`，並以 CHECK 約束限定軟刪時間及操作人一致。實際 SQL migration 與 EF snapshot 同步。

```mermaid
erDiagram
    INV_SAFETY_STOCK_THRESHOLD {
        bigint id PK
        bigint company_id
        bigint item_id
        bigint warehouse_id
        decimal minimum_quantity
        int version
        boolean is_deleted
    }
    INV_STOCK_MOVEMENT {
        bigint id PK
        bigint company_id
        bigint item_id
        bigint warehouse_id
        decimal quantity
    }
    INV_SAFETY_STOCK_THRESHOLD }o..o{ INV_STOCK_MOVEMENT : compares_by_company_item_warehouse
```

虛線表示查詢時以鍵比較，沒有資料庫 FK；零結存沒有異動行仍可顯示門檻。

## WU-INV-011a 組裝入庫草稿（`Inventory_AssemblyDraft` 已套用 myerp）

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.154 | 1.0 | inv_assembly | This table stores company-scoped assembly headers, draft state, approval state and posting time. | Developer | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6 |
| REQ_DS43.155 | 1.0 | inv_assembly_line | This table stores one finished item or component per assembly line and its posted unit cost. | Developer | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4 |
| REQ_DS43.156 | 1.0 | inv_assembly_line_tracking | This table stores the lot or serial quantities selected for each assembly line. | Developer | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4 |

對照 BlueWhale GoodsAssembly／GoodsAssemblyDetails；MyERP 額外獨立保存批序號，沒有 PP 表外鍵。三表均有 `id bigint identity`、公司與審計／版本欄位；軟刪除欄位只在表頭，明細隨表頭複合外鍵級聯。組裝表頭另有 `document_no varchar(30)`、`business_date date`、`status varchar(30)`、`remark nvarchar(1000)`、`posted_at datetime2(6) NULL`。單號在 `(company_id, document_no)` 永久唯一；列表索引 `(company_id, business_date, id)`、`(company_id, status, id)`。

明細有 `assembly_id`、`line_no`、`role varchar(20)`（Finished／Component）、`item_id`、`warehouse_id`、`location_id NULL`、`quantity decimal(19,6)`、`posted_unit_cost decimal(19,6) NULL`。單據內 line_no 唯一，Finished 角色以篩選唯一索引保證至多一行，至少一行及至少一個 Component 由交易內應用驗證。`(company_id, assembly_id)` 複合 FK 指向表頭；`(company_id, item_id, warehouse_id)` 供查詢。MD ID 不建 FK。`posted_unit_cost` 在核准交易保存：耗料記錄鎖定移動平均，成品記錄按四位耗料行值求得的六位單價；出庫異動仍保留 null 單價供估值程序依原規則運作。成本保存後不可改。

批序號明細有 `line_id`、`seq_no`、`lot_no nvarchar(50) NULL`、`serial_no nvarchar(100) NULL`、`quantity decimal(19,6)`，擇一；`(company_id, line_id)` 複合 FK、`(company_id, line_id, seq_no)` 唯一，號碼的同一行重複由篩選唯一索引阻止。實際成本及過帳行以 `inv_stock_movement`（REQ_DS43.135）和追蹤明細（REQ_DS43.144）記錄，不維護可改寫的結存表。

```mermaid
erDiagram
    INV_ASSEMBLY ||--|{ INV_ASSEMBLY_LINE : contains
    INV_ASSEMBLY_LINE ||--o{ INV_ASSEMBLY_LINE_TRACKING : tracks
    INV_ASSEMBLY ||--o{ INV_STOCK_MOVEMENT : posts
```

## WU-INV-015d PUR／SD 過帳設計

沿用 `inv_stock_movement`（REQ_DS43.135）及批序號表 REQ_DS43.142–144；不新增 INV 表。`source_type` 固定為 `PURCHASE_INBOUND` 或 `SALES_OUTBOUND`，`source_id` 只保存來源模組單據 ID，不建跨模組外鍵或 EF navigation。既有公司＋來源＋行號＋方向唯一約束和來源鎖用於防重放。PUR／SD 的單據表與 ER 圖由各自模組定義；本輪不推測欄位。

## WU-INV-014d 估值讀取設計

估值以現有 `inv_stock_movement`（REQ_DS43.135）的不可變異動為唯一來源，不新增持久化表。014a 已新增 `(company_id, item_id, posted_at, id)` 覆蓋索引，涵蓋 `direction, quantity, unit_cost, source_type, source_id, source_line_no`；只在同公司物料內作順序讀取，SQL 不 JOIN 其他模組表。估值結果是查詢資料，不是庫存彙總或 FI 憑證。

```mermaid
erDiagram
    INV_STOCK_MOVEMENT {
        bigint id PK
        bigint company_id
        bigint item_id
        datetime posted_at
        string direction
        decimal quantity
        decimal unit_cost
        string source_type
        bigint source_id
    }
```

## WU-INV-010a 盤點（010a1：`Inventory_Stocktake` migration 已套用 myerp）

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.151 | 1.0 | inv_stocktake | This table stores company-scoped stocktake headers, their count scope, snapshot marker and approval and posting state. | Developer | REQ_F4115.7.1, REQ_F4115.7.2, REQ_F4115.7.3, REQ_F4115.7.4, REQ_F4115.7.5, REQ_F4115.7.6, REQ_F4115.7.7 |
| REQ_DS43.152 | 1.0 | inv_stocktake_line | This table stores the snapshot book quantity and counted quantity of each item, warehouse and location stock key. | Developer | REQ_F4115.7.1, REQ_F4115.7.2, REQ_F4115.7.3, REQ_F4115.7.4, REQ_F4115.7.5 |
| REQ_DS43.153 | 1.0 | inv_stocktake_line_tracking | This table stores the snapshot book quantity and counted quantity of each lot or serial number in a stocktake line. | Developer | REQ_F4115.7.1, REQ_F4115.7.2, REQ_F4115.7.3, REQ_F4115.7.4, REQ_F4115.7.5 |

對應 BlueWhale REQ_DS43.42 Stocktake。舊系統 `pandianItem` 以 `decimal(18,2)` 存帳面、實盤與差異；MyERP 只存帳面與實盤，差異在查詢時計算，避免三欄不一致。

`inv_stocktake` 沿用庫存單據的審計欄位：`company_id`、建立／修改人與時間、`version`、軟刪除欄位。其他欄位：
- `document_no varchar(30)`、`business_date date`、`status varchar(30)`。
- `scope_json nvarchar(max)`：倉庫、類別、物料 ID 陣列，CHECK `ISJSON`。
- `snapshot_at datetime2(6)`。
- `snapshot_movement_id bigint NULL`：快照時公司內最大的異動 ID；公司沒有異動時為 NULL。
- `remark nvarchar(1000)`、`custom_fields nvarchar(max)`、`posted_at datetime2(6)`。

CHECK 狀態與過帳時間、軟刪除的組合，以及 JSON 格式。`(company_id, document_no)` 永久唯一；`(company_id, business_date, id)` 與 `(company_id, status, id)` 供列表篩選。

`inv_stocktake_line` 含 `stocktake_id`、`line_no`、`item_id`、`warehouse_id`、`location_id` 及審計欄位，另有：
- `book_quantity decimal(19,6)`：大於等於 0。
- `counted_quantity decimal(19,6) NULL`：未盤為 NULL，否則大於等於 0。
- `is_added bit`：實地新增的行，帳面必須為 0。
- `recount_required bit`：重新快照時帳面有變。

約束與索引：
- CHECK 行號為正數、數量非負、新增行帳面為 0。
- `(company_id, stocktake_id)` 複合 FK 指向表頭，Cascade 刪草稿。
- `(company_id, stocktake_id, line_no)` 唯一；`(company_id, stocktake_id, item_id, warehouse_id, location_id)` 唯一（NULL 儲位視為同一鍵）。
- `(company_id, item_id, warehouse_id)` 索引，供範圍互斥檢查。
- 跨模組 MD ID 不建 FK。

`inv_stocktake_line_tracking` 含 `line_id`、`seq_no`、`lot_no nvarchar(50)` 或 `serial_no nvarchar(100)`（擇一）、`book_quantity decimal(19,6)`、`counted_quantity decimal(19,6) NULL` 及審計欄位。
- 序號的帳面與實盤只能是 0 或 1。
- `(company_id, line_id)` 複合 FK 指向明細，Cascade。
- `(company_id, line_id, seq_no)` 唯一；同一行內批號、序號各以篩選唯一索引防止重複（按 ADR-060 正規化後的值）。
- 送審時，子表帳面合計須等於行帳面、實盤合計須等於行實盤。
- 核准後不再修改。

```mermaid
erDiagram
    INV_STOCKTAKE ||--|{ INV_STOCKTAKE_LINE : counts
    INV_STOCKTAKE_LINE ||--o{ INV_STOCKTAKE_LINE_TRACKING : details
    INV_STOCKTAKE ||--o{ STOCK_MOVEMENT : "posts gain/loss"
    INV_STOCKTAKE {
        bigint id PK
        bigint company_id
        string document_no
        date business_date
        string status
        string scope_json
        datetime snapshot_at
        bigint snapshot_movement_id
    }
    INV_STOCKTAKE_LINE {
        bigint id PK
        bigint stocktake_id FK
        bigint item_id
        bigint warehouse_id
        bigint location_id
        decimal book_quantity
        decimal counted_quantity
        bool is_added
        bool recount_required
    }
    INV_STOCKTAKE_LINE_TRACKING {
        bigint id PK
        bigint line_id FK
        string lot_no
        string serial_no
        decimal book_quantity
        decimal counted_quantity
    }
```

## WU-INV-009a 庫存調撥（`Inventory_Transfer` migration 已套用 myerp）

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.148 | 1.0 | inv_transfer | This table stores company-scoped inventory transfer headers and their approval and posting state. | Developer | REQ_F4115.6.1, REQ_F4115.6.2, REQ_F4115.6.3, REQ_F4115.6.4, REQ_F4115.6.5, REQ_F4115.6.6 |
| REQ_DS43.149 | 1.0 | inv_transfer_line | This table stores one item, source and destination stock key and equal transfer quantity per line. | Developer | REQ_F4115.6.1, REQ_F4115.6.2, REQ_F4115.6.3, REQ_F4115.6.4 |
| REQ_DS43.150 | 1.0 | inv_transfer_line_tracking | This table stores the lot or serial numbers carried unchanged from source to destination. | Developer | REQ_F4115.6.1, REQ_F4115.6.2, REQ_F4115.6.3, REQ_F4115.6.4 |

`inv_transfer` 沿用庫存單據審計欄位：`company_id`、建立／修改人與時間、`version`、`document_no varchar(30)`、`business_date date`、`status varchar(30)`、`remark nvarchar(500)`、`custom_fields nvarchar(max)`、`posted_at datetime2(6)`、軟刪除欄位；CHECK 狀態與過帳時間、軟刪除的組合及 JSON。`(company_id, document_no)` 永久唯一；`(company_id, business_date, id)` 與 `(company_id, status, id)` 供列表篩選。

`inv_transfer_line` 含 `transfer_id`、`line_no`、`item_id`、`source_warehouse_id`、`source_location_id`、`destination_warehouse_id`、`destination_location_id`、`quantity decimal(19,6)` 及審計欄位；CHECK 行號／數量正數、來源與目的的倉庫加儲位組合不同（含 NULL 儲位）。`(company_id, transfer_id)` 複合 FK 指向表頭、Cascade 刪草稿；`(company_id, transfer_id, line_no)` 唯一。來源及目的各有 `(company_id, warehouse_id, location_id)` 索引，物料有 `(company_id, item_id)` 索引；跨模組 MD ID 不建 FK。

`inv_transfer_line_tracking` 含 `line_id`、`seq_no`、`lot_no nvarchar(50)` 或 `serial_no nvarchar(100)`、`quantity decimal(19,6)` 及審計欄位；批號／序號擇一，序號數量必須為 1。`(company_id, line_id)` 複合 FK 指向明細、Cascade；`(company_id, line_id, seq_no)` 唯一並支援按序載入。草稿整組替換明細時子表一起替換；核准後不修改。

```mermaid
erDiagram
    INV_TRANSFER ||--|{ INV_TRANSFER_LINE : contains
    INV_TRANSFER_LINE ||--o{ INV_TRANSFER_LINE_TRACKING : carries
    INV_TRANSFER ||--o{ STOCK_MOVEMENT : posts
    INV_TRANSFER {
        bigint id PK
        bigint company_id
        string document_no
        date business_date
        string status
    }
    INV_TRANSFER_LINE {
        bigint id PK
        bigint transfer_id FK
        bigint item_id
        bigint source_warehouse_id
        bigint source_location_id
        bigint destination_warehouse_id
        bigint destination_location_id
        decimal quantity
    }
    INV_TRANSFER_LINE_TRACKING {
        bigint id PK
        bigint line_id FK
        string lot_no
        string serial_no
        decimal quantity
    }
```

## WU-INV-008b 批號與序號（migration `Inventory_LotSerial`）

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.142 | 1.0 | inv_lot | This table stores company-scoped lot numbers per item with optional manufacture and expiry dates. | Developer | REQ_F4115.24.1, REQ_F4115.24.3, REQ_F4115.24.5, REQ_F4115.24.6, REQ_F4115.22.4, REQ_F4115.22.5, REQ_F4115.22.7 |
| REQ_DS43.143 | 1.0 | inv_serial | This table stores company-scoped serial numbers per item, each representing one base unit. | Developer | REQ_F4115.24.2, REQ_F4115.24.3, REQ_F4115.24.5, REQ_F4115.24.6, REQ_F4115.22.4, REQ_F4115.22.5, REQ_F4115.22.7 |
| REQ_DS43.144 | 1.1 | inv_stock_movement_tracking | This table stores append-only lot or serial quantities of each stock movement. | Developer | REQ_F4115.24.1, REQ_F4115.24.2, REQ_F4115.24.3, REQ_F4115.24.4, REQ_F4115.24.5, REQ_F4115.24.6, REQ_F4115.22.4, REQ_F4115.22.5, REQ_F4115.22.7, REQ_F4115.27.3 |
| REQ_DS43.145 | 1.0 | inv_other_receipt_line_tracking | This table stores the lot or serial numbers entered on other receipt lines. | Developer | REQ_F4115.24.1, REQ_F4115.24.2, REQ_F4115.24.4 |
| REQ_DS43.146 | 1.0 | inv_other_issue_line_tracking | This table stores the lot or serial numbers selected on other issue lines. | Developer | REQ_F4115.24.3, REQ_F4115.24.4 |
| REQ_DS43.147 | 1.0 | inv_opening_stock_line_tracking | This table stores the lot or serial numbers of product initial stock lines. | Developer | REQ_F4115.24.1, REQ_F4115.24.2, REQ_F4115.24.4 |

`inv_lot`：`lot_no nvarchar(50)`，`(company_id, item_id, lot_no)` 唯一（資料庫定序不分大小寫），可選 `manufacture_date`／`expiry_date date`，CHECK 有效期限不早於生產日期、批號非空；不存數量。`inv_serial`：`serial_no nvarchar(100)`，`(company_id, item_id, serial_no)` 唯一；不存在庫狀態。兩表的物料為 MD 跨模組 ID，不建 FK；另有 `(company_id, id)` 替代鍵供同公司複合 FK。

`inv_stock_movement_tracking`：`(company_id, movement_id)` 複合 FK 指向 `inv_stock_movement`，`(company_id, lot_id)`／`(company_id, serial_id)` 複合 FK 指向批號／序號（皆 Restrict）；CHECK 批號與序號擇一、數量為正、序號數量為 1；`trg_inv_stock_movement_tracking_immutable` 拒絕 UPDATE／DELETE。索引：`(company_id, movement_id)`；`(company_id, lot_id) INCLUDE (movement_id, quantity)` 與 `(company_id, serial_id) INCLUDE (movement_id, quantity)` 供結存核對與追溯。批序號結存 = 明細數量依所屬異動方向加總，按異動的倉庫／儲位分組。

三張單據批序號子表結構相同：`(company_id, line_id)` 複合 FK 指向各自明細（其他入庫／出庫 Cascade，期初 Restrict 因期初不可刪），`(company_id, line_id, seq_no)` 唯一保留輸入順序；`lot_no`／`serial_no` 擇一，CHECK 數量為正、序號數量 1；入庫與期初另有生產日期／有效期限（序號不可帶日期），出庫子表沒有日期欄。草稿整組替換明細時子表一併替換。

```mermaid
erDiagram
    STOCK_MOVEMENT ||--o{ INV_STOCK_MOVEMENT_TRACKING : details
    INV_LOT ||--o{ INV_STOCK_MOVEMENT_TRACKING : lot
    INV_SERIAL ||--o{ INV_STOCK_MOVEMENT_TRACKING : serial
    INV_OTHER_RECEIPT_LINE ||--o{ INV_OTHER_RECEIPT_LINE_TRACKING : captures
    INV_OTHER_ISSUE_LINE ||--o{ INV_OTHER_ISSUE_LINE_TRACKING : selects
    INV_OPENING_STOCK_LINE ||--o{ INV_OPENING_STOCK_LINE_TRACKING : captures
    INV_LOT {
        bigint id PK
        bigint company_id
        bigint item_id
        string lot_no
        date manufacture_date
        date expiry_date
    }
    INV_SERIAL {
        bigint id PK
        bigint company_id
        bigint item_id
        string serial_no
    }
    INV_STOCK_MOVEMENT_TRACKING {
        bigint id PK
        bigint company_id
        bigint movement_id FK
        bigint lot_id FK
        bigint serial_id FK
        decimal quantity
    }
    INV_OTHER_RECEIPT_LINE_TRACKING {
        bigint id PK
        bigint company_id
        bigint line_id FK
        int seq_no
        string lot_no
        string serial_no
        decimal quantity
        date manufacture_date
        date expiry_date
    }
```

## WU-INV-007a 物料期初庫存

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.140 | 1.0 | inv_opening_stock | This table stores immutable product initial stock batches with the idempotent request key, opening date and posting time. | Developer | REQ_F4115.23.1, REQ_F4115.23.3, REQ_F4115.23.4 |
| REQ_DS43.141 | 1.0 | inv_opening_stock_line | This table stores one opening quantity and unit cost per item, warehouse and optional location. | Developer | REQ_F4115.23.1, REQ_F4115.23.2, REQ_F4115.23.3, REQ_F4115.23.4 |

`inv_opening_stock` 含通用審計、版本與 `custom_fields`（ISJSON 檢查）；`(company_id, request_key)` 唯一，`request_key varchar(64)`；`(company_id, opening_date, id)` 支援列表排序。`inv_opening_stock_line` 以 `(company_id, opening_stock_id)` 複合 FK 指向表頭，`(company_id, opening_stock_id, line_no)` 唯一；`ux_inv_opening_stock_line_balance_key`（`company_id, item_id, warehouse_id, location_id`）不帶篩選條件的唯一索引，令每個結存鍵（含無儲位）只有一筆期初；另建公司／倉庫／儲位索引。`quantity`、`unit_cost decimal(19,6)`，`amount decimal(19,4)`；CHECK 保證數量為正、單價與金額非負、行號為正。物料、倉庫、儲位為跨模組 ID，不建 FK。批次以 `source_type = OPENING_STOCK`、`source_id = id` 寫入 `inv_stock_movement`，MD 不存數量。

```mermaid
erDiagram
    INV_OPENING_STOCK ||--|{ INV_OPENING_STOCK_LINE : contains
    INV_OPENING_STOCK ||--o{ STOCK_MOVEMENT : posts
    INV_OPENING_STOCK {
        bigint id PK
        bigint company_id
        string request_key
        date opening_date
        string remark
        datetime posted_at
    }
    INV_OPENING_STOCK_LINE {
        bigint id PK
        bigint company_id
        bigint opening_stock_id FK
        int line_no
        bigint item_id
        bigint warehouse_id
        bigint location_id
        decimal quantity
        decimal unit_cost
        decimal amount
    }
```

WU-INV-006 查詢沿用 `inv_stock_movement`（REQ_DS43.135）與其公司／結存鍵、公司／業務日期索引，不新增資料表或可修改彙總。結存按物料、倉庫、儲位分組；明細按業務日期及 ID 穩定分頁。對應 REQ_F4115.1.1–2。

WU-INV-002 新增 `inv_reference`；WU-INV-003 新增 `inv_stock_movement`。所有交易表含 `company_id`，異動帳只增不改，來源行唯一，數量 `decimal(19,6)`。詳細約束見 ADR-051、ADR-053。

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.134 | 1.0 | inv_reference | This table stores immutable inventory source references to master items, warehouses and optional locations. | Developer | REQ_F4115.21.3 |
| REQ_DS43.135 | 1.1 | inv_stock_movement | This table stores append-only inventory receipts and issues from approved source documents. | Developer | REQ_F4115.22.1, REQ_F4115.22.2, REQ_F4115.22.3, REQ_F4115.22.4, REQ_F4115.22.5, REQ_F4115.22.6, REQ_F4115.22.7, REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.25.1, REQ_F4115.25.2, REQ_F4115.25.3, REQ_F4115.27.1, REQ_F4115.27.2, REQ_F4115.27.3 |
| REQ_DS43.136 | 1.0 | inv_other_receipt | This table stores company-scoped other receipt headers, document numbers and approval state. | Developer | REQ_F4115.2.1, REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 |
| REQ_DS43.137 | 1.0 | inv_other_receipt_line | This table stores the ordered item, warehouse, optional location, quantity and cost snapshot of each other receipt. | Developer | REQ_F4115.2.1, REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4 |
| REQ_DS43.138 | 1.0 | inv_other_issue | This table stores company-scoped other issue headers, document numbers and approval state. | Developer | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.4, REQ_F4115.3.5, REQ_F4115.3.6 |
| REQ_DS43.139 | 1.0 | inv_other_issue_line | This table stores ordered stock issue lines with quantity and estimated approval amount. | Developer | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.4 |

`inv_reference` 的每個來源鍵在公司內唯一；物料、倉庫、儲位 ID 與代碼快照在 guard 保護下同時寫入。`company_id + item_code`、`company_id + warehouse_code + location_code` 索引用於 MD Usage 判斷；各引用 ID 亦有公司複合索引。跨模組不建 FK。引用保留歷史，即使來源單據作廢亦不可刪除。`location_id` 與 `location_code` 必須同時為空或同時有值。通用審計欄位由 interceptor 寫入。

```mermaid
erDiagram
    INVENTORY_REFERENCE {
        bigint company_id
        string source_key
        bigint item_id
        string item_code
        bigint warehouse_id
        string warehouse_code
        bigint location_id
        string location_code
    }
    INVENTORY_DOCUMENT ||--o{ INVENTORY_REFERENCE : claims
    INVENTORY_REFERENCE }o--|| ITEM : references
    INVENTORY_REFERENCE }o--|| WAREHOUSE : references
    INVENTORY_REFERENCE }o--o| STORAGE_LOCATION : references
    INVENTORY_DOCUMENT ||--o{ STOCK_MOVEMENT : posts
    INVENTORY_DOCUMENT {
        bigint company_id
        string status
    }
    STOCK_MOVEMENT {
        bigint company_id
        string source_type
        bigint source_id
        int source_line_no
        string direction
        bigint reference_id
        bigint item_id
        bigint warehouse_id
        bigint location_id
        decimal quantity
        decimal unit_cost
        date business_date
    }
    INVENTORY_REFERENCE ||--o| STOCK_MOVEMENT : supports
```

`STOCK_MOVEMENT` 已落實；圖中的 `INVENTORY_DOCUMENT` 是後續單據概念，未建表。跨模組線為應用層參照，不是 SQL 外鍵。異動帳以 `(company_id, reference_id)` 複合外鍵連到引用，來源行以 `(company_id, source_type, source_id, source_line_no, direction)` 唯一。結存索引 `(company_id, item_id, warehouse_id, location_id)` INCLUDE `direction, quantity`；另有公司與業務日期、倉庫與儲位索引。`quantity > 0`、方向及成本 CHECK 防止非法列；trigger 拒絕 UPDATE、DELETE。

## 其他入庫（WU-INV-004a，migration `Inventory_OtherReceipt`）

`inv_other_receipt`：`id`、`company_id`、`document_no varchar(30)`、`business_date date`、`status varchar(30)`、`remark nvarchar(500)`、`custom_fields nvarchar(max)`（ISJSON 檢查）、`posted_at datetime2(6)`、`is_deleted bit`、`deleted_at datetime2(6)`，以及共同審計／版本欄位。`(company_id, document_no)` 唯一（含已刪草稿，單號不重用）；`(company_id, business_date, id)` 及 `(company_id, status, id)` 支援列表篩選與排序；`(company_id, id)` 為明細複合 FK 的備用鍵。CHECK：狀態只可為 `Draft`／`PendingApproval`／`Rejected`／`Posted`；`posted_at` 只在 `Posted` 有值；`is_deleted` 與 `deleted_at` 一致且只有草稿可刪（ADR-055）。

`inv_other_receipt_line`：`id`、`company_id`、`receipt_id`、`line_no`、`item_id`、`warehouse_id`、`location_id`、`quantity decimal(19,6)`、`unit_cost decimal(19,6)`、`amount decimal(19,4)` 與共同審計／版本欄位。`(company_id, receipt_id)` 以複合 FK 指向表頭（同公司）；唯一索引 `(company_id, receipt_id, line_no)` 同時覆蓋該 FK。`quantity > 0`、`unit_cost >= 0`、`amount >= 0`、`line_no > 0` 由 CHECK 保護；物料、倉庫、儲位跨模組只存 ID，不建 SQL FK。`(company_id, item_id)`、`(company_id, warehouse_id, location_id)` 索引用於查詢與引用判斷。`amount` = 數量 × 單價取 4 位，表頭金額為明細加總。

```mermaid
erDiagram
    INV_OTHER_RECEIPT ||--|{ INV_OTHER_RECEIPT_LINE : contains
    INV_OTHER_RECEIPT ||--o{ STOCK_MOVEMENT : posts
    INV_OTHER_RECEIPT {
        bigint id PK
        bigint company_id
        string document_no
        date business_date
        string status
        string remark
        datetime posted_at
        bool is_deleted
        datetime deleted_at
    }
    INV_OTHER_RECEIPT_LINE {
        bigint id PK
        bigint company_id
        bigint receipt_id FK
        int line_no
        bigint item_id
        bigint warehouse_id
        bigint location_id
        decimal quantity
        decimal unit_cost
        decimal amount
    }
```

圖中的過帳關聯由 `source_type = OTHER_RECEIPT`、`source_id = receipt.id` 與來源行號實現，不另建異動帳到表頭的 SQL FK。

## 其他出庫（WU-INV-005a，migration `Inventory_OtherIssue`）

`inv_other_issue` 與入庫表頭相同的審計、版本、軟刪除及狀態約束；公司內單號永久唯一，日期與狀態各有公司複合索引。`inv_other_issue_line` 以 `(company_id, issue_id)` 複合 FK 指向表頭，`(company_id, issue_id, line_no)` 唯一；物料、倉庫及儲位只存跨模組 ID，另建公司與物料、公司與倉庫／儲位索引。`quantity decimal(19,6) > 0`；`unit_cost decimal(19,6) >= 0` 與 `amount decimal(19,4) >= 0` 是審批用估算快照，異動帳出庫 `unit_cost` 為 null，成本估值留 WU-INV-014。CHECK 保證行號、JSON、狀態及過帳時間合法。

```mermaid
erDiagram
    INV_OTHER_ISSUE ||--|{ INV_OTHER_ISSUE_LINE : contains
    INV_OTHER_ISSUE ||--o{ STOCK_MOVEMENT : posts
    INV_OTHER_ISSUE {
        bigint id PK
        bigint company_id
        string document_no
        date business_date
        string status
        datetime posted_at
    }
    INV_OTHER_ISSUE_LINE {
        bigint id PK
        bigint company_id
        bigint issue_id FK
        int line_no
        bigint item_id
        bigint warehouse_id
        bigint location_id
        decimal quantity
        decimal unit_cost
        decimal amount
    }
```

異動帳以 `source_type = OTHER_ISSUE`、`source_id = issue.id` 連回來源，不建 SQL FK；同公司與來源行的防重放由過帳服務保證。
# WU-INV-016d 選擇資料

5.20 共用選擇介面不新增 INV 資料表、外鍵或 ER 關係；物料、倉庫及儲位仍由 MD 擁有。INV API 只能經 MD Contracts 應用介面取得只讀選項，保存沿用 `IInventoryReferenceGuard` 驗證。本切片沒有 migration。

## SD 銷退入庫成本（WU-SD-008a3，migration `Inventory_SalesReturnIssueCost`，ADR-188）

不新增資料表或欄位。`inv_stock_movement` 以 `source_type = 'SALES_RETURN'`、`source_id` = 銷退 ID、`source_line_no` = 銷退行號、`direction = 'In'` 保存，沿用唯一索引 `(company_id, source_type, source_id, source_line_no, direction)` 做冪等；`unit_cost` 為原出庫成本或 NULL。新增唯讀 SP `dbo.usp_inv_movement_issue_cost(@company_id, @movement_id)`：以 `ix_inv_stock_movement_valuation` 讀同公司同物料、(posted_at,id) 嚴格早於目標出庫的異動，重播與 `usp_inv_value_item` 相同的移動平均規則，回傳單位成本（未定價／空池為 NULL）；目標不存在、屬他公司或非出庫 THROW 51038。Down 刪除 SP。

## BI 庫存報表固定來源（WU-BI-002b1）

| Requirement ID | Version | Table Name | Description | Author | Related Function |
|---|---|---|---|---|---|
| REQ_DS43.228 | 1.0 | inv_report_manifest | This table stores a complete, time-limited inventory report source set with its filters and SHA-256 digest. | Developer | REQ_F4117.4.1, REQ_F4117.4.2, REQ_F4117.4.3 |

`inv_report_manifest` 記錄公司、建立／更新審計與版本、actor／權限範圍摘要、含頭尾日期、物料／倉庫／儲位篩選、每頁筆數、到期、完整行 JSON、SHA-256 與行數。`(company_id,expires_at)` 索引支援讀取與後續清理；CHECK 驗證公司／actor、審計初始狀態、日期跨度、正 ID、頁長、JSON 與行數。來源行包含原異動 ID、來源鍵、方向、結存鍵、六位數量、業務日期與過帳時間；在單一 SQL Snapshot 依業務日期及異動 ID 排序擷取 `business_date <= through`，故期初仍可計算。不存在跨模組 FK。保留 10 分鐘；到期拒讀。此表是報表技術快照，不是庫存彙總，不能回寫 `inv_stock_movement`。正式續頁 token 與 owner 授權由 WU-BI-002b2 接入。

```mermaid
erDiagram
    INV_STOCK_MOVEMENT ||--o{ INV_REPORT_MANIFEST : "captured source IDs in JSON"
    INV_REPORT_MANIFEST {
        bigint id PK
        bigint company_id
        bigint created_by
        datetime updated_at
        bigint updated_by
        int version
        varchar actor_scope_digest
        date from_date
        date through_date
        bigint item_id
        bigint warehouse_id
        bigint location_id
        int page_size
        datetimeoffset expires_at
        nvarchar rows_json
        varchar rows_sha256
        int total_count
    }
```
