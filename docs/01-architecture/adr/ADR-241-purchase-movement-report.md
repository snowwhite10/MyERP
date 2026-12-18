# ADR-241: PUR movement detail and grouped report reads

Date: 2026-11-30T18:34:49+08:00

Status: Accepted

## Context

REQ_F4117.1.2–4 needs a detail set that reconciles with product and supplier summaries. PUR saves commercial amounts on order lines, while receipt and return lines save movement quantities. Combining those amounts as if every movement had a sale value would double count.

## Decision

Extend `IPurchaseReportSource` with detail, product summary and supplier summary reads. PUR exposes owner routes under `/api/v1/pur/reports/`, guarded by `PUR.REPORT.VIEW` and current SYS data scope. Each route uses the same inclusive business-date and positive-ID filters. The source set contains each Approved order line, Posted receipt line and Posted return line once, using each document's own business date and scope. Cancelled orders and non-Posted movements are excluded.

The detail has saved order net/tax/gross only for order rows. Receipt and return commercial amounts are null; their quantity remains separate. Product groups use material ID and currency, with quantities in the material's base unit. Supplier groups use supplier ID and currency and omit cross-material quantity totals. Full-set source counts and ordered amounts per currency are returned on every page. One SQL snapshot transaction covers the source reads and aggregates for each request. Saved-reference display names are loaded through MD Contracts for authorised page IDs. The ordering is fixed and a client `sort` is rejected.

## Consequences

The owner routes provide a per-request consistent view and no business mutation. They do not promise a stable set across separate page requests; WU-BI-002a5 will supply the durable manifest. BI's own permission, route and interface remain WU-BI-002c.
