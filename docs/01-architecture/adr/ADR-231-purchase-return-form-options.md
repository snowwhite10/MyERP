# ADR-231 — Return form options API (007e5a) before the return form (007e5b)

Date: 2026-11-29T06:34:54+08:00

Status: Accepted

## Context

WU-PUR-007e5 (介面 4.17／4.18 purchase return create／edit form) needs, for a user who may hold only PUR.RETURN.CREATE or EDIT: the purchase orders that still have something to return, and for one order every Posted receipt line with receipt number／date, item code／name／tracking mode, warehouse code／name, the returnable quantity, the receipt unit cost and the lots／serials captured on receipt. The existing `GET /purchase-returns/source-lines?purchaseOrderId=` (007c3) returns IDs only, omits lines with nothing left to return (a revision form could not show them) and there is no order picker. Reusing `/purchase-orders/*`, `/purchase-receipts/*` or `/md/*` would force ORDER.VIEW／RECEIPT.VIEW／MD.VIEW. SUBMIT additionally refuses quantity that is invoiced or reserved by a matched invoice (BR-PUR-041, 008b5), which the form should warn about before the user submits. Form plus API exceed one 90-minute unit, as with receipts (ADR-229).

## Decision

1. Split 007e5 into **007e5a** (back-end options, real SQL + authorized HTTP) and **007e5b** (front-end form). Parent not counted.
2. Add under `/api/v1/pur/purchase-returns`, each `RequireAnyPermission(PUR.RETURN.CREATE, PUR.RETURN.EDIT)` and re-checked in `PurchaseReturnOptionService` against the current company:
   - `GET order-options` — paged, keyword on order number, fixed order business date desc then ID desc (`sort` 400). Current-company, non-deleted orders with a document number and at least one Posted receipt line where received − returned − pending returns > 0. **No order status filter**, matching the draft save (which only requires the order to exist). Returns supplier code／name from MD saved references and `returnableLineCount`.
   - `GET order-options/{purchaseOrderId}/lines` — order header plus **all** Posted receipt lines (same source predicate as the draft save, max 1000, receipt date → receipt ID → line order), including lines with zero returnable. Each line carries `returnableQuantity` (draft save limit) and `uninvoicedReturnable` = returnable − (posted invoiced + matched reserved), clamped at 0 (SUBMIT limit), `invoicedOrMatched`, `unitCost` (receipt cost; posting uses the INV original cost) and captured `tracking`. Item and warehouse names come from `IInventorySelectionOptions.SavedAsync` (inactive warehouses still named). Unknown／other-company／deleted orders are 422 `PUR.RETURN.INVALID_SOURCE` (the save code); an order without Posted receipts returns an empty list.
   - `GET warehouse-options` — active warehouses (a return line may issue from another warehouse than received).
3. The 007c3 `source-lines` endpoint stays unchanged for compatibility; the form uses the new endpoints.
4. Order／receipt data scope is not applied (same as the draft service); the return's own CREATE／EDIT scope governs saved returns.

## Consequences

Option values are advisory; save and SUBMIT keep re-validating under SQL locks. MD names flow only through Contracts with IDs taken from saved PUR rows. 007e5b can build the form, warn when `uninvoicedReturnable` is below the entered quantity, and pick lots／serials from receipt capture without extra permissions.
