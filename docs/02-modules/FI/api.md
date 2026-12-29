# FI API and public contract (credit limits implemented; rest planned)

WU-BI-003a3b adds the internal FI Contracts API `IFinanceRevenueSource.CaptureAsync(from, through)` and `ReadAsync(manifestId, from, through)`; there is no HTTP route. Both require current-company `AR.REVENUE.VIEW`. Capture fixes the complete Posted SD Invoice/Return GL and FI AR source set under one SQL Snapshot, saves the FI manifest, and returns exact base-currency net revenue with source count and cutoff time. Read validates current authority, actor/scope/interval/expiry and JSON SHA-256 before returning the same saved result. Invalid interval is 400; missing permission is 403; expired or incomplete evidence is 409. BI must add its own VIEW gate before calling this contract.

WU-BI-003a3c adds the internal FI Contracts API `IFinanceOpenArSource.CaptureAsync(asOf)` and `ReadAsync(manifestId, asOf)`; no HTTP route exists yet. `AR.OPEN_REPORT.VIEW` and effective company scope are required on both calls (ADR-245). Capture takes one SQL Snapshot of FI Posted sales invoice receivables, Posted sales credits and Posted collection write-offs, checks GL/source identity and allocation totals, then stores the exact set with SHA-256. Read rechecks actor, role/scope, company, date, expiry, digest, row counts and exact arithmetic. The result is company base-currency gross open AR with principal and applied allocation counts. An empty complete set is zero; invalid date is 400, denied permission/scope 403, expired or changed manifest 409, incomplete source 422. The prior KPI balance requires an independent capture at `from - 1 day`. BI must add its own VIEW gate and product route in WU-BI-003b.

WU-FI-003a2b (2026-11-14T10:52:44+08:00, ADR-117) adds the internal FI Contracts API `IPurchaseInvoicePostingService.PostInCurrentTransactionAsync(PurchaseInvoicePostingCommand)` for PUR posting (no HTTP route). It also adds the FI-owned PUR read port `IFinancePurchaseInvoiceSource`, which PUR implements in WU-PUR-008a; until then, calls return 500 `FI.PURCHASE_POSTING.SOURCE_CONTRACT_UNAVAILABLE`. The command carries company, invoice, supplier, source version and fingerprint. The snapshot carries state (only `Matched` posts), date, currencies, rate, header and per-line original/base net, tax and gross. Results: Posted (pending the caller's commit; the receipt carries company, invoice, supplier, version, fingerprint, currency/gross, base currency/base gross, purchase source ID, payable ID and journal ID for PUR to compare), Unchanged (identical replay, PUR not read), Rejected (transaction still open; `InvalidLine` = journal line with an unusable account, `InvalidSourceLine` = PUR line whose amounts do not reconcile) and Fault (the caller's transaction is rolled back). Errors `FI.PURCHASE_POSTING.*`: INVALID_INPUT 400, SOURCE_NOT_FOUND 404, SOURCE_NOT_POSTABLE 422, SOURCE_MISMATCH 409, SOURCE_CONFLICT 409, INVALID_AMOUNTS 422, MAPPING_MISSING 422, ACCOUNT_INVALID 422, LOCK_TIMEOUT 409, SOURCE_CONTRACT_UNAVAILABLE 500, INCONSISTENT_STATE 500, WRITE_FAILED 500. GL rejections such as `FI.GL_POSTING.PERIOD_MISSING` are passed through unchanged.

WU-FI-002a2b (2026-11-14T00:21:28+08:00, ADR-108) adds the internal FI Contracts API `ISalesInvoicePostingService.PostInCurrentTransactionAsync(SalesInvoicePostingCommand)` for SD issuing (no HTTP route) and the FI-owned SD read port `IFinanceSalesInvoiceSource` that SD implements. Results: Posted (pending caller commit, receipt for SD to compare), Unchanged (identical replay), Rejected (transaction open), Fault (already rolled back). New codes: 400 `FI.SALES_POSTING.INVALID_INPUT`, 404 `SOURCE_NOT_FOUND`, 409 `SOURCE_MISMATCH` / `SOURCE_CONFLICT` / `FI.CREDIT.LOCK_TIMEOUT`, 422 `SOURCE_NOT_POSTABLE` / `INVALID_AMOUNTS` / `MAPPING_MISSING` / `ACCOUNT_INVALID` (with line), 500 `SOURCE_CONTRACT_UNAVAILABLE` / `INCONSISTENT_STATE` / `WRITE_FAILED`; GL codes pass through.

WU-FI-002c1: `GET /api/v1/ar/sales-sources` lists committed FI-owned Invoice/Return sources for the current company with `AR.SALES_SOURCE.VIEW`, deterministic pagination, `customerId`, `sourceType`, `from`, `to`, and `businessDate`/`id` sort. `GET /{id}` reads one saved source, invoice open base amount, and related credit allocations; `GET /by-key/{sourceType}/{sourceId}` resolves the permanent SD source key after a timeout. Other-company or absent IDs return 404 `FI.SALES_SOURCE.NOT_FOUND`; invalid query is 400, missing permission 403. There are no public writes. The source lacks branch/owner dimensions, so a valid SYS scope reads the company's history, as with GL journals. WU-FI-002c2 adds the read-only screen and exact decimal text client; API contract is unchanged.

WU-FI-002a3a (2026-11-14T05:11:46+08:00, ADR-113) adds the internal FI Contracts API `ISalesCreditPostingService.PostInCurrentTransactionAsync(SalesCreditPostingCommand)` for posting SD billed returns. The service implementation comes in 002a3b, and there is no HTTP route. The unit also adds the FI-owned SD read port `IFinanceSalesReturnSource`. Each return line carries the original invoice ID and line ID, the quantity, the six amounts and the SD-saved invoice line cap. Results have the same Posted / Unchanged / Rejected / Fault semantics as invoices. The receipt lists each allocation: invoice, line, receivable, quantity and gross. New 422 codes, each with the 1-based return line: `FI.SALES_POSTING.DUPLICATE_LINE`, `ORIGINAL_NOT_POSTED`, `ORIGINAL_MISMATCH`, `CREDIT_EXCEEDS_LINE`, `CREDIT_EXCEEDS_INVOICE` and `CREDIT_EXCEEDS_OPEN`.

WU-FI-002a3b (2026-11-14T05:25:20+08:00, ADR-113) registers the internal implementation of `ISalesCreditPostingService` (still no HTTP route). Processing order: credit key lock → replay on `ar_sales_source` (Return) → SD return read → FI original invoice sources and receivables → committed prior allocations → cumulative and open checks → GL `SD/Return` joined posting (the mapping version is the same `gl_sales_invoice_account_map` row) → credit source, one `ar_credit_allocation` per line, `open_base_amount` reduction. A source saved without its receivable or allocations returns 500 `INCONSISTENT_STATE`; a write failure returns Fault 500 `WRITE_FAILED` after rolling back the caller's transaction.

WU-FI-002a2a (2026-11-14T00:04:28+08:00, ADR-107) adds the internal FI Application contract `IGlJoinedPostingService.PostInCurrentTransactionAsync(GlPostingRequest)`, with no HTTP route. It posts inside the caller's open SQL transaction and never commits. Posted means pending the caller's commit. Rejected and Unchanged keep the transaction open. A Fault has already rolled the transaction back. New error 503 `FI.GL_POSTING.TRANSACTION_ABORTED` (lock contention or a lost transaction; nothing committed, retry the whole operation).

WU-FI-004a3o (2026-11-05T21:21:10+08:00) adds an internal `SnapshotConflict` outcome to posting-time draft recheck when repeated account references disagree across lines. It adds no route or public contract; GL posting remains WU-FI-004a3.

WU-FI-004a3f (2026-11-05T16:45:51+08:00) adds an FI Application-only whole-journal draft rule. It accepts previously checked scalar account snapshots and base-currency legs, then returns complete ordered lines or zero lines. It exposes no HTTP route or cross-module posting contract; `IGlPostingService` and source adapters remain WU-FI-004a3.

WU-FI-004a3g (2026-11-05T16:52:27+08:00) adds `SnapshotConflict` to the internal draft result when a repeated account ID or code has incompatible snapshots. It adds no HTTP route; mapping and MD authority remain transaction checks in WU-FI-004a3.

WU-FI-001a checkpoint: `MyERP.Modules.Finance.Contracts` now defines `ICustomerCreditService` with explicit `DbTransaction` arguments for lock acquisition and snapshot reads. `CreditSnapshot` distinguishes available zero from unavailable reasons and validates nonnegative `decimal(19,4)` values, identity and base-currency code. No implementation is registered, and no SQL table or HTTP route exists yet. Callers must not interpret this type alone as a working FI provider.

WU-FI-001b1 (2026-11-04): FI Application `CreditLimitCommandService` implements the write side behind the routes below, without HTTP yet: `CreateAsync(input)`, `UpdateAsync(id, version, input)` and `DeactivateAsync(id, version)`, with `CreditLimitInput(customerId, effectiveFrom, effectiveTo, amount)` and `CreditLimitDetail` (id, customer, server base currency, dates, amount, status, version, audit stamps). Errors: 400 `COMMON.REQUEST.VALIDATION_FAILED` per field (`customerId`, `effectiveFrom`, `effectiveTo`, `amount`; customer cannot change on edit), 403 `COMMON.PERMISSION.DENIED`, 404 `FI.CREDIT.LIMIT_NOT_FOUND` (also other company), 409 `COMMON.CONCURRENCY.CONFLICT` stale version, 409 `FI.CREDIT.LIMIT_OVERLAP`, 409 `FI.CREDIT.LOCK_TIMEOUT`, 422 `FI.CREDIT.LIMIT_NOT_ACTIVE`, `FI.CREDIT.BASE_CURRENCY_MISSING`, `FI.CREDIT.CURRENCY_MISMATCH` and MD customer errors (ADR-074). WU-FI-001b2 adds the controller, permission catalog, list/detail query and Swagger.

WU-FI-001b2 (2026-11-04): **implemented** by `CreditLimitsController` (Swagger tag "FI - Credit limits"); `AR.CREDIT.*` is in the SYS permission catalog through `FinancePermissions` (seed FINANCE all four, MANAGER/VIEWER VIEW only; ADR-075). Details:

WU-FI-001d (2026-11-04, ADR-077): all five credit-limit responses now add nullable `customerCode` and `customerName`. FI obtains them from MD `ICustomerLabels`: one read-only batch per list page, one lookup for detail or command result before commit. Inactive and soft-deleted customers remain labelled; foreign-company or unknown IDs return null. A label lookup failure rolls back the command, so no post-commit 500 can mislead the user. No new route or permission is introduced.

- `GET /api/v1/ar/credit-limits` → `PagedResult<CreditLimitSummary>` (`id, customerId, baseCurrency, effectiveFrom, effectiveTo, amount, status, version`). Query: `page`, `pageSize` (1–200), `customerId` (> 0), `status` (`Active`/`Deactivated`), `from`/`to` (periods sharing an inclusive date with the window, either bound open), `sort` = one of `effectiveFrom` (default `-effectiveFrom`), `effectiveTo`, `customerId`, `amount`, id tie-break. `keyword` is rejected 400 (no searchable text). Deactivated history is listed.
- `GET /api/v1/ar/credit-limits/{id}` → `CreditLimitDetail`; another company's id is 404 `FI.CREDIT.LIMIT_NOT_FOUND`.
- `POST /api/v1/ar/credit-limits` body `{customerId, effectiveFrom, effectiveTo, amount}` → 201 `CreditLimitDetail` with `Location`. Company, `baseCurrency` and `status` in the body are ignored; base currency comes from MD.
- `PUT /api/v1/ar/credit-limits/{id}` body `{version, customerId, effectiveFrom, effectiveTo, amount}` → 200 `CreditLimitDetail`.
- `POST /api/v1/ar/credit-limits/{id}/deactivate` body `{version}` → 200 `CreditLimitDetail` with `status: "Deactivated"`.
- Anonymous 401; each action checks its own permission (403, no change); 400/404/409/422 as in 001b1 above; MD customer of another company is 404 `MD.CUSTOMER.NOT_FOUND`. Every problem body carries `errorCode` and `traceId`; unexpected 500 uses the shared ProblemDetails handler with traceId.

| Method | Route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ar/credit-limits` | `AR.CREDIT.VIEW` | Current-company paged list with customer/status/date filters (company-wide, ADR-075). |
| GET | `/api/v1/ar/credit-limits/{id}` | `AR.CREDIT.VIEW` | One limit including audit stamps; hidden ids are 404. |
| POST | `/api/v1/ar/credit-limits` | `AR.CREDIT.CREATE` | Create an approved limit interval under the credit key lock. |
| PUT | `/api/v1/ar/credit-limits/{id}` | `AR.CREDIT.EDIT` | Replace an active interval by version; preserve audit/history. |
| POST | `/api/v1/ar/credit-limits/{id}/deactivate` | `AR.CREDIT.DEACTIVATE` | Deactivate by version without reusing identity. |

Public FI Contracts proposal: `AcquireCreditLockAsync(companyId, customerId, transaction)` and `GetSnapshotAsync(companyId, customerId, evaluationDate, transaction)`; the exact C# signature may vary, but both operations must use the caller's transaction. Snapshot fields: identity, base currency, limit, posted open AR, evaluation date, timestamp/version, availability code. No cross-module entity navigation or FI document detail is exposed. A read-only snapshot outside a transaction is advisory. All writes reject stale version or overlapping dates with 409, invalid inputs with 400, inaccessible IDs with 404, missing authority with 403, unavailable reference with named 422 and unexpected errors with traceId. FI is authoritative for these results; SD maps contract failures to its own `SAL.CREDIT.*` errors.

## WU-FI-002d planned internal source contract and read API

No endpoint or C# interface is implemented by this design unit. `IFinancialSalesSource` is an FI Contracts proposal with `PostSalesInvoiceAsync(savedInvoiceId, sourceVersion, fingerprint, transaction)`, `PostSalesReturnCreditAsync(savedReturnId, sourceVersion, fingerprint, transaction)` and `FindCommittedSourceAsync(companyId, sourceType, sourceId)`. Commands require the caller's existing SQL transaction and FI credit lock. FI fetches the saved SD snapshot through an SD Contracts read interface, verifies it, and returns `{sourceType, sourceId, postingId, journalId, companyId, customerId, currency, originalGross, baseGross, changed}`. Credit result also returns original invoice posting IDs and allocated amounts. An identical committed replay has `changed=false`; it cannot emit a new-save success message. Signatures may be refined in implementation, but source identity, transaction participation and result comparison are mandatory.

| Method | Read route (WU-FI-002c1) | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ar/sales-sources` | `AR.SALES_SOURCE.VIEW` | Paged, company/SYS-scope list of committed invoice and credit sources; filter by customer, source type, date and number. |
| GET | `/api/v1/ar/sales-sources/{id}` | `AR.SALES_SOURCE.VIEW` | Immutable source, journal reference, original/open amounts and linked credit allocations; hidden IDs return 404. List and detail sources carry display-only `sourceDocumentNo` (SD invoice or return number), `customerCode` and `customerName` (Master Data label); allocations carry `originalDocumentNo` and `creditDocumentNo`. Each is null when unavailable. |
| GET | `/api/v1/ar/sales-sources/by-key/{sourceType}/{sourceId}` | `AR.SALES_SOURCE.VIEW` | Permanent source-key lookup after timeout; absent key returns 404. |

FI does not expose a public posting HTTP route: only SD's authorized ISSUE or final return decision calls the internal transaction contract. WU-FI-002c1 implements the read routes with Swagger and real SQL/HTTP tests. Read validation returns 400, inaccessible or absent ID 404, and missing permission 403. Posting errors remain on the internal transaction contract. A timeout can resolve a committed result by the stable key before retry.

## WU-FI-003d planned purchase source contract and read API

No endpoint or C# interface is implemented here. Proposed FI Contracts operation: `PostPurchasePayableAsync(savedPurchaseInvoiceId, sourceVersion, fingerprint, transaction)` plus `FindCommittedPurchaseSourceAsync(companyId, purchaseInvoiceId)`. The implementation may refine signatures, but the caller's existing SQL transaction, saved PUR verification, stable source identity and returned result comparison are mandatory. FI returns `{sourceId, sourceVersion, companyId, supplierId, currency, originalGross, baseGross, payableId, journalId, changed}`. The PUR caller must hold order/receipt/invoice locks before invocation; FI never reads `pur_` or writes `inv_` tables.

| Method | Read route (WU-FI-003c1) | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ap/purchase-sources` | `AP.PURCHASE_SOURCE.VIEW` | Stable paged company list; `supplierId`, `sourceId` (PUR invoice ID), inclusive `from`/`to` business date, `openOnly`; one sort `businessDate` (default descending) or `id`; keyword 400. Rows carry payable ID and open amounts (null when the payable row is missing), plus display-only `sourceDocumentNo` from PUR's company-scoped supplier invoice number port and `supplierCode`/`supplierName` from Master Data (each null when unavailable); the detail source carries the same fields. |
| GET | `/api/v1/ap/purchase-sources/{id}` | `AP.PURCHASE_SOURCE.VIEW` | Immutable source, saved amount components, rate, journal ID and payable original/open; absent or other-company 404 `FI.PURCHASE_SOURCE.NOT_FOUND`; source without payable 500 `FI.PURCHASE_SOURCE.INCONSISTENT_STATE`. |
| GET | `/api/v1/ap/purchase-sources/by-key/{sourceType}/{sourceId}` | `AP.PURCHASE_SOURCE.VIEW` | Permanent key lookup (`PurchaseInvoice`, PUR invoice ID) after timeout; uncommitted key 404, invalid type or ID 400. |

There is no public FI posting HTTP route. Only the authorized PUR POST action calls this internal contract. WU-FI-003c1 (ADR-239) implements the three read routes with Swagger and real SQL/HTTP tests (FI-PUR-READ-001～009); scope is company-wide for any granted SYS data scope because source and payable have no branch/owner dimension. A source read after timeout distinguishes committed, absent and still in-flight outcomes; only committed identical data can be displayed as Posted. Invalid format 400, absent/hidden 404, missing authority 403, version/fingerprint conflict 409, unavailable mapping or source 422, unexpected 500 with traceId.

## WU-FI-004d planned GL posting contract and read API

No C# interface or endpoint exists from this design unit. Proposed FI Contracts operation `IGlPostingService.PostAsync(savedSourceKey, sourceVersion, fingerprint, transaction)` accepts only an authenticated FI source adapter, joins the caller's existing transaction, verifies the owning module's saved source and FI-owned account mapping, then returns `{companyId, sourceKey, journalId, periodId, baseCurrency, debitTotal, creditTotal, changed}`. Source adapters for AR/AP do not pass arbitrary client journal lines. `FindCommittedAsync(companyId, sourceKey)` reads a committed result after an unknown timeout; absent or in-flight is not success. The implementation may refine signatures while retaining these invariants.

WU-FI-004a3e: the existing MD `IChartOfAccounts` read result now includes `Id`, `CompanyId` and `Version`. FI account preflight consumes this public result and an FI-owned current mapping version; no HTTP route or posting interface is exposed by this pure rule. `IGlPostingService` must resolve the MD result and mapping inside its caller transaction before saving.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/gl/journals` | `GL.JOURNAL.VIEW` | Stable paged company/SYS-scope list filtered by source, period, date and account. Each row also carries display-only `sourceDocumentNo`: the source document number answered by the owning module (FI documents from FI; SD invoices/returns and PUR invoices through their document number ports), null for sources without a number (fund account openings, seeded manual journals) or when unavailable. |
| GET | `/api/v1/gl/journals/{id}` | `GL.JOURNAL.VIEW` | Immutable header (with the same display-only `sourceDocumentNo`), balanced entries, saved account labels and source; inaccessible IDs return 404. |
| GET | `/api/v1/gl/periods` | `GL.PERIOD.VIEW` | Company-scoped period list and state. |

WU-FI-004b1 (2026-11-12T21:07:28+08:00) implements four read routes: `GET /api/v1/gl/periods`, `GET /api/v1/gl/periods/{id}`, `GET /api/v1/gl/journals`, and `GET /api/v1/gl/journals/{id}`. All require a bearer token and their respective `GL.PERIOD.VIEW` or `GL.JOURNAL.VIEW` permission. Period list supports page/pageSize (1–200), start/end sort, status and inclusive date overlap; journal list supports page/pageSize, businessDate/id sort, period, inclusive business dates, saved source module/type/id and saved account code. Responses use `PagedResult` or one detail. Journal detail includes immutable source and ordered line snapshots. Invalid filters return 400, missing permission 403, foreign or missing ID 404; unexpected failure uses common ProblemDetails with traceId. These routes have OpenAPI response descriptions. There is no public journal write route; period write HTTP belongs to WU-FI-004b2.
| POST | `/api/v1/gl/periods` | `GL.PERIOD.CREATE` | Create nonoverlapping Open period under company lock. |
| PUT | `/api/v1/gl/periods/{id}` | `GL.PERIOD.EDIT` | Versioned date edit only; a status field is 400. Posted dates cannot be excluded. |
| POST | `/api/v1/gl/periods/{id}/close` | `GL.PERIOD.CLOSE` | Versioned close; unchanged state returns `changed=false`. |
| POST | `/api/v1/gl/periods/{id}/reopen` | `GL.PERIOD.REOPEN` | Versioned reopen; unchanged state returns `changed=false`. |
| DELETE | `/api/v1/gl/periods/{id}?version=n` | `GL.PERIOD.DELETE` | Delete only if no Posted journal references the period. |

WU-FI-004b2 exposes the five period writes above with distinct permissions. Creation is always Open and returns 201 plus Location; edit/close/reopen return `{period, changed}` so an unchanged request does not claim a save. The company, current state for date edits and audit fields come from the server under the company SQL lock. 400 covers invalid dates/id/version or a client status field; 404 hides foreign or missing IDs; 409 covers stale version or inclusive overlap; 422 covers removal of Posted history. The common handler adds traceId to unexpected 500. There is no public journal POST, PUT or DELETE. Browser UI and its translated feedback remain WU-FI-004c.

## WU-FI-005d planned sales collection and settlement API

These routes and FI Contracts signatures are proposed, not implemented. `ApproveSalesCollectionAsync(savedReceiptId, version, fingerprint, transaction)` and `ApproveCollectionSettlementAsync(savedSettlementId, version, fingerprint, transaction)` join the SYS caller's existing transaction after the credit key lock and verify FI-saved records. `FindCommittedCollectionSourceAsync(companyId, type, id)` resolves timeout/replay in a fresh transaction. Results include company/customer, saved version/fingerprint, receipt/settlement/journal IDs, original/allocated/unapplied base amounts and `changed`. Read-only `GetOpenArSnapshotAsync` exposes the committed sum for the credit contract, without SD table access.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ar/sales-collections` | `AR.COLLECTION.VIEW` | Company/SYS-scope paged receipt list and filters. |
| GET | `/api/v1/ar/sales-collections/{id}` | `AR.COLLECTION.VIEW` | Receipt detail, immutable source and unapplied amount. |
| POST | `/api/v1/ar/sales-collections` | `AR.COLLECTION.CREATE` | Save Draft; no GL or AR exposure change. |
| PUT | `/api/v1/ar/sales-collections/{id}` | `AR.COLLECTION.EDIT` | Versioned Draft/Rejected edit. |
| POST | `/api/v1/ar/sales-collections/{id}/submit` | `AR.COLLECTION.SUBMIT` | Enter SYS workflow; final approval invokes FI contract. |
| POST | `/api/v1/ar/sales-collections/{id}/reject` | `AR.COLLECTION.APPROVE` | Authorized SYS rejection with reason. |
| DELETE | `/api/v1/ar/sales-collections/{id}` | `AR.COLLECTION.DELETE` | Soft delete unposted Draft/Rejected only. |
| GET | `/api/v1/ar/collection-settlements` | `AR.SETTLEMENT.VIEW` | Paged settlement list with receipt/invoice filters. |
| GET | `/api/v1/ar/collection-settlements/{id}` | `AR.SETTLEMENT.VIEW` | Ordered allocations and saved receipt/AR balances. |
| POST | `/api/v1/ar/collection-settlements` | `AR.SETTLEMENT.CREATE` | Save Draft one-receipt allocation. |
| PUT | `/api/v1/ar/collection-settlements/{id}` | `AR.SETTLEMENT.EDIT` | Versioned Draft/Rejected edit. |
| POST | `/api/v1/ar/collection-settlements/{id}/submit` | `AR.SETTLEMENT.SUBMIT` | SYS final approval atomically posts GL and reduces AR. |
| POST | `/api/v1/ar/collection-settlements/{id}/reject` | `AR.SETTLEMENT.APPROVE` | Authorized SYS rejection with reason. |
| DELETE | `/api/v1/ar/collection-settlements/{id}` | `AR.SETTLEMENT.DELETE` | Soft delete unposted Draft/Rejected only. |

Final approval is a SYS workflow callback guarded by the corresponding APPROVE authority, never an arbitrary posting body. WU-FI-005b settles exact route and workflow shape, Swagger, error codes and authorized SQL/HTTP tests; 005c handles the UI. No API exists in this design unit.

## WU-FI-006d planned purchase payment and AP settlement API

WU-FI-006a1 supplied the payment Draft persistence model. WU-FI-006a2 adds GET by ID and POST/PUT/DELETE Draft routes; their real HTTP acceptance is still pending. List, submit and settlement routes remain planned.

No route or C# interface is implemented here. Proposed FI Contracts operations `ApprovePurchasePaymentAsync(savedPaymentId, version, fingerprint, transaction)` and `ApprovePaymentSettlementAsync(savedSettlementId, version, fingerprint, transaction)` join the SYS caller's transaction, verify FI-saved documents and call `IGlPostingService`. `FindCommittedPaymentSourceAsync(companyId, type, id)` resolves an unknown timeout with a fresh transaction. The result gives source/payment/settlement/journal IDs, company/supplier, saved version/fingerprint, original/allocated/unapplied payment and open payable base amounts, and `changed`. `GetOpenApSnapshotAsync` exposes committed FI payables less committed allocations, without reading PUR tables.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ap/purchase-payments` | `AP.PAYMENT.VIEW` | Paged current-company list (deleted excluded). Filters `status`, `supplierId`, `bankAccountId`, `from`/`to` (inclusive), `unappliedOnly` (Posted with unapplied > 0), `keyword` (≤50; number or bank reference); sort one of `businessDate` (default desc), `documentNo`, `amount`. Rows carry supplier/fund labels, `unappliedAmount` and `journalId` (null until Posted). 400 lists every bad filter. BR-FI-173. (WU-FI-006b3) |
| GET | `/api/v1/ap/purchase-payments/{id}` | `AP.PAYMENT.VIEW` | Saved payment with `unappliedAmount` (committed amount not yet written off) and `journalId` (payment posting journal), both from `ap_payment_source` and null until Posted (WU-FI-006c4). |
| POST | `/api/v1/ap/purchase-payments` | `AP.PAYMENT.CREATE` | Save Draft; no GL or AP change. |
| PUT | `/api/v1/ap/purchase-payments/{id}` | `AP.PAYMENT.EDIT` | Versioned Draft/Rejected edit. |
| POST | `/api/v1/ap/purchase-payments/{id}/submit` | `AP.PAYMENT.SUBMIT` | Body `{version}`. Draft/Rejected → SYS `AP.PAYMENT`; returns `{id, documentNo, status, version, approval, posting}`: Pending with `posting=null`, or Posted with the posting receipt (journal, amount, unappliedAmount) on a zero-step workflow. 404/409/422 as BR-FI-171; posting rejections keep `FI.PURCHASE_PAYMENT_POSTING.*`. (WU-FI-006b1) |
| POST | `/api/v1/ap/purchase-payments/{id}/withdraw` | `AP.PAYMENT.SUBMIT` | Body `{version}`. Pending → SYS round Cancelled, payment Draft. Other status 422 `FI.PURCHASE_PAYMENT.INVALID_STATUS`. (WU-FI-006b1) |
| DELETE | `/api/v1/ap/purchase-payments/{id}` | `AP.PAYMENT.DELETE` | Soft delete unposted Draft/Rejected only. |
| GET | `/api/v1/ap/payment-settlements` | `AP.SETTLEMENT.VIEW` | Paged current-company list (deleted excluded). Filters `status`, `supplierId`, `paymentId`, `from`/`to`, `keyword` (≤50; write-off or payment number); sort one of `businessDate` (default desc), `documentNo`, `totalAmount`. Rows carry supplier labels, `paymentDocumentNo`, `totalAmount`, `lineCount` and `journalId` (null until Posted). BR-FI-173. (WU-FI-006b3) |
| GET | `/api/v1/ap/payment-settlements/{id}` | `AP.SETTLEMENT.VIEW` | Ordered allocations and saved balances. Each line: `lineNo`, `payableId`, `amount`, `payableOpenAmount` (current open base), `postingDate` (payable posting date), `purchaseInvoiceId` (PUR invoice ID from the FI purchase source) and display-only `sourceDocumentNo` (PUR supplier invoice number via `IFinancePurchaseInvoiceNumberSource`, null when unavailable). Create/replace responses carry the same lines. |
| POST | `/api/v1/ap/payment-settlements` | `AP.SETTLEMENT.CREATE` | Save Draft one-payment allocation. |
| PUT | `/api/v1/ap/payment-settlements/{id}` | `AP.SETTLEMENT.EDIT` | Versioned Draft/Rejected edit. |
| POST | `/api/v1/ap/payment-settlements/{id}/submit` | `AP.SETTLEMENT.SUBMIT` | Body `{version}`. Draft/Rejected → Draft checks re-run (422 with `lineErrors`) → SYS `AP.SETTLEMENT`; returns `{id, documentNo, status, version, approval, posting}`: Pending with `posting=null`, or Posted with the write-off receipt (journal, total, paymentUnappliedAmount, allocations with payableOpenBaseAmount) on a zero-step workflow. Posting rejections keep `FI.PAYMENT_WRITEOFF_POSTING.*`. BR-FI-172. (WU-FI-006b2) |
| POST | `/api/v1/ap/payment-settlements/{id}/withdraw` | `AP.SETTLEMENT.SUBMIT` | Body `{version}`. Pending → SYS round Cancelled, write-off Draft. Other status 422 `FI.PAYMENT_SETTLEMENT.INVALID_STATUS`. (WU-FI-006b2) |
| DELETE | `/api/v1/ap/payment-settlements/{id}` | `AP.SETTLEMENT.DELETE` | Soft delete unposted Draft/Rejected only. |

WU-FI-006a3 implements `GET/POST/PUT/DELETE /api/v1/ap/payment-settlements[/{id}]` with separate `AP.SETTLEMENT.VIEW/CREATE/EDIT/DELETE` permissions. The request accepts `paymentId` (FI payment document ID of a Posted payment), `businessDate`, `lines[{payableId, amount}]` (1–1000, distinct, positive, ≤4 decimals) and `remark`; PUT adds `version`, DELETE takes `?version=`. Supplier, currency, total, number, status and actor are server-derived; lines are saved in ascending payable ID order. Errors: 400 field errors (`lines[i].payableId`／`lines[i].amount`), 404 `FI.PAYMENT_SETTLEMENT.NOT_FOUND`, 409 stale version, 422 `FI.PAYMENT_SETTLEMENT.PAYMENT_NOT_POSTED`／`PAYMENT_MISMATCH`（other currency or payment dated after write-off）／`PAYMENT_INSUFFICIENT`／`INVALID_STATUS`, and 422 `FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID` with `lineErrors[{line, payableId, reason}]` where reason is `FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_NOT_FOUND`／`PAYABLE_MISMATCH`／`PAYABLE_AFTER_SETTLEMENT`／`EXCEEDS_OPEN`. Detail returns lines with current payable open amount, payment number and current unapplied amount. Submit/withdraw: WU-FI-006b2 (BR-FI-172); list: WU-FI-006b3 (BR-FI-173).

SYS final decision endpoints remain SYS-owned and require the relevant FI APPROVE permission through the final callback; rejection saves its reason without posting. There is no public arbitrary posting route. WU-FI-006b completes list and workflow route shape; 006c implements UI. The Draft request accepts supplierId, bankAccountId, bankReference, businessDate, amount and remark only. PUT adds version; DELETE accepts version query. Company, number, currency, status and actor are server-derived. Real HTTP and SQL verification of these new routes is required before marking 006a2 done.

## WU-FI-007d planned other collection API

WU-FI-007a1 adds only the Draft persistence model (no endpoint or contract). WU-FI-007a2 adds only the `ar_other_collection_source` and `gl_other_collection_account_map` persistence models; SQL 51073 guard errors must be translated by the 007a3/007a4 services (409 for reference collision or immutable source, 422 for mapping misuse).

No endpoint or C# interface is implemented here. Proposed FI Contracts operation `ApproveOtherCollectionAsync(savedCollectionId, version, fingerprint, transaction)` is callable only from SYS final approval in the caller's transaction. It re-reads the FI-owned saved document, validates MD category/bank and FI mapping, then calls `IGlPostingService`. `FindCommittedOtherCollectionAsync(companyId, collectionId)` resolves unknown timeout by permanent source key in a fresh transaction. Result includes document/source/journal IDs, company, saved category/bank/reference/date, base amount, version/fingerprint and `changed`; it contains no AR allocation or credit delta.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ar/other-collections` | `AR.OTHER_COLLECTION.VIEW` | Company/SYS-scope paged list by state, date, category and bank. |
| GET | `/api/v1/ar/other-collections/{id}` | `AR.OTHER_COLLECTION.VIEW` | Saved document, income mapping snapshot and committed journal; hidden ID is 404. |
| POST | `/api/v1/ar/other-collections` | `AR.OTHER_COLLECTION.CREATE` | Save Draft, without GL or AR effect. |
| PUT | `/api/v1/ar/other-collections/{id}` | `AR.OTHER_COLLECTION.EDIT` | Versioned Draft/Rejected edit. |
| POST | `/api/v1/ar/other-collections/{id}/submit` | `AR.OTHER_COLLECTION.SUBMIT` | Enter SYS workflow; final approval invokes the internal FI contract. |
| DELETE | `/api/v1/ar/other-collections/{id}` | `AR.OTHER_COLLECTION.DELETE` | Soft delete unposted Draft/Rejected only. |

SYS owns final approve/reject routes; the final callback requires `AR.OTHER_COLLECTION.APPROVE` and saves the rejection reason. There is no public arbitrary GL posting route. WU-FI-007b fixes Swagger and error examples (400/401/403/404/409/422/500 with traceId), scope and real SQL/HTTP proof. Request bodies cannot supply a journal, account, actor or AR target.

WU-FI-007a3 adds the in-process `OtherCollectionDocumentService` (no HTTP route yet; 007b adds the controller and Swagger): `CreateAsync(input)`, `ReplaceAsync(id, version, input)`, `DeleteAsync(id, version)`, `GetAsync(id)`. Input `OtherCollectionDocumentInput(payerDescription, incomeCategoryId, bankAccountId, bankReference, businessDate, amount, remark)`; company, currency (MD base), number (`AR.OTHER_COLLECTION`), status and actor are server-derived. Permissions `AR.OTHER_COLLECTION.VIEW/CREATE/EDIT/DELETE` (not yet registered in the module permission list; 007b registers them with SUBMIT/APPROVE). Errors: 400 field map; 403 `COMMON.PERMISSION.DENIED`; 404 `FI.OTHER_COLLECTION.NOT_FOUND`; 409 stale version or `FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE` (live Draft, Posted source, SQL 51073 or filtered unique index); 422 `FI.OTHER_COLLECTION.INVALID_STATUS`, `INCOME_CATEGORY_NOT_FOUND/INACTIVE/NOT_INCOME`, `FUND_ACCOUNT_NOT_FOUND/INACTIVE/CURRENCY_MISMATCH`, `BASE_CURRENCY_MISSING`. Detail returns MD category/fund labels and `journalId` (null until 007a4 posts).

WU-FI-007a4 adds the in-process `IOtherCollectionPostingService.PostInCurrentTransactionAsync(OtherCollectionPostingCommand(companyId, collectionId, sourceVersion, fingerprint))` (ADR-258; no HTTP route; 007b's SYS approval handler calls it inside the approval transaction). Outcomes: `Posted` (changed=true), `Unchanged` (changed=false, original receipt), `Rejected` (caller transaction still open), `Fault` (rolled back). Errors `FI.OTHER_COLLECTION_POSTING.*`: 400 INVALID_INPUT; 404 SOURCE_NOT_FOUND; 409 SOURCE_MISMATCH, SOURCE_CONFLICT, BANK_REFERENCE_DUPLICATE, LOCK_TIMEOUT; 422 SOURCE_NOT_POSTABLE, INVALID_SOURCE, CATEGORY_INVALID, FUND_ACCOUNT_INVALID, MAPPING_MISSING, ACCOUNT_INVALID (+ line), GL PERIOD_MISSING/PERIOD_CLOSED; 500 INCONSISTENT_STATE, WRITE_FAILED. Fingerprint `FI-OTHER-COLLECTION-v1:` + SHA-256 hex.

WU-FI-007b1 (ADR-259) registers `AR.OTHER_COLLECTION.VIEW/CREATE/EDIT/DELETE/SUBMIT` (FINANCE all; MANAGER/VIEWER VIEW; the final decision is SYS `SYS.APPROVAL.PROCESS`, no FI APPROVE code), seeds the `AR.OTHER_COLLECTION` number rule (`OC`+yyyyMM+4) and adds the in-process `OtherCollectionSubmissionService.SubmitAsync(id, version)` / `WithdrawAsync(id, version)` → `OtherCollectionWorkflowResult(id, documentNo, status, version, approval, posting?)` plus the SYS handler `OtherCollectionApprovalResultHandler` (`AR.OTHER_COLLECTION`). Errors: 403 without SUBMIT; 404; 409 stale version, `FI.OTHER_COLLECTION.APPROVAL_STATE_CHANGED`, `APPROVAL_RESULT_INVALID`; 422 `INVALID_STATUS`, `BASE_CURRENCY_CHANGED`, Draft MD codes and any `FI.OTHER_COLLECTION_POSTING.*` (the whole approval rolls back). HTTP routes, list query and the income map maintenance API are WU-FI-007b2.

WU-FI-007b2a implements `OtherCollectionsController` (Swagger tag `FI - Other collections`) on `/api/v1/ar/other-collections`; responses describe non-AR earned income (no customer, receivable, allocation, unapplied cash or credit exposure). `GET` list (`AR.OTHER_COLLECTION.VIEW`): filters `status` (Draft/Pending/Rejected/Approved/Posted, by name), `incomeCategoryId`, `bankAccountId`, `from`/`to` (inclusive), `keyword` ≤ 50 (document number, deposit reference or payer); one sort of `businessDate` (default descending), `documentNo`, `amount`, ID tie-break; row `OtherCollectionSummary(id, documentNo, payerDescription, businessDate, currency, amount, incomeCategoryId/code/name, bankAccountId/code/name, bankReference, status, version, journalId?)`. `GET /{id}` (VIEW) returns `OtherCollectionDocumentDetail` with `journalId` once Posted. `POST` (CREATE) body `OtherCollectionDocumentInput` (amount may be JSON text for exact decimals) → 201 + Location. `PUT /{id}` (EDIT) body = input + `version`; Rejected returns to Draft. `DELETE /{id}?version=` (DELETE) → 204 soft delete. `POST /{id}/submit` and `POST /{id}/withdraw` (SUBMIT) body `{ version }` → `OtherCollectionWorkflowResult` (Pending, or Posted + posting receipt with `incomeAccountId`/`journalId` when SYS has no applicable step). Errors are ProblemDetails with `errorCode` and `traceId`: 400 field/filter map, 401, 403 `COMMON.PERMISSION.DENIED`, 404 `FI.OTHER_COLLECTION.NOT_FOUND` (deleted or other company), 409 `COMMON.CONCURRENCY.CONFLICT` / `FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE`, 422 `FI.OTHER_COLLECTION.*` (status, category, fund account, base currency), `SYS.NUMBER_RULE.NOT_CONFIGURED` and posting codes `FI.OTHER_COLLECTION_POSTING.*` on immediate approval, 500 unexpected. `OtherCollectionDocumentStatus` serializes by name. The category→income-account map API is WU-FI-007b2b (below).

## WU-FI-008d planned other payment API

WU-FI-008a1 adds only the Draft persistence model `ap_other_payment_doc` (no endpoint or contract). WU-FI-008a2 adds only the `ap_other_payment_source` and `gl_other_payment_account_map` persistence models; SQL 51039 guard errors must be translated by the 008a3/008a4 services (409 for reference collision or immutable source, 422 for mapping misuse).

WU-FI-008a3 adds the in-process `OtherPaymentDocumentService` (no HTTP route yet; 008b adds the controller and Swagger): `CreateAsync(input)`, `ReplaceAsync(id, version, input)`, `DeleteAsync(id, version)`, `GetAsync(id)`. Input `OtherPaymentDocumentInput(payeeDescription, expenseCategoryId, bankAccountId, bankReference, businessDate, amount, remark)`; company, currency (MD base), number (`AP.OTHER_PAYMENT`), status and actor are server-derived. Permissions `AP.OTHER_PAYMENT.VIEW/CREATE/EDIT/DELETE` (not yet registered in the module permission list; 008b registers them with SUBMIT/APPROVE). Errors: 400 field map; 403 `COMMON.PERMISSION.DENIED`; 404 `FI.OTHER_PAYMENT.NOT_FOUND`; 409 stale version or `FI.OTHER_PAYMENT.BANK_REFERENCE_DUPLICATE` (live Draft, Posted source, SQL 51039 or filtered unique index); 422 `FI.OTHER_PAYMENT.INVALID_STATUS`, `EXPENSE_CATEGORY_NOT_FOUND/INACTIVE/NOT_EXPENSE`, `FUND_ACCOUNT_NOT_FOUND/INACTIVE/CURRENCY_MISMATCH`, `BASE_CURRENCY_MISSING`. MD contract `IIncomeExpenseCategoryLookup.FindByIdAsync(id)` was added (current company, includes inactive; null for missing/deleted/foreign).

WU-FI-008a4 (ADR-211) adds the in-process `IOtherPaymentPostingService.PostInCurrentTransactionAsync(OtherPaymentPostingCommand(companyId, paymentId, sourceVersion, fingerprint))` (no HTTP route; 008b's SYS final approval calls it inside its transaction). The fingerprint is `OtherPaymentFingerprint.Create(document)` (`FI-OTHER-PAYMENT-v1:` + SHA-256). Result `OtherPaymentPostingResult(kind Posted|Unchanged|Rejected|Fault, changed, httpStatus, errorCode, invalidLine, receipt)`; receipt carries source row, journal, category, expense account ID, map version, bank, reference, base currency and amount. Codes `FI.OTHER_PAYMENT_POSTING.*`: 400 INVALID_INPUT; 404 SOURCE_NOT_FOUND; 409 SOURCE_MISMATCH, SOURCE_CONFLICT, BANK_REFERENCE_DUPLICATE, LOCK_TIMEOUT; 422 SOURCE_NOT_POSTABLE, INVALID_SOURCE, CATEGORY_INVALID, FUND_ACCOUNT_INVALID, MAPPING_MISSING, ACCOUNT_INVALID (+line); GL 422 `FI.GL_POSTING.PERIOD_*` passed through; 500 INCONSISTENT_STATE, WRITE_FAILED (transaction rolled back). MD contract `IChartOfAccounts.FindByIdAsync(id)` was added (current company, includes inactive; null for missing/deleted/foreign).

WU-FI-008b1 (ADR-212) registers `AP.OTHER_PAYMENT.VIEW/CREATE/EDIT/DELETE/SUBMIT` in the FI permission catalog (FINANCE all; MANAGER/VIEWER VIEW) and seeds the Development number rule `AP.OTHER_PAYMENT` (`OP`+yyyyMM+4, monthly). MD contract change: `IIncomeExpenseCategoryUsage.IsInUseAsync(long categoryId, string categoryCode)`; FI implements it for other payment documents, sources and category maps, and `IFundAccountUsage` also covers other payment documents and sources. Still no HTTP route (008b3).

WU-FI-008b2 adds the in-process `OtherPaymentSubmissionService` (HTTP route in 008b3): `SubmitAsync(id, version)` (Draft or Rejected → Pending; MD category/fund account/base currency re-checked first; SYS `ApprovalSubmission("AP.OTHER_PAYMENT", id, documentNo, amount, remark≤200)`; a zero-step workflow approves and posts in the same transaction) and `WithdrawAsync(id, version)` (Pending → Draft, SYS round cancelled). Both need `AP.OTHER_PAYMENT.SUBMIT`. Result `OtherPaymentWorkflowResult(id, documentNo, status, version, approval, posting?)`. `OtherPaymentApprovalResultHandler` (`IApprovalResultHandler`, document type `AP.OTHER_PAYMENT`) runs inside SYS's approval transaction: Approved → save Approved, post with the saved version + `OtherPaymentFingerprint` → Posted; Rejected → Rejected (reason stays in SYS history). Errors: 403 `COMMON.PERMISSION.DENIED`; 404 `FI.OTHER_PAYMENT.NOT_FOUND`; 409 stale version, `FI.OTHER_PAYMENT.APPROVAL_RESULT_INVALID`, `FI.OTHER_PAYMENT.APPROVAL_STATE_CHANGED`; 422 `FI.OTHER_PAYMENT.INVALID_STATUS`, `BASE_CURRENCY_CHANGED`, the 008a3 MD codes; on final approval every posting rejection keeps its `FI.OTHER_PAYMENT_POSTING.*` code and status (404/409/422, other → 500) and rolls the whole SYS decision back.

WU-FI-008b3a implements `OtherPaymentsController` (Swagger tag `FI - Other payments`) on `/api/v1/ap/other-payments`; responses describe a non-AP expense (no supplier, payable, allocation or unapplied amount). `GET` list (`AP.OTHER_PAYMENT.VIEW`): filters `status` (Draft/Pending/Rejected/Approved/Posted, by name), `expenseCategoryId`, `bankAccountId`, `from`/`to` (inclusive), `keyword` ≤ 50 (document number, withdrawal reference or payee); one sort of `businessDate` (default descending), `documentNo`, `amount`, ID tie-break; row `OtherPaymentSummary(id, documentNo, payeeDescription, businessDate, currency, amount, expenseCategoryId/code/name, bankAccountId/code/name, bankReference, status, version, journalId?)`. `GET /{id}` (VIEW) returns `OtherPaymentDocumentDetail` with `journalId` once Posted. `POST` (CREATE) body `OtherPaymentDocumentInput` → 201 + Location. `PUT /{id}` (EDIT) body = input + `version`; Rejected returns to Draft. `DELETE /{id}?version=` (DELETE) → 204 soft delete. `POST /{id}/submit` and `POST /{id}/withdraw` (SUBMIT) body `{ version }` → `OtherPaymentWorkflowResult` (Pending, or Posted + posting receipt when SYS has no applicable step). Errors are ProblemDetails with `errorCode` and `traceId`: 400 field/filter map, 401, 403 `COMMON.PERMISSION.DENIED`, 404 `FI.OTHER_PAYMENT.NOT_FOUND` (deleted or other company), 409 `COMMON.CONCURRENCY.CONFLICT` / `FI.OTHER_PAYMENT.BANK_REFERENCE_DUPLICATE`, 422 `FI.OTHER_PAYMENT.*` (status, category, fund account, base currency), `SYS.NUMBER_RULE.NOT_CONFIGURED` and posting codes `FI.OTHER_PAYMENT_POSTING.*` on immediate approval, 500 unexpected. Status enums serialize by name. The category→expense-account map API (`GL.OTHER_PAYMENT_MAP.VIEW/EDIT`, `gl_other_payment_account_map`) is WU-FI-008b3b.

No endpoint or C# interface is implemented here. Proposed FI Contracts operation `ApproveOtherPaymentAsync(savedPaymentId, version, fingerprint, transaction)` is callable only from SYS final approval in the caller transaction. It re-reads the saved FI document, validates MD category/bank and FI mapping, then calls `IGlPostingService`. `FindCommittedOtherPaymentAsync(companyId, paymentId)` resolves an unknown timeout by permanent source key in a fresh transaction. The result contains payment/source/journal IDs, company, category/bank/reference/date, base amount, saved version/fingerprint and `changed`, with no AP allocation or payable delta.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/ap/other-payments` | `AP.OTHER_PAYMENT.VIEW` | Company/SYS-scope paged list by state, date, category and bank. |
| GET | `/api/v1/ap/other-payments/{id}` | `AP.OTHER_PAYMENT.VIEW` | Saved payment, expense mapping snapshot and committed journal; hidden ID is 404. |
| POST | `/api/v1/ap/other-payments` | `AP.OTHER_PAYMENT.CREATE` | Save Draft without bank, GL or AP effect. |
| PUT | `/api/v1/ap/other-payments/{id}` | `AP.OTHER_PAYMENT.EDIT` | Versioned Draft/Rejected edit. |
| POST | `/api/v1/ap/other-payments/{id}/submit` | `AP.OTHER_PAYMENT.SUBMIT` | Enter SYS workflow; final approval invokes internal FI posting. |
| DELETE | `/api/v1/ap/other-payments/{id}` | `AP.OTHER_PAYMENT.DELETE` | Soft delete unposted Draft/Rejected only. |

SYS owns final approve/reject routes; final callback requires `AP.OTHER_PAYMENT.APPROVE` and saves a rejection reason. There is no public arbitrary GL posting route. WU-FI-008b fixes Swagger, scope and 400/401/403/404/409/422/500 examples with real SQL/HTTP. Request bodies cannot supply journal, account, actor, AP target or amount different from the saved source.

## WU-FI-009d planned statement source contract

Proposed FI Contracts operations `GetCustomerStatementAsync(companyId, customerId, from, through, pageToken)` and `GetSupplierStatementAsync(companyId, supplierId, from, through, pageToken)` return a scoped, consistent read of committed FI movements. Response fields: partner, base currency, inclusive range, cutoff, opening, period charges, period credits/allocations, closing, count, ordered lines with source and running balance, and next token. A token binds filters and cutoff; changed filters, expiry or tampering require a fresh request. BI owns the public Client/Supplier Statement routes, export and Swagger for REQ_F4116.4.4–5. FI owns `AR.STATEMENT.VIEW`/`AP.STATEMENT.VIEW` data authorization and cannot be bypassed by BI. 400 covers malformed range/token, 401/403 authority, 404 hidden partner, 409 expired cutoff, 422 unsupported currency or overflow and 500 with traceId unexpected failures. No route or C# interface exists from this design unit.

## WU-FI-010d planned cash-book source contract

Proposed FI Contracts operation `GetCashBookAsync(companyId, fundAccountId, from, through, pageToken)` returns a company/SYS-scope, base-currency, consistent read of Posted cash-side lines. Response fields: saved fund-account identity/type, currency, inclusive range, cutoff, opening, period debit/credit totals, closing, count, ordered lines with source/journal/line IDs, running balance and next token. Token binds every filter and cutoff; a fresh request is required after expiry. FI checks `CM.CASH_BOOK.VIEW` and uses MD's public fund-account lookup. BI owns the public Cash & Bank Report route, Swagger and export for REQ_F4116.4.1; it cannot bypass FI authorization or read GL/MD tables. 400 covers malformed range/token, 401/403 authority, 404 hidden account, 409 expired cutoff, 422 unsupported currency or mapping/overflow, and unexpected 500 carries traceId. No route or C# interface exists from this design unit. Bank-statement import, matching and adjustment commands are outside this read API and belong to WU-FI-011d.

ADR-282 sequencing: WU-FI-010a3b1 will specify the FI opening Draft/submit/withdraw/approval operations and their Swagger statuses before implementation. WU-FI-010a3b2 will expose the cash book read only after it can distinguish a certified zero opening from missing history; missing, pre-baseline or mismatched opening evidence returns a named 422 incomplete-source response without totals or pages. This checkpoint introduces no route or contract.

WU-FI-010a3b1a schema checkpoint (2026-12-19T14:22:00+08:00): no opening route, DTO, permission or Swagger operation is exposed. WU-FI-010a3b1b must define and implement Draft/get/update/submit/withdraw with versioned responses; 010a3b1c must connect SYS final approval to Posted evidence. Until then clients cannot claim an opening balance.

WU-FI-010a3b1b1 draft API checkpoint (2026-12-19T14:31:26+08:00): `GET /api/v1/cm/cash-openings/{fundAccountId}` (`CM.CASH_OPENING.VIEW`) returns one current-company claim with saved date, signed base amount, status, version, approval and GL identity; an absent/foreign account or absent claim is 404. `POST /api/v1/cm/cash-openings` (`CM.CASH_OPENING.CREATE`) accepts `{fundAccountId,effectiveDate,amount}` and returns 201 with location; `PUT /api/v1/cm/cash-openings/{fundAccountId}` (`CM.CASH_OPENING.EDIT`) accepts `{version,effectiveDate,amount}` and returns 200. Both write routes validate MD account and company base currency through public contracts; invalid fields are 400, duplicate or stale version 409, and inactive/unmapped/foreign-currency account, missing base currency or existing cash history are named 422 (foreign/missing account 404). Swagger action summaries and response codes are on the controller. Draft/Rejected alone may be edited; Rejected becomes Draft and clears the old approval identity. No submit/withdraw route, approval handler or posting route exists yet. A Draft response is not balance certification.

WU-FI-010a3b1c workflow API checkpoint (2026-12-19T14:47:05+08:00, ADR-283): POST and PUT accept optional `offsetAccountId` (required and validated as an active postable Equity account for a nonzero amount, 400 when missing, 422 `FI.CASH_OPENING.OFFSET_ACCOUNT_INVALID` otherwise; ignored/cleared for zero). The detail adds `offsetAccountId`, `offsetAccountCode`, `offsetAccountName`. `POST /api/v1/cm/cash-openings/{fundAccountId}/submit` and `/withdraw` (`CM.CASH_OPENING.SUBMIT`) take `{version}` and return `{opening, approval}`: submit answers Pending, or Posted when SYS has no applicable step; withdraw answers Draft. Order: 404 → 409 stale version → 422 status (`FI.CASH_OPENING.INVALID_STATUS`) → 422 MD/base currency/offset/history re-check (`BASE_CURRENCY_CHANGED`, `HISTORY_EXISTS`, …) → SYS → posting. GL rejections keep their GL codes (e.g. closed period); 409 `FI.CASH_OPENING.LOCK_TIMEOUT`; 500 `FI.CASH_OPENING.INCONSISTENT_STATE` rolls back everything. SYS approve/reject uses the shared approval API with document type `CM.CASH_OPENING`.

WU-FI-010a3a implements only an internal offline rule and saved-set codec. There is no HTTP route, FI Contracts operation, Swagger change or client token. WU-FI-010a3b owns those product boundaries.

## WU-FI-011d planned bank reconciliation API

No route or C# interface is implemented here. Proposed FI Contracts `ImportBankStatementAsync` persists external evidence only; `GetReconciliationAsync` pairs a frozen bank revision with `GetCashBookAsync` at its committed cutoff. Client bodies never supply a journal, GL account, book balance, reviewer identity or posting source. Import response includes manifest ID, file digest and `imported/skipped/rejected` counts with row reasons. Match commands carry expected version and idempotency key. A committed replay returns `changed=false`; timeout recovery reads the manifest or reconciliation by durable key.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| POST | `/api/v1/cm/bank-statements/import` | `CM.RECON.IMPORT` | Validate and stage one UTF-8 CSV; report each row outcome without GL change. |
| GET | `/api/v1/cm/bank-statements/{id}` | `CM.RECON.VIEW` | Bank evidence, original digest and row reasons in company scope. |
| GET | `/api/v1/cm/reconciliations/{id}` | `CM.RECON.VIEW` | Bank/book totals, cutoff, paged dispositions and differences. |
| POST | `/api/v1/cm/reconciliations/{id}/auto-match` | `CM.RECON.MATCH` | Propose only unique one-to-one matches; report matched/skipped/ambiguous counts. |
| PUT | `/api/v1/cm/reconciliations/{id}/matches/{bankRowId}` | `CM.RECON.MATCH` | Versioned manual match or unmatch with reason. |
| POST | `/api/v1/cm/reconciliations/{id}/submit` | `CM.RECON.SUBMIT` | Freeze evidence and begin SYS review. |
| POST | `/api/v1/cm/reconciliations/{id}/approve` | `CM.RECON.APPROVE` | Separate reviewer records decision; no GL posting. |
| POST | `/api/v1/cm/reconciliations/{id}/reject` | `CM.RECON.APPROVE` | Record reason and versioned return to Draft. |
| GET | `/api/v1/cm/reconciliations/{id}/export` | `CM.RECON.EXPORT` | Export approved frozen cutoff and row dispositions. |

WU-FI-011b finalizes Swagger, SYS workflow route shape and 400/401/403/404/409/422/500 examples with real SQL/HTTP tests. There is no adjustment POST in this slice; it requires a separately specified approved FI source.
## WU-FI-012d planned fixed asset contracts

No route or C# interface is implemented in this design unit. Proposed internal `CapitaliseAssetAsync`, `PostDepreciationAsync` and `DisposeAssetAsync` accept saved FI document IDs, expected versions and the caller's SQL transaction; they re-read saved data and call `IGlPostingService` with permanent typed sources. `FindCommittedAssetSourceAsync` resolves unknown outcomes by company, source type and source ID in a fresh transaction. The contract returns changed, card/source/journal IDs, saved base amounts and state; callers cannot supply GL lines or override the accounting date.

WU-FI-012a2 now has an immutable acquisition-source SQL table for that lookup. No asset service, HTTP route or final approval handler is registered yet; the table alone has no posting effect.

MD now exposes `IAssetClassLookup.FindByIdAsync` and already exposes `ICurrencyLookup.GetBaseCurrencyAsync` and `IChartOfAccounts.FindByIdAsync`/`RequirePostableAsync`. FI Draft validation must consume these public snapshots, reject inactive or foreign classes and inactive base currency, and save only the scalar class ID. The class read contract does not register an FI route or posting handler.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/fa/assets` | `FA.ASSET.VIEW` | Scoped paged cards, state/class/date filters. |
| GET | `/api/v1/fa/assets/{id}` | `FA.ASSET.VIEW` | Card, calculated book value and immutable posting links. |
| POST | `/api/v1/fa/assets` | `FA.ASSET.CREATE` | Save unposted acquisition Draft. |
| PUT | `/api/v1/fa/assets/{id}` | `FA.ASSET.EDIT` | Versioned Draft/Rejected edit only. |
| POST | `/api/v1/fa/assets/{id}/submit` | `FA.ASSET.SUBMIT` | Submit to SYS; a zero-step approval capitalizes in the same transaction. |
| POST | `/api/v1/fa/depreciation/preview` | `FA.DEPRECIATION.PREVIEW` | Read-only asset/period schedule and reasons. |
| POST | `/api/v1/fa/depreciation/runs` | `FA.DEPRECIATION.POST` | Per-asset idempotent posting with exact result counts. |
| GET | `/api/v1/fa/depreciation/runs/{id}` | `FA.DEPRECIATION.VIEW` | Committed results and per-asset reasons. |
| POST | `/api/v1/fa/disposals` | `FA.DISPOSAL.CREATE` | Save unposted disposal Draft. |
| POST | `/api/v1/fa/disposals/{id}/submit` | `FA.DISPOSAL.APPROVE` | SYS final approval and atomic GL disposal. |
| GET | `/api/v1/fa/disposals/{id}` | `FA.DISPOSAL.VIEW` | Saved disposal and linked journals. |

WU-FI-012e fixes Swagger, request limits, response shape, scope and 400/401/403/404/409/422/500 with traceId through real SQL/HTTP tests. No arbitrary journal POST is public.

## WU-FI-013d planned tax contracts

No route or C# interface is implemented here. Internal RecordOutputTaxAsync and RecordInputTaxAsync accept only a persisted SD/PUR source ID/version and caller transaction; FI re-reads saved components through public contracts and posts detail with GL atomically. FindCommittedTaxSourceAsync resolves unknown outcomes. PrepareTaxReturnAsync returns a frozen cutoff, source manifest, totals and named incompleteness/difference reasons; clients cannot supply tax totals or arbitrary GL lines.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/tax/returns` | `TAX.RETURN.VIEW` | Scoped period/revision list. |
| POST | `/api/v1/tax/returns/prepare` | `TAX.RETURN.PREPARE` | Freeze draft from committed sources. |
| GET | `/api/v1/tax/returns/{id}` | `TAX.RETURN.VIEW` | Revision, cutoff, totals and filing state. |
| GET | `/api/v1/tax/returns/{id}/reconciliation` | `TAX.RETURN.VIEW` | Paged source-to-GL differences. |
| POST | `/api/v1/tax/returns/{id}/submit` | `TAX.RETURN.SUBMIT` | Versioned SYS review request. |
| POST | `/api/v1/tax/returns/{id}/approve` | `TAX.RETURN.APPROVE` | Separate reviewer freezes reconciled revision. |
| POST | `/api/v1/tax/returns/{id}/filing-evidence` | `TAX.RETURN.FILE` | Save external acknowledgement and evidence. |
| GET | `/api/v1/tax/returns/{id}/export` | `TAX.RETURN.EXPORT` | Export exact frozen revision. |

WU-FI-013b defines Swagger and 400/401/403/404/409/422/500 behavior with real SQL/HTTP tests. Filing evidence does not call a government endpoint or create a payment journal; those need separate requirements.

## WU-FI-014d planned exchange-difference contracts

No route or C# interface is implemented here. FI's planned internal `PostCollectionFxAsync` and `PostPaymentFxAsync` take a saved FI allocation ID, expected version and caller transaction; they re-read the committed exposure and cash booking, compute historical base and saved settlement base, release any overlay and post one balanced GL source. `ValueOpenExposureAsync` accepts period, currency and approved policy ID, freezes a committed manifest and rate snapshot, then posts deltas under FI locks. `FindCommittedFxSourceAsync` resolves unknown outcomes by permanent source key. Callers cannot supply GL lines, exchange difference, rate override or accounting period.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/fx/exposures` | `FX.EXPOSURE.VIEW` | Scoped, paged open original/historical/valued base exposure and saved rates. |
| GET | `/api/v1/fx/differences` | `FX.DIFFERENCE.VIEW` | Paged realized/unrealized source and Posted GL reconciliation. |
| POST | `/api/v1/fx/valuations/preview` | `FX.VALUATION.PREVIEW` | Read-only eligible, excluded and delta figures with per-source reasons. |
| POST | `/api/v1/fx/valuations` | `FX.VALUATION.POST` | Versioned SYS approval request and atomic period valuation; exact result counts. |
| GET | `/api/v1/fx/valuations/{id}` | `FX.DIFFERENCE.VIEW` | Saved revision, cutoff, rate, source manifest and GL status. |
| GET | `/api/v1/fx/differences/export` | `FX.DIFFERENCE.EXPORT` | Export one frozen authorized cutoff without mutation. |

WU-FI-014b/c must specify Swagger request/response and 400/401/403/404/409/422/500 outcomes with real SQL/HTTP and browser tests. Existing AR/AP collection and payment routes retain their ownership; they expose FX result links only after their settlement source exists.
## WU-BI-001d proposed financial report source Contracts

No public C# Contracts interface or HTTP route exists yet. FI Application now has AR/AP owner methods; BI will call through an authorized boundary added in WU-BI-001b. FI checks its own permissions and SYS scope on every call. A client cannot supply posting state, balance, rate, GL account or cutoff contents.

| Operation | Input | FI authority | Output |
|---|---|---|---|
| `GetReceivableDetailsAsync` | Company, optional customer, `asOf`, include-zero-open, page size, opaque token | `AR.DETAIL.VIEW` | `PrincipalDetailPage` with AR direction. |
| `GetPayableDetailsAsync` | Company, optional supplier, `asOf`, include-zero-open, page size, opaque token | `AP.DETAIL.VIEW` | `PrincipalDetailPage` with AP direction. |
| `GetOtherIncomeExpensesAsync` | Company, inclusive `from/through`, optional kind, page size, opaque token | `FI.OTHER_REPORT.VIEW` | `OtherSourcePage` with income/expense/net totals. |

`PrincipalDetailPage`: company/base currency, `asOf`, immutable committed cutoff, full-set row count, full-set original/credit/settled/open base totals, ordered rows, next token and explicit incomplete reason. Each row: principal FI ID; saved partner ID/label; source module/type/ID/reference; Posted business date/time; journal ID; document currency/original gross/rate snapshot; saved original base gross; committed credit and settlement base sums; open base; allocation IDs/kinds/dates/base amounts. All amounts are decimal and totals cover the frozen full set, independent of page size. The optional zero-open flag changes row inclusion, not outstanding totals.

Implementation checkpoint (ADR-272): `FiArApDetailSource.ReadPayablesAsOfAsync` and `FiApDetailReportService.ReadAsync／ExportAsync` are FI Application services, not public routes. They return existing Posted invoice/payment facts through a saved `ApDetail` manifest. `AP.DETAIL.VIEW` is a constant until WU-BI-001b defines/grants the permission. Purchase credit-note allocation remains pending because no such FI Posted source exists.

`OtherSourcePage`: company/base currency, inclusive range, immutable committed cutoff, full-set row count, positive income and expense base totals, signed net base total, rows and next token. Each row: OtherCollection or OtherPayment kind, FI source ID/reference, saved category ID/label and mapped account ID, business/posting date, positive base gross, signed base amount and journal ID. A bank-leg or payment allocation is not sufficient evidence for an other source.

The FI implementation chooses a durable, SQL-proven committed manifest covering principal, allocation, source and journal rows; an identity or timestamp high-water mark alone is invalid. Tokens bind all filters and actor scope and are authenticated. Continuation and export recheck current authority, even when the manifest remains valid. Sort detail by `(businessDate, postingTime, principalId)` and other sources by `(businessDate, postingTime, kind, sourceId)`. Empty results return zero totals and a valid cutoff. Expired manifest 409 requires explicit refresh; malformed or filter-mismatched token 400; missing permission 403; hidden identity 404; unsupported currency, >366-day other-source range, missing provenance or arithmetic mismatch 422; unexpected 500 includes traceId. WU-BI-001a must split the implementation by available FI sources and prove out-of-order commits with two SQL connections before BI exposes these reads.

Actor scope digest (WU-BI-001a7, ADR-097): `FiReportActorScopeRules.Digest(actorUserId, companyId, kind, roleIds, partnerScope)` gives `ActorScopeDigest` as lowercase hex SHA-256 over a versioned canonical text with sorted, de-duplicated role and partner IDs (`*` for all partners). The endpoint recomputes it on every continuation, so a changed scope turns the old token into a binding mismatch (400 `FI.REPORT.TOKEN_INVALID`). Invalid digest input is a server wiring fault (500). The digest is not authority.

Continuation coordinator (WU-BI-001a8, ADR-098): `FiReportContinuationRules.ContinueArAp`／`ContinueOtherIncomeExpense` chain the steps for one continuation. The actor scope digest is recomputed (never taken from the client). The token is validated before any manifest load, the expiry is checked before any re-read, and the stored manifest's binding and cutoff are checked against the token. The manifest is then re-read and paged, and a next-page token is issued only when `HasNext`. The result is either a page (plus an optional `NextToken`) or a `FiReportProblem`, never a partial page. Authorization (VIEW, partner filter within scope, 401／403／404) stays with the endpoint.

First-page coordinator (WU-BI-001a9, ADR-099): `FiReportContinuationRules.FirstArAp`／`FirstOtherIncomeExpense(request without token, actor, key, now, ttl, read, saveManifest)` return the same result shape. Wiring faults (token present, TTL outside 1–60 minutes, short key, default clock, company ≤ 0, invalid actor scope, wrong family) are 500 and invalid client filters are 400, all before the FI read. Then read → manifest create (more than 10,000 rows 422, disagreement 500) → save (null／≤ 0 ID 500, no page) → page 1 → a page-2 token only when `HasNext`. The first token feeds `Continue*` directly.

Single entry (WU-BI-001a10, ADR-100): `FiReportContinuationRules.ReadArAp`／`ReadOtherIncomeExpense(request, actor, key, now, ttl, read, saveManifest, loadManifest, reread)` is the only call the endpoint makes per page. A missing request, actor or any of the four callbacks is 500 before any I/O, on either path. `token` null → first page (never loads or re-reads); any other value, including empty or blank → continuation (never reads or saves; blank is 400 `FI.REPORT.TOKEN_INVALID`, `token: Required`). The endpoint must keep a present-but-empty `token` query value as `""` so it never starts a new first page.

Frozen export (WU-BI-001a11, ADR-101): `FiReportContinuationRules.ExportArAp`／`ExportOtherIncomeExpense(request with token, actor, key, now, headers, loadManifest, reread)` return `FiReportExportResult(Content, RowCount, Problem)`. Missing request／actor／callbacks or bad headers (null, a null entry, wrong column count) are 500 before any I/O. A wrong report family is also 500. After that, the checks are the same as a continuation: a bad token is 400 `FI.REPORT.TOKEN_INVALID` with nothing loaded; a gone or expired manifest is 409 with nothing re-read; a stored binding／cutoff mismatch is 500. Then the coordinator re-reads and calls the ADR-095 export. It exports every member, regardless of page size or token page. Any disagreement is 500 and no partial content is returned. EXPORT permission and the audit row stay with the endpoint. Export also accepts the first page's export token (ADR-102 below).

Export token (WU-BI-001a12, ADR-102): `FiReportContinuationResult<TPage>` has a new `ExportToken` field. `First*`／`Read*` with a null token issue it on every successful first page, including single-page and empty reports. It points at `(cutoff, saved manifestId, 1)` and is signed with the export MAC domain (`FiReportCursorPurpose.Export`). `NextToken` is still issued only when there is a next page. `Continue*` results and problem results have no export token. `Export*` accepts an export token or a continuation token. `Continue*` (and `Read*` with a token) reject an export token with 400 `FI.REPORT.TOKEN_INVALID` and load nothing. The WU-BI-001b endpoint returns `exportToken` next to `nextToken`.

WU-BI-001a16 internal owner contract: `IFinanceOtherIncomeExpenseSource.ReadSnapshotAsync(from, through, kindFilter)` returns `FinanceOtherSourceSnapshot` and immutable line DTOs to BI. `kindFilter` is null, `OtherCollection` or `OtherPayment`; a bad value or date is 400, over 366 days and incomplete Posted/GL evidence are named 422, missing company-wide `FI.OTHER_REPORT.VIEW` is 403. FI verifies both source families within the date range before applying the kind filter. This operation reads one SQL Snapshot; it does not issue a durable manifest, token, public route or Swagger operation. BI must wait for the manifest slice before exposing continuation or export.

WU-BI-001a17 internal service (ADR-274): `FiOtherIncomeExpenseReportService.ReadAsync(FiOtherIncomeExpenseReportQuery(from, through, kindFilter, pageSize, continuationToken))` returns one `OtherIncomeExpensePage` with `nextToken` and, on the first page only, `exportToken`; `ExportAsync(query with token, headers)` returns BOM-less CSV of every saved row. A null token captures a new Snapshot and saves an `OtherIncomeExpense` row in `ar_report_manifest`; any other token re-reads only that saved set. Every call rechecks company-wide `FI.OTHER_REPORT.VIEW` (403) and the actor scope digest. Changed filters, page size, role set or a tampered token are 400 `continuationToken`; an expired or unknown manifest is 409; more than 10,000 rows is 422; a corrupt saved set is 500 `FI.REPORT.MANIFEST_INCONSISTENT`. Rows always show original source IDs. No public route or Swagger operation yet (WU-BI-001b).

Error mapping (WU-BI-001a6, ADR-096): `FiReportProblemRules.Map` turns token and manifest rule results into the response. Invalid client filter → 400 `COMMON.REQUEST.VALIDATION_FAILED` per field. Missing／malformed／tampered／mismatched token → 400 `FI.REPORT.TOKEN_INVALID` (`token: Required|Invalid` only). Expired or gone manifest → 409 `FI.REPORT.MANIFEST_EXPIRED`. More than 10,000 rows → 422 `FI.REPORT.TOO_LARGE`. Server wiring faults and inconsistent re-reads → 500 `COMMON.SERVER.INTERNAL_ERROR` with no field detail; internal details go only to the traceId log.

## WU-FI-015d planned month/year close contracts

Design only: no C# interface or route exists. `CheckCloseReadinessAsync` takes company, period/year ID and authenticated actor; FI obtains a committed source manifest, policy version, GL/subledger differences and named blockers from public module contracts. `CloseMonthAsync`/`CloseYearAsync` accept an opaque readiness revision and expected state version, never client totals. `PostAdjustmentAsync` accepts a saved FI adjustment ID/version in the caller transaction and derives its GL lines from approved FI policy. `FindCloseOutcomeAsync` resolves unknown commit outcomes. `ReopenAsync` takes reason/evidence and approved SYS decision, never a request to edit Posted lines.

| Method | Proposed route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/gl/periods` | `GL.PERIOD.VIEW` | Scoped calendar, states and versions. |
| POST | `/api/v1/gl/periods/{id}/readiness` | `GL.PERIOD.VIEW` | Read-only frozen month readiness, exact blocker/source counts. |
| POST | `/api/v1/gl/periods/{id}/close` | `GL.PERIOD.CLOSE` | Versioned approval using readiness revision and independent reviewer. |
| POST | `/api/v1/gl/periods/{id}/reopen` | `GL.PERIOD.REOPEN` | Reviewed reverse-order reopen with reason/evidence. |
| POST | `/api/v1/gl/years/{id}/readiness` | `GL.YEAR.VIEW` | Read-only annual checks and carry-forward preview. |
| POST | `/api/v1/gl/years/{id}/close` | `GL.YEAR.CLOSE` | Atomic approved close and carry-forward source. |
| POST | `/api/v1/gl/years/{id}/reopen` | `GL.YEAR.REOPEN` | Reviewed compensation and linked new revision. |
| POST | `/api/v1/gl/adjustments` | `GL.ADJUSTMENT.CREATE` | Save versioned unposted FI adjustment draft. |
| POST | `/api/v1/gl/adjustments/{id}/submit` | `GL.ADJUSTMENT.APPROVE` | SYS review and final FI/GL posting. |
| GET | `/api/v1/gl/close-history` | `GL.PERIOD.VIEW` or `GL.YEAR.VIEW` | Scoped revisions, actors, blockers and linked sources. |
| GET | `/api/v1/gl/close-history/export` | `GL.CLOSE.EXPORT` | Frozen, formula-safe history export. |

Readiness response: company, period/year inclusive dates, state/version, policy version, committed cutoff and manifest digest, source counts per family, GL debit/credit and subledger differences, blocker/waiver IDs and reasons, reviewer eligibility and expiry. Close response: changed, old/new state/version, revision ID, cutoff, actor/reviewer, linked adjustment/close/carry-forward journal IDs and actual counts. An expired or changed manifest is 409; missing policy, source provider, incomplete reconciliation or downstream dependency is 422; anonymous 401, absent permission 403, hidden company/source 404, invalid fields 400, unexpected 500 with traceId. Timeout is unknown until a new state/source lookup. WU-FI-015b/c must define Swagger and prove these contracts with real SQL/HTTP and browser tests.

## WU-FI-002a4b SD invoice account map maintenance (2026-11-14T01:26:35+08:00, ADR-110)

Implemented by `SalesInvoiceAccountMapController` (Swagger tag "FI - GL sales invoice account map"). Singleton per current company; no id, POST or DELETE.

| Method | Route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/gl/sales-invoice-account-map` | `GL.SALES_MAP.VIEW` | `SalesInvoiceAccountMapRead`: `configured`, `version` (0 when not configured), `receivableAccount` / `revenueAccount` / `outputTaxAccount` (`code`, `name` or null when MD lacks it, `isActive`, `isPostable`; null when not configured), `createdAt/By`, `updatedAt/By`. |
| PUT | `/api/v1/gl/sales-invoice-account-map` | `GL.SALES_MAP.EDIT` | Body `{version, receivableAccountCode, revenueAccountCode, outputTaxAccountCode}`; version 0 creates. 200 `{map, changed}`; unchanged codes → `changed=false`, same version. |

Errors: 401 anonymous; 403 `COMMON.PERMISSION.DENIED`; 400 `COMMON.REQUEST.VALIDATION_FAILED` with `errors` per field (blank or >30 characters, negative version); 409 `FI.SALES_MAP.VERSION_CONFLICT` (stale, 0 while a map exists, concurrent first save); 422 `FI.SALES_MAP.ACCOUNT_INVALID` with extension `accountErrors` `{field: MD.ACCOUNT.NOT_FOUND | MD.ACCOUNT.INACTIVE | MD.ACCOUNT.NOT_POSTABLE}`. Every change writes a `sys_audit_log` CREATE/UPDATE row. FI now reports mapped codes to MD `IAccountUsage`.

## WU-FI-003a2c purchase invoice account map API (2026-11-14, ADR-118)

| Method | Route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/gl/purchase-invoice-account-map` | `GL.PURCHASE_MAP.VIEW` | `PurchaseInvoiceAccountMapRead`: `configured`, `version` (0 when not configured), `payableAccount` / `purchaseAccount` / `inputTaxAccount` (`code`, `name` or null when MD lacks it, `isActive`, `isPostable`; null when not configured), `createdAt/By`, `updatedAt/By`. |
| PUT | `/api/v1/gl/purchase-invoice-account-map` | `GL.PURCHASE_MAP.EDIT` | Body `{version, payableAccountCode, purchaseAccountCode, inputTaxAccountCode}`; version 0 creates. 200 `{map, changed}`; unchanged codes → `changed=false`, same version. |

Errors: 401 anonymous; 403 `COMMON.PERMISSION.DENIED`; 400 `COMMON.REQUEST.VALIDATION_FAILED` with `errors` per field (blank or >30 characters, negative version); 409 `FI.PURCHASE_MAP.VERSION_CONFLICT` (stale, 0 while a map exists, concurrent first save); 422 `FI.PURCHASE_MAP.ACCOUNT_INVALID` with extension `accountErrors` `{field: MD.ACCOUNT.NOT_FOUND | MD.ACCOUNT.INACTIVE | MD.ACCOUNT.NOT_POSTABLE}`. Every change writes a `sys_audit_log` CREATE/UPDATE row for `gl_purchase_invoice_account_map`. FI reports the three mapped codes to MD `IAccountUsage`. The SD map (`/api/v1/gl/sales-invoice-account-map`) is a separate row with its own version and permissions.

## WU-FI-005a2d sales collection account map API (2026-11-14, ADR-123)

| Method | Route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/gl/sales-collection-account-map` | `GL.COLLECTION_MAP.VIEW` | `SalesCollectionAccountMapRead`: `configured`, `version` (0 when not configured), `unappliedCashAccount` / `receivableAccount` (`code`, `name` or null when MD lacks it, `isActive`, `isPostable`; null when not configured), `salesInvoiceReceivableAccountCode` (SD invoice map AR code, null when that map is not configured), `warnings` (`FI.COLLECTION_MAP.RECEIVABLE_DIFFERS_FROM_SALES_MAP` when the configured AR control code differs), `createdAt/By`, `updatedAt/By`. |
| PUT | `/api/v1/gl/sales-collection-account-map` | `GL.COLLECTION_MAP.EDIT` | Body `{version, unappliedCashAccountCode, receivableAccountCode}`; version 0 creates. 200 `{map, changed}` (map includes the warning); unchanged codes → `changed=false`, same version. |

Errors: 401 anonymous; 403 `COMMON.PERMISSION.DENIED`; 400 `COMMON.REQUEST.VALIDATION_FAILED` with `errors` per field (blank or >30 characters, negative version); 409 `FI.COLLECTION_MAP.VERSION_CONFLICT` (stale, 0 while a map exists, concurrent first save); 422 `FI.COLLECTION_MAP.ACCOUNT_INVALID` with extension `accountErrors` `{field: MD.ACCOUNT.NOT_FOUND | MD.ACCOUNT.INACTIVE | MD.ACCOUNT.NOT_POSTABLE | FI.COLLECTION_MAP.SAME_ACCOUNT (receivableAccountCode only, equal to the unapplied code after trim, case-insensitive)}`. Every change writes a `sys_audit_log` CREATE/UPDATE row for `gl_sales_collection_account_map`. FI reports both mapped codes to MD `IAccountUsage`. The map version is the `FI/SalesCollection` and `FI/CollectionWriteOff` mapping version; the SD map is a separate row with its own version and permissions.

## WU-FI-006a4d purchase payment account map API (2026-12-09T23:47:00+08:00, ADR-254)

| Method | Route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/gl/purchase-payment-account-map` | `GL.PAYMENT_MAP.VIEW` | `PurchasePaymentAccountMapRead`: `configured`, `version` (0 when not configured), `unappliedPaymentAccount` / `payableAccount` (`code`, `name`, `isActive`, `isPostable`; null when not configured), `purchaseInvoicePayableAccountCode` (null when the purchase invoice map is not configured), `warnings` (`FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP`), `createdAt/By`, `updatedAt/By`. |
| PUT | `/api/v1/gl/purchase-payment-account-map` | `GL.PAYMENT_MAP.EDIT` | Body `{version, unappliedPaymentAccountCode, payableAccountCode}`; version 0 creates. 200 `{map, changed}`; unchanged codes → `changed=false`, same version. |

Errors: 401 anonymous; 403 `COMMON.PERMISSION.DENIED`; 400 `COMMON.REQUEST.VALIDATION_FAILED` (blank or >30 characters, negative version); 409 `FI.PAYMENT_MAP.VERSION_CONFLICT` (stale, 0 while a map exists, concurrent first save); 422 `FI.PAYMENT_MAP.ACCOUNT_INVALID` with `accountErrors` `{field: MD.ACCOUNT.NOT_FOUND | MD.ACCOUNT.INACTIVE | MD.ACCOUNT.NOT_POSTABLE | FI.PAYMENT_MAP.SAME_ACCOUNT}`. Every change writes a `sys_audit_log` CREATE/UPDATE row for `gl_purchase_payment_account_map`.

## WU-FI-005b4a sales collection receipt API (2026-11-15T00:54:25+08:00, ADR-129)

Implements the receipt half of the WU-FI-005d plan. There is no FI reject route: approve and reject are `/api/v1/sys/approvals/{id}/approve|reject` (`SYS.APPROVAL.PROCESS`), which call the FI `AR.COLLECTION` handler in the same transaction.

| Method | Route | Permission | Contract |
|---|---|---|---|
| GET | `/api/v1/ar/sales-collections` | `AR.COLLECTION.VIEW` | `PagedResult<CollectionReceiptSummary>`; filters `customerId`, `bankAccountId`, `status`, `from`, `to`, `keyword`; sort `businessDate` (default `-businessDate`), `documentNo`, `amount`. Rows carry MD labels and `unappliedAmount` (null until Posted). |
| GET | `/api/v1/ar/sales-collections/{id}` | `AR.COLLECTION.VIEW` | `CollectionReceiptDocumentDetail` incl. audit fields, `unappliedAmount` and `journalId` once Posted. |
| POST | `/api/v1/ar/sales-collections` | `AR.COLLECTION.CREATE` | Body `{customerId, businessDate, amount, bankAccountId, bankReference, remark}` → 201 + Location, Draft. |
| PUT | `/api/v1/ar/sales-collections/{id}` | `AR.COLLECTION.EDIT` | Same body plus `version`; Draft/Rejected only, Rejected returns to Draft. |
| DELETE | `/api/v1/ar/sales-collections/{id}?version=` | `AR.COLLECTION.DELETE` | 204; soft delete Draft/Rejected. |
| POST | `/api/v1/ar/sales-collections/{id}/submit` | `AR.COLLECTION.SUBMIT` | Body `{version}` → `CollectionReceiptWorkflowResult` `{id, documentNo, status, version, approval, posting}`; Posted with `posting` when SYS approves at once. |
| POST | `/api/v1/ar/sales-collections/{id}/withdraw` | `AR.COLLECTION.SUBMIT` | Body `{version}`; Pending → Draft, approval Cancelled. |

Errors: 401; 403 `COMMON.PERMISSION.DENIED`; 400 field errors; 404 `FI.COLLECTION.RECEIPT_NOT_FOUND`; 409 `COMMON.CONCURRENCY.CONFLICT` / `FI.COLLECTION.BANK_REFERENCE_DUPLICATE` / `FI.COLLECTION.RECEIPT_APPROVAL_RESULT_INVALID`; 422 `FI.COLLECTION.RECEIPT_INVALID_STATUS`, MD reference codes, `FI.COLLECTION.BASE_CURRENCY_CHANGED`, `SYS.NUMBER_RULE.NOT_CONFIGURED`; a posting refusal during the SYS decision returns the FI posting code (for example `FI.COLLECTION_POSTING.FUND_ACCOUNT_INVALID`) and rolls back the decision. Settlement routes follow in WU-FI-005b4b.

## WU-FI-005b4b collection settlement API (2026-11-15T01:20:10+08:00, ADR-130)

Implements the settlement half of the WU-FI-005d plan. Approve and reject are SYS routes, as for receipts.

| Method | Route | Permission | Contract |
|---|---|---|---|
| GET | `/api/v1/ar/collection-settlements` | `AR.SETTLEMENT.VIEW` | `PagedResult<CollectionSettlementSummary>` `{id, documentNo, customerId, businessDate, currency, receiptId, receiptDocumentNo, totalAmount, lineCount, status, version, customerCode, customerName}`; filters `customerId`, `receiptId`, `status`, `from`, `to`, `keyword` (document number); sort `businessDate` (default `-businessDate`), `documentNo`, `totalAmount`. |
| GET | `/api/v1/ar/collection-settlements/{id}` | `AR.SETTLEMENT.VIEW` | `CollectionSettlementDocumentDetail` incl. receipt number and current unapplied amount, audit fields, lines `{lineNo, receivableId, amount, receivableOpenAmount, sourceDocumentNo, sourceType, sourceId, postingDate}` (`sourceDocumentNo` = SD invoice number via the FI-owned `IFinanceSalesInvoiceNumberSource`, null when unknown; source and posting date come from the saved line's receivable) and `journalId` (GL journal once Posted, else null; ADR-279). |
| POST | `/api/v1/ar/collection-settlements` | `AR.SETTLEMENT.CREATE` | Body `{receiptId, businessDate, lines:[{receivableId, amount}], remark}` → 201 + Location, Draft. Customer comes from the receipt; total is the line sum. |
| PUT | `/api/v1/ar/collection-settlements/{id}` | `AR.SETTLEMENT.EDIT` | Same body plus `version`; Draft/Rejected only, lines replaced, Rejected returns to Draft. |
| DELETE | `/api/v1/ar/collection-settlements/{id}?version=` | `AR.SETTLEMENT.DELETE` | 204; soft delete Draft/Rejected. |
| POST | `/api/v1/ar/collection-settlements/{id}/submit` | `AR.SETTLEMENT.SUBMIT` | Body `{version}` → `CollectionSettlementWorkflowResult` `{id, documentNo, status, version, approval, posting}`; Posted with `posting` when SYS approves at once. |
| POST | `/api/v1/ar/collection-settlements/{id}/withdraw` | `AR.SETTLEMENT.SUBMIT` | Body `{version}`; Pending → Draft, approval Cancelled. |

Errors: 401; 403 `COMMON.PERMISSION.DENIED`; 400 field errors (`lines[i].receivableId`, `lines[i].amount`); 404 `FI.COLLECTION.SETTLEMENT_NOT_FOUND`; 409 `COMMON.CONCURRENCY.CONFLICT` / `FI.COLLECTION.SETTLEMENT_APPROVAL_RESULT_INVALID`; 422 `FI.COLLECTION.SETTLEMENT_INVALID_STATUS`, `FI.COLLECTION_WRITEOFF.RECEIPT_NOT_POSTED|RECEIPT_MISMATCH|RECEIPT_INSUFFICIENT`, `FI.COLLECTION_WRITEOFF.ALLOCATION_INVALID` with `lineErrors: [{line, receivableId, reason}]`, `SYS.NUMBER_RULE.NOT_CONFIGURED`. A posting refusal during the SYS decision returns the FI write-off code (with `lineErrors` for bad lines) and rolls back the decision.

## WU-FI-005c2a open receivable read API (2026-11-15T05:19:06+08:00, ADR-132)

| Method | Route | Permission | Contract |
|---|---|---|---|
| GET | `/api/v1/ar/collection-settlements/open-receivables` | `AR.SETTLEMENT.VIEW` | `PagedResult<OpenReceivableSummary>` `{receivableId, sourceType, sourceId, postingDate, currency, originalAmount, openAmount, sourceDocumentNo}`; `sourceDocumentNo` is the display-only SD invoice number from a company-scoped port (null when unavailable). `customerId` required; filter `postedOnOrBefore` (inclusive); sort `postingDate` (default ascending) or `openAmount`, one field; paging. Only current-company receivables with open amount > 0. |

Errors: 401; 403 `COMMON.PERMISSION.DENIED`; 400 field errors (`customerId`, `sort`, `pageSize`).

## WU-FI-008b3b other payment expense account map API

`GET /api/v1/gl/other-payment-account-map` (VIEW) lists all current-company MD Expense categories, including inactive and unconfigured, with current account labels and usable status. `PUT /api/v1/gl/other-payment-account-map/{expenseCategoryId}` (EDIT) writes one FI mapping with version 0 for create or saved version for update; same account returns `changed=false`. 400 field errors, 401/403, 404 category, 409 version, and 422 category/account errors have ProblemDetails with traceId. Posted source snapshots are immutable. FI-OP-MAP-HTTP-001～006 exercise the contract with real HTTP/SQL.

WU-FI-008c1 client reads the existing `/api/v1/ap/other-payments` list and this map GET separately, respecting each permission. It parses `amount` from JSON text to preserve `decimal(19,4)` digits. No backend route changes in this slice.

WU-FI-008c2 browser uses the same authorized endpoints for one Draft create, versioned edit/delete, submit/withdraw and one category mapping PUT. The browser sends `amount` as an exact JSON decimal string; create/update HTTP DTOs accept decimal strings without binary64 conversion. A successful document write triggers a fresh detail GET and list GET. The mapping PUT uses the row's held version and the `changed` flag to choose success versus warning feedback. No migration or new route is introduced.

WU-FI-009a2 checkpoint: `ar_statement_manifest` is internal FI storage. No statement endpoint is exposed until source verification, `AR.STATEMENT.VIEW` authorization and cross-page fixed-set tests pass. BI presentation routes remain WU-FI-009b.

The internal `FiStatementManifestCodec` is available to the FI owner for verified movement JSON and SHA-256 round trips. It is not an API or a permission boundary; callers must reauthorize actor/company/customer and enforce expiry before `Read`.

`FiCustomerStatementSourceReader` is an internal SQL Snapshot-only FI source verifier. It is not registered as a route or public contract. The FI owner must supply current company, base currency and customer authority, then save its verified rows in the same Snapshot transaction before exposing a paged result.

WU-FI-009a2 owner checkpoint: `FiCustomerStatementOwner.CaptureAsync(customerId, from, through)` performs the Snapshot capture; `ReadAsync(manifestId, customerId, from, through, page, pageSize)` reauthorizes and pages the immutable saved set with precomputed running balances. FI Contracts now exposes `IFinanceCustomerStatementSource` with those two operations. Its response carries the manifest ID, inclusive range, saved base currency, capture/expiry time, all totals and line count, plus ordered movement identity, signed amount and running balance. The interface resolves to the same scoped FI owner, so BI cannot bypass the current FI grant or customer visibility. No HTTP route is registered; BI route, export, Swagger and UI belong to WU-FI-009b. FI-STMT-024 SQL profiling and the remaining field, status and error cases must pass before this contract is used by BI.

WU-FI-009a2 HTTP checkpoint (2026-12-04T12:29:08+08:00): FI exposes its accounting source at `POST /api/v1/ar/customer-statement-sources` (body `customerId`, `from`, `through`) and `GET /api/v1/ar/customer-statement-sources/{manifestId}` (same filters plus `page`, `pageSize`). Both require `AR.STATEMENT.VIEW`, call the scoped FI owner, and document 200/400/401/403/404/409/422/500. POST creates an immutable capture; GET only rereads its saved set. BI's presentation/export route remains WU-FI-009b. Real authenticated HTTP status/traceId tests are pending; the architecture route/permission test and Debug build pass.

WU-FI-009a2 HTTP checkpoint (2026-12-04T12:55:57+08:00): actual /openapi/v1.json exposes POST capture and GET saved-read with documented 200/400/401/403/404/409/422/500 responses. Real SQL/authenticated HTTP FI-STMT-017 rereads an unchanged empty manifest, rejects anonymous 401, cross-company 403, different actor 409 FI.STATEMENT.MANIFEST_INVALID, invalid pageSize 400 with field error, missing customer 404, and revoked grant 403; rejection leaves exactly one saved manifest. Customer UI errors remain WU-FI-009b.

WU-FI-009a2 Posted HTTP acceptance (2026-12-04T17:03:51+08:00): FI-STMT-008 exercises POST/GET over real Posted invoice evidence and requires GET to preserve the saved amount after a later posting, a fresh POST to include both amounts, role reassignment to return 409 and a narrowed Self scope to return 403. The integration project compiles; this SQL run was stopped for physical memory pressure and is deferred, so these results are not yet claimed.

WU-FI-009a2 Posted HTTP result (2026-12-25T23:16:27+08:00): the deferred FI-STMT-008 case above now passes over real HTTP and SQL Server. No route, field or error code changed.

## WU-FI-012a2 acquisition Draft API checkpoint (2026-12-08T04:55:05+08:00)

| Method | Route | Permission | Contract |
|---|---|---|---|
| GET | `/api/v1/fa/assets/{id}` | `FA.ASSET.VIEW` | Current-company card fields, status and version; Posted/Disposed cards include `posting` (`journalId`, `businessDate`, `amount`, `sourceVersion`) only when immutable FI acquisition source and committed GL source key agree. Draft and inaccessible/deleted cards reveal no posting. |
| POST | `/api/v1/fa/assets` | `FA.ASSET.CREATE` | Acquisition fields only; returns 201 Draft and Location. Company, base currency, status and audit are server-derived. |
| PUT | `/api/v1/fa/assets/{id}` | `FA.ASSET.EDIT` | Body `{version,draft:{assetCode,description,assetClassId,acquisitionDate,inServiceDate,cost,residual,usefulLifeMonths,sourceReference}}`; Draft/Rejected only. Code stays permanent. |
| POST | `/api/v1/fa/assets/{id}/submit` | `FA.ASSET.SUBMIT` | Body `{version}`; Draft/Rejected enters SYS `FA.ASSET`. Pending returns its round; zero-step approval posts GL and permanent FI source in the same transaction. Stale version 409, ineligible mapping/class/account/period 422. |
| POST | `/api/v1/fa/assets/{id}/withdraw` | `FA.ASSET.SUBMIT` | Body `{version}`; only the saved Pending round can be cancelled; card returns to Draft and clears its instance ID in the same transaction. |
| GET | `/api/v1/fa/asset-account-maps/{assetClassId}` | `FA.ACCOUNT_MAP.VIEW` | Current-company MD class mapping; an unconfigured class returns version 0 and null account IDs. Missing, deleted or foreign class returns 404. |
| PUT | `/api/v1/fa/asset-account-maps/{assetClassId}` | `FA.ACCOUNT_MAP.EDIT` | `{version,assetAccountId,clearingAccountId}` creates at version 0 or updates the saved version. MD Asset debit and Liability clearing credit must be active and postable; stale version 409, invalid class/account 422, malformed input 400. No GL write. |

Field validation returns 400 with individual field names; duplicate code and stale version return 409; noneditable state or changed asset code returns 422. Anonymous, missing permission and other-company IDs return 401/403/404 respectively. MD class and base currency are read only via their public contracts. The submit route capitalizes only a zero-step SYS approval; a configured final approval is handled in the SYS decision transaction. Pending flow, rejection, withdrawal and fault paths still need end-to-end verification before this work unit is complete.

## WU-FI-007b2b other collection income account map API

`OtherCollectionAccountMapController` (Swagger tag `FI - GL other collection account map`). `GET /api/v1/gl/other-collection-account-map` (`GL.OTHER_COLLECTION_MAP.VIEW`) lists every current-company MD Income category, including inactive and unconfigured, ordered by code: `OtherCollectionAccountMapRow(incomeCategoryId, incomeCategoryCode, incomeCategoryName, incomeCategoryActive, configured, version, incomeAccount{id, code, name, isActive, isPostable, isUsable}?, createdAt/By, updatedAt/By)`. `PUT /api/v1/gl/other-collection-account-map/{incomeCategoryId}` (`GL.OTHER_COLLECTION_MAP.EDIT`) body `{ version, incomeAccountCode }` creates at version 0 or updates the saved version and returns `{ row, changed }`; the same account returns `changed=false` without a new version. Errors are ProblemDetails with `errorCode` and `traceId`: 400 field map (`version`, `incomeAccountCode` blank or > 30), 401, 403 `COMMON.PERMISSION.DENIED`, 404 `FI.OTHER_COLLECTION_MAP.CATEGORY_NOT_FOUND`, 409 `FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT`, 422 `FI.OTHER_COLLECTION_MAP.CATEGORY_INVALID` (Expense category) and `FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID` with `field=incomeAccountCode` and `reason` `MD.ACCOUNT.NOT_FOUND`／`INACTIVE`／`NOT_POSTABLE` or `FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT`. No DELETE route. The row version is the GL `FI/OtherCollection` mapping version; Posted sources keep their snapshot. Roles: FINANCE both, MANAGER／VIEWER VIEW. FI-OC-MAP-HTTP-001～006.

WU-FI-007c1 client reads `/api/v1/ar/other-collections` (list) and `/api/v1/gl/other-collection-account-map` (GET) separately, respecting each permission; `amount` is parsed from JSON text to preserve `decimal(19,4)` digits. No backend route changes in this slice.

WU-FI-003e2 Draft contract (API implemented on the feature branch): `GET /api/v1/ap/purchase-credits/{id}` requires `AP.CREDIT.VIEW`; `POST /api/v1/ap/purchase-credits` requires `AP.CREDIT.CREATE` and returns 201; `PUT /api/v1/ap/purchase-credits/{id}` requires `AP.CREDIT.EDIT` and a version; `DELETE /api/v1/ap/purchase-credits/{id}?version=` requires `AP.CREDIT.DELETE` and returns 204. Client sends supplier ID, credit date, positive base-currency total, 1–1000 payable ID/amount lines and optional remark. Server owns company, currency, number, status and audit. GET returns current-company Draft including sorted lines and version. Invalid fields return 400 with field names; stale version/number returns 409; ineligible targets return 422 with line reasons; other-company or deleted document returns 404. If a create response is lost, an operator must check the permanent number in the authoritative store and GET the found ID before resubmission; this API currently has no number lookup or idempotency key for an unattended client. WU-FI-003e3 will specify SYS approval and posting routes. AP report routes must not expose Draft credits.

WU-FI-003e3a establishes only the internal committed source and allocation schema. No new HTTP route or permission is opened by this mapping. SYS submit/withdraw and final posting routes remain WU-FI-003e3b; no reader may infer a posted credit from Draft lines or an empty committed table.

WU-FI-003e3b: `POST /api/v1/ap/purchase-credits/{id}/submit` and `/withdraw`, both body `{version}` and permission `AP.CREDIT.SUBMIT`, return `{id,documentNo,status,version,approval,posting?}`. Submit allows Draft/Rejected; withdraw allows Pending. SYS approval can be Pending or immediately Approved/Posted; final approver uses the standard `/api/v1/sys/approvals/{instanceId}/approve` route. Posting receipt contains committed source ID, journal ID, base-currency total and payable allocations. The controller documents 403/404/409/422; malformed body is 400 and unexpected failure is 500 ProblemDetails with traceId. Missing map or account, changed base currency, ineligible supplier/payable or closed period refuses the whole transaction. The purchase-credit source remains internal; GET returns the document and saved Draft allocation lines, not a report view.

WU-FI-003e3c checkpoint: a base-currency change detected at final SYS approval returns 422 `FI.PURCHASE_CREDIT.BASE_CURRENCY_CHANGED` with an edit-and-save reason; the SYS approval remains Pending and no credit posting is committed.

WU-FI-009a3 supplier statement source (2026-12-10T16:23:31+08:00, ADR-260, BR-FI-174): `POST /api/v1/ap/supplier-statement-sources` (body `supplierId`, `from`, `through`, inclusive 1–366 days) captures one verified Posted AP movement set in a SQL Snapshot and returns page 1 (50 lines); `GET /api/v1/ap/supplier-statement-sources/{manifestId}?supplierId=&from=&through=&page=&pageSize=` (pageSize 1–200) rereads the saved capture. Both require company-wide `AP.STATEMENT.VIEW` and document 200/400/401/403/404/409/422/500. Response: `manifestId`, `from`, `through`, `baseCurrency`, `capturedAt`, `expiresAt`, `opening`, `charges` (Posted payables), `allocations` (payment write-off allocations), `closing`, `totalLines`, `page`, `pageSize`, `lines[]` (`lineId`, `businessDate`, `postingTime`, `postingSequence`, `movementKind` Charge/Allocation, `sourceModule` PUR/FI, `sourceId`, `journalId`, `signedAmount`, `runningBalance`). Errors: 400 named field (`supplierId`, `from`, `through`, `manifestId`, `page`, `pageSize`), 403 `COMMON.PERMISSION.DENIED`, 404 `FI.STATEMENT.SUPPLIER_NOT_FOUND`, 409 `FI.STATEMENT.MANIFEST_INVALID` / `FI.STATEMENT.BASE_CURRENCY_INVALID`, 422 `FI.STATEMENT.SOURCE_INCOMPLETE`. BI consumes `IFinanceSupplierStatementSource`; presentation and export are WU-FI-009b.

## WU-BI-001b FI report HTTP routes (2026-12-18T18:40:02+08:00, ADR-275)

**Implemented** by `FinanceReportsController` (Swagger tag "FI - Reports"). Every route is a GET under `/api/v1/fi/reports`.

| Route | Grants | Query |
|---|---|---|
| `ar-details` | `AR.DETAIL.VIEW` | `asOf`, `customerId?`, `includeZeroOpen=false`, `pageSize=50` (1–200), `continuationToken?` |
| `ar-details/export` | `AR.DETAIL.VIEW` + `AR.DETAIL.EXPORT` | same, `continuationToken` = exportToken or nextToken (required) |
| `ap-details` | `AP.DETAIL.VIEW` | `asOf`, `supplierId?`, `includeZeroOpen`, `pageSize`, `continuationToken?` |
| `ap-details/export` | `AP.DETAIL.VIEW` + `AP.DETAIL.EXPORT` | same, token required |
| `other-income-expenses` | `GL.OTHER_REPORT.VIEW` | `from`, `through` (≤366 days), `kind?` (`OtherCollection`／`OtherPayment`), `pageSize`, `continuationToken?` |
| `other-income-expenses/export` | `GL.OTHER_REPORT.VIEW` + `GL.OTHER_REPORT.EXPORT` | same, token required |

**Paging.** A page returns `{ page, includeZeroOpen (AR/AP), nextToken, exportToken }`. Omit `continuationToken` to start a new saved set (10-minute TTL). Repeat the same filters and page size with `nextToken` to read the same frozen set.

**Export.** An export returns `text/csv; charset=utf-8` with a UTF-8 BOM. The response sets:
- `Content-Disposition: attachment; filename=ar-detail-yyyyMMdd.csv` (other: `other-income-expense-from-through.csv`)
- `Content-Language`
- `X-Export-Row-Count`

Header titles follow Accept-Language (zh-Hant default, zh-Hans, en). The file is complete before any byte is sent. Each successful export writes one `SECURITY`/`EXPORT` audit row with the report code, filters and row count, never the token.

**Errors.** Every problem body carries `errorCode` and `traceId`.

| Status | Meaning |
|---|---|
| 401 | Anonymous request |
| 403 | Missing grant or non-company scope (`COMMON.PERMISSION.DENIED`) |
| 400 | `COMMON.REQUEST.VALIDATION_FAILED` on `continuationToken` (changed filters, page size or roles, a tampered token, an export token used for paging, or a missing export token) or on `pageSize`／dates |
| 404 | `FI.AR_DETAIL.CUSTOMER_NOT_FOUND`／`FI.AP_DETAIL.SUPPLIER_NOT_FOUND` |
| 409 | Expired or gone manifest |
| 422 | `*.SOURCE_INCOMPLETE`, `FI.OTHER_REPORT.RANGE_TOO_LONG`, base currency missing, or too many rows |
| 500 | `FI.REPORT.MANIFEST_INCONSISTENT` or `*.SOURCE_INVALID` |

The other-report grant prefix changed from `FI.` to `GL.` because FI owns only the GL/AR/AP/FA/CM/TAX prefixes. Seed: FINANCE holds all six grants; MANAGER／VIEWER hold the three VIEW grants.

WU-FI-010a3b1d page checkpoint (2026-12-19T14:59:07+08:00): `GET /api/v1/cm/cash-openings/{fundAccountId}` now also returns `approvalHistory` (every SYS round of document type `CM.CASH_OPENING`, newest first: status, submittedAt/by, steps with status, actor, time, comment) through the shared `IApprovalHistoryReader`, same shape as PUR orders. POST/PUT/submit/withdraw responses leave it empty; the page re-reads after each write. No other contract change.

WU-FI-010a3b2a read-source checkpoint (2026-12-19T15:07:02+08:00, ADR-284): no HTTP route yet. FI-internal `FiCashBookSource.ReadAsync(fundAccountId, from, through)` requires `CM.CASH_BOOK.VIEW` with company scope (403), resolves the account through MD `IFundAccountLookup` (404 `FI.CASH_BOOK.FUND_ACCOUNT_NOT_FOUND`), validates 1–366 inclusive days (400 `dateRange`/`fundAccountId`), and returns opening, debits, credits, closing and ordered lines with running balance and GL source identity. Named 422: `OPENING_MISSING`, `BEFORE_OPENING`, `UNSUPPORTED_CURRENCY`, `BASE_CURRENCY_MISSING`, `SOURCE_INCOMPLETE`, `OVERFLOW`, `TOO_MANY_ROWS`. WU-FI-010a3b2b adds the frozen manifest, page tokens, `GET /api/v1/cm/cash-book` and the FI Contracts read for BI-010b.

WU-FI-010a3b2b cash book API (2026-12-19T15:17:05+08:00, ADR-285): `GET /api/v1/cm/cash-book?fundAccountId={id}&from=yyyy-MM-dd&through=yyyy-MM-dd&pageSize=50&continuationToken=` under `CM.CASH_BOOK.VIEW` (company scope). Response `FinanceCashBookPage`: `companyId`, `fundAccountId`, `fundAccountCode`, `fundAccountName`, `fundAccountActive`, `baseCurrency`, `from`, `through`, `openingEffectiveDate`, `opening`, `debits`, `credits`, `closing` (whole range), `pageNumber`, `pageSize`, `totalRows`, `lines[]` (`journalLineId`, `journalId`, `businessDate`, `postedAt`, `sourceModule`, `sourceType`, `sourceId`, `accountCode`, `debit`, `credit`, `runningBalance`), `nextToken` (null on last page) and `expiresAt`. Omit the token for a fresh first page (new SQL Snapshot, saved as `ar_report_manifest` kind `CashBook`, 10-minute TTL); continuations repeat `fundAccountId`, `from`, `through`, `pageSize`. Errors: 400 `fundAccountId`/`dateRange` (1–366 days)/`pageSize` (1–200)/`continuationToken` (`FI.REPORT.TOKEN_INVALID`, malformed, tampered or mismatched binding); 401; 403 `COMMON.PERMISSION.DENIED`; 404 `FI.CASH_BOOK.FUND_ACCOUNT_NOT_FOUND`; 409 `FI.CASH_BOOK.MANIFEST_EXPIRED`; 422 `FI.CASH_BOOK.OPENING_MISSING`, `BEFORE_OPENING`, `UNSUPPORTED_CURRENCY`, `BASE_CURRENCY_MISSING`, `SOURCE_INCOMPLETE`, `OVERFLOW`, `TOO_MANY_ROWS`; 500 `FI.CASH_BOOK.MANIFEST_INCONSISTENT`. FI Contracts: `IFinanceCashBookSource.ReadPageAsync(FinanceCashBookQuery)` returns the same page for BI-010b (no FI table access).
