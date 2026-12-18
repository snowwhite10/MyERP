# ADR-258: FI other collection atomic GL posting with cash-book debit (WU-FI-007a4, WU-FI-010a2o2)

Date: 2026-12-10T06:10:19+08:00

Status: Accepted

## Context

BR-FI-052/053/054/055 require FI to post a saved other collection (non-invoice earned income) inside the SYS
final-approval transaction: re-read the saved Draft/Pending document, check MD income category and fund account, use
FI's versioned category→income account map (`gl_other_collection_account_map`, REQ_DS43.243), lock
company/bank/reference, collection source and GL keys in a fixed order, debit bank and credit income, and write the
permanent source `ar_other_collection_source` (REQ_DS43.242). The posting must create no AR receivable, allocation,
unapplied collection or credit-exposure change. WU-FI-010a2o2 (cash side of the same transaction) was scheduled
directly after 007a4; ADR-211 (other payment) already established the full pattern including the
`fi_cash_book_line` write added by 010a2o1.

## Decision

1. Mirror ADR-211 with the opposite sides: `IOtherCollectionPostingService.PostInCurrentTransactionAsync(command)`
   (FI internal; 007b's SYS approval handler is the production caller). Order: shape 400 → company 404 → unlocked
   read (names the bank key only) → applock `ar_other_collection_bank:{company}:{bank}:{REFERENCE}` → applock
   `ar_other_collection:{company}:{collection}` → replay by the permanent source row (same version+fingerprint →
   Unchanged, otherwise 409 SOURCE_CONFLICT) → UPDLOCK re-read → state 422 (Draft/Pending/Approved post;
   Rejected/deleted/Posted-without-source do not) → claim 409 SOURCE_MISMATCH → content 422 → posted-reference 409 →
   MD category (active **Income**) / fund (active, base currency, ledger) 422 → map 422 → accounts 422 →
   `IGlJoinedPostingService` (period lock and Open-period checks stay GL's) → one SaveChanges for source row, cash-book
   line and Draft → Posted. Rejected keeps the caller's transaction open; Fault rolls it back.
2. Journal line 1 = Dr fund account ledger, line 2 = Cr mapped income (same base amount). The mapped account must be
   active, postable and MD type **Revenue** only; AR control (asset) and unapplied-collection clearing (liability) are
   therefore rejected with 422 `FI.OTHER_COLLECTION_POSTING.ACCOUNT_INVALID` line 2.
3. `OtherCollectionFingerprint` v1 (`FI-OTHER-COLLECTION-v1:` + SHA-256 hex) covers company, ID, income category,
   date, currency, amount (4 dp), bank and reference; payer, remark, number, status and audit fields are excluded.
4. `OtherCollectionPostingScope` + `OtherCollectionMappingVersionSource` (`FI/OtherCollection`) give GL the per-category
   map version, exactly like ADR-211 item 2.
5. The bank-reference lock is direction-scoped (`ar_other_collection_bank`), distinct from other payment withdrawals
   (`ap_other_payment_bank`) and from sales collection receipts (`ar_collection_bank`), matching the 007a2 schema where
   each source table reserves references only within its own direction/document family.
6. WU-FI-010a2o2 is delivered in the same change: the debit cash line (`fi_cash_book_line`, fund account, GL account
   and line IDs, source key, business date, posted time) is written in the same SaveChanges, so the source, journal and
   cash identity commit or roll back together. Splitting it into a later round would have required re-opening the
   service for ~15 lines and a second set of identical tests.

## Consequences

- 007b only has to wire SYS submission/approval, permissions, number rule seed and HTTP; the posting contract is fixed.
- Same-reference sales collection and other collection on one bank are not mutually blocked; reconciliation (P2) must
  treat them as separate documents. A cross-family reference rule would need a new requirement.
- Unknown-timeout resolution is the caller's fresh committed source read (BR-FI-054), done in 007b.
