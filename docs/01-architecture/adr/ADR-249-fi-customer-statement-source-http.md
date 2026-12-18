# ADR-249 — FI customer statement source HTTP boundary

Date: 2026-12-04T12:30:31+08:00  
Status: Accepted  
Work unit: WU-FI-009a2

## Context

The FI owner already captures an immutable, authorised Posted movement set through `IFinanceCustomerStatementSource`. FI-STMT-017 requires testing the actual HTTP 400/403/409/422/500 boundary, while the existing plan assigns the customer facing BI report and export to WU-FI-009b. The source had no HTTP endpoint to exercise that boundary.

## Decision

Expose a narrow FI source API under `/api/v1/ar/customer-statement-sources`. POST creates a verified capture; GET pages that saved capture. Both require `AR.STATEMENT.VIEW` and delegate to the same scoped FI owner, which rechecks the current grant and customer visibility. BI still owns the customer facing report, export, presentation and any BI permission; BI calls the FI contract and never reads FI tables. The FI route exposes accounting evidence and does not add a second statement calculation.

## Consequences

An FI authorised client may inspect source evidence before the BI page ships. POST can persist a new immutable manifest, so it must not be a GET. The route adds a public API surface requiring authenticated HTTP, error and traceId tests before WU-FI-009a2 is complete. Expired, changed or corrupt captures keep the owner's existing 409 behavior; unexpected dependencies use the global 500 handler.
