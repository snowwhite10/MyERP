# ADR-240: Split PUR/SD operational report sources and deliver PUR order tracking first

Date: 2026-11-30T06:09:50+08:00

Status: Accepted

## Context

WU-BI-002a asks for real-SQL owner read contracts for eight PUR/SD reports (REQ_F4117.1.1–2.4) with a durable committed source set that stays fixed across pages (BR-BI-017). That is several 30–90 minute units: two owners, four report shapes each, plus a new manifest mechanism. No BI module project exists yet; its HTTP routes and pages belong to WU-BI-002c.

PUR's saved quantities also need an explicit reading of BR-BI-013's tracking formula. PUR records `posted_received` and `pending_receipt_reserved` on the order line (CHECK `posted_received + pending_receipt_reserved <= quantity`) and `posted_returned` on the receipt line. A Posted return does not lower the order line's `posted_received`, and receipt options offer `quantity − posted_received − pending` — a return does not reopen the order for receiving.

## Decision

Split the parent (not counted) into:

- **WU-BI-002a1** PUR order tracking (REQ_F4117.1.1) — this unit.
- **WU-BI-002a2** PUR purchase detail and by-product/by-supplier summaries (REQ_F4117.1.2–4).
- **WU-BI-002a3** SD order tracking (REQ_F4117.2.1).
- **WU-BI-002a4** SD sales detail and by-product/by-client summaries (REQ_F4117.2.2–4).
- **WU-BI-002a5** owner-held durable manifest and continuation token for the PUR/SD reads (BR-BI-017; reuse the ADR-093/094 rule shapes), including backdated-commit and changed-scope cases (BI-OPS-010).

WU-BI-002a1 decisions:

- Contract `IPurchaseReportSource.ReadOrderTrackingAsync` and its DTOs live in `MyERP.Modules.Purchasing.Contracts`, so the BI module consumes PUR without touching PUR tables.
- PUR also exposes the owner read as `GET /api/v1/pur/reports/order-tracking` with new permission `PUR.REPORT.VIEW` (the owner permission named in the WU-BI-002d design). The BI route (`BI.PURCHASE_REPORT.VIEW`) is still WU-BI-002c and must require both permissions.
- Rows: one per line of non-deleted current-company orders with status Approved or Cancelled. Draft, PendingApproval and Rejected orders are not committed orders and are excluded. Business date is inclusive `from..through`, both required, at most 366 days.
- Quantities are shown separately: ordered, Posted received (order line), Posted returned (sum of the order line's receipt lines), pending receipt (reserved, never added to received). `open = ordered − Posted received` for Approved lines, following PUR's own semantics (a return does not reopen receiving); Cancelled lines show 0 open and keep their history.
- Data scope of `PUR.REPORT.VIEW` applies to the order's owner/branch/department, like order VIEW.
- Totals (line count, open line count, cancelled line count) cover the full filtered set. Quantities are not summed across materials because units differ.
- Count, totals, page rows and returned quantity are read in one SQL snapshot transaction. Each request is a fresh snapshot; a fixed set across pages is WU-BI-002a5. `generatedAt` is the read time from `IClock`.
- The sort order is fixed (business date → order ID → line number); `sort` is rejected with 400. Supplier and material code/name come from MD saved references (inactive still shown, deleted null).

## Consequences

BI-OPS-001 is accepted at owner level (I); E coverage waits for WU-BI-002c. Until WU-BI-002a5 is done, a later page can reflect commits made after page 1. The response therefore does not claim a frozen cutoff, and BI must not present multi-page results as frozen.
