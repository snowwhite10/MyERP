# ADR-259: FI other collection permissions, number rule, usage guards and SYS approval posting (WU-FI-007b1)

Date: 2026-12-10T09:44:06+08:00

Status: Accepted

## Context

WU-FI-007b (other collection authorised draft / approval API) inherits from 007a3 the permission registration, the
`AR.OTHER_COLLECTION` SYS number rule seed and the MD delete guards for income categories and fund accounts, and from
007a4 the SYS final-approval caller of `IOtherCollectionPostingService` (ADR-258). The whole unit (service layer +
HTTP controller + query service + income account map maintenance API + Swagger + real HTTP tests) exceeds the 90-minute
single-round limit; the other payment equivalent was split into 008b1 / 008b2 / 008b3a / 008b3b (ADR-212).

## Decision

1. Split 007b into **007b1** (this ADR: permissions, number rule, usage guards, submission/withdraw service, SYS
   handler and same-transaction approval posting) and **007b2** (HTTP `OtherCollectionsController`
   `/api/v1/ar/other-collections` list/detail/create/edit/delete/submit/withdraw, `OtherCollectionQueryService`,
   income account map maintenance API `/api/v1/gl/other-collection-account-map` with its own
   `GL.OTHER_COLLECTION_MAP.VIEW/EDIT`, Swagger, real HTTP). 007b2 may split again into b2a/b2b like 008b3.
2. Permissions `AR.OTHER_COLLECTION.VIEW/CREATE/EDIT/DELETE/SUBMIT`: FINANCE all; MANAGER and VIEWER VIEW only. The
   final approve/reject decision is the SYS `SYS.APPROVAL.PROCESS` action on the `AR.OTHER_COLLECTION` round (same as
   ADR-212 for other payment), so no separate FI `APPROVE` code is registered; BR-FI-057's "APPROVE" is satisfied by
   the SYS action scope.
3. Number rule `AR.OTHER_COLLECTION` = `OC` + yyyyMM + 4 digits, monthly reset, seeded through the SYS seed contract.
4. `FinanceIncomeExpenseCategoryUsage` and `FinanceFundAccountUsage` additionally report live (not soft-deleted)
   other collection documents, permanent `ar_other_collection_source` rows and (category only)
   `gl_other_collection_account_map` rows, by stable MD ID within the current company.
5. `OtherCollectionSubmissionService` mirrors `OtherPaymentSubmissionService`: SUBMIT permission → transaction →
   UPDLOCK → 404 → 409 version → 422 status; submit re-runs the Draft MD checks and rejects a changed base currency
   (422 `FI.OTHER_COLLECTION.BASE_CURRENCY_CHANGED`); a zero-step workflow approves and posts in the same transaction.
   Withdraw cancels the SYS round and returns to Draft.
6. `OtherCollectionApprovalPosting` saves Approved (that saved version is the posting source version), calls
   `IOtherCollectionPostingService` with `OtherCollectionFingerprint`, and maps any Rejected/Fault outcome to the ERP
   exception carrying the stable `FI.OTHER_COLLECTION_POSTING.*` code, so SYS's approval transaction rolls back.
   `OtherCollectionApprovalResultHandler` (`AR.OTHER_COLLECTION`) acts only on a Pending document; Rejected → Rejected.

## Consequences

- 007b2 only adds HTTP, list/query, map maintenance and Swagger; workflow semantics are fixed and tested in-process.
- The UI (007c) depends on 007b2.
