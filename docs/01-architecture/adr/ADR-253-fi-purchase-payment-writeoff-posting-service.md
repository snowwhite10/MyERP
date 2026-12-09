# ADR-253 — Purchase payment write-off posting service: supplier → payment → payables → write-off locks, committed re-check, foreign payable open ratio (WU-FI-006a4c)

Date: 2026-12-09. Status: Accepted (WU-FI-006a4c).

## Context

ADR-251 split WU-FI-006a4; 006a4b (ADR-252) posts payments into `ap_payment_source` with unapplied = amount. Slice 006a4c posts one saved payment write-off (`ap_payment_settlement_doc` + lines, 006a3) into `ap_payment_settlement` / `ap_payment_allocation`, mirroring the collection write-off service (ADR-122) but reading the FI-owned document directly (as ADR-252 does) instead of through a source port. Open questions: lock order with payment posting, how to re-check balances, how `ap_posted_payable.open_amount` (document currency) moves when the allocation is in base currency, and which IDs the permanent rows reference.

## Decision

- `IPurchasePaymentWriteOffPostingService.PostInCurrentTransactionAsync(PurchasePaymentWriteOffPostingCommand)` (internal `PurchasePaymentWriteOffPostingService`). Command: company, settlement document ID, supplier, version, `PurchasePaymentWriteOffFingerprint` (`FI-PAYMENT-WRITEOFF-v1:` + SHA-256 of company, ID, supplier, date, currency, payment document ID, total and every line's payable ID/amount in line order; status, number, remark excluded).
- Lock order (BR-FI-045, all exclusive transaction applocks, 15 s): `ap_supplier:{company}:{supplier}` (same key as payment posting) → replay check → `UPDLOCK, HOLDLOCK` document re-read → `ap_payment:{company}:{payment document}` (same key as payment posting) → `ap_payable:{company}:{payable}` ascending → `ap_payment_writeoff:{company}:{settlement}` → GL keys. Payment posting takes supplier → payment, so no inversion. `ap_payable` is new; any later writer of `ap_posted_payable.open_*` (purchase returns/credits) must take it after the supplier key.
- Replay by `ap_payment_settlement` (company, `PaymentWriteOff`, document ID): same supplier/version/fingerprint → `Unchanged` with committed rows and current balances; otherwise 409 `SOURCE_CONFLICT`.
- Document checks: only non-deleted `Approved` (422 `SOURCE_NOT_POSTABLE`); stale claim 409 `SOURCE_MISMATCH`; base currency, 1–1000 lines numbered 1..n in ascending distinct payable ID, positive decimal(19,4), total = line sum, else 422 `INVALID_SOURCE`.
- Committed balances are read after the keys and re-checked with the 006a3 Draft rules (`CheckPayment`, `CheckLines`): payment absent 422 `PAYMENT_NOT_POSTED`; other supplier/currency or later date 422 `PAYMENT_MISMATCH`; total > unapplied 422 `PAYMENT_INSUFFICIENT`; every bad line in `LineErrors` with 422 `ALLOCATION_INVALID`. A loser of a concurrent race therefore fails 422, never over-allocates.
- Journal (BR-FI-046): source `FI/PaymentWriteOff`, Dr map `payable_account_code`, Cr map `unapplied_payment_account_code`, total; mapping version = map row version (ADR-251). Missing map 422 `MAPPING_MISSING`; bad account 422 `ACCOUNT_INVALID` with line (1 AP, 2 clearing); GL rejections pass through.
- Writes in one SaveChanges sequence after GL: `ap_payment_settlement.payment_id` and `ap_payment_allocation.payment_id` hold the **`ap_payment_source` row ID** (the existing FKs), not the document ID; unapplied −= total; each payable `open_base_amount` −= allocation; document → Posted. Any fault after GL rolls back the caller's transaction.
- **Foreign-currency payable open amount**: allocations are base currency. For a base-currency payable `open_amount` decreases by the same amount. For a foreign-currency payable `open_amount` keeps its open/open-base ratio (`round(open × newBase ÷ oldBase, 4, away from zero)`), is 0 exactly when `open_base_amount` reaches 0, and is at least 0.0001 while base remains, satisfying `ck_ap_posted_payable_amounts`. Exchange differences on settlement are out of phase-1 scope (FI-014).

## Consequences

- Real SQL tests FI-AP-PAY-WO-001～011 and unit FI-AP-PAY-WO-012 cover posting, replay, rejections, payment and line re-checks, foreign payable ratio, accounts/period, GL fault rollback of every row, lock modes, held-key timeouts and two-connection races.
- The SYS approval caller, HTTP and UI belong to 006b/006c; 006a4d delivers the map API.
