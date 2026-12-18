
# ADR-267 — BI purchase report frozen CSV export

Date: 2026-12-11T01:35:34+08:00  
Status: Accepted  
Work unit: WU-BI-002c6a

## Context

ADR-265 assigned frozen exports of the PUR, SD and INV operational reports to WU-BI-002c6. One unit for three owners exceeds the 90-minute limit, so it is split by source: **c6a PUR**, **c6b SD** (summaries wait for the sprint-order-6 currency GROUP BY fix), **c6c INV**. Purchase order tracking has only a view continuation and no shareable source set, so its export is a separate P3 item (**c6d**), not part of c6a.

PUR owner tokens bind company, actor scope digest, filters **and page size** (`OperationalReportBinding`). An export therefore cannot reopen the viewed set with a different page size such as 200: PUR would reject the token with 400. The statement export (ADR-261/262) could read 200-line pages because its FI manifest id is not page-size bound.

## Decision

1. New routes `GET /api/v1/bi/reports/purchase-detail/export`, `purchase-by-product/export`, `purchase-by-supplier/export`. Each requires `BI.PURCHASE_REPORT.VIEW`, the new `BI.PURCHASE_REPORT.EXPORT` and `PUR.REPORT.VIEW`.
2. The request is the viewed query: the same filters and `pageSize`, plus the viewed `sourceSetToken`, page 1 and no `continuationToken` (otherwise 400 before any owner read). BI calls the owner with the source set, then follows each `nextToken` with the same filters until the last page. The file is the viewed saved set, never a new capture; a commit after viewing is absent.
3. Shared `FrozenReportExport` (Reporting/Application) collects pages for any owner. Before writing it refuses more than 10,000 rows or more than 500 owner reads (pageSize below 20 for large sets) with 422 `BI.REPORT.EXPORT_TOO_LARGE`. Every page must repeat page number, total count, source-set token and a fingerprint of dates and full-set totals. It must also have the expected length, with `nextToken` null exactly on the last page. Any mismatch is 422 `BI.REPORT.SOURCE_INCONSISTENT` with no byte written. Owner 400/403/409 pass through.
4. `PurchaseReportCsv` gives zh-Hant (default) / zh-Hans / en column titles, source types (purchase order / receipt / return), statuses (Approved / Posted) and the per-currency total label by Accept-Language. Unknown codes are written formula-safe. Dates are ISO. Numbers are invariant and keep PUR's saved scale (for example `10.0000`, as in the JSON report). Each file ends with one total row per currency carrying ordered net/tax/gross from the owner's full-set totals, never summed by BI. Totals are not added across currencies. UTF-8 with BOM, `Content-Language`, `X-Export-Row-Count` (data rows only), filename `{view}-{from:yyyyMMdd}-{through:yyyyMMdd}.csv`.

## Consequences

- c6b/c6c reuse `FrozenReportExport` with their own CSV wording.
- The BI page (002c7) must call export with the exact viewed query and token. After the 10-minute manifest expiry PUR returns 409 and the page must offer to rerun.
- No migration. New permission `BI.PURCHASE_REPORT.EXPORT` is not granted to any seeded role automatically; administrators assign it.
