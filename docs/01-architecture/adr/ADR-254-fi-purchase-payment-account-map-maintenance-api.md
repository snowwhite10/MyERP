# ADR-254 — Purchase payment account map maintenance API, purchase-invoice payable warning and demo row (WU-FI-006a4d)

Date: 2026-12-09. Status: Accepted (WU-FI-006a4d).

## Context

ADR-251 created `gl_purchase_payment_account_map` (unapplied-payment clearing and AP control codes, one row per company,
row version = GL `FI/PurchasePayment` and `FI/PaymentWriteOff` mapping version). ADR-252/253 post payments and write-offs
against it, but no environment has a row, so payment posting always fails closed. ADR-251 asked for the same maintenance
contract as the collection map (ADR-123), with a warning when AP control differs from the purchase invoice map's payable.

## Decision

- **Same contract as ADR-123**, separate resource `GET`/`PUT /api/v1/gl/purchase-payment-account-map`, no POST/DELETE.
  GET returns `configured=false`, version 0 when no row. PUT version 0 creates; any other version must equal the saved one,
  otherwise 409 `FI.PAYMENT_MAP.VERSION_CONFLICT` (also for the loser of two concurrent first saves). Codes trimmed,
  required, ≤ 30 characters (400). Unchanged codes return `changed=false` and keep the version.
- **Equal codes are 422** `FI.PAYMENT_MAP.ACCOUNT_INVALID` with `accountErrors.payableAccountCode = FI.PAYMENT_MAP.SAME_ACCOUNT`
  (SQL check `ck_gl_purchase_payment_account_map_distinct` enforces the same trimmed, case-insensitive rule). MD reasons
  (`MD.ACCOUNT.NOT_FOUND/INACTIVE/NOT_POSTABLE`) take precedence on the same field.
- **Purchase invoice payable warning is computed on every read**: `purchaseInvoicePayableAccountCode` (null when the purchase
  invoice map is not configured) and `warnings = ["FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP"]` when a configured map
  names another code (case-insensitive). Never blocks a save.
- **Permissions `GL.PAYMENT_MAP.VIEW` / `GL.PAYMENT_MAP.EDIT`.** The backlog wording said `AP.PAYMENT_MAP.*`; every other FI
  account map (`GL.SALES_MAP`, `GL.PURCHASE_MAP`, `GL.COLLECTION_MAP`, `GL.OTHER_PAYMENT_MAP`) uses the `GL.` prefix, and the
  map is GL configuration, so the `GL.` prefix is kept for consistency. Seed FINANCE gets both; MANAGER/VIEWER VIEW only.
- **Demo data.** MD demo chart gains `1191 暫付款` (asset, debit). `GlDemoSeeder` creates map `1191 / 2101` (v1) for each
  seed company without a row (same AP code as the demo purchase invoice map, so no warning) and never changes an existing
  row; `GlDemoSeedResult` gains `PurchasePaymentMaps`.

## Consequences

- Development payment posting no longer fails closed once 006b supplies approval; the screen joins 006c and reuses the
  collection map layout and warning banner, adding `FI.PAYMENT_MAP.*` to the frontend error whitelist.
- MD demo seed adds 2 accounts and FI 2 map rows; re-seeding adds nothing.
