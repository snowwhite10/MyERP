# ADR-230 — Purchase return view: amount source, stale amounts and refusal details

Date: 2026-11-29T02:31:32+08:00

Status: Accepted

## Context

WU-PUR-007e4 builds 介面 4.16 (list / detail / CSV / print plus SUBMIT / DELETE). The LIST summary carries the base-currency
`returnAmount` and `amountEstimated` (007c5), but the saved detail (`GET /{id}`, 007c3) does not. Computing the amount in the
browser would need decimal multiplication and rounding that exactly match the server (round(quantity × cost, 4) per line), and
JavaScript numbers cannot hold `decimal(19,6)` values exactly. SUBMIT refusals carry `lineNo` / `lineNos` (return line numbers)
and, for quantity limits, `receiptLines[{receiptLineId, requested, returnable, invoicedOrMatched?}]`.

## Decision

1. The detail shows the return amount from the list summary row of the same ID **and version**; otherwise "—". No browser
   arithmetic on business amounts.
2. When a re-read or an action changes a return's status or version, the list row keeps the new status/version but its amount is
   blanked ("—" with a "search again" hint) until the list reloads, because a Posted return switches from the receipt cost
   (estimate) to the original inventory cost.
3. Each line shows the original inventory cost once Posted ("original receipt cost"), otherwise the receipt unit cost marked
   "estimate"; the list marks unposted amounts with an "Estimate" tag and a visible note explains it.
4. SUBMIT refusals list the affected return lines (highlighted in the table) and, per receipt line, requested vs still returnable
   (and invoiced / matched for INVOICED_QUANTITY_EXCEEDED). The refusal body is parsed with exact decimal text for these
   quantities. A zero-step SUBMIT can surface INV codes (stock, lot, serial, `INV.PURCHASE_RETURN.*`); they are translated.
5. 007e4 was not split (estimated within 90 minutes by reusing the 007e1／e2 receipt patterns), so ADR-228's e4 slice is delivered
   whole.

## Consequences

No back-end change. Supplier, item and warehouse stay as IDs (ADR-228). The return create / edit form (007e5) will add the
"Revise" entry for Draft / Rejected returns.
