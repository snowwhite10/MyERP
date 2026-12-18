# ADR-255 — Purchase payment submit/withdraw and SYS final approval posting (WU-FI-006b1)

Date: 2026-12-10. Status: Accepted (WU-FI-006b1).

## Context

WU-FI-006b ("payment and write-off authorised CRUD, SYS final approval in the same transaction, Swagger and real SQL/HTTP
acceptance") covers two documents, two SYS document types and two posting services (ADR-252, ADR-253). That is more than
one 90-minute round. The payment Draft API (006a2) and the posting service (006a4b) are done. No caller moves a payment
from Draft to Approved yet.

## Decision

- **Split 006b** into 006b1 (purchase payment submit/withdraw + SYS `AP.PAYMENT` result handler, real HTTP/SQL),
  006b2 (write-off submit/withdraw + SYS `AP.SETTLEMENT` result handler calling `IPurchasePaymentWriteOffPostingService`),
  and 006b3 (payment/write-off list endpoints, OpenAPI completeness, end-to-end payment → write-off → AP balance HTTP check).
- **Same shape as other payments (ADR-212, WU-FI-008b2).** `PurchasePaymentSubmissionService` locks the row (UPDLOCK)
  and checks 404 → 409 (version) → 422 (status) in that order. On submit it re-runs the Draft MD checks (Approved supplier,
  active base-currency fund account) and rejects a changed base currency (422 `FI.PURCHASE_PAYMENT.BASE_CURRENCY_CHANGED`),
  all before calling SYS. A zero-step workflow approves and posts in the submit transaction.
  `PurchasePaymentApprovalPosting` saves Approved (that version is the posting source version). It then calls
  `IPurchasePaymentPostingService` with the saved supplier and `PurchasePaymentFingerprint`. Any rejection throws the
  stable `FI.PURCHASE_PAYMENT_POSTING.*` code, so SYS's approval (or the submit) rolls back completely. Rejected returns
  the payment for editing or resubmission. A new permission, `AP.PAYMENT.SUBMIT`, covers both submit and withdraw.
  Seed FINANCE gets it; MANAGER and VIEWER do not.
- **Status is serialized by name.** `PurchasePaymentDocumentStatus` gets `JsonStringEnumConverter`, so responses say
  `"Draft"`/`"Pending"`/`"Posted"` like other payments, before the 006c screen depends on it. Two 006a2 HTTP assertions
  that read the number 0 now read `"Draft"`. This changes the contract and keeps the checks just as strict. The
  write-off status enum is changed in 006b2, together with its workflow.

## Consequences

- Purchase payments can now reach Posted through SYS. The payment source, GL journal and cash book credit are written
  in the approval transaction.
- Open AP is unchanged until a write-off is approved (006b2).

## Addendum — WU-FI-006b2 (2026-12-10)

The write-off workflow uses the same shape: `PurchasePaymentSettlementSubmissionService` (`AP.SETTLEMENT.SUBMIT`, UPDLOCK, 404 → 409 → 422),
`PurchasePaymentSettlementApprovalPosting` and the SYS `AP.SETTLEMENT` result handler. Submit re-runs the Draft
payment and line checks (unlocked) on the saved lines so a write-off whose balances were already used fails with
`lineErrors` before a SYS round exists; the locked re-check inside the posting service remains the authority at final
approval. Write-off status is serialized by name (BR-FI-172).
