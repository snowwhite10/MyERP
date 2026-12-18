# BI data structure

WU-BI-003a2a adds no table or migration. The SD-owned fixed-set SQL manifest and ER update belong to 003a2b; this rule takes transient first-approval facts only.

WU-BI-003b1 adds no BI table or migration. Its two cards use FI-owned immutable revenue and open-AR manifests through FI Contracts; schema and ER ownership remain in FI.

WU-BI-002a4p2a adds SD-owned `sal_report_movement_row` (REQ_DS43.232) as a child of `sal_report_manifest`. It holds ordered saved movement facts and SQL grouping columns under a same-company FK; BI owns no new table and accesses the rows only through `ISalesReportSource`. New first-page SD movement captures use this row store; the reader also accepts earlier JSON manifests until expiry. SQL aggregation and bounded response reads remain p2c.

WU-BI-003a3b (partial): FI owns `ar_revenue_manifest` (REQ_DS43.229). It records company, actor, scope digest, inclusive interval, base currency, expiry, JSON source rows, SHA-256 and row count. SQL rejects invalid owner/date/currency/JSON and a trigger rejects UPDATE/DELETE; `company_id, expires_at` is indexed. FI now populates it from its own GL and AR tables in one SQL Snapshot and validates it on read. No BI-owned table or cross-module FK exists. BI product route and remaining integrity/edge coverage are still pending.

```mermaid
erDiagram
    ar_sales_source ||--o{ ar_revenue_manifest : "captured in immutable JSON"
    ar_revenue_manifest {
        bigint id PK
        bigint company_id
        bigint created_by
        date from_date
        date through_date
        char base_currency
        nvarchar rows_json
        varchar rows_sha256
    }
```

WU-BI-002c2 introduces no BI table or migration. Its three read-only HTTP routes use PUR's existing committed source manifest via `IPurchaseReportSource`; BI does not own or join PUR report tables.

WU-BI-002a5a adds the pure PUR／SD continuation token rule (ADR-242). WU-BI-002a5b connects PUR tracking to the reversible `pur_report_manifest` owner table (REQ_DS43.226; see PUR data-structure). WU-BI-002a5c extends the table's report-kind CHECK to movement detail and both summaries. The saved JSON holds complete source detail rows, including immutable document links and saved MD names; SHA-256 protects the payload. Product and supplier groups are recalculated from the exact saved rows. No BI table or new `REQ_DS43` ID is needed. Both tracking and movement tokens are issued after their SQL Snapshot manifest commits.

WU-BI-002a5d1 adds the separate SD-owned `sal_report_manifest` (REQ_DS43.227; see SD data-structure). It stores a complete tracking or movement source set with an integrity digest and all authorisation/filter bindings. WU-BI-002a5d2 connects tracking continuation; WU-BI-002a5d3 reuses the same table for the four-kind detail source and both summaries. No BI-owned table is created.

WU-BI-000d introduces no persistence and allocates no `REQ_DS43` ID. Financial facts remain in FI-owned future tables; BI receives immutable read DTOs through FI Contracts. A saved export job or schedule, if required later, needs a separate BI data requirement and migration.

```mermaid
flowchart LR
    BI[BI financial report read] --> FI[FI authorised read contracts]
    FI --> GL[FI Posted GL and subledgers]
    BI --> View[Page or frozen export]
```

No BI-to-FI database FK or EF navigation is permitted. The diagram represents contract flow, not a physical ER model; there is no BI table to show in an ER diagram yet.

WU-BI-003d adds no table or `REQ_DS43` ID. Future dashboard cards consume owner read DTOs through Application/Contracts, with FI, SD and INV retaining their own source tables and committed manifests. A BI materialized KPI cache would need a separate design, migration and invalidation proof before use.

WU-BI-002d also allocates no table or `REQ_DS43` ID. PUR/SD/PP/INV retain their source data and expose authorised immutable DTOs. A future durable report manifest may be owner-held or use an owner-provided committed snapshot mechanism; its persistence design and migration belong to the source implementation units, and BI cannot substitute a local copy. The contract flow extends to PUR, SD, PP and INV with no cross-module database FK.

WU-BI-004d also allocates no `REQ_DS43` ID because it delivers design only. Comparison/drill use immutable owner manifest DTOs and do not persist source rows in BI. WU-BI-004c must define BI-owned schedule, occurrence/run and artifact metadata tables with same-company keys, version, unique schedule/resolved-instant occurrence, lease state, status/reason, frozen filter digest, owner cutoff, file digest and retention; the exact schema and reversible migration are deferred to its true-SQL test-first unit. Artifact storage must be bounded and download guarded. No BI-to-owner database FK, EF navigation or copied accounting/stock fact is allowed.

```mermaid
flowchart LR
    Schedule[BI schedule definition] --> Run[BI occurrence and run metadata]
    Run --> Artifact[BI frozen artifact metadata]
    Run --> Owner[Owner authorised committed manifest]
    Owner --> Facts[FI or PUR or SD or PP or INV owned facts]
```

This is a planned ownership flow, not a physical ER diagram; BI tables do not yet exist.

WU-BI-002a1 adds no table, migration or `REQ_DS43` ID. The PUR order-tracking read uses the existing `pur_purchase_order`, `pur_purchase_order_line` and `pur_purchase_receipt_line` columns inside PUR. BI receives `PurchaseOrderTrackingReport` DTOs through PUR Contracts.
