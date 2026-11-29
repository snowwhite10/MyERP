# ADR-239: Split purchase payable source trace delivery

Date: 2026-11-30T05:22:44+08:00

Status: Accepted

## Context

WU-FI-003c combines a company-scoped read API, Swagger, real SQL and authorised HTTP acceptance, a new three-language light/dark trace screen, Playwright states against the real API and a UX review. As with WU-FI-002c (ADR-200), this exceeds one 30–90 minute work unit.

## Decision

Split the parent into WU-FI-003c1 (read-only API with SQL/HTTP acceptance) and WU-FI-003c2 (screen, REQ_IO_A, mock and real-API Playwright, UX QA). Both are required before the parent is DONE.

- Routes: `GET /api/v1/ap/purchase-sources`, `GET /{id}`, `GET /by-key/{sourceType}/{sourceId}`; permission `AP.PURCHASE_SOURCE.VIEW` (granted to FINANCE, MANAGER, VIEWER like `AR.SALES_SOURCE.VIEW`).
- The source and payable have no branch, department or owner dimension, so any granted SYS data scope reads the current company's history (as for GL journals and sales sources).
- List filters: `supplierId`, `sourceId` (PUR invoice ID), inclusive `from`/`to` business date and `openOnly` (payable open base amount > 0, the "state" in the WU-FI-003d proposal). Sort: one of `businessDate` (default descending) or `id`. Keyword search is rejected with 400 because FI saves no document number; the screen links by PUR invoice ID.
- Detail returns the saved amount components, exchange rate, GL journal ID and the posted payable (original/open in original and base currency). A source whose payable row is missing is an inconsistent state and returns 500 `FI.PURCHASE_SOURCE.INCONSISTENT_STATE` rather than a partial success.
- Absent, foreign-company or uncommitted IDs/keys return 404 `FI.PURCHASE_SOURCE.NOT_FOUND`. No write route is exposed.

## Consequences

The 003c2 screen and WU-PUR-INV-UX-P3b (PUR Posted detail links) can consume a stable, tested contract. 003c1 alone does not claim UI acceptance.
