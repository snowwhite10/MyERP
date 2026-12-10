# ADR-263 — INV flow report owner views and fixed cross-page tokens

Date: 2026-12-10T21:21:01+08:00  
Status: Accepted  
Work unit: WU-BI-002b2

## Context

WU-BI-002b1 persists one SQL Snapshot of every Posted `inv_stock_movement` row through the end date (pre-period rows included for opening) in `inv_report_manifest`, keyed by company, actor ID, actor scope digest, filters and page size. REQ_F4117.4.1–3 need three views over that set (balance, detail, summary) with stable paging and full-set totals. PUR/SD owners already use the shared HMAC `OperationalReportCursor` (ADR-241/243), whose binding has only `PartnerId` and `ItemId` filter slots; INV filters by item, warehouse and location. Posted movements carry no branch, department or owner columns.

## Decision

1. INV owns `IInventoryFlowReportSource` (Contracts) and `InventoryFlowReportService`, exposed at `GET /api/v1/inv/reports/inventory-flow-detail`, `/inventory-balance`, `/inventory-flow-summary` under `INV.REPORT.VIEW`. BI facades come later (WU-BI-002c) and must call this contract only.
2. Authority: every call (first page, continuation, source set) requires current-company `INV.REPORT.VIEW` with **company** effective data scope. Narrower scopes fail closed with 403 `COMMON.PERMISSION.DENIED`, as for low-stock (WU-BI-003a4), because a movement cannot be attributed to a branch or owner.
3. Tokens reuse `OperationalReportCursor` with three new kinds (`InventoryFlowDetail`, `InventoryBalance`, `InventoryFlowSummary`). `PartnerId` carries the warehouse ID, `ItemId` the item ID; the location ID is hashed together with the INV actor digest into the binding's 64-hex digest (`MyERP.INV.FlowReportBinding.v1`). The cursor format is unchanged, so existing PUR/SD tokens stay valid.
4. The first request without a token captures a new manifest and returns the requested page (a direct page number is therefore a fresh snapshot). `continuationToken` serves the next page of the same view; `page` must be omitted/1 or equal the token page. `sourceSetToken` (bound to the detail kind, page marker 2) opens page 1 of any view on the same set. Both tokens together, sort, or any token whose filter/actor/view differs → 400.
5. Saved set missing, expired, other actor or filter mismatch → 409 `INV.REPORT.MANIFEST_EXPIRED`; SHA/JSON/count/order damage or arithmetic overflow → 422 `INV.REPORT.SOURCE_INCOMPLETE`; more than 100,000 source rows → 422 `INV.REPORT.SOURCE_LIMIT` (from 002b1).
6. Views are derived in memory from the one saved set: detail = in-period rows ordered by business date, movement ID; balance = all rows grouped by item → warehouse → location (opening from pre-period rows, closing = opening + in − out, negative flag); summary = in-period rows grouped by key and direction (In before Out). Totals report counts only (source, opening, movement, in, out, balance keys, negative closing) because base units differ between items.

## Consequences

- No migration: the 002b1 table already stores all bound filters.
- Item/warehouse/location codes and names are not returned; the BI page (002c) resolves them through MD. Inactive or deleted references keep their historical IDs.
- High-volume, error-injection and date-boundary SQL checks remain in WU-BI-002b3.
