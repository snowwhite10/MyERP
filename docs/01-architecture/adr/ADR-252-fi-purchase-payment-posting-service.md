# ADR-252 — Purchase payment posting service: supplier → payment → bank-reference locks, Approved only, document marked Posted (WU-FI-006a4b)

Date: 2026-12-09. Status: Accepted (WU-FI-006a4b).

## Context

ADR-251 split WU-FI-006a4. Slice 006a4b posts one saved purchase payment (`ap_purchase_payment_doc`) to GL and the permanent FI payment source `ap_payment_source` inside the caller's SQL transaction, mirroring the collection receipt service (ADR-121) and the other payment service (ADR-211). Open questions: which lock protects the supplier side (AP has no credit lock like `ar_credit`), which document states may post, who marks the document Posted, and whether the cash book leg is written now.

## Decision

- `IPurchasePaymentPostingService.PostInCurrentTransactionAsync(PurchasePaymentPostingCommand)` (FI Application, internal implementation `PurchasePaymentPostingService`). The command carries company, payment ID, supplier, version and `PurchasePaymentFingerprint` (`FI-PURCHASE-PAYMENT-v1:` + SHA-256 of company, ID, supplier, date, currency, amount, fund account and bank reference; status, number, remark and custom fields excluded).
- Lock order (all `sp_getapplock` Exclusive, transaction owner, 15 s default): `ap_supplier:{company}:{supplier}` → `ap_payment:{company}:{payment}` → replay check → `UPDLOCK, HOLDLOCK` document re-read → `ap_payment_bank:{company}:{bank}:{UPPER(reference)}` → GL period/source keys. The supplier key is new and will be taken first by 006a4c write-offs as well (supplier → payment → payables ascending), so payment posting and write-off of the same supplier serialize without lock inversion. Bank key comes after the read because the reference is only known then; it is distinct from `ap_other_payment_bank` and `ar_collection_bank`.
- Replay is decided by `ap_payment_source` (unique company/type/source ID) under the locks: same supplier, version and fingerprint → `Unchanged` (200, `changed=false`, committed receipt, nothing written); otherwise 409 `SOURCE_CONFLICT`.
- Only a non-deleted `Approved` document may post (422 `SOURCE_NOT_POSTABLE` otherwise). Stale supplier/version/fingerprint → 409 `SOURCE_MISMATCH`; foreign currency (≠ base) or unusable content → 422 `INVALID_SOURCE`. 006b's SYS final approval will set Approved and call the service in the same transaction.
- Journal (BR-FI-166): Dr map `unapplied_payment_account_code`, Cr MD fund account ledger, same base amount, mapping version = map row version. Fund ledger equal to the clearing account → 422 `ACCOUNT_INVALID` line 2. No map → 422 `MAPPING_MISSING`; inactive/currency-mismatched/no-ledger fund account → 422 `FUND_ACCOUNT_INVALID`; GL rejections pass through.
- On GL `Posted` the service verifies line 2 is the bank credit, writes `ap_payment_source` with `unapplied_amount = amount` and marks the document `Posted` in the same SaveChanges (like ADR-211), so a Posted document always has its source row. Any fault after GL rolls back the caller's transaction.
- No `fi_cash_book_line` is written in this slice: WU-FI-010a2p adds the cash leg on the same transaction (its backlog dependency). No AP payable, settlement or allocation changes (006a4c).

## Consequences

- Real SQL tests FI-AP-PAY-POST-001～008 cover posting, replay, rejections, caller transaction, lock modes, held-key timeouts and a two-connection race (one source row).
- 010a2p must extend `WriteAsync` with the cash book row and update FI-AP-PAY-POST-001's "no cash line" assertion. (Done 2026-12-10, FI-CASH-026.)
- The approval/HTTP caller and front end belong to 006b/006c.
