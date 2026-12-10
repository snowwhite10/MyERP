# ADR-260 — FI supplier statement source owner

Date: 2026-12-10T16:23:31+08:00  
Status: Accepted  
Work unit: WU-FI-009a3

## Context

REQ_F4116.11.2 and BR-FI-068 define the supplier statement: a Posted purchase-invoice payable is a positive AP movement and a committed payment write-off allocation is a negative one; unapplied payments and other payments do not change AP. WU-FI-009a2 already delivered the customer owner: a SQL Snapshot read of FI-owned Posted evidence, an immutable actor-bound manifest (`ar_statement_manifest`, 10-minute expiry) and an FI source HTTP route (ADR-249). Customer and supplier IDs come from different MD tables and can be equal, so a manifest keyed only by `partner_id` could be reread under the wrong partner type.

## Decision

1. Reuse the same manifest table, codec and paging rules. Add `partner_kind` (`Customer`/`Supplier`, `varchar(10)`, default `Customer`, CHECK) and index it before `partner_id`. Every saved read filters on kind; the supplier and customer actor digests also use different domain prefixes, so a capture is never interchangeable between AR and AP. Migration `Finance_SupplierStatementManifestKind` Down deletes supplier captures (short-lived) before dropping the column instead of relabelling them as customer captures.
2. `FiSupplierStatementSourceReader` keysets `gl_source_key` for `PUR/PurchaseInvoice` and `FI/PaymentWriteOff`, requires exactly one Posted journal per key, the matching `ap_purchase_source` (identity, version, fingerprint, date) and exactly one `ap_posted_payable` with the same supplier/date/currency/original base amount. Write-offs require the matching `ap_payment_settlement`, its `ap_payment_source` (same supplier and currency) and 100-row keyset allocations whose payment, payable supplier and total match. Company counts of sources, payables and settlements by `through` and currency must equal what was verified; any disagreement rejects the whole capture with `FI.STATEMENT.SOURCE_INCOMPLETE` and saves nothing.
3. `FiSupplierStatementOwner` requires company-wide `AP.STATEMENT.VIEW` (distinct from `AR.STATEMENT.VIEW`), checks the supplier through MD `ISupplierSelectionOptions.SavedAsync` (current company, inactive suppliers stay readable, absent → 404 `FI.STATEMENT.SUPPLIER_NOT_FOUND`) and exposes `IFinanceSupplierStatementSource` in FI Contracts for BI. Shared grant, field, paging and digest logic moved to `FiStatementOwnerSupport`; the customer owner keeps its error order and digest output.
4. FI source route `POST/GET /api/v1/ap/supplier-statement-sources` mirrors ADR-249. BI presentation, export and UI remain WU-FI-009b.

## Consequences

Supplier statements have the same cutoff, immutability and paging guarantees as customer statements without a second manifest table. Purchase returns/debit notes have no FI source yet (BR-FI-022); when added they must join the reader and counts as `Credit` movements. Foreign-currency payables are stated in base currency using the saved base amounts. The deferred WU-FI-009a2 edge verifications (codec null/hex/overflow, missing manifest, GET permission matrix, fifteen-table no-mutation) apply equally to the shared code and stay deferred.
