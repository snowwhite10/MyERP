# ADR-233 — Receipt／return list and detail carry saved reference code · name (007e7 split into e7a API／e7b screens)

Date: 2026-11-29T07:48:21+08:00

Status: Accepted

## Context

ADR-232 found that screens 4.4／4.16 show supplier, item, warehouse and order-line **IDs** because
`GET /api/v1/pur/purchase-receipts`, `GET /purchase-receipts/{id}`, `GET /purchase-returns` and `GET /purchase-returns/{id}`
return IDs only. WU-PUR-007e7 asks for API names, screen changes, an order picker for the list filter, mocked E2E updates and
three-language light／dark screenshots. Backend real-SQL／HTTP tests plus two screens, E2E and UX review exceed one
90-minute unit.

## Decision

1. Split 007e7 into **007e7a** (API, this unit) and **007e7b** (4.4／4.16 screens show code · name with `#ID` fallback, list
   "purchase order" filter becomes a picker, mocked E2E assertions, screenshots, `myerp-ux-review`, `web-design-guidelines`).
   Parent not counted.
2. New `PurchaseReferenceNames` (PUR Application) reads display references **only through MD Contracts**
   (`ISupplierSelectionOptions.SavedAsync`, `IInventorySelectionOptions.SavedAsync`): current company, not soft-deleted,
   inactive included. One supplier batch and one item／warehouse batch per page or document — no N+1, no cross-module table read.
   Callers pass only IDs taken from documents the user is already authorised to read; no MD.VIEW is required (same rule as the
   form options, ADR-229／231).
3. Additive, nullable response fields (existing fields and JSON names unchanged):
   - receipt LIST: `supplierCode`, `supplierName`;
   - receipt GET／GET edit: `purchaseOrderNo`, `supplierCode`, `supplierName`; lines `purchaseOrderLineNumber`,
     `materialCode`, `materialName`, `warehouseCode`, `warehouseName`;
   - return LIST: `supplierCode`, `supplierName` (supplier of the order);
   - return GET／GET edit: `supplierCode`, `supplierName`; lines `materialCode`, `materialName`, `warehouseCode`,
     `warehouseName` (return lines already carried receipt number／line number and order number).
   A soft-deleted or unknown reference yields null and the screen falls back to `#ID`. Order number／line number come from PUR's
   own tables with `IgnoreQueryFilters` and an explicit company filter, so a later soft-deleted order still shows its number.
4. Names are filled on GET only. POST／PUT responses keep them null: the forms already show names from their option APIs and
   navigate to the detail, which re-reads. CSV exports keep IDs (column contract of 007a10／007c5 unchanged); adding names to
   CSV is not required by 4.4／4.16 and is left out.
5. Service tests whose DbContext has no MD model use `PurchaseNoReferenceNames` (all references missing); resolution itself is
   covered by real SQL＋authorised HTTP tests `ReceiptListAndDetailCarrySavedReferenceCodesAndNamesWithViewOnly` and
   `ReturnListAndDetailCarrySavedReferenceCodesAndNamesWithViewOnly`.

## Consequences

- The frontend can show code · name without MD permissions; 007e7b only changes screens and tests.
- Each LIST adds one MD supplier query; each GET adds one supplier and one item／warehouse query (receipt GET also one order and
  one order-line query).
