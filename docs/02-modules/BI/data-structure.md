# BI data structure

WU-BI-002a5a (2026-11-30T23:44:54+08:00) adds only the pure PUR／SD continuation token rule (ADR-242). It creates no table or migration. WU-BI-002a5b now has a PUR complete-row JSON payload with SHA-256 integrity check, but no database table or token-issuing endpoint yet. The next slice must define the owner-held manifest table, its company/scope/filter/expiry binding and immutable rows. A token must not be issued before a durable manifest exists.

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
