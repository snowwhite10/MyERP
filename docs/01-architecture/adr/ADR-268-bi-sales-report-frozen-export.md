
# ADR-268 — BI sales report frozen CSV export

Date: 2026-12-11T01:47:15+08:00  
Status: Accepted  
Work unit: WU-BI-002c6b

## Context

ADR-267 split the operational report exports by owner and built the shared `FrozenReportExport` for PUR (c6a). SD (c6b) has the same source-set protocol: SD tokens bind company, actor, effective scope, filters and page size, and detail and both summaries share one saved `sal_report_manifest` set. SD differs from PUR in three ways: four source types (Approved order, Posted outbound, Posted return, Posted invoice) and no per-row status; full-set totals carry ordered, returned **and** invoiced net/tax/gross per currency; and the summary SQL still has the sprint-order-6 currency GROUP BY defect.

## Decision

1. New routes `GET /api/v1/bi/reports/sales-detail/export`, `sales-by-product/export`, `sales-by-client/export`. Each requires `BI.SALES_REPORT.VIEW`, the new `BI.SALES_REPORT.EXPORT` and `SAL.REPORT.VIEW`. Request protocol, 10,000-row / 500-read limits, page consistency (dates, the four line counts and all nine currency amounts) and 422 behaviour are exactly ADR-267 / BR-BI-037.
2. `SalesReportCsv` gives zh-Hant (default) / zh-Hans / en wording with the SD screen terms: source types 銷售訂單／銷售出庫／銷售退貨／銷售發票 (Sales order / Sales outbound / Sales return / Sales invoice). Status is not a column: the source type already states it (orders are Approved, the others Posted) and SD rows carry no status.
3. Detail (14 columns) has one amount triple, so each currency gets three total rows — ordered, returned and invoiced total — with the currency in the Currency column and the owner's net/tax/gross in the last three columns. Summaries (by product 20 columns, by client 16) end with one total row per currency carrying all nine owner amounts in the last nine columns. BI never sums and never adds currencies. Outbound rows have blank amounts, as in the JSON report.
4. Real SQL/HTTP acceptance covers detail export. Summary exports are asserted only to return the same status as SD's own summary for the same saved set until sprint order 6 fixes the SD GROUP BY; unit tests cover their content.

## Consequences

- No migration. `BI.SALES_REPORT.EXPORT` is not granted to seeded roles automatically.
- c6c (INV) reuses the same pattern with quantity-only totals. The BI page (002c7) must send the viewed query and token; SD 409 means run again.
