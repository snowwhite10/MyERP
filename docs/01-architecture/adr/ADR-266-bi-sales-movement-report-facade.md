
# ADR-266 — BI sales movement report facade

Date: 2026-12-11T01:20:33+08:00  
Status: Accepted  
Work unit: WU-BI-002c5

## Context

ADR-265 split WU-BI-002c and assigned 002c5 to the BI sales detail and summary routes. SD already owns `ISalesReportSource.ReadSalesDetailAsync`, `ReadSummaryByProductAsync` and `ReadSummaryByClientAsync` and its own routes `/api/v1/sal/reports/sales-detail`, `/summary-by-product` and `/summary-by-client`. BI only exposed `sales-order-tracking` (002c3).

Both SD summaries currently fail on real SQL Server because `SalesMovementManifestStore` groups by `currency COLLATE Latin1_General_100_BIN2` while selecting plain `currency` (sprint order 6, seven BI SD integration failures). Fixing the SD owner SQL is outside this facade unit.

## Decision

1. Add `GET /api/v1/bi/reports/sales-detail`, `/sales-by-product` and `/sales-by-client` to `ReportingSalesReportsController`. Each requires **both** `BI.SALES_REPORT.VIEW` and `SAL.REPORT.VIEW`, passes the complete `SalesMovementQuery` to the matching SD owner method and returns the SD response unchanged. BI route names follow the PUR facade (`purchase-by-product`/`purchase-by-supplier`), not SD's `summary-by-*`.
2. Tokens stay SD tokens. BI issues none and reads no `sal_*` tables.
3. The real SQL/HTTP test (`BI_SD_FACADE_002`) asserts the permission gates (401, BI-only 403, SAL-only 403, foreign company 403, sort 400) on all three routes and full detail paging/continuation. For the summaries it asserts that the BI status equals the SD owner route status for the same request. This proves delegation without hiding or depending on the owner defect. When order 6 fixes the GROUP BY, `BI_SD_MOVE_001` proves summary content and the parity check keeps passing.

## Consequences

- No migration and no new permission (`BI.SALES_REPORT.VIEW` exists since 002c3).
- Until order 6 is fixed, the BI summaries return the same 500 as SD. The BI page (002c7) must not ship before that fix.
- Export remains 002c6.
