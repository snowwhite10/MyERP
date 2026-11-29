# ADR-237 — Purchase invoice create／revise form (008c2b)

Date: 2026-11-29T12:30:26+08:00

Status: Accepted

## Context

WU-PUR-008c2b delivers 介面 4.20／4.21 on top of the 008c2a option GETs (ADR-236). Several points were not fixed by earlier decisions:

- `PUT /api/v1/pur/invoices/{id}` accepts only a **Draft** invoice (`PUR.INVOICE.NOT_DRAFT` otherwise); `Rejected` exists as a state but cannot be revised by PUT, unlike receipts and returns.
- POST／PUT bodies carry `net`, `tax` and `gross` per line and the server refuses (`PUR.INVOICE.INVALID_LINES`) any value that differs from its own BR-PUR-036e calculation.
- POST／PUT replies only `{id, version}`, and the 4.19 list had no way to open a given invoice.
- Draft save does not check the invoiceable quantity; MATCH does (`INSUFFICIENT_RECEIPT_QUANTITY`). Price or tax-rate differences from the order are allowed and become MATCH differences.

## Decision

1. One standalone component `PurchaseInvoiceForm` serves `/pur/purchase-invoices/new` (`PUR.INVOICE.CREATE`) and `/pur/purchase-invoices/:id/edit` (`PUR.INVOICE.EDIT`), with the unsaved-changes guard. The revision form shows itself only for a `Draft`; any other state shows "only a draft invoice can be edited". On 4.19 the "Edit" button appears only on a Draft detail with EDIT; "New invoice" appears with CREATE.
2. Amounts are computed in the browser with exact BigInt arithmetic, the same way as `PurchaseInvoiceDraftLines`: net = round4(qty × price), tax = round4(net × rate ÷ 100), half away from zero; gross = net + tax. They are shown live and sent as 4-decimal text. No JavaScript double is ever used.
3. One row per Posted receipt line with something left to invoice, prefilled with the order's saved price and rate (editable); a blank quantity means the line is not invoiced. On revision, saved lines come first and keep their line numbers. New rows are numbered from the highest saved number + 1.
4. Above the invoiceable quantity and a price／rate that differs from the order are **warnings only**: the draft saves, and MATCH decides. Local validation mirrors the server shape checks: number 1–80 UTF-16 units with no control／format characters or lone surrogates, quantity > 0 (13+6), price ≥ 0 (13+6), rate 0–100 (4 dp), each line gross and the total gross below 10^15.
5. Refusals: `NUMBER_EXISTS` (409) and `INVALID_NUMBER` are shown beside the number field, which gets focus. A version 409 offers a confirmed reload. `DRAFT_LOCK_UNAVAILABLE` keeps the input. `NOT_DRAFT`／404 re-read the invoice. `INVALID_SOURCE_IDENTITY`／`INVALID_AMOUNT_SOURCE` re-read the order lines and keep the input. 400 `lines[i].field` paths are shown on the row they name. For a timeout, lost connection or 5xx, the screen says the result is unknown and asks the user to check the list (ADR-235).
6. After saving, the screen navigates to `/pur/purchase-invoices?id=N`. 4.19 opens that detail after the first list reply, because the table's initial sort emission reloads the list and would otherwise close a detail opened earlier.

## Consequences

- A Rejected invoice cannot be corrected on 4.21 until the back end allows it. A Rejected→Draft revision path is left to the invoice lifecycle; no backlog item is added because RESOLVE-reject already returns an invoice to Draft.
- Front-end and back-end rounding must change together. The Vitest cases PUR-INV-UI-020 pin the half-away-from-zero rule (a truncation mutation turns 3 tests red).
