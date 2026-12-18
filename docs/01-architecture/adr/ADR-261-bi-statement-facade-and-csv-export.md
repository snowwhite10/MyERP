# ADR-261 — BI client/supplier statement facade and same-manifest CSV export

Date: 2026-12-10T19:49:14+08:00  
Status: Accepted  
Work unit: WU-FI-009b1

## Context

REQ_F4117.5.4–5 need authorised BI client and supplier statements whose every page and export use one FI source set. FI already owns the statement (ADR-249, ADR-260): `IFinanceCustomerStatementSource` / `IFinanceSupplierStatementSource` capture a Posted set into an immutable actor-bound manifest (10-minute expiry) and read pages of 1–200 lines. WU-BI-000d planned the BI routes but left export format and export authority open; the other-income design mentions Excel.

## Decision

1. `GET /api/v1/bi/reports/client-statement` and `/supplier-statement` take partner ID, inclusive `from`/`through`, optional `manifestId`, `page` (default 1) and `pageSize` (default 50). Without `manifestId` BI calls FI `CaptureAsync`; if a page other than FI's first page is requested it then reads that page from the new manifest. With `manifestId` BI calls `ReadAsync` only. The FI page is returned unchanged; BI computes nothing.
2. Paging is validated in BI before capture (same bounds and field names as FI) so a bad request never leaves an unused manifest.
3. Each route requires its BI VIEW permission plus FI `AR.STATEMENT.VIEW` / `AP.STATEMENT.VIEW`, checked on every request; FI also rechecks company-wide scope and actor binding.
4. `/export` requires BI VIEW, a new BI EXPORT permission (`BI.CLIENT_STATEMENT.EXPORT`, `BI.SUPPLIER_STATEMENT.EXPORT`) and FI VIEW, plus a mandatory `manifestId`, so the file is the set the user viewed. Format is UTF-8 BOM CSV through the shared `CsvExportWriter` (formula-safe text, invariant numbers): header, `Opening`, every line in FI order, `Closing`, base currency per row; headers `X-Export-Row-Count` and `X-Statement-Manifest-Id`. CSV is chosen over Excel because every existing MyERP export is CSV and no spreadsheet library is in the fixed stack.
5. Export reads all pages (200 each) into memory before writing. More than 10,000 lines → 422 `BI.STATEMENT.EXPORT_TOO_LARGE`; any page with a different manifest, total, opening, closing, currency or short line count → 422 `BI.STATEMENT.SOURCE_INCONSISTENT`. No byte is written on either error, so no truncated file is produced.

## Consequences

BI has no FI table access and no balance arithmetic. An expired manifest makes view and export return FI's 409; the UI (WU-FI-009b2/b3) must offer a fresh capture. Each export page read re-loads the FI manifest, so very large statements cost O(lines²/200) decoding; the 10,000-line cap bounds this. Pages and field IDs `REQ_IO_A7.20/21.*` remain WU-FI-009b2/009b3.
