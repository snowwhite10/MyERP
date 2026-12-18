# ADR-269 — BI inventory report frozen CSV export

Date: 2026-12-11T01:58:53+08:00  
Status: Accepted  
Work unit: WU-BI-002c6c

## Context

ADR-267 built the shared `FrozenReportExport` (PUR, c6a) and ADR-268 reused it for SD (c6b). INV (c6c) has the same source-set protocol (ADR-263: tokens bind company, actor, scope, filters and page size; detail, balance and summary share one saved `inv_report_manifest` set). INV differs in that rows carry only item/warehouse/location IDs (no codes or names), quantities are base units of each item, and the full-set totals (`InventoryFlowTotals`) are seven counts only — there is no quantity or amount total, because items have different base units.

## Decision

1. New routes `GET /api/v1/bi/reports/inventory-flow-detail/export`, `inventory-balance/export`, `inventory-flow-summary/export`. Each requires `BI.INVENTORY_REPORT.VIEW`, the new `BI.INVENTORY_REPORT.EXPORT` and `INV.REPORT.VIEW`. Request protocol, 10,000-row / 500-read limits and 422 behaviour are exactly ADR-267 / BR-BI-037; the page fingerprint is the from/through dates plus all seven INV counts.
2. `InventoryReportCsv` gives zh-Hant (default) / zh-Hans / en wording: the eleven INV ledger source types (purchase receipt/return, sales outbound/return, opening stock, other receipt/issue, stock transfer, stocktake, assembly, disassembly), direction In/Out (入庫／出庫) and the negative-closing flag (是／否, Yes/No). Unknown source types or directions are written as their formula-safe code.
3. Columns follow the owner rows: detail 11 (source type, movement ID, source ID, source line no, direction, item/warehouse/location ID, quantity, business date, posted at `yyyy-MM-dd HH:mm:ss` local), balance 8 (three IDs, opening/in/out/closing quantity, negative closing), summary 6 (three IDs, direction, movement count, quantity). Location may be blank.
4. **No total row.** INV gives no quantity total and BI must not sum quantities across items with different base units; the counts are not column totals of the file. The row count is in `X-Export-Row-Count`. Codes/names are not added: BI would have to call MD per row, which the owner contract does not provide; the page (002c7) shows names from MD lookups.

## Consequences

- No migration. `BI.INVENTORY_REPORT.EXPORT` is not granted to seeded roles automatically.
- BI-INV-FREEZE-008 (file) is done at the API level; the UI download and 409 handling are 002c7.
