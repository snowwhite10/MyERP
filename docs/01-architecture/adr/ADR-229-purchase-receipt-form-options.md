# ADR-229 — Receipt form options API (007e3a) before the receipt form (007e3b)

Date: 2026-11-29T01:41:13+08:00

Status: Accepted

## Context

WU-PUR-007e3 (介面 4.5／4.6 receipt create／edit form) needs, for a user who may hold only PUR.RECEIPT.CREATE or EDIT: the approved purchase orders that can still be received, each order line's item, tracking mode, ordered／received／pending／available quantity and the base unit cost a draft would save, and active warehouses. No such endpoint existed (ADR-228 anticipated this). Reusing `/purchase-orders/*` or `/md/*` would force PUR.ORDER.VIEW／MD.VIEW, contradicting api.md ("CREATE／EDIT users obtain data through action-scoped source options"). The form plus the API exceed one 90-minute unit.

## Decision

1. Split 007e3 into **007e3a** (back-end options, real SQL + authorized HTTP) and **007e3b** (front-end form). Parent not counted.
2. Add under `/api/v1/pur/purchase-receipts`, each `RequireAnyPermission(PUR.RECEIPT.CREATE, PUR.RECEIPT.EDIT)` and re-checked in the service against the current company:
   - `GET order-options` — paged, keyword on order number, fixed order business date desc then ID desc (`sort` refused 400). Only current-company, non-deleted, Approved orders with a document number and at least one line where ordered − received − pending > 0. Returns supplier code／name from MD saved references (inactive suppliers still shown) and `receivableLineCount`.
   - `GET order-options/{purchaseOrderId}/lines` — the order header plus **all** lines (including those with zero available, so the revision form can still show saved lines) with item code／name／tracking mode (MD saved references), quantities and `unitCost`. Unknown／other-company／deleted／non-Approved orders are 422 `PUR.RECEIPT.INVALID_SOURCE` (same code as saving, so the form shows one message).
   - `GET warehouse-options` — active warehouses via `IInventorySelectionOptions.WarehousesAsync` (code order, keyword).
3. Purchase order data scope is **not** applied, matching the draft CREATE service (company only); the receipt's own CREATE／EDIT data scope governs saved receipts.
4. The base unit cost formula moves to `PurchaseReceiptCost.UnitCost` and is used by both the options and the draft save, so the previewed cost cannot diverge from the saved snapshot. Lines without cost return `unitCost: null`; saving still answers 422 COST_UNAVAILABLE.

## Consequences

Option values are advisory; save and SUBMIT keep re-validating under SQL locks. Module boundaries hold: MD names come only through `ISupplierSelectionOptions.SavedAsync` and `IInventorySelectionOptions.SavedAsync` with IDs taken from saved purchase order rows. 007e3b can build the form without extra permissions.
