# ADR-234 — Receipt／return list "purchase order" filter is a select dialog gated by PUR.ORDER.VIEW

Date: 2026-11-29T11:28:36+08:00

Status: Accepted

## Context

WU-PUR-007e7b replaces the numeric "purchase order ID" filter of screens 4.4／4.16 (ADR-232 UX P3: users do not know
internal IDs) with a chooser. The only API that lists purchase orders by number is the purchase order list of screen 4.1
(`GET /api/v1/pur/purchase-orders`), protected by `PUR.ORDER.VIEW`. Users with only `PUR.RECEIPT.VIEW` or `PUR.RETURN.VIEW`
cannot call it, and adding a new "order options" endpoint only for a filter would widen data exposure without a requirement.

## Decision

1. Shared helper `choosePurchaseOrderFilter` (`purchase-order-filter.ts`) opens the standard `ErpDialogService.select` over the
   4.1 list (number search, newest first; number, business date, currency) and returns the chosen order. The filter still
   sends `purchaseOrderId` (API and URL contract unchanged); the page shows the order number.
2. The "Choose…" button appears only with `PUR.ORDER.VIEW`. Without it a hint explains why and suggests opening the list
   from a purchase order; an order filter set by a link stays visible (number taken from listed rows, else `#ID`) and can be
   cleared.
3. Like the other filters, the chosen order applies on the next search; Reset clears it.
4. Saved references in list and detail show `code · name` via `savedReferenceLabel` (only code when MD has no name, `#ID`
   when the API returns null — ADR-233).

## Consequences

- No new backend endpoint; VIEW-only users lose no capability they had (they can still filter via links and clear).
- If a later requirement needs VIEW-only users to choose orders, add a scoped options endpoint and remove the gate.
