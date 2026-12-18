# ADR-236 — Purchase invoice form options API (008c2a) before the invoice form (008c2b)

Date: 2026-11-29T12:01:11+08:00

Status: Accepted

## Context

WU-PUR-008c2 (介面 4.20／4.21 purchase invoice create／revise form) needs, for a user holding PUR.INVOICE.CREATE or EDIT: the purchase orders that can still be invoiced, and for one order every Posted receipt line with receipt number／date, order line number, item code／name, the saved order unit price and tax rate (MATCH baseline) and the invoiceable quantity. The revision form also needs to read the saved draft. No such GET existed: `GET /api/v1/pur/invoices/{id}` needs VIEW, and `/purchase-orders/*`, `/purchase-receipts/*` or `/md/*` would require ORDER／RECEIPT／MD view permissions. Invoices carry no branch／department／owner, so every invoice action accepts only a company-wide grant (008a51, 008a55). Form plus API exceed one 90-minute unit, as with receipts (ADR-229) and returns (ADR-231).

## Decision

1. Split 008c2 into **008c2a** (back-end options, real SQL + authorized HTTP) and **008c2b** (front-end 4.20／4.21 form). Parent not counted.
2. Add under `/api/v1/pur/invoices`, each `RequireAnyPermission(PUR.INVOICE.CREATE, PUR.INVOICE.EDIT)` and re-checked in `PurchaseInvoiceOptionService`: at least one of the two must be granted with **company** data scope for the current company, else 403 `COMMON.PERMISSION.DENIED` (same rule as the save).
   - `GET order-options` — paged, keyword on order number, fixed order business date desc then ID desc (`sort` 400). Current-company, non-deleted **Approved** orders with a document number and at least one Posted receipt line where received − returned − pending returns − posted invoiced − matched reserved > 0. Returns supplier code／name from MD saved references and `invoiceableLineCount`.
   - `GET order-options/{purchaseOrderId}/lines` — order header plus **all** Posted receipt lines of the order (max 1000; receipt date → receipt ID → line order), including lines with zero invoiceable so a revision can show saved lines. Each line carries order line ID／number, item code／name (`IInventorySelectionOptions.SavedAsync`), saved `unitPrice`／`taxRatePercent`, the five quantity components and `invoiceableQuantity` (clamped at 0). Unknown, other-company, deleted or non-Approved orders are 422 `PUR.INVOICE.INVALID_SOURCE_IDENTITY` (the save's source code).
   - `GET {id}/edit` — the existing invoice detail body, gated by company-wide PUR.INVOICE.EDIT instead of VIEW; any status is returned (PUT still accepts only Draft／Rejected), missing／deleted／other-company 404.
3. Editable invoices (Draft／Rejected) hold no matched reservation (only Matched／Disputed do; RESOLVE reject releases it), so the options do not need an "exclude this invoice" parameter.

## Consequences

Option values are advisory; draft save, MATCH and POST keep re-validating under the supplier lock. MD names flow only through Contracts with IDs taken from saved PUR rows. 008c2b can build the form (supplier and currency come from the chosen order), prefill price／tax from the order baseline, and warn when the entered quantity exceeds `invoiceableQuantity` without extra permissions.
