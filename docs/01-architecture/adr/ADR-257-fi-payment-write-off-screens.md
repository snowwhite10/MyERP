# ADR-257 — Payment write-off screens 6.15/6.16 (WU-FI-006c2)

Date: 2026-12-10. Status: Accepted (WU-FI-006c2).

## Context

The payment write-off API (`/api/v1/ap/payment-settlements`, WU-FI-006a3/006b2/006b3) has no screen. The AR side has the
same pair of screens (6.29/6.30) and an `open-receivables` endpoint for its line picker. The AP side has no
`open-payables` endpoint, but `GET /api/v1/ap/purchase-sources?supplierId&to&openOnly=true` (BR-FI-165,
`AP.PURCHASE_SOURCE.VIEW`) already lists each committed purchase invoice with its posted payable ID and open base amount.

## Decision

- **Same layout as 6.29/6.30.** Routes `/ap/payment-settlements`, `/new`, `/:id/edit` with `AP.SETTLEMENT.VIEW/CREATE/EDIT`;
  row actions need `AP.SETTLEMENT.SUBMIT` (Submit on Draft and Rejected, Withdraw on Pending) and `AP.SETTLEMENT.DELETE`.
  Menu: Finance → Payment write-offs.
- **Payment picker** reads `GET /api/v1/ap/purchase-payments?status=Posted&unappliedOnly=true`, so only payments with an
  amount left to apply are offered.
- **Payable picker** reuses the purchase source list (no new backend endpoint): the payment's supplier, `to` = write-off date,
  `openOnly=true`, oldest first; rows without a posted payable are dropped. The list has no keyword search, so the picker's
  search box takes a purchase invoice ID (`sourceId`); other text matches nothing without a request. Users without
  `AP.PURCHASE_SOURCE.VIEW` see "Add payables" disabled with the reason. After a 422 `lineErrors` the form re-reads the
  supplier's open payables (any date, ≤ 5 pages of 200) to refresh "Open now".
- **Honest results.** Saving says nothing is reduced. A pending submit says no payable is reduced yet. A zero-step posting
  states the journal, the total, the payment's unapplied amount left and, per payable, the amount reduced and the open
  amount after it (from the posting receipt). The list shows the journal only when Posted ("Not posted yet" otherwise).
  Refused submits list each line's reason; posting refusals keep their `FI.PAYMENT_WRITEOFF_POSTING.*` text.

## Consequences

No backend change. The edit form shows "—" for the posting date and invoice of saved lines (the detail API has neither),
as on 6.30; the list filters are not kept in the URL, as on 6.29. Both are P3 backlog (WU-FI-006c5).
