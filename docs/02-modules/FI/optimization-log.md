# FI optimization log

## 2026-12-20T11:19:59+08:00 — WU-FI-SETL-629-RESPONSIVE navigation follow-up

The 6.29 filter form sends keyword, status and dates to the list API, but its browser URL does not reflect the filters, page, sort or open detail. Reloading and sharing the page therefore lose the view state. This is a P3 navigation improvement recorded as `WU-FI-SETL-629-URL` for the second phase, when new tests are permitted. The present narrow-layout review fixed the missing sideways-scroll hint and split Search/Reset controls; temporary keyboard/API query checks and the existing list E2E passed. No additional optimization was attempted under the first-phase rule.

## 2026-12-19T19:53:26+08:00 — WU-FI-OC-604-EMPTY-HINT stale settlement unit tests

The full frontend run failed 54–152 tests across 4–11 unrelated files, with a different set each run; each file alone passed. Baseline (changes stashed) reproduced it with collection-settlement.spec.ts and payment-settlement.spec.ts alone. Cause: commit 9cff310d made a refused submit with line errors read the settlement detail to label lines by invoice number, but FI-SETL-UI-007 and FI-PSET-UI-007 never handled that GET. `HttpTestingController.verify()` in afterEach threw, TestBed was not reset, and every later file in the same Vitest worker failed with "Cannot configure the test module…". Fix: both tests now expect the detail read — the collection test checks the receivable #id label before it returns and the invoice number after; the payment test checks that a 404 keeps the payable #id with no new error and that a later read shows the invoice number. No product code changed; full run 1716/1716.

## 2026-12-19T14:02:34+08:00 — WU-FI-UX-SPOT-630 screenshot probe

The first 500 screenshot probe failed because the rejected settlement initially contained a receivable with zero open balance. Local validation prevented the PUT, so the expected error banner never appeared. The existing E2E scenario reproduced the failure; moving the route mock and capture after the scenario selects a receivable with 800 open made the PUT and 500 banner observable. The targeted case then passed 1/1, including the later 422, successful save, 409 and read-only checks. No product defect or product-code change was found. First-phase rules paused new standalone tests.

## 2026-12-18T04:19:47+08:00 — WU-FI-003e3c atomic rollback acceptance

Three targeted SQL INSERT failures at the source, allocation and Posted audit write each produced an HTTP 500 and left the full-row SHA-256 snapshots of ten SYS/FI/GL/AP/audit tables unchanged. Removing each trigger and retrying the same credit posted once with a balanced 25.0000 journal. No product defect or optimization change was found. The temporary probes were removed. Debug build had zero warnings/errors; frontend production build passed. The first-phase rule paused new automated tests.

## 2026-12-18T00:43:31+08:00 — WU-FI-003e3c live race and replay checkpoint

The live Development API race on one 2100.0000 payable produced one 1575.0000 Posted credit and one 422 rejected submit; locked balance reread left 525.0000. The winning credit's original and current version replays returned 409 and 422 respectively, with one source, allocation and balanced GL journal after both. No product change was indicated. The first Debug solution build overlapped the live API process and failed with file-lock MSB3027 errors; after stopping the API, the fresh single-node build passed with zero warnings/errors. SQL write-fault injection remains for the next continuation.

## 2026-12-18T00:30:59+08:00 — WU-FI-003e3c static replay review

The authorized submission path locks the current-company, nondeleted credit row before loading its EF-tracked document and checking version and Draft/Rejected status. The shared EF filters constrain that read by company and soft deletion. Final posting takes the supplier lock and ascending payable locks, then rereads open balances before GL/FI/AP writes. No code defect was established by this inspection. The SQL memory gate passed once; the Debug solution build passed with zero warnings/errors. These observations do not establish FI-AP-CREDIT-033 replay/concurrency or FI-AP-CREDIT-034 injected rollback behavior, which still require real HTTP/SQL probes. The first-phase rule pauses adding automated tests.

## 2026-12-17T23:46:08+08:00 — WU-FI-003e3c verification checkpoint

The existing posting service locks the supplier and then payable IDs in ascending order inside the SYS transaction, checks current payable amounts, writes the GL journal, immutable FI source and allocations, reduces open AP, and commits with the SYS decision. Review found a missing actionable reason when a saved credit's currency differed from the current base currency at final approval. The final check now returns `FI.PURCHASE_CREDIT.BASE_CURRENCY_CHANGED` before the target-validation error, preserving rollback. A single SQL memory gate passed; the Debug solution build had zero warnings/errors and the existing purchase-credit HTTP/SQL class passed 21/21. Read-only SQL confirmed two posted sources each allocated 25.0000, with exact Dr 2141/Cr 5101 lines at 25.0000. Transaction-wrapped UPDATE/DELETE attempts against committed source/allocation rows were all rejected (51026/547), with original amounts unchanged. Concurrent claims, replay and injected source/allocation/audit failures were not exercised; WU-FI-003e3c remains open. MASTER_PROMPT §14's first-phase sprint rule pauses new automated tests. No migration was added.

## 2026-12-17T23:34:45+08:00 — WU-FI-003e3b blocked retry and closure

The targeted `FI_AP_CREDIT_018` process initially produced no output during build; process inspection found a `dotnet test` parent with seven MSBuild child nodes, before the test host started. Cancelling that attempt and running a single-node Debug build with disabled build servers completed in 43 seconds with zero warnings or errors. A fresh `--no-build` run of the purchase-credit HTTP/SQL class passed 18/18, including USD document currency with TWD base currency rejection and FI-AP-CREDIT-029–031. The earlier HTTP pre-controller stall did not recur on this branch, which includes the subsequent SYS approval-handler resolution fix; this run does not establish that the MSBuild node count caused the earlier HTTP stall. No product or test code was changed. Backend full suite completed 4,958/4,959; its only failure was the already deferred FI_STMT_024 fixture violating the posted-receipt unapplied-balance SQL rule. The seven formerly failing SD GROUP BY cases passed. The purchase-credit work unit is verified; 003e3c still owns replay, concurrent claims, fault injection and exact GL-line assertions. The feature branch cannot merge to main while the full suite fails.

## 2026-12-15T18:29:39+08:00 — WU-FI-003e3b third integration diagnosis

The `FI_AP_CREDIT_018` real HTTP/SQL fixture completed database rebuild, three payable origins, login and pre-request snapshot. A bounded POST to create a Draft with a disabled supplier timed out after 30 seconds. Tagged temporary probes showed the POST passing authentication, rate limiting, IP whitelist, company access and authorization middleware, but never entering `PurchaseCreditsController.Create`; therefore `ValidateTargetsAsync` and the supplier rule were not reached. There was no test PASS. The candidate of eager `PurchaseCreditSubmissionService` resolution was tested by resolving it only for submit/withdraw actions; the same POST still timed out, so this is not an established fix. MVC controller activation, model binding and endpoint dispatch remain to distinguish; obtain managed thread stacks, ThreadPool counters and SQL session/connection-pool state at the stall. The temporary middleware, controller, service, test probes, 30-second test wrapper and action-resolution change were all removed. The existing committed USD document-currency check and regression remain untouched and unverified. This is the third unsuccessful 003e3b attempt, recorded as BLOCKED; do not merge the branch or claim the approval-posting work unit complete.

## 2026-12-15T06:17:51+08:00 — WU-FI-003e3b approval posting review and verification checkpoint

Reviewed the SYS callback and zero-step path against the joined GL transaction: both use the same FI approval posting method, shared supplier then ascending payable locks, a locked-balance reread, current purchase-invoice account map, one permanent source and allocation set, and one commit. A failed map check in both paths returns 422 and leaves the SYS round, document version, GL and AP untouched. Three real HTTP/SQL tests (FI-AP-CREDIT-029–031) each passed when run individually before the subsequent test-host stall; Architecture 2,678/2,678, DocGen 22/22 and Debug build with zero warnings/errors passed. Full backend run showed the three unit projects passing, but integration execution stopped producing output; the process CPU remained flat and SQL DMV showed no active test request, so the run was interrupted without claiming an integration or full-suite result. Repeated targeted runs likewise stalled after test-host start. SQLCMD could query `myerp_test`; the stall has no established cause or tight repro yet, and no test was weakened.

Code inspection found that Draft preflight supplied a payable's base currency to the pure rule, allowing a USD invoice with a TWD base currency to appear eligible for a TWD-only credit. Draft and final approval now supply the payable's document currency. A matching real SQL regression was added to FI-AP-CREDIT-018 but has not completed because of the test-host stall. The verified implementation remains on the feature branch; rerun that targeted regression and FI-AP-CREDIT-029–031 before closing this work unit, then the full Draft class and backend suite. The seven established SD currency GROUP BY failures and deferred FI_STMT_024 still prevent merging to main.

## 2026-12-15T00:58:04+08:00 — WU-FI-003e2 final Draft boundary review

Reviewed the 1,000-line validation and timeout recovery boundary. The new real SQL fixture creates 1,000 distinct Posted payable origins in four batches, avoiding 4,000 per-row SaveChanges calls; the HTTP assertion checks the permanent number, all 1,000 distinct returned and stored lines, exact total, unchanged payable open amounts and unchanged GL/AP snapshot. The lost-response test deliberately discards a successful post-commit HTTP response, looks up the committed permanent number and confirms the saved Draft via GET before deciding not to resubmit. Both targeted cases and the full Draft HTTP class (18/18) passed. No product-code change was needed. This is a deterministic transport simulation; the current API has no public lookup-by-number or request idempotency key, so a future interactive client needs a separate recovery contract before automatic retry is safe. Full backend verification on 2026-12-15T01:14:19+08:00 was 4,943 passed / 10 failed: the seven established SD currency GROUP BY cases, deferred FI_STMT_024 fixture, and two load-dependent OtherReceipt SQL deadlocks. No merge to main was attempted.

## 2026-12-15T00:27:07+08:00 — WU-FI-003e2 Draft acceptance checkpoint

Reviewed the four independent permission gates and editable status check. Added real HTTP/SQL cases for denied VIEW/CREATE/EDIT/DELETE, and Pending/Approved/Posted edit/delete refusal with unchanged AP balance. Added field-level 400 boundary cases for empty lines, zero/five-decimal/overflow amount, missing business date, total mismatch and 501-character remark, plus accepted 500-character remark. Both targeted cases and the whole settlement Draft class (12/12) passed; Debug solution build has zero warnings/errors. No product defect appeared in these paths. Negative and 1001-line HTTP boundaries, rejected-state edit, inactive/foreign-currency supplier, atomic line replacement failure, number reuse/races and injected rollback remain open; this work unit stays in progress.

## 2026-12-14T19:57:27+08:00 — WU-FI-003e2 schema checkpoint

Reviewed the new credit Draft model against the payment settlement model. EF migration scaffolding initially emitted an empty migration because the FI module had not registered the new `IModuleDbModel`; registration and regeneration fixed that. The generated migration's literal index arrays triggered CA1861, so the standard EF-generated-array suppression was added to that migration only. Real SQL schema test first failed for missing tables and then passed 1/1. Company ID participates in both line foreign keys and all uniqueness keys, while no cross-module supplier FK was introduced. API, permissions, number rule, input validation, audit transaction and rollback still need implementation and acceptance before 003e2 can close.

## 2026-12-09T08:03:58+08:00 — WU-FI-012a2 closed GL period review

Reviewed the SYS final approval transaction and FI joined GL rejection path. A real authorised HTTP/SQL test closes the acquisition period after submission, expects named 422 with traceId, and checks that the Pending card and SYS version, permanent source count, GL journal count and audit count remain unchanged. Reopening the period permits the same approval version to post one source and two GL lines. The path passed without product changes. Mapping changes, injected GL/audit faults, AP clearing and full-table summaries remain open.

## 2026-12-09T07:32:08+08:00 — WU-FI-012a2 configured approval SQL review

Reviewed the FI submission transaction, SYS final callback and joined GL write against BR-FI-094 and REQ_F4115.15.2. The existing handler uses the saved approval instance ID and caller transaction. Added real authorised HTTP/SQL regressions for a two-step flow, withdraw and resubmit, a stale cancelled round, final approval replay, rejection without a source, and an inactive MD class at final decision. The first step leaves GL untouched; final approval writes one permanent source and two journal lines. A final decision rejected for inactive class preserves the Pending SYS version, FI card, source, GL and audit count; reactivating the class permits the same decision version to succeed. The new cases passed without product changes. Review found no defect in these paths. Double-client final-decision races, closed period, mapping changes, AP source, injected GL/audit failures and full-table atomicity remain open.

Full backend validation on 2026-12-09T07:46:24+08:00 was 4600 passed and 8 failed. Seven failures are the previously recorded SD movement report SQL `GROUP BY` defect. The eighth is the deferred `FI_STMT_024_SingleSettlementWithTwoThousandTwoHundredFiveReceivablesIsAtomicAndBounded`: its test data save at `FiStatementStoreTests.cs:88` raises `A posted FI collection receipt starts fully unapplied.` This run gives a red signal, but the 12m49s whole-suite command is not a tight diagnosis loop. Under `diagnosing-bugs`, no causal hypothesis or fix is claimed. That separate deferred verification remains for FI module closeout or explicit instruction; this asset acquisition unit did not change the statement or receipt code.

## 2026-12-09T07:19:45+08:00 — WU-FI-012a2 SYS workflow caller checkpoint

Review found that the asset card did not retain the SYS approval round, so a delayed callback could act on a later Pending submission. Added a positive persisted approval instance ID, a round guard, a scoped SYS result handler with deferred posting resolution to avoid the MD/workflow dependency cycle, and authorised submit/withdraw routes. A zero-step approval invokes posting before commit. The first guard test build was red (missing `VerifyDecision`); after implementation Architecture passes. Real HTTP/SQL confirms both zero-step capitalisation with one permanent source and two GL lines, and missing-map 422 rollback across the card and SYS round. The first rollback test expected a string status although the existing API serialises the enum as a number; corrected the assertion without changing product behaviour. Existing permission catalogue expectations were extended for the new submit grant. Configured multi-step SYS approval, withdrawal, concurrency, AP clearing and injected faults remain unverified; this work unit stays open.

## 2026-12-09T07:06:05+08:00 — WU-FI-012a2 asset approval posting service checkpoint

Review found the prior request factory and mapping-version source had no transaction owner invoking them. Added a caller-transaction service that rechecks the MD class and mapped accounts, fixes the Approved source version, posts through joined GL, and saves the immutable FI source and Posted card. Scope is cleared after the GL call; an Unchanged result is a source conflict. Rejection or fault raises an exception for caller rollback. Compile-red CS0103, targeted 4/4 and Architecture 2523/2523 pass; SDK 11 with analyzers disabled built Debug with zero warnings/errors. The service is not yet called by a SYS approval handler, and its SQL path has not been tested.

## 2026-12-09T02:47:27+08:00 — WU-FI-012a2 SYS response identity boundary

- Problem: a submission caller could change the wrong asset state if it trusted a SYS result for another document, asset, or withdrawal state.
- Change: added a reusable guard for the instance ID, document type, asset ID and allowed states; an invalid result raises a named 409.
- Effect: focused tests 6/6 passed. The guard is not yet connected to the submission service, so the transaction path is not claimed as protected. Review found no new database write or cross-module table access.

## 2026-12-09T02:37:40+08:00 — WU-FI-012a2 acquisition source fingerprint checkpoint

Reviewed the SYS final-decision transaction, FI joined GL posting path and saved asset/source schema before connecting capitalisation. A saved acquisition needs a deterministic digest that covers company, card identity, source version, dates, class, amounts, currency and reference. Added length-prefixed invariant UTF-8 SHA-256 encoding; this avoids delimiter ambiguity and produces the uppercase 64-character value required by the permanent source table. A unit test first failed at compilation, then passed for repeated input and changes to cost, reference and version. Architecture 2510/2510 and Debug build passed. The full integration run was stopped after the existing SD report GROUP BY SQL error appeared; no full-suite pass is claimed. The result does not itself post or approve an asset. Final approval must still lock and recheck the saved card, MD class/accounts, mapping, Open period and GL source in one transaction. The helper has no I/O or side effects.

## 2026-12-09T02:24:42+08:00 — WU-FI-012a2 map state, race and fault review

Reviewed the authorized mapping service against BR-FI-094a. Real SQL/HTTP checks found the existing MD account eligibility reasons, row-lock/version conflict and global 500 handler behaved as designed; no product change was needed. Added three regression cases, each passed 1/1, with unchanged company asset/GL/audit counts for rejected requests and exactly one audit increment for the winning edit. The failure response carries traceId without internal exception text. Final SYS approval still needs transaction-level source and account revalidation; no posting claim is made here.

## 2026-12-09T02:11:23+08:00 — WU-FI-012a2 account map rejection checkpoint

Reviewed the MD public account lookup and FI mapping write boundary. The real SQL/HTTP case first expected a foreign-company account reason, then showed that MD intentionally hides it as a missing account; the test now asserts the public result. Anonymous, split permissions, foreign class, inactive class and missing/foreign account rejections leave the map unconfigured and company asset/GL/audit counts unchanged. Targeted integration 1/1 passed after that correction; Debug integration build had zero warnings and errors. No product change was necessary. Input 400, injected 500, other account states, simultaneous map writers and final approval posting remain open.

## 2026-12-09T02:04:37+08:00 — WU-FI-012a2 account map HTTP verification checkpoint

Reviewed the saved mapping's version path against BR-FI-094a. The authorized real SQL/HTTP case confirmed version-zero creation, an identical PUT preserving the version, and stale PUT returning the named 409 with traceId. Reread and company GL count remained unchanged. No product change was needed for these paths. Build was zero-warning; targeted integration 1/1 passed. The direct xUnit executable was used because SDK 10.0.301 is unavailable and SDK 11 does not accept this project's MTP `dotnet test --project` arguments. Permissions, invalid related records, simultaneous writers and injected failure are still unverified.

## 2026-12-09T01:59:10+08:00 — WU-FI-012a2 account map API checkpoint

Added current-company GET/PUT for one permanent FI asset-class map. Review found that the new VIEW/EDIT permissions changed the exact FI permission catalogue, so the architecture seed-role expectations were extended: FINANCE has both actions, MANAGER/VIEWER only VIEW. The deterministic full ArchitectureTests run first failed on that mismatch and passed after correction. Input validation was compile-red before implementation, then 5/5 passed. Debug architecture project build had zero warnings/errors. No real SQL or HTTP map request has been run in this checkpoint; version races, error responses and posting remain open. SDK 10.0.301 is absent; SDK 11 built net10 with analyzers disabled.

## 2026-12-09T01:52:21+08:00 — WU-FI-012a2 MD account read checkpoint

Review found that the previous pure mapping rule had no caller reading the saved account IDs through MD's public contract. Added `FixedAssetAccountResolver` using sequential `IChartOfAccounts.FindByIdAsync` reads on the scoped DbContext, then applied the existing FI reason order. The resolver does not query `md_account` or write GL. Missing, inactive, foreign-company, non-postable and wrong-type cases now pass 11/11; ArchitectureTests pass 2504/2504. Final approval must still call the resolver inside its transaction and reject before any Posted write. SDK 10.0.301 remains absent; SDK 11 built net10 with analyzers disabled.

## 2026-12-08T21:51:50+08:00 — WU-FI-012a2 account mapping SQL checkpoint

Real SQL first failed because `fa_asset_account_map` was absent. The new FI table reserves one company/class pair without a cross-module MD foreign key. Review found that a simple unique index would allow delete/recreate and version reuse, so the migration adds a trigger rejecting deletion, identity changes and non-increasing versions. The SQL test covers same-company conflict, independent company rows, rollback rejection, valid version increment and deletion rejection. Targeted integration 1/1 and Architecture 2493/2493 pass; the `myerp` migration is applied with no pending model changes, and connected DocGen reports 0 Error/613 Warning. The table is not yet read by approval; MD account validation, authorised maintenance, AP clearing and atomic GL posting remain in this work unit. SDK 10.0.301 is absent; SDK 11 built net10 with analyzers disabled.

## 2026-12-08T21:42:09+08:00 — WU-FI-012a2 FI account mapping rule checkpoint

The FI class mapping requires two MD account snapshots, with asset debit restricted to an active postable Asset account and acquisition clearing credit to an active postable Liability account in the card company. A pure FI rule now emits distinct missing, foreign-company, inactive, non-postable and wrong-type reasons before posting. Red compile failed on missing types; targeted 8/8 and ArchitectureTests 2493/2493 passed after implementation. Review: the rule has no MD database dependency or write path, and checks the debit side first for deterministic errors. SQL mapping storage/version, approval wiring, AP settlement, transaction rollback and replay remain open; SDK 10.0.301 is absent, so SDK 11 with analyzers disabled supplied this checkpoint's build.

## 2026-12-08T21:37:08+08:00 — WU-FI-012a2 acquisition posting read boundary review

Reviewed the FI acquisition source query against three inconsistent GL source identities and an outside-company reader. All three mismatches return an empty posting link; the foreign reader gets 404. The first test attempted to update a committed GL source key and correctly hit its immutability trigger. The fixture now saves mismatched evidence before commit. Targeted real SQL test 1/1 and Debug build with SDK 11/analyzers disabled passed; production code did not need change. FI account mapping, SYS final approval, AP handling, rollback and replay remain open.

## 2026-12-08T21:19:52+08:00 — WU-FI-012a2 Draft field boundary review

Added authenticated real HTTP/SQL checks for seven invalid Draft fields. Every POST returns 400 with its own field name and traceId, without changing company asset, GL or audit counts. The existing validation rules already enforce the limits; no product code changed. Targeted test 1/1 and the Draft HTTP class 5/5 passed. SDK 10.0.301 remains unavailable; SDK 11 built the net10 tests with analyzers disabled. Mapping, acquisition source read, SYS approval and joined GL posting remain outstanding.

## 2026-12-08T21:13:42+08:00 — WU-FI-012a2 concurrent Draft edit review

Added authenticated real HTTP/SQL coverage using two clients that submit the same saved version. One PUT succeeds, one returns `409 COMMON.CONCURRENCY.CONFLICT` with traceId; reload matches the winner, version and audit increase exactly once, and GL stays unchanged. The existing `UPDLOCK, HOLDLOCK` and version check required no product change. The first test expectation used the wrong common error code, then the corrected test and all four Draft HTTP cases passed. SDK 10.0.301 is still missing; SDK 11 built net10 with analyzers disabled, so full pinned-SDK verification remains open. Mapping, source lookup, final SYS approval and atomic GL posting remain outstanding.

## 2026-12-08T21:00:46+08:00 — WU-FI-012a2 deleted-code HTTP review

Added a real authenticated HTTP regression for reusing an asset code after the Draft is soft deleted. The permanent SQL unique index and service conflict mapping already return `409 FI.ASSET.CODE_DUPLICATE` with a traceId; company asset, GL and audit counts remain unchanged. Targeted integration test 1/1 passed, so no product change was needed. The pinned SDK 10.0.301 remains unavailable; SDK 11 compiled the net10 test with analyzers disabled and `global.json` was restored. Concurrent edit, 500 injection, mapping and final approval posting remain open.

## 2026-12-08T20:54:13+08:00 — WU-FI-012a2 Draft HTTP state and class review

Added a real SQL/authenticated HTTP regression for inactive and soft-deleted MD classes, Posted card edit, and soft-deleted Draft read/edit. Each rejection leaves company asset, GL journal and audit counts unchanged. The existing class test now passes 2/2; the service needed no product change. The pinned .NET SDK 10.0.301 is unavailable in the current shell, so the integration project was compiled using SDK 11.0.100 with analyzers disabled to avoid SDK 11-only CA2026 errors in unchanged files; the net10 test executable then ran directly under .NET 10.0.15. This is a targeted verification, not a full SDK-10 solution build. Remaining boundaries include soft-deleted code reuse, traceId/500, concurrent edit, mapped accounts and final approval posting.

## 2026-12-08T05:05:06+08:00 — WU-FI-012a2 Draft read and state boundary

The real SQL service test first showed `GetAsync(0)` returning 404 instead of a named field error. The service now rejects nonpositive IDs after authorization with `RequestValidationException`, matching the edit boundary. Added Pending/Posted edit rejection and soft-deleted Draft read/edit rejection; all leave GL unchanged. The first deleted-row fixture failed `ck_fa_asset_deleted` because it omitted `deleted_at` and retained Posted status; corrected the fixture to use a deleted Draft with a fixed timestamp. Targeted integration test 1/1 and Debug solution build with zero warnings/errors pass. Authenticated HTTP 401/403/404/400/409/422/500, audit unchanged, mapping, final approval and capitalisation remain open.

## 2026-12-08T04:22:29+08:00 — WU-FI-012a2 MD class error boundary review

Added real HTTP/SQL regression coverage for blank, invalid and oversized class codes; blank and oversized names; invalid page, page size and sort; and an invalid update that must leave the saved name, active state and version intact. Two independent clients concurrently creating the same company/code yield exactly one Created row and one named duplicate conflict. The three targeted integration tests pass. Review found the existing service validation and SQL unique constraint already satisfy these cases, so no product code changed. A forced 500 with traceId and UI timeout handling remain to be tested; no FI Draft or GL effect is claimed.

## 2026-12-08T04:16:48+08:00 — WU-FI-012a2 MD class HTTP checkpoint

Review: The MD route has distinct VIEW, CREATE and EDIT grants; class code stays immutable, inactive rows remain searchable, and DELETE is unavailable while FI reference protection is absent. A real HTTP/SQL regression now covers anonymous, grant and company denial, normal create/edit, duplicate code, stale version and inactive list. The test fixture initially disposed its request before TestServer read the body; awaiting `SendAsync` within the request lifetime fixed that fixture error. The expected duplicate error code and unsupported DELETE status were aligned with the observed API contract (`MD.ASSET_CLASS.DUPLICATE_CODE`, 405). Targeted integration test 1/1 passed. No product code changed; invalid field HTTP, concurrent create, UI and FI Draft/posting remain.

## 2026-12-08T04:06:37+08:00 — WU-FI-012a2 MD class maintenance API checkpoint

The previous uncommitted `AssetClassService` and SQL test were completed with DI registration and a permission-gated list/create/update route. Review withheld delete because FI asset references lack a cross-module usage guard and delete/write lock. The first SQL test failed at update with a version conflict: its local DbContext lacked the production audit/version interceptor, so a newly inserted row retained version 0. The test now uses `AuditSaveChangesInterceptor` and saves the original version before update. The targeted SQL class is 3/3, Architecture 2485/2485 and Debug solution build has zero warnings/errors. HTTP permission/error cases, maintenance UI and FI Draft/posting are still outstanding; the existing BI/SD full-suite failure is not retested here.

## 2026-12-08T00:12:17+08:00 — WU-FI-012a2 MD class read boundary review

The existing FI Draft rule accepted a caller-supplied class snapshot but MD had no asset-class source or public lookup. Added MD-owned `md_asset_class`, unfiltered company/code uniqueness, and `IAssetClassLookup`; FI can now fetch a scoped, live class without reading MD tables. A foreign or deleted class returns null, an inactive class remains visible for a specific rejection, and missing company context fails closed. The integration tests first failed compilation because the model and service did not exist, then passed 2/2 after implementation. Review found the generated migration's inline index arrays triggered CA1861; replacing them with static fields restored the zero-warning build. No class maintenance endpoint, FI Draft command or GL posting was implemented, so no capitalisation success is claimed. Architecture 2485/2485, connected DocGen 0 Error/613 Warning, and formal `myerp` migration Up passed. Existing deferred BI/SD full-suite failures are not retried here.

## 2026-12-08T00:02:27+08:00 — WU-FI-012a2 concurrent source identity review

The first source schema checkpoint proved sequential uniqueness but did not prove behavior across two SQL sessions. A new real-SQL test commits its card and journal prerequisites, holds the first source insert uncommitted, then opens a second connection to insert the same source. The second session waits until the first commits, receives SQL unique-key error 2601/2627, and one source remains. Review found a scheduling false-positive risk in checking `Task.IsCompleted` before the second worker had started; the test now signals after opening its connection. Targeted 1/1 and source class 14/14 passed. This is storage protection only; authorised Draft entry, MD contracts, approval posting and product replay remain open.

## 2026-12-07T23:55:30+08:00 — WU-FI-012a2 acquisition source rejection review

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 來源 identity CHECK 與軟刪保留鍵只有結構證據，缺少實際拒絕斷言。 | 前一檢查點只驗指紋、類型、外公司 FK 和一般重複。 | 對公司、資產、來源、來源版本、傳票與行版本六種零值逐一插入，並在資產軟刪後重試相同來源鍵。 | 真實 SQL 來源類別 13/13；每個零值都命中 identity CHECK，軟刪後仍命中永久唯一索引。 |

審查未發現需修改的產品碼；雙連線競態、受權入口及過帳服務仍屬此工作單元。

## 2026-12-07T23:40:01+08:00 — WU-FI-012a2 acquisition source storage review

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 同一交易內先驗 UPDATE 再驗 DELETE 可能只命中已被回滾的零筆資料。 | SQL trigger 的 THROW 可使該測試交易不再保留先前插入的來源。 | UPDATE 與 DELETE 各自從新交易建立有效來源；檢查命中一筆後再嘗試變更。 | 兩種不可變操作各有獨立真實 SQL 斷言，定向 3/3。 |
| 產生的 migration 固定欄位陣列觸發 CA1861。 | EF 產生碼在此專案視分析規則為錯誤。 | 將欄位陣列提升為 `static readonly`。 | Debug 解決方案建置 0 警告／錯誤。 |

本檢查點只交付永久來源結構；服務、SYS 最終審批、MD 驗證與 GL 資本化仍在同一工作單元待完成。

## 2026-12-07T19:01:37+08:00 — WU-FI-010a2o1 other payment cash leg review

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 已過帳其他付款有 GL 現金側貸方，FI 資金帳卻沒有可追溯分錄。 | 原過帳只保存 `ap_other_payment_source` 和 Posted 單據。 | 在原呼叫者交易讀已建立的 journal 與第 2 條 GL 行，核對日期、幣別、金額和貸方後，同次保存 fund ID、GL account/line、source key 及原過帳時間；異常回滾。 | FI-CASH-025 真實 SQL 先紅（預期 1、實際 0）後綠；付款相關整合 77/77、Architecture 2473/2473、DocGen 22/22、Debug 建置 0 警告／錯誤。 |
| 重放與失敗路徑可能重複或留下孤立現金行。 | 現金投影需要跟永久來源鍵和原交易同生命週期。 | 補呼叫者回滾、來源衝突、外公司拒絕、併行重放、鎖逾時的現金行數斷言；AP 四表驗零新增。 | 同主張只保留 1 行，拒絕及回滾保留 0 行；沒有把其他付款當成 AP 核銷。 |

Review found no additional product optimization that can be made without a new source contract. The known BI/SD GROUP BY full-suite failures remain in deferred verification; this work unit does not claim a full backend pass.

## 2026-12-04T17:52:46+08:00 — WU-FI-009a2 pagination and validation order review

The owner rejects negative page extremes and page-size extremes before MD or manifest access. Five cases with simultaneous invalid inputs fix the documented first-field order; the current grant still precedes field validation. No product change was needed. Targeted owner tests 25/25 and full ArchitectureTests 2473/2473 passed. A large positive page with an existing saved manifest, HTTP date binding and the fifteen-table read-only SQL comparison remain unverified; no completion claim is made.

## 2026-12-04T17:47:20+08:00 — WU-FI-009a2 saved-page date boundary review

The saved-page owner validates date fields before MD customer and manifest lookup. Four new offline cases cover missing start/end, reversed range and a range beyond 366 days, asserting the exact field error. The first method-name filter selected zero tests, so validation used the owner class filter (17/17) and the full Architecture suite (2465/2465). No product logic changed. Real HTTP model binding and the fifteen-table FI-STMT-019 no-mutation comparison remain deferred; neither is claimed as passed.

## 2026-12-04T17:40:54+08:00 — WU-FI-009a2 saved-page read review

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 已存頁 GET 驗證 manifest 後再次查詢同一列，比對日期使用第二次讀取。 | store 只回傳解碼結果，owner 為了日期再查一次；兩次讀取增加 SQL 往返及中途狀態差異的窗口。 | store 同時回傳已授權、已驗 SHA 的記錄與結果；owner 用該筆記錄比對日期及分頁。 | FI 與 ArchitectureTests 單工序建置 0 警告／錯誤，owner 邊界 13/13。真實 SQL 十五表不變性仍 deferred，未宣稱通過。 |


## 2026-12-04T17:15:37+08:00 — WU-FI-009a2 year-end rule regression

FI-STMT-005 now asserts that Dec 31 is opening, Jan 1 and Jan 31 are included in the period, and Feb 1 is excluded from both lines and totals. The first compile reported CA1861 for inline expected arrays; moving them to static readonly fields resolved the analyzer error without changing the assertion. Targeted FI-STMT-005 2/2, FI-STMT-006 12/12, and Architecture 2461/2461 passed. Review found that owner field validation is covered offline, while malformed or missing HTTP date text still requires model-binding verification; no product code changed. Existing Posted HTTP and 2,205-allocation SQL runs remain deferred.

## 2026-12-04T12:49:03+08:00 — WU-FI-009a2 HTTP failure boundary checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| FI 來源 HTTP 的範圍衝突、來源不完整和依賴故障只有 owner 層或路由 metadata 覆蓋。 | 真實授權與 ProblemDetails 管線尚未一起檢查；跨 host 測試廠各有臨時 JWT 金鑰。 | 新增已保存空 manifest 的 409、缺 FI 證據 422 和注入 MD 查詢故障 500 真實 HTTP 斷言，故障廠以其金鑰重新登入；共用斷言直接回傳已讀的問題本文。 | 定向 1/1 通過，三種錯誤均有 errorCode／traceId 且沒有額外 manifest；未改產品碼。 |

## 2026-12-04T12:37:23+08:00 — WU-FI-009a2 HTTP boundary checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 新增的 FI 來源路由只有架構覆蓋，尚未證明真實授權管線的拒絕順序與無效請求不落庫。 | 路由先於 HTTP 整合驗收建立；授權、ProblemDetails、FI owner 需要一起驗證。 | 補真實 HTTP 401、BI-only 403、有效 FI grant 下 `customerId=0` 的 400、traceId、欄位錯誤與零 manifest 斷言。 | 定向測試 1/1 通過；初次測試預期碼拼寫不符，核對正式 `COMMON.REQUEST.VALIDATION_FAILED` 後修正。產品碼無須更動。 |

409／422／500、超時與斷網尚待驗；FI-STMT-024 保持資源延後。

## 2026-12-04T12:17:48+08:00 — WU-FI-009a2 source-state test checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| FI-STMT-014 只以已過帳來源及未提交交易驗證，沒有用真實 SQL 證明保存的非過帳收款／核銷單據不會滲入客戶餘額。 | 對帳單來源讀取器只查 Posted GL/FI/AR 表，測試夾具此前沒有同時保存 Draft、Pending、Rejected 和軟刪除文件。 | 新增同客戶同日的三種收款及核銷文件與已過帳發票，斷言只出現已過帳發票來源和精確 100.0000 期末。 | 整合專案建置 0 警告／錯誤；記憶體守衛唯一一次 PASS（2.611／2.607／2.609 GiB）；定向真實 SQL 1/1。審查無須修改產品來源讀取邏輯。 |

本次是既有隔離行為的補充測試，沒有產品路由或 UI；FI-STMT-017 與延後的 FI-STMT-024 仍待驗，009a2 未完成。

## 2026-12-04T12:11:12+08:00 — WU-FI-009a2 field and grant checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 無效的 manifest ID、起始日或分頁大小未指向正確欄位，部分輸入還在 MD 查詢後才拒絕。 | owner 將日期與分頁錯誤合併到 `through` 或 `page`，且沒有驗 manifest ID。 | 保持 FI 授權先行，之後逐欄驗 `customerId/from/through/manifestId/page/pageSize`，再查 MD 客戶；補 BI-only grant 拒絕測試。 | 定向測試先紅 10/11，後 11/11；Architecture 2457/2457、Debug 建置 0 警告／錯誤。 |

檢查限制：沒有新增 HTTP 路由或畫面；FI-STMT-014、017 與延後的 024 仍待驗，未聲稱整個 009a2 完成。

## 2026-12-04T12:04:39+08:00 — WU-FI-009a2 FI Contracts checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| BI 尚無可消費的客戶對帳單 FI 公開契約。 | FI owner 只在 Application 暴露內部頁面與 Domain 行型別。 | 加入只含已保存數值與來源識別的 FI Contracts DTO／介面；同一 scoped owner 實作並映射，不重做 SQL 查詢。 | 架構測試先因介面缺失編譯紅，後定向 1/1；Debug 解決方案建置 0 警告／錯誤。BI 可經契約擷取及重讀，授權仍由 FI owner 執行。 |

審查限制：本次沒有對帳單 HTTP 路由、BI 畫面或新的 SQL 執行。FI-STMT-006/014/017 及延後的 FI-STMT-024 仍未完成，契約不得被當成整個 009a2 的驗收。

## 2026-12-04T11:58:23+08:00 — WU-FI-009a2 large settlement verification checkpoint

FI-STMT-024 adds a single 2,205-receivable Posted settlement fixture, command-parameter interception, sampled managed-heap peak and elapsed capture time. It also asserts exact closing and rejects an incomplete later company source without changing the saved statement. The fixture is compiled but its SQL assertions remain unverified: the one allowed memory gate passed at 5.437/5.456/5.469 GiB, then available memory fell to 2.29 GiB during the targeted run, so the run was stopped under the resource rule. The integration test project builds with zero warnings/errors. The 128 MiB bound is a regression threshold for this fixture; measured peak and elapsed time must be reviewed when SQL verification resumes. No product behavior is claimed from this checkpoint.

## 2026-12-04T08:02:07+08:00 — WU-FI-009a2 bounded source read checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 公司來源讀取隨全公司交易數增加，且先前的 `Contains` ID 清單無固定上限。 | GL key、journal、FI source、AR、settlement 一次 `ToArray`，再建多份字典。 | 以 source key ID 做 100 筆 keyset 分頁，相關證據按每頁 journal/source 身分查詢；全公司來源與 AR 計數仍由 SQL 提供。 | 1,205 筆兩客戶真實 SQL 案例中，目標客戶 205 筆跨頁順序及餘額正確；末頁來源缺失時無新 manifest。定向 10/10、Architecture 2446/2446、Debug 建置 0 錯誤。 |

審查限制：本次未記錄尖峰配置或 SQL 計畫。單一信用／核銷來源若有極大量分配行，`receivableIds` 仍可能增大；須補量測與分塊測試。既有 BI/SD `currency` GROUP BY 全量失敗屬 deferred 002a4p2c，未把本單元宣稱為全量通過。

## 2026-12-04T07:52:20+08:00 — WU-FI-009a2 empty, rollback and paging review

Real SQL `FiStatementStoreTests` 10/10 proves empty capture/read, transaction rollback exclusion, atomic rejection of incomplete committed evidence, and 205 Posted rows across the 200/5 page boundary. The rollback test initially failed because EF kept the rolled-back `CreditKey` tracked; clearing the test DbContext tracker between independent transactions fixed the fixture without changing product logic. The SQL reader currently materializes company-wide keys, journals and source arrays; the 205-row assertion verifies paging and a small saved payload, not a bounded-memory guarantee. A larger multi-customer profile and targeted projection/chunking remain required before 009a2 closes. Architecture 2446/2446; Debug solution build has zero warnings and errors. Existing BI/SD GROUP BY failure still prevents declaring full backend green.

## 2026-12-04T07:44:02+08:00 — WU-FI-009a2 in-flight Snapshot review

| 檢查 | 結果 |
|---|---|
| 未提交倒填過帳 | 第二 SQL 連線在交易中保存 Posted 發票，第一連線 Capture 只見已提交行；第二連線提交後舊 manifest 的第一頁、空第二頁與總額不變，新 Capture 才含新行。定向真實 SQL 7/7。 |
| 續頁授權 | 角色指派 ID 改變使 digest 不符，回 409；權限收窄至本人 scope 時先回 403。沒有把舊授權當成續頁資格。 |
| 架構／全量 | Architecture 2446/2446。全量重現既有 BI/SD `sal_report_movement_row.currency` 缺 `GROUP BY`，已歸入 deferred WU-BI-002a4p2c；此輪未更動 SD。 |

仍需空集合、較大行集分頁／記憶體、失敗來源交易，以及其餘欄位／錯誤邊界，故 009a2 不結清。

## 2026-12-04T07:30:02+08:00 — WU-FI-009a2 owner Snapshot checkpoint

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| Internal source reader and manifest store had no current authority boundary or one-transaction owner. | A caller could save fixture rows outside the verified SQL Snapshot, or reuse a saved digest after grant revocation. | Added `FiCustomerStatementOwner` with current SYS grant and Company scope, MD customer visibility, same-Snapshot read/save, and per-read authorization, range, expiry and digest checks. | Real SQL verifies two-connection Posted invoice capture, old-set stability and page running balance after later inserts; no public route is exposed. |

Review: FI reads only FI-owned GL/AR tables and calls MD through `ICustomerLabels`. The internal service does not mutate GL/AR, and the manifest is immutable. Architecture tests initially failed 2/2446 because the fixed permission seed expectation omitted the new AR code; the expected catalogue and scoped DI assertion were updated, then 2446/2446 passed. Page offset arithmetic was widened to `long` so a very large page number cannot wrap to an earlier page. Remaining work is an actual in-flight out-of-order commit test, explicit narrower-scope and actor-role changes, export/BI contract, larger-source bounded memory review and full regression. Do not close 009a2 on this checkpoint.

## 2026-12-04T07:23:19+08:00 — WU-FI-009a2 reader boundary checkpoint

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Existing SQL source coverage combined several business movements in one case and did not independently prove company or date isolation. | A combined fixture can conceal a source completeness error behind a later failure. | Added isolated real SQL cases for Feb 28/29/Mar 1, foreign-company incomplete Posted GL, missing FI source and missing Posted AR. | Five `FiStatementStoreTests` pass; through-date opening and closing use only eligible committed rows. |
| The new date fixture initially failed before reaching the reader. | It inserted one unique customer credit key per invoice. | Reused the existing key when seeding additional invoices for the same customer. | Fixture now exercises the intended SQL reader path. |

Review: this checkpoint changes tests and traceability only. The reader still scans company-wide keys and journals; owner authorization, bounded source access, same-Snapshot manifest save and two-connection posting remain before product acceptance. Debug solution build has zero warnings and errors.

## 2026-12-04T02:58:51+08:00 — WU-FI-009a2 manifest codec checkpoint

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A durable manifest row alone does not prove that later reads use all the same FI movements. | JSON could be truncated or edited while leaving an apparently valid header. | Added a pure codec that saves all opening and period rows, SHA-256 and period count, then checks digest/count and recalculates balances on read. | Unit regressions reject changed JSON, a truncated set and duplicate evidence; the original running balance survives a round trip. |

Review: the codec contains no database query, route or permission bypass and does not claim SQL source completeness. The FI owner still needs a single Snapshot transaction, Posted GL/AR evidence, MD customer access, per-read authorisation and two-connection cutoff tests. Architecture 2446/2446 passed; existing BI/SD full-suite failures remain separately tracked.

## 2026-12-04T02:44:22+08:00 — WU-FI-009a2 schema checkpoint

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A maximum SQL identity cannot represent a committed cutoff under out-of-order transactions. | Identity is allocated before commit and later backdated rows can sort into an earlier page. | Added an FI-owned immutable JSON manifest keyed by company, customer, actor scope and bounded date interval. | The future owner can save the exact source set in one Snapshot transaction; no reader is exposed yet. |
| A stored manifest could otherwise be edited after capture. | Table constraints alone permit valid UPDATE/DELETE statements. | Added an UPDATE/DELETE refusal trigger and a real SQL regression; invalid ranges are rejected by CHECK. | Saved rows cannot be rewritten or removed, and invalid interval storage fails. |

Review: the schema has no cross-module foreign key, stores no credentials, and the current checkpoint creates no account mutation or public statement. Source completeness, actor reauthorisation, exact digest verification, two-connection ordering and paging remain in this work unit.

Full-suite diagnosis: `ModuleOwnsCreditContractAndArTables` failed because its exact FI model registration list omitted the new manifest model. Adding the new type to that existing assertion preserved the inventory check; targeted 1/1 and Architecture 2443/2443 passed. The separate BI/SD currency GROUP BY and report HTTP 500 failures were already tracked under WU-BI-002a4p2c; they are outside this FI schema change.

## 2026-12-03T20:59:16+08:00 — WU-FI-008c6

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Other Payment document numbers could not be copied or opened in a new tab. | The table used an action button and held the selected payment only in component memory. | Use a semantic link with a real `payment` URL; intercept only an ordinary primary click. | Native Ctrl/Cmd/middle click and copied links open the saved detail. |
| Reload lost the opened payment; company switch risked retaining another company's ID. | URL restoration tracked list filters only. | Validate positive safe IDs, restore the editor, keep ID while filtering, clear it on dismissal and company switch. | Reload returns to the same company-scoped detail without a write. |
| Initial deep link appeared closed in the first unit run. | Initial company effect cleared the restored editor before rendering. | Clear editor only on an actual company switch. | Regression now covers initial load and company change. |

Fresh Web Interface Guidelines review of `other-payment-page.ts`: the document number is an anchor with a visible focus outline; form labels, URL state, translated content and native browser navigation pass. UX checklist A–E: inspected four new 6.10 screenshots (zh-Hant light/dark, zh-Hans dark, en dark); the saved document, state, action buttons and link remain readable. Existing empty, error and write feedback cases are unchanged. No P1/P2 issue observed. The first four-worker E2E run hit the previously tracked menu/dropdown flake while switching from dark back to light. This test now captures light before its single dark switch; it still covers both themes and three languages without redundant interaction.

## 2026-12-03T16:51:37+08:00 — WU-P0-E2E-FLAKE-NEWTAB

The FI-GL-JNL-UI-010 test only checked the new tab URL, so a Forbidden page passed. A saved-detail assertion made the exact symptom fail deterministically. The screenshot showed the new tab had no company and no permissions. The shared E2E session init script and authorization routes had been registered on the original `page` only; the new tab could not receive them. Registering them on the browser context gives each tab its own session bootstrap and authorization response. The journal mock store also uses context routes so the new tab can read the same saved data. The regression now asserts the second authorization request and saved source ID 9. Product route guards and access rules were unchanged. Targeted four-worker repeats 8/8, the complete GL journal spec 8/8, login spec 6/6 and E2E typecheck passed. A separate one-off MD account startup failure did not reproduce in eight four-worker repeats and remains a backlog item.

## 2026-12-03T16:17:27+08:00 — WU-FI-PSRC-URL

Interface 5.28 previously kept the list query and open detail only in component memory. The purchase source ID is now a real link whose URL includes submitted supplier/invoice/date/open-only filters, page, size, sort and the FI `source` ID. A normal click opens the panel in place; modified or middle click follows the link. The first ng-zorro table query is ignored so it cannot overwrite a restored page and detail. Paging uses the submitted filter snapshot, while typing alone does not alter requests. Empty out-of-range pages return to page 1; company switch clears the old query and invalidates late detail reads. No backend or schema change.

Review: `myerp-ux-review` checklist A–E on four new URL-restored screenshots found no P1/P2 issue; read-only navigation produces no success toast. Fresh Web Interface Guidelines review of `purchase-source-page.ts` found that the new link needed an explicit focus-visible ring; added the same primary-colour outline used by inputs and buttons. Semantic link, labelled inputs, URL state, translated content and dark mode intact. Existing error/empty/permission states remain covered by FI-PSRC-UI cases. Targeted Angular tests 11/11, frontend full 1484/1484, mock E2E screen 5/5, E2E typecheck, DocGen 22/22 and isolated consistency 0 Error / 614 Warning pass. Full E2E started after one memory-gate PASS (3.239/3.204/3.347 GiB); free physical memory fell to 2.251 GiB during the 842-case run, so it was stopped and added to deferredVerifications.

## WU-FI-SRC-URL — 2026-12-03T15:50:40+08:00

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A shared link opened page 1 without the selected detail. | The list and detail lived only in component state. | Restore validated query parameters and the FI source ID, and write submitted filters, paging, sort and opened detail to the URL. | Reload repeats the same read-only query and detail. |
| Direct link initially lost its page and detail in the browser, though unit tests passed. | nz-table emitted its default page before applying the bound restored page. | Ignore its first initialization query; keep a browser regression assertion. | FI-SRC-URL-004 changed from red to green. |
| Paging could use unsubmitted filter edits. | The form inputs were also the list request state. | Store applied filters separately; reset them on company switch. | Paging and shared links use only committed search conditions. |
| FI source ID was an action button despite a shareable target. | The original screen had no link URL. | Use an anchor with a real href and intercept only an ordinary primary click. | New tab and copy link keep the current query and FI source. |

Web Interface Guidelines review of `sales-source-page.ts`: labels, visible focus, semantic table, translated states, dark theme and URL state pass. The source ID is now a link for browser navigation. The two URL-restored light/dark screenshots were inspected; no new P1/P2 UX issue. Verification: frontend unit 1481/1481, targeted Playwright 1/1, E2E typecheck, production build, DocGen unit 22/22 and isolated source consistency 0 Error / 614 Warning (SQL schema not checked). Full E2E is deferred under the runner's low-memory precheck.

## WU-P0-E2E-TYPECHECK — 2026-12-03T12:46:37+08:00

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Global E2E TypeScript check rejected the return source mock. | The detail helper accepted only the invoice shape, whose receivable fields are non-null. | Type the helper from the saved invoice/return collection. | Both committed source shapes remain valid, and the existing UI and API assertions are unchanged. |

## WU-BI-003a3c open AR owner review — 2026-12-02T21:05:55+08:00

- Finding: current `ar_posted_receivable.open_base_amount` is mutable and cannot answer an old as-of date. Change: calculate saved original base gross less credit and collection allocations dated at or before the requested day from one Snapshot, then persist the exact set. Effect: later backdated postings appear only in a new capture; the old manifest remains stable.
- Finding: credit and collection allocation tables can both issue numeric ID 1, and decimal source subtotals may overflow. Change: pure rule deduplicates `(kind, id)` and FI owner performs checked source-total addition, failing the whole result as incomplete. Unit regression and real SQL fixture preserve both paths.
- Finding: FI receivables lack a historical branch/department/owner dimension. Change: narrower effective scopes fail 403, documented in ADR-245; actor, roles and scope are rebound on every manifest read. A future scoped KPI needs a persisted ownership dimension.
- The first SQL fixture was rejected by the receipt-origin trigger because it seeded a receipt as partially unapplied. The fixture now starts fully unapplied as production posting requires; no product constraint or test expectation was weakened. The targeted test went red on this setup error and green after correction.
- Verification: Debug build 0 warnings/errors; FI owner targeted real SQL 3/3, pure unit 5/5, all integration 1548/1548, Shared/DocGen/Architecture projects passed; official `myerp` migration Up and `myerp_test` Down/Up passed. SQL-backed isolated DocGen reported 0 Error/613 Warning. A full-solution rerun collided with an orphaned integration child from an earlier failed Architecture run; terminating both children and running the integration project alone yielded 1548/1548 without weakening tests.

## WU-FI-008c1 other payment list review — 2026-11-27T21:47:00+08:00

- 首次截圖發現 1280px 視窗下欄名與缺對照原因逐字換行。改為表格內橫向捲動、固定日期與對照欄最小寬度，加入可見捲動提示；頁面本身不溢出，重截三語亮暗正常畫面檢查。
- 對照 GET 與付款列表權限分開；無 GL 對照查看權或讀取失敗時顯示未知／無權，不猜測為缺設定。公司切換用 generation 避免舊回應覆蓋新列表；金額由原始 JSON 保留四位精度。
- 故障注入 E2E 的第一次失敗來自共用守衛同時收集預期 500 的 API 及瀏覽器資源錯誤，測試明確白名單該次故障後 2/2 通過；沒有放寬產品錯誤守衛。Web Interface Guidelines 檢查表單標籤、焦點、語意、長字串與暗色對比；修正欄寬，沒有剩餘 P1/P2 發現。測試覆蓋範圍與後續 008c2–c4 見 test-plan。
- 提交前帶 `myerp_test` 的 DocGen 曾有 6 Error：兩筆 FI 表定義表頭不符讀取器、兩張整合測試專用表被列為未記錄的產品表。修正 FI 兩筆表頭後以正式 `myerp` 唯讀 schema 重跑，0 Error／614 Warning；後端全量 4168/4168，前端全量 1311/1311，模擬 E2E 2/2。

## WU-FI-005c3b2 real receivable E2E review — 2026-11-27T14:50:32+08:00

- The fixture creates its receivable through MD, INV and SD APIs and the existing FI posting integration. It does not insert an AR row. The test checks Draft and Pending keep both balances, then compares Posted screen values with the immutable allocation and SQL balances.
- Reused the approval-flow restoration path for collection, settlement, order and delivery; review caught that the open-receivable picker does not filter by document number, so the test selects the known receivable ID instead.
- The memory gate returned DEFER at 1.944/1.891/1.881 GiB. The focused spec type-checks, but real API execution and screenshots remain unverified. The repository-wide E2E typecheck also reports four pre-existing errors in unrelated specs; the focused check has none.

## WU-FI-006a payment foundation review — 2026-11-27T14:33:49+08:00

- The first migration was empty because `PurchasePaymentDbModel` was not registered. Registered it before regenerating the migration; the real SQL table test changed from 0/3 to 3/3. The generated migration also needs the existing `ap_posted_payable` company alternate key for company-scoped allocation FKs.
- Added database triggers to keep posted source identity immutable, start payments fully unapplied, prevent an unapplied increase, and prevent changes to posted settlements or allocations. Aggregate allocation limits still require the WU-FI-006a transaction service; the foundation alone does not post or settle money.
- The first full suite exposed a stale explicit architecture model list. Added the new model to that list and reran focused `FinanceModuleTests` 5/5. During the full integration run, free physical memory fell to 1.289 GiB; the run was stopped and is deferred with the expanded SQL constraint test. No further full run was attempted.

## WU-FI-002c1 sales source read API review — 2026-11-26T01:20:21+08:00

- **Company and SYS scope.** FI's source and receivable entities use the current-company EF filters; no branch, department or owner column exists. Reused the same company-wide permission rule as GL journals, with a distinct `AR.SALES_SOURCE.VIEW` code. The real SQL HTTP test proves other-company IDs are 404 and an ungranted role gets 403.
- **Query shape.** List reads only source summaries plus indexed invoice receivable lookups. Detail reads one source, at most one invoice receivable, and ordered credit lines; allocation joins stay within FI and carry the persisted original source ID. The stable key uses the unique source index and returns 404 until committed.
- **Review fix.** The first detail query captured a full receivable entity in the allocation predicate. It now captures only its nullable ID. This keeps EF parameterisation simple and avoids retaining entity state in the query expression; the real SQL HTTP test covers invoice and return details.
- **Test diagnosis.** The first full backend pass found two stale architecture permission arrays after the new permission was registered. Updated their expected FINANCE/MANAGER/VIEWER sets and asserted the read service is scoped; the focused architecture loop passed 5/5. No product permission was removed.

## WU-FI-002b SD invoice and return integration review — 2026-11-26T01:00:19+08:00

- **Persisted evidence.** The existing SD commands already call FI's public posting contracts in the caller's transaction. The new SQL assertion compares the saved return allocations with FI credit allocations and verifies the credit source's GL legs and original receivable link. It also identifies the invoice source saved by the real ISSUE command.
- **Model boundary.** The SD test fixture does not register FI entities in its EF model. The test uses parameterised, read-only SQL projections to inspect persisted FI rows; product code still reaches FI only through its application contract. No extra posting path or product change was needed.
- **Scope.** INV inbound is a recording contract in this integration test; its real SQL path is covered by INV-SRET-001–005 and the SD return real API E2E. FI source read API and screen remain WU-FI-002c.

## WU-FI-005a2a sales collection account map — 2026-11-14T15:19:02+08:00

- **Bank account kept in MD, not duplicated.** Problem: the 005a2 plan listed "bank → GL" as a map column, but MD fund accounts already carry a ledger account (ADR-041); a second copy could disagree. Change: the FI map holds only unapplied-cash and AR control; 005a2b resolves the bank ledger through MD (ADR-120). Effect: one source of truth; gap recorded — the posted receipt stores a fund-account ID while the MD lookup is by code.
- **Distinct-code check added.** Equal unapplied and AR accounts would make every settlement a self-cancelling entry. A trimmed, case-insensitive check rejects it in SQL (FI-COLL-MAP-001 covers insert, case/space variants and update).
- **Reused the SD/Return delegation pattern** for `FI/CollectionWriteOff` instead of a generic multi-type store: one extra 15-line class, and `GlPostingMappingVersionRules.Select` still sees exactly one source per type. Reconsider a generic map store if a fourth map appears (noted in ADR-116 for three).

## WU-FI-005a1 collection posted-source schema — 2026-11-14

- **Insert-time "fully unapplied" rule in SQL.** Problem: if a service bug saved a receipt with unapplied below its amount, some cash would vanish from both unapplied cash and settled AR, and no allocation would explain it. Change: the receipt trigger requires `unapplied = amount` on insert and lets unapplied only decrease afterwards. Effect: every reduction of unapplied cash must come with a settlement written in the same transaction (BR-FI-034). A future reversal design must revise the trigger on purpose; it cannot happen by accident.
- **Consistency checks by trigger, not wide alternate keys.** Matching customer and currency through composite FKs would need new 3–4 column alternate keys on `ar_posted_receivable` (an existing, already-populated table) and on the receipt. The existing table stays untouched, and one AFTER INSERT trigger per table compares the row to its parents (same approach as ADR-115).
- **Index review.** Every FK column is covered by a leading index: receipt and settlement customer by the customer indexes, settlement → receipt by `ix_…_receipt_id`, allocation → settlement by the unique settlement/receivable index, allocation → receipt and receivable by their INCLUDE `amount` indexes. The INCLUDE indexes let the 005a2 caps sum committed allocations without key lookups.
- **Test fix during green.** The first green run failed one case: the "customer without a credit key" probe used `Customer + 1`, which is the fixture's second customer and does have a key. It now uses `SecondCustomer + 1`. This was a test defect, not a product change.

## WU-FI-003a2c purchase invoice account map API — 2026-11-14T11:03:25+08:00

- **Reuse instead of copy where the rule is identical.** Problem: a straight clone of the SD map service would duplicate MD postability reasons, version matching and the account label record, so a later fix to one (e.g. a new MD reason) could miss the other. Change: the purchase service calls `SalesInvoiceAccountMapRules.AccountReason` / `VersionMatches` and returns `SalesInvoiceMappedAccount`; only field names, normalisation and the zero-change comparison are purchase-specific. The demo seeder validates codes with the same `AccountReason`. Effect: API, seed and posting agree on which accounts are usable; FI-PUR-MAP-HTTP-004 and FI-SALES-MAP-HTTP-004 pass with identical reasons.
- **Considered and rejected: one generic map service/controller.** Two three-field maps with different public field names; a generic type would need field descriptors and per-map error codes/permissions. Revisit if a third map (e.g. payments) appears (same conclusion as 003a2a for the store).
- **Separate permissions verified, not assumed.** FI-PUR-MAP-HTTP-008 proves a purchase-only user cannot read the SD map and that editing the purchase map leaves the SD version alone (the reason for separate rows, ADR-116).
- **Review: account reads.** `ReadAsync` calls `IChartOfAccounts.FindAsync` three times (one small indexed lookup each) — the same as the SD map; a batch lookup is not available on the MD contract and the singleton read is not hot. Left as is.

## WU-FI-003a2a purchase invoice account map — 2026-11-14T10:32:51+08:00

- **Separate table instead of widening the SD map.** Problem: one shared row would share one version, so editing purchase accounts would make in-flight SD invoice postings fail 409 `MAPPING_CHANGED` (and the reverse). Change: own table and own store for `PUR/PurchaseInvoice` (ADR-116). Effect: independent versions; FI-PUR-MAP-004 proves the SD row is never read as a purchase map.
- **Considered and rejected: a generic map store.** The SD and purchase stores share ~10 lines of company-scoped lookup. A generic base would need a type parameter, a column projection and source constants for two callers. Kept as two small sealed classes for readability; revisit if a third map appears.
- **Exact error number in trigger tests.** Each trigger case asserts 51027, not just "some SqlException", so a check constraint cannot hide a missing trigger; the 31-character case covers truncation (2628/8152) separately from checks.

## WU-FI-003a1 purchase source schema — 2026-11-14T10:18:33+08:00

- **Stale-assembly migration avoided.** Problem: the first build failed with CA1861 (constant arrays in the `foreach` over money property names), and `ef migrations add --no-build` in the same command still produced a migration from the old assembly. Change: the generated files were deleted before anything else ran (the snapshot was untouched); the arrays became `static readonly` fields; the migration was regenerated after a clean build. Effect: the migration contains only the two new tables. For later rounds: never chain `--no-build` EF commands after a build without checking its exit code.
- **Payable origin guard in SQL rather than a wide FK.** Matching supplier, date, currencies and gross through a composite FK would need a 7-column alternate key on the source. Instead, one AFTER trigger compares the payable to its source and to its previous row. Currency comparison uses a binary collation, so a case-only change cannot slip through under the case-insensitive default. The `open = 0` ⇔ `open_base = 0` check prevents a half-cleared payable that rounding in later payment slices could otherwise leave behind.
- **Test simplification.** The first draft looped over rejected payable rows with savepoints; a trigger `THROW` dooms the whole transaction, so the loop could not continue reliably. Those cases moved into theories with one transaction each, and each case asserts the exact error number (51026 for the trigger, 547 for checks), so a check cannot hide a missing trigger.

## WU-FI-002a4a SD invoice account map — 2026-11-14T01:03:01+08:00

- **One row, one version.** Problem: the account read and the GL version read are two ports; separate storage could drift and make every posting 409. Change: one store implements both and uses the 6.4 `version` column as the mapping version. Effect: they agree by construction; only a real concurrent change is rejected (FI-SALES-MAP-003/005).
- **Version can never be reused.** Problem: deleting and re-creating the row would restart at version 1, so a journal line's `mapping_version` could later name different accounts. Change: guard trigger 51025 blocks DELETE, company change and non-increasing version (FI-SALES-MAP-001).
- **Test fixture honesty.** Two SD/Invoice sources are a 500 configuration fault (ADR-103), so test fakes now replace the production registration instead of silently adding a second one; the "no source" 500 test removes the production source explicitly and a new assertion covers "source but no row" → 409.
- **Not changed:** each posting reads the map row twice (account codes before the draft, version after the GL locks). Both are a unique-index seek; caching would defeat the concurrent-change check.

## WU-FI-002a2b invoice posting service — 2026-11-14T00:21:28+08:00

- **Replay before the SD read.** Problem: once SD marks the invoice Posted (or later soft-deletes it), re-reading SD could turn an identical replay into 422/404. Change: under the credit lock FI first checks its own permanent `ar_sales_source` key and returns Unchanged with the saved receipt. Effect: replay needs no SD read (FI-SALES-INV-003 asserts zero reads) and is stable against later SD state.
- **No DI start-up failure while SD has no implementation.** The SD port and the account map are resolved as `IEnumerable` and a missing/duplicate registration is a named 500/422 result instead of a host start-up error.
- **Fault keeps ADR-107's promise.** A GL Unchanged without an FI source and a failed FI row write both roll the caller back, so every Fault means "nothing remains"; the change tracker is cleared so a later SaveChanges cannot resend the failed rows.
- **Not changed:** account lookups run one MD query per leg (≤ 3); a batched MD lookup is not justified for three rows.

## WU-FI-002a2a joined GL posting — 2026-11-14T00:04:28+08:00

- **Reuse instead of a second posting path.** Problem: invoice posting must write GL inside the caller's transaction (BR-FI-013), but `IGlPostingService` owns its scope, transaction and retry loop. Change: `GlPostingAttemptSession` takes an optional owned scope; without one it joins the caller's transaction, its commit is a no-op and disposal leaves everything to the caller. `GlPostingAttemptRunner.PostJoinedAsync` reuses the private single-attempt order. Effect: lock order, authority reads, decision and write plan stay one implementation for both modes; the standalone posting tests pass unchanged.
- **Safety: no retry or lookup inside a caller transaction.** A fresh-connection lookup after a failure could report Unchanged while the caller's own transaction had already been rolled back by the writer. `ClassifyJoined` therefore only reports (503 `TRANSACTION_ABORTED` / 500 `WRITE_FAILED`), and the joined port's lookup throws `NotSupportedException` so that misuse is caught at once.
- **Failures that leave the transaction open.** An authority-read SQL error is not rolled back by the writer. `GlJoinedPostingService` rolls back on every Fault and every exception, so the outcome contract "Fault ⇒ the caller's transaction is gone" holds for all paths (FI-GL-JOIN-004 proves this for a pre-write failure).
- **Not changed:** the applock timeout is still the writer default (15 s). Making it configurable is deferred to 002a2c if its race tests need a shorter wait.

## WU-FI-002a1 sales source schema — 2026-11-13T23:47:09+08:00

- **Defect found by a red test.** Problem: the lowercase currency `usd` passed `[currency] LIKE '[A-Z][A-Z][A-Z]'`. Cause: the database's default collation is case-insensitive, so the `[A-Z]` range matches lowercase letters too. Change: the new `ck_ar_sales_source_currency` uses `COLLATE Latin1_General_BIN`. Effect: the theory row now passes. The older checks on `ar_credit_limit`, `ar_posted_receivable` and `gl_journal` have the same weakness and are logged as P3 WU-FI-001f (ADR-106).
- **False-green guard.** Problem: before the migration, 9 of 13 tests passed only because the INSERT failed with error 208 (missing table). Change: rejection assertions go through `AssertRejectedAsync`, which accepts only 547/2601/2627/51024. Effect: a genuine red of 13/13.
- **Migration hygiene.** Running `dotnet ef migrations add --no-build` after `migrations remove` used a stale assembly and produced a full-schema migration. The fix was to discard it, restore the snapshot from git, build, and add the migration again. For later rounds: always build before `--no-build` EF commands. The generated FK-covering indexes `ix_ar_sales_source_company_id_gl_journal_id` and `ix_ar_credit_allocation_company_id_credit_source_id` are kept because the composite FKs lead with `company_id`, matching the GL tables.

## WU-FI-004c3 posted journal view — 2026-11-13T19:46:53+08:00

- Reuse: the credit-limit page kept its own `"amount"` regex and private text-error helper. Journals have four money keys in nested header/lines, so a shared `parseJsonWithDecimalText` (rewrites only listed numeric keys to strings before `JSON.parse`; an escaped key inside a string value cannot match) and `formatDecimalText`/`isZeroDecimalText` moved to `shared/decimal-text.ts`; `jsonTextErrors` moved to `core/http/api-error.ts`. `formatCreditAmount` now delegates and the credit tests still pass unchanged. `validIsoDate` moved to `shared/date.ts` so the journal chunk does not import the period page.
- Screenshot review (19 images, 6.22-*): no P1/P2. P3 (E3) fixed in this unit: business dates, period ranges and posted times broke at the hyphen in zh-Hant (`2026-11-` / `12`); those cells and sortable headers are now `nowrap`, with an E2E computed-style assertion.
- `web-design-guidelines`: code filters (source module/type, account code) now have `spellcheck="false"`; labels wrap their controls, `autocomplete="off"`, validation uses `role="alert"`, number columns are tabular and right-aligned, focus-visible outline present. Not changed (P3, recorded here): the journal number is a button that sets `journal=<id>` in the URL rather than an `<a>` that supports Ctrl+click; the `例如 SD` placeholder has no trailing ellipsis, matching existing filter placeholders.
- Design decisions: the theme menu is under the modal overlay, so screenshots close the dialog before switching theme. A journal-only role cannot read periods, so the period filter is hidden, labels show `#id` and a URL `periodId` is ignored rather than filtering by a value the user cannot see. Detail 404/403 offer no retry because retrying cannot succeed.
- The first i18n helper re-serialised `fi.json`; as in 004c2 it was replaced by a text append so only the new `glJournal` block changes.

## WU-FI-004c2 accounting period maintenance — 2026-11-13T19:12:35+08:00

- Screenshot review (13 images, 6.21-*): no P1. P2 (A4): a refused row action (stale version, Posted delete, missing period) showed the reason without saying which period; the error now starts with the period dates (`fi-gl-period-action-target`) and unit/E2E assert it. P3 to backlog: repeated row button labels ("Change dates") lack period context for screen readers; the shared stale-version text says "reload and retry" although the list has already been re-read.
- The first draft used "開放/开放" in new messages while the existing Open tag says "開啟/开启"; all new texts now use the tag's wording (D3).
- Overlap, Posted-date exclusion and 5xx keep the dialog and input so the user can correct dates (B5); stale version and 404 close it because the held version can never succeed, then re-read the list.
- The first JSON helper re-serialised `fi.json` and re-indented the credit-limit block; it was reverted and replaced by text insertion so only GL keys change.

## WU-FI-004c1 accounting period view — 2026-11-13T18:47:08+08:00

- Split WU-FI-004c into period list (c1), period write dialogs (c2), journal view (c3) and real-API dual assertion with QA report (c4), so each slice stays within the 90-minute limit.
- Screenshot review found the Retry button stretched across the grid page under the error; it now keeps its own width. The web-interface review added `autocomplete="off"` to the date filters. Title Case and fixed `yyyy-MM-dd` dates follow ui-conventions instead of the generic guideline.
- A deep link past the last page would show an empty table while saved periods exist; the page now re-reads page 1 (FI-GL-UI-008). A company switch drops filters so another company is never filtered by stale criteria (FI-GL-UI-005).
- The first E2E run failed on the test itself: after Reset the page correctly shows the unfiltered empty message, not search-empty. The assertion was corrected; the product was right.

## WU-FI-004b2 period write HTTP — 2026-11-12T21:28:12+08:00

- Review found that the SQL period writer already serialized updates and guarded Posted dates, but its required `isOpen` argument would let a general date-edit route change state. Added a nullable state/date overload that reads omitted values after taking the company lock; the public PUT explicitly rejects a `status` field. Close/reopen have distinct permissions and routes.
- The HTTP response reports `changed=false` when the writer finds no effective mutation, using the saved version after the command. This prevents a UI from claiming a successful change on a repeat close/reopen or unchanged date edit.
- The initial real-SQL HTTP test failed before the request because the new permissions were absent from the catalogue. After adding them, the target test passed; a later full run exposed two exact permission-list architecture assertions, updated to include the new codes while preserving the FINANCE/MANAGER/VIEWER distinction. No SQL schema or journal write path changed.
- Commit-time recheck 2026-11-13T18:36:11+08:00 (uncommitted work from the previous round): Debug build 0 warnings/errors, GL HTTP 5/5, Architecture 1938/1938; two-thread full run 3128/3129 with only the existing `InventoryValuationTests.HundredThousandMovementsUseValuationIndex` SQL timeout (host memory pressure), passing 1/1 when run alone. No FI code changed.
- Full validation reached 3129/3129 with one test thread; SQL-backed DocGen reported 0 Error/579 Warning. A two-thread run reproduced the previously documented PUR quotation HTTP 404→500 flake (targeted 1/1 and serial full green); its investigation is recorded in PUR's optimization log. Additional HTTP assertions verify invalid dates/version and all five OpenAPI write operations; GL HTTP targeted 5/5 passed before the final full rerun.

## WU-FI-004a3 GL posting parent acceptance — 2026-11-12T17:23:00+08:00

- Review found that the existing SQL writer and service covered atomic insert, replay, cross-company isolation and rollback, but `gl_source_key`, `gl_journal` and `gl_journal_line` still allowed direct UPDATE/DELETE after commit. A read-only public API would not protect against another application path using the shared DbContext.
- Added one reversible migration with set-based UPDATE/DELETE triggers on the three FI-owned permanent tables. Affected rows raise 51023; a parent FK can reject DELETE first with 547. The trigger allows zero-row statements and INSERT, so normal atomic posting remains possible. No model columns or cross-module dependencies changed.
- The real-SQL test was red because source-key UPDATE succeeded. It then passed after migration, checking all three tables, unchanged counts and replay. The first green attempt showed that FK 547 precedes the parent trigger on DELETE; the assertion now accepts either integrity error while still requiring unchanged rows. No business assertion was weakened. The full backend suite and SQL DocGen were rerun after the change; see progress for final counts.
- The first parallel full run passed 3123/3124; an existing PUR quotation HTTP test expected 404 after soft-deleting a currency but received 500. Its targeted rerun passed 1/1, and a complete run with `--max-threads 1` passed 3124/3124. The failure did not recur, so no PUR product or test change was justified in this FI unit. Parallel SQL resource contention is the leading unconfirmed explanation; retained log: `logs/fi-004a3-full-retry.txt` (ignored by Git). SQL DocGen against `myerp` passed 0 Error/579 Warning, and EF reported no pending model changes.

## WU-FI-001d blocked retry — 2026-11-12T16:54:08+08:00

- The three-sample SQL memory gate passed at 5.130/5.028/5.133 GiB. The previously failing `NumberGeneratorTests.ParallelGenerationFromManyContextsNeverDuplicatesOrSkips` passed alone (1/1), and the full backend suite passed 3121/3121 with `--max-threads 1`. The FI-CREDIT-024 rollback test `CustomerLabelFailureRollsBackTheCreditWrite` passed alone (1/1), confirming zero committed limit/key rows on label failure.
- The first SQL DocGen run found seven missing PUR invoice/order/receipt tables in the production `myerp` schema. Existing committed migrations had not been applied there; `dotnet ef database update` completed, and SQL DocGen then reported 0 Error/579 Warning. No product code or test assertion changed. Review found no remaining FI-001d defect; the warnings are existing source coverage work, not schema mismatches.

## WU-FI-004a2k SQL checkpoint retry — 2026-11-12T16:40:45+08:00

- The memory gate passed at 4.802/4.819/4.774 GiB and independent SQL login passed. Initial fixture failure was EF `PendingModelChangesWarning`: the PUR source migration had created four tables but its model snapshot omitted them. Regenerating the snapshot closed the model gap; `dotnet ef migrations has-pending-model-changes` then reported no changes.
- The next fixture failure showed the invoice claim identity FK migration sorted before both referenced PUR tables. The production `myerp` migration history had no `Purchasing_Invoice*` entries, so its ID was moved after the invoice draft table migration. A fresh test database now migrates successfully.
- Targeted period endpoint/rollback test 1/1, `FinancePeriodWriteTests` 8/8, and full backend 3121/3121 passed on real SQL. Review: no FI business logic or assertion was weakened; the same test catches shared endpoints, adjacent dates and unchanged saved row/version after rejection. Parent 004a2 still owns posting shared-lock acceptance.

## WU-FI-004a3x1b2a GL posting service composition — 2026-11-06T13:45:54+08:00

- SQL memory gate 1.935/1.866/1.866 GiB: DEFER, so 004a3x1b2 was split into 004a3x1b2a (offline service composition, this unit) and 004a3x1b2b (SQL port, DI and real SQL acceptance). Problem: no `IGlPostingService` type existed, and a cross-company request would only be noticed by the SQL port after a transaction was opened. Change: `IGlPostingService` / `GlPostingService` in FI Application — company-scope check before any I/O, then `GlPostingAttemptRunner.PostAsync`. Tests failed compilation first (CS0246); Architecture 1540/1540, Debug solution 0 warnings/errors.
- Review: (1) The scope check applies only to well-formed requests, so malformed input stays 400 regardless of company context. (2) No DI registration yet: registering the service without a port would fail resolution at runtime; 004a3x1b2b registers port and service together. (3) No duplicated logic — retry budget, step order and outcome mapping stay in the runner.

## WU-FI-004a3x1b1 GL posting authority assembly and connection-loss rules — 2026-11-06T13:39:21+08:00

- SQL memory gate 1.988/2.081/2.027 GiB: DEFER, so no SQL fixture ran. 004a3x1b was split into 004a3x1b1 (offline assembly and connection-loss rules, this unit) and 004a3x1b2 (SQL port, service, DI and real SQL acceptance). Problem: the port's `ReadAuthorityAsync` had to map raw rows into `GlPostingAuthority`, keep MD accounts aligned with draft lines and detect corrupt reads; that logic would only be testable with SQL. Change: `GlPostingAuthorityRules` (Application) and `GlPostingConnectionRules` (Infrastructure). Tests failed compilation first (CS0246); after implementation the Debug build reported CA1859 (private helper returned an interface) and CA2201 (test used `new Exception`) — both fixed. Architecture 1533/1533, Debug 0 warnings/errors.
- Review: (1) Account codes are re-keyed with an ordinal dictionary, so a caller passing an ignore-case map cannot match `cash-a` to `CASH-A`. (2) Each distinct code is read once even when several lines use it; the result still has one entry per line because `GlJournalDraftRecheckRules` indexes by line. (3) The assembler deliberately does not reject closed periods, currency or mapping drift — the decision returns the specific 409/422 codes; only untrustworthy reads become 500. (4) Severity ≥ 20 SqlException is classified but cannot be constructed offline; 004a3x1b2 must cover it against SQL (killed session).

## WU-FI-004a3x1a GL posting attempt orchestration — 2026-11-06T13:32:11+08:00

- SQL memory gate 2.440/2.445/2.442 GiB: DEFER, so no SQL fixture ran. 004a3x1 was split into 004a3x1a (offline attempt order, this unit) and 004a3x1b (SQL port and service). Problem: the attempt delegate of 004a3x2 still left the step order, per-step failure phase, plan rebuilding and disposal to the SQL service, where they could only be tested with real SQL. Change: `GlPostingAttemptRunner` fixes that order over `IGlPostingTransactionPort`/`IGlPostingAttemptSession`, so 004a3x1b only implements I/O. Tests failed compilation first (CS0246); after implementation targeted 18/18, plus one boundary test (FI-GL-ATTEMPT-015) → 19/19, Architecture 1519/1519, Debug 0 warnings/errors.
- Review: (1) The runner, not the port, decides the failure phase, so an adapter cannot mislabel a commit failure as BeforeCommit and cause a blind retry after a possible commit. (2) Commit gets `CancellationToken.None`: a cancelled commit would leave the caller with an exception while the post might be committed. (3) Source identity and company are prechecked before the lock, because `GlPostingWriter.LockAsync` throws `ArgumentException` for them, which would otherwise become 500 `WRITE_FAILED` instead of 400/404. (4) Dispose failures are swallowed after the result is decided so a broken rollback cannot hide a Posted result.

## WU-FI-004a3x2 GL posting retry loop — 2026-11-06T13:23:39+08:00

- SQL memory gate 2.498/2.505/2.497 then 2.277/2.264/2.492 GiB: DEFER, so no SQL fixture ran. 004a3x was split into 004a3x2 (offline loop, this unit) and 004a3x1 (the SQL service). Problem: 004a3u and 004a3t each covered one step, but nothing tied them into a loop. The service and source adapters would each have rewritten the order, the shared counter and the lookup-failure handling, and those copies could drift. Change: `GlPostingRetryLoop.RunAsync` reuses `Classify`, `Resolve` and `RetryOrExhausted` and adds no second mapping. Tests failed compilation first (CS0246); after implementation the targeted run passed 24/24 and Architecture 1500/1500. The Debug build has 0 warnings and 0 errors.
- Review: (1) A lookup that throws is treated as incomplete (503) rather than propagated, so a broken recovery connection never surfaces as a raw 500 that hides a possibly committed post. A cancellation with a cancelled token is rethrown. (2) An exception from the attempt delegate is deliberately not caught: guessing a phase would risk a blind retry after a commit. Mapping exceptions belongs to the attempt adapter (004a3x1). (3) There is no backoff delay, because the writer's applocks already wait up to their timeout before 51021. Any backoff should be added only if real SQL retries in 004a3x1 show contention.

## WU-FI-004a3w GL posting writer — 2026-11-06T13:12:42+08:00

- SQL memory gate 2.948/2.904/2.910 GiB PASS. Tests were written first and failed compilation (CS0246 `GlPostingWriter`, CS0117 `ApplockNotGranted`); after implementation `FinancePostingWriterTests` 7/7 on real SQL and Architecture 1476/1476.
- Problem found while designing: an applock timeout surfaced as a custom SQL number that 004a3u would have classified as 500 `WRITE_FAILED`, so a briefly busy source would fail instead of retrying. Change: the writer raises 51021 for timeout/lock-deadlock and 51022 for other lock failures, and `GlPostingFailureRules` retries 51021 like 1205/1222 within the same budget.
- Review: (1) the period lock resource string was duplicated in `GlPeriodWriteService`; it now calls `GlPostingWriter.PeriodLockResource`, so period edits and postings cannot drift onto different resources. (2) A failed `SaveChanges` leaves plan rows tracked as Added and would re-insert them on the next save; the writer detaches them and rolls back, and FI-GL-WRITE-003 proves the same context can post afterwards. (3) The writer refuses unrelated pending changes and already-written plans so a retry cannot carry stale rows into the posting transaction. (4) Rollback failures after a broken connection are swallowed only for `DbException`/`InvalidOperationException` so the original SQL error number reaches 004a3u.

## WU-FI-004a3v GL posting error translations — 2026-11-06T09:02:10+08:00

- SQL memory gate returned 1.441/1.462/1.437 GiB DEFER; no SQL fixture ran. Problem: 22 `FI.GL_POSTING.*` codes had no frontend translation or whitelist, so any future posting screen would show only "unknown error" — and a generic failure text for 503 `RESULT_UNKNOWN` would mislead users into thinking nothing was posted. Change: `gl-posting-errors.ts` (whitelist, `glPostingErrorKey`, `glPostingResultUncertain`) plus trilingual `errors.FI.GL_POSTING`. Tests failed first (ArchitectureTests 5 red: missing keys/file), then green.
- Review (myerp-ux-review message checks, no screen yet): 500 messages point to the trace ID (B2); uncertain-commit messages never claim nothing was posted and tell the user to reload first (A1/A5); rolled-back messages say so explicitly. An ArchitectureTests check keeps the frontend whitelist aligned with backend constants by reflection so new codes cannot be forgotten. Screenshot review deferred to WU-FI-004c.

## WU-FI-004a3u posting SQL failure classification — 2026-11-06T08:53:21+08:00

- SQL memory gate returned 0.824/0.861/0.906 GiB DEFER; no SQL fixture ran. Problem: 004a3t resolved unknown commits, but nothing said which writer exceptions are unknown, retryable or final, nor bounded retries, so a deadlock loop or a timeout reported as 500 was possible. Change: `GlPostingFailureRules` (pure, takes the SQL error number, no SqlClient dependency) plus `RETRY_EXHAUSTED`/`WRITE_FAILED` codes; tests failed compilation first (CS0246), then 36/36.
- Review: unknown-result paths deliberately skip the budget check (the work may be committed; the committed lookup must run), and the timeout resolution's `RetryPosting` reuses `RetryOrExhausted` with the same counter so the two rules cannot loop forever. Architecture 1448/1448, Debug build 0 warnings/errors.

## WU-FI-004a3t posting timeout resolution — 2026-11-06T08:46:57+08:00

- SQL memory gate returned 1.462/1.597/1.609 GiB DEFER; no SQL fixture ran. Problem: BR-FI-028 required a fresh committed lookup after an unknown commit, but no rule said which lookup results may be reported, retried or must stay unknown, so each source adapter could call an in-flight result a success. Change: `GlPostingTimeoutRules` reuses `GlSourceReplayRules` and `GlPostingOutcomeRules` (no second mapping) and adds 503 `RESULT_UNKNOWN`; tests failed compilation first (CS0246), then 9/9.
- Review: the candidate is validated before the lookup-completed flag so caller errors are not hidden as 503; supplementary boundaries added (version > int.MaxValue, foreign company with an incomplete lookup). Architecture 1412/1412, Debug build 0 warnings/errors.

## WU-FI-004a3s posting outcome mapping — 2026-11-06T08:40:41+08:00

- SQL memory gate returned 2.017/2.018/2.029 GiB DEFER; no SQL fixture ran. Problem: decision, preflight and write-plan statuses had no single external mapping, so 004b HTTP and each source adapter would each choose `changed` and 400/404/409/422/500 themselves. Change: `GlPostingOutcomeRules` plus `GlPostingErrors` constants; tests failed compilation first (CS0246), then 11/11.
- Review: the implementation's guard that a `Ready` plan cannot turn a malformed `Ready` decision (no period or a journal ID) into `ProceedToWrite` had no test; a supplementary test now covers it, plus keeping the line number on internal draft faults without exposing a journal ID. An exhaustive enum test guards future statuses. Architecture 1403/1403, Debug build 0 warnings/errors.

## WU-FI-004a3r posting write plan — 2026-11-06T08:33:24+08:00

- SQL memory gate returned 1.893/1.888/1.894 GiB DEFER; no SQL fixture ran. Problem: a `Ready` decision carried only a period ID, so the future writer would have had to map draft snapshots to entities itself and could save a mutated draft or a prefix. Change: `GlPostingWritePlanRules` builds all rows or none, re-validating draft sequence 1..n and recomputing the BR-FI-026 balance against header totals, and reusing `GlSourceReplayRules` for canonical source text instead of copying its checks. Tests failed compilation first (CS0246), then 8/8.
- Review: `checked` int conversion is safe because the replay rule already bounds the version; empty results are shared immutable instances, while Ready rows are new per call (tested). Architecture 1390/1390 and Debug build with zero warnings/errors. SQL insert order, locks and whole rollback remain WU-FI-004a3.

## WU-FI-004a3o cross-line posting recheck — 2026-11-05T21:21:10+08:00

- SQL memory gate returned 2.151/2.153/2.153 GiB DEFER; no SQL fixture ran. Review found that the posting-time recheck compared each line with a fresh MD result but could accept an internally contradictory set of repeated account snapshots if the draft or supplied results changed after assembly. Tests first failed compilation for missing `SnapshotConflict`; the recheck now indexes fresh scalar snapshots by account ID and code after each line's individual checks.
- A later conflicting ID/code/name/version returns the later one-based line and no allowed decision, while identical repeated legs remain valid. Supplementary malformed-code cases pass. Architecture 406/406, DocGen 22/22 and Debug build with zero warnings/errors passed. Authoritative MD reads, period lock, permanent snapshot and atomic SQL posting remain WU-FI-004a3.

## WU-FI-004a3m posting preflight composition — 2026-11-05T21:08:09+08:00

- SQL memory gate returned 1.484/1.468/1.522 GiB DEFER; no SQL fixture ran. The header and account/mapping recheck were separately callable, leaving a posting writer able to take only the header decision. A new combined pure gate requires both and exposes a period ID only on complete success. Tests first failed compilation without the gate; targeted 4/4 then passed.
- Review added missing-account, Closed-period, stale-account and malformed-source cases. Rejections retain the appropriate reason and line without leaking an allowed period. Architecture 392/392, DocGen 22/22 and Debug build with zero warnings/errors passed. SQL source authority, durable snapshots, MD usage and atomic posting still require WU-FI-004a3.

## WU-FI-004a3l header preflight — 2026-11-05T21:01:57+08:00

- SQL memory gate returned 1.778/1.775/1.773 GiB DEFER, so no SQL fixture or full integration suite ran. The posting header lacked a single offline decision combining saved source company, canonical base currency, complete balanced draft and exactly one Open period for the saved business date. New tests first failed compilation without the rule; the nine targeted tests then passed.
- Review found a purported allowed draft with a missing line threw `NullReferenceException`. A supplementary test reproduced it, then an explicit incomplete-line check returned `InvalidDraft` without a period ID. Architecture 386/386, DocGen 22/22 and Debug build with zero warnings/errors passed. The transactional writer must still reload saved source, company currency, MD accounts, mapping and periods under the company lock.

## WU-FI-004a3k posting-time amount recheck — 2026-11-05T17:20:01+08:00

- SQL memory gate returned 1.726/1.727/1.728 GiB DEFER; no SQL fixture ran. Code review found the existing recheck accepted a draft whose line amounts or header totals had changed after assembly. New tests first failed compilation without `InvalidBalance` and `BalanceStatus`; the recheck now recomputes BR-FI-026 amounts and compares both totals before allowing the draft.
- A test initially used a valid one-sided credit as a purported invalid-side case. Corrected it to a real both-sided leg. Review also separated line-balance failure from header-total mismatch so the latter does not report nested `BalanceStatus.Allowed`. The fresh MD/mapping check and pending SQL transaction boundary remain intact.

## WU-FI-004a3j posting-time draft recheck — 2026-11-05T17:11:34+08:00

- SQL memory gate returned 1.701/1.707/1.710 GiB DEFER, so no SQL fixture or migration ran. A draft could be valid when assembled but stale by the time a posting transaction saves it. Added a pure recheck against caller-supplied fresh MD results and FI mapping version; tests first failed to compile because the rule was absent.
- Review found that a changed mapping was masked by a missing account list. Moved mapping comparison ahead of list-count validation; supplementary repeated-account/version test passed, then Architecture 371/371 passed. Nine new cases cover matching, rename/version, mapping, inactive/nonpostable, missing/foreign/changed account, malformed draft and repeated accounts. DocGen 22/22 and Debug build 0 warnings/errors passed. The caller still must acquire the company period lock and fetch authoritative data within the same SQL transaction.

## WU-FI-004a3i account rejection reason — 2026-11-05T17:04:11+08:00

- SQL memory gate returned 1.806/1.787/1.776 GiB DEFER; no SQL fixture ran. A failed MD account preflight was flattened to `InvalidAccountSnapshot`, so later posting error mapping could not identify the reason. Tests first failed to compile without `AccountStatus`; the draft now returns the original MD status and line while exposing zero lines and totals.
- Review found that a nominally allowed snapshot with null account code threw `NullReferenceException`. A follow-up red test reproduced it, then a code shape check returned `InvalidSnapshot`. Missing candidate/result remains reasonless, and amount failures have no account reason. Authoritative MD checks and user facing mapping remain the parent work unit.

## WU-FI-004a3h incomplete draft leg — 2026-11-05T16:58:05+08:00

- SQL memory gate returned 1.967/1.966/1.965 GiB DEFER, so no SQL fixture ran. Review found that an incomplete candidate array or a missing account result threw `NullReferenceException` after earlier lines had been assembled in memory.
- Test-first: the targeted test failed with that exception. A guard now returns `InvalidAccountSnapshot` with the one-based line and empty lines/totals. The same test covers both missing candidate and missing account result; targeted class passed 8/8. The transactional writer and permanent snapshot remain open.

## WU-FI-004a3g repeated account snapshot consistency — 2026-11-05T16:52:27+08:00

- SQL memory gate returned 1.121/1.110/1.114 GiB DEFER, so no SQL fixture or full integration suite ran. Review found that a valid draft could repeat one account with different code/name/version or reuse one code for different IDs. That could yield internally contradictory immutable line history.
- Test-first compilation failed at missing `SnapshotConflict`; after adding per-draft ID and code indexes, the targeted class passed 7/7. Repeated identical account legs remain separate and balanced. The later transaction must still reload MD and mapping authority before persistence.

## WU-FI-004a3f whole-journal offline draft — 2026-11-05T16:45:51+08:00

- SQL memory gate returned 1.093/1.102/1.109 GiB DEFER. A posting service could otherwise assemble and retain a valid first leg before discovering an invalid second account or amount. Added one pure whole-journal draft rule that emits ordered scalar snapshots and totals only after every account and amount passes; failure returns zero lines and totals.
- Test-first: new tests failed compilation at the missing `GlJournalLineCandidate`, then passed 5/5. Review found repeated account legs and invalid amount precision needed explicit follow-up assertions; added both without collapsing line order. SQL snapshot storage, MD usage, transaction revalidation and full SQL acceptance remain open.

## WU-FI-004a3e account snapshot preflight — 2026-11-05T16:39:54+08:00

- MD's public `AccountInfo` lacked account ID, company ID and version, so FI could not match the candidate account reference to an authoritative MD result. Added those scalar fields to the MD projection and a pure FI preflight for mapping version, company, ID/code, active leaf state and bounded snapshot data. No MD table access was added in FI.
- Test-first loop: the new test initially failed to compile on missing `GlAccountSnapshotStatus`. Targeted tests then passed. Full Architecture went 347/348 because the first implementation put the MD contract reference in FI Domain. The architecture test identified the exact dependency; moving the pure adapter rule to FI Application preserved Domain isolation. Architecture then passed 348/348. Added input-code and error-order boundary tests afterward.
- Debug solution build passed with zero warnings/errors, DocGen 22/22 and `git diff --check` passed. The SQL memory gate returned 1.187/1.165/1.265 GiB DEFER, so the changed MD integration assertion, SQL posting and full suite were not executed. The account/mapping/name/version snapshot still needs durable FI storage and transaction-level revalidation; `GlAccountSnapshotRules` alone cannot establish posting authority.

## WU-FI-004a2k third resource checkpoint — 2026-11-05T16:29:54+08:00

- The three-sample SQL memory gate returned DEFER at 1.809/1.855/1.876 GiB; an independent `sqlcmd` query returned 1. This is the third consecutive resource checkpoint for this slice, so it is BLOCKED under the project rule. The already compiled endpoint/adjacency/rollback test has not reached the SQL fixture or a red/green result.
- No code, test, threshold or SQL setting changed. The earlier fixture `READ_COMMITTED_SNAPSHOT` and company applock timeouts still need a red-capable diagnosis after the gate passes; the retry sequence is in blocked.md. This checkpoint does not establish product acceptance.

## WU-FI-004a2k second resource checkpoint — 2026-11-05T16:26:18+08:00

- The three-sample memory gate returned DEFER at 1.801/1.807/1.787 GiB. An independent `sqlcmd` probe returned 1, so SQL connectivity is presently available, but the established 2.5 GiB gate still prevents starting the fixture.
- Static review confirmed the new test reads the saved January row through a fresh DbContext after each of two overlap rejections and after the accepted adjacent update. It asserts dates, Open state and version. No test or product code changed; SQL red/green, the earlier RCSI/applock timeout diagnosis and the full SQL suite remain unverified.

## WU-FI-004a2k period update SQL checkpoint — 2026-11-05T16:22:54+08:00

- The memory gate read 1.293/1.328/1.344 GiB (DEFER); independent `sqlcmd` timed out during login. The fixture was not started, so neither the earlier RCSI timeout nor the company applock timeout has a reproducible SQL signal this round. No timeout, gate, or product code changed.
- Review found the existing SQL tests checked shared endpoints on create but did not prove update adjacency or that an overlap rejection preserved the saved row and version. Added a test that reads from a separate context after two rejected updates and after an accepted adjacent update. The test compiles; SQL execution and the red/green observation await a PASS gate.
- Debug solution build passed with zero warnings/errors, Architecture 338/338 passed, and `git diff --check` passed. The full SQL suite and period/posting shared-lock acceptance remain open.

## WU-FI-004a3d persisted source shape preflight — 2026-11-05T16:17:38+08:00

- SQL gate read 1.482/1.475/1.363 GiB (DEFER) and an independent `sqlcmd` login timed out, so no fixture or migration ran. The intermittent fixture RCSI/applock failures still need diagnosis after a PASS gate; this slice does not alter SQL timeouts or tests.
- Review found `GlSourceReplayRules` accepted source text longer than the `gl_source_key` varchar columns, non-ASCII characters that can be stored lossily, and versions above the SQL `int` field. A unit test went red with `Expected: InvalidSource; Actual: New`. The preflight now enforces the 20/30/128 character bounds, printable ASCII and `int` version bound before source-key comparison. Follow-up assertions cover invalid candidates against saved keys and invalid saved receipts.
- Architecture 338/338, DocGen 22/22, Debug solution build 0 warnings/errors and `git diff --check` passed. No product SQL/HTTP/UI success is claimed. The SQL posting service must still validate source authority and use the company period lock.

## WU-FI-004a3c base journal amount preflight — 2026-11-05T16:09:26+08:00

- The 004a2 SQL endpoint/rollback validation could not run: the three-sample memory gate read 1.749/1.751/1.760 GiB (DEFER); independent `sqlcmd` returned 1. This is the gate's stated resource condition, not evidence of a code defect. The earlier intermittent fixture `READ_COMMITTED_SNAPSHOT` and applock timeout still need a red-capable loop when the gate passes; no SQL setting or test threshold was changed.
- Review found that future GL posting still lacked a reusable BR-FI-026 line amount decision. Added a pure preflight with named outcomes, one-based invalid line, exact `decimal(19,4)` range and checked aggregate bound. It returns zero totals for every rejection, so a caller cannot mistake a partial sum for a valid journal. It keeps repeated account legs separate; source authority and MD account eligibility remain later service checks.
- Test-first evidence: the new test file initially failed to compile because `GlJournalBalanceStatus` did not exist. After implementation, its 8 tests passed; Architecture 337/337, Shared 381/381, DocGen 22/22, Debug solution build 0 warnings/errors. SQL/full integration and HTTP/UI tests were deferred by the memory gate. No data structure, API or UI contract changes in this pure slice.

## WU-FI-004a2j same-version mutation races — 2026-11-05T15:59:23+08:00

- The interrupted turn left two uncommitted real SQL race tests. Review found they assert persisted version and exactly one committed update or delete without changing product code. A three-sample memory gate passed at 2.519/2.517/2.517 GiB and independent `sqlcmd` returned 1.
- Diagnosis loop: `dotnet test --project tests/backend.integration/MyERP.IntegrationTests/MyERP.IntegrationTests.csproj --filter-class '*FinancePeriodWriteTests*' --max-threads 1` reached the new test but failed at `GL period lock was not granted` after 15 seconds; the existing simultaneous-create test failed the same way. A subsequent `--filter-method '*SimultaneousUpdate*' --max-threads 1` passed both new tests in 32 seconds. A DMV query after the failure found no lingering `gl_period` application lock. The failure is intermittent and not yet a deterministic product regression. Likely causes to distinguish next time: SQL instance pauses (independent probe would also slow), fixture contention (failure follows whole-class runs), or a long transaction (DMV shows a granted lock while waiting). No lock timeout or test assertion was weakened.
- Review and follow-up: the new tests cover a useful same-version race seam. They do not cover a simultaneous posting write because no posting service exists. Keep 004a2 open for adjacent overlap/rollback SQL tests, and require 004a3 to acquire the same company lock before treating Posted protection as concurrent-safe.
- A wider class retry at 2026-11-05T16:02:31+08:00 failed before tests: fixture database creation timed out after 65 seconds on `ALTER DATABASE [myerp_test] SET READ_COMMITTED_SNAPSHOT ON` (0/7). This is separate from the first run's applock timeout and prevents a full-class pass claim. No SQL fixture or migration setting was changed to bypass it.

## WU-FI-004a2i saved Posted date mutation — 2026-11-05T12:27:53+08:00

- Problem: the SQL period service only created rows; update/delete could not enforce the existing version and Posted-date rules against persisted journals. New integration tests first failed to compile because both methods were missing. The service now takes the company transaction applock, reloads the saved period and actual Posted dates, applies the pure decisions, and commits only allowed changes. An unchanged update retains its version.
- Review: the first green run found a duplicate tracked `GlPeriod` when the caller reused one DbContext. The service detaches only an unchanged local instance before attaching the freshly read row; a pending local edit raises an error instead of being discarded. Five targeted real SQL tests pass, including endpoint exclusion, deletion protection, stale versions, wrong company, unchanged and state-only update. Posting must acquire the same period lock, and update/delete races plus full integration remain open.
- Full-suite checkpoint (2026-11-05T12:31:10+08:00): Architecture, Shared and DocGen projects passed. Integration again failed in existing `AccountTests.ConcurrentParentDeleteAndChildCreateNeverOrphanChildren` and `ItemCategoryTests.ConcurrentOppositeMovesCannotCreateCycle` with `Company lock was not granted`; `QuotationMutationTests.TwoConnectionsCannotWithdrawAndReviseSameVersion` reported a SQL timeout. The full run was stopped after these failures. This slice does not claim full integration acceptance.

## WU-FI-004a2f unchanged period update preflight — 2026-11-05T11:23:14+08:00

- Problem: a period update with the same saved dates and state returned `Allowed`; a later service could increment version and report success despite no data change. The new focused test first failed to compile because `Unchanged` was absent. The decision now returns `Unchanged` only after checking version, identity, Posted-date retention and overlap; a state-only change stays `Allowed`. Review kept the no-op check last so stale or inconsistent snapshots are not silently accepted.
- SQL checkpoint: initial memory gate 3.071/3.136/3.073 GiB PASS and independent `sqlcmd` succeeded. The all-integration run exposed existing `AccountTests.ConcurrentParentDeleteAndChildCreateNeverOrphanChildren` company-lock timeout and `NumberGeneratorTests.ParallelGenerationFromManyContextsNeverDuplicatesOrSkips` login timeout. A second gate fell to 2.532/2.525/2.407 GiB DEFER, so the run was stopped. The focused red-capable command is `dotnet test --project tests/backend.integration/MyERP.IntegrationTests/MyERP.IntegrationTests.csproj --no-build --max-threads 2`; its long shared fixture and falling memory prevent a deterministic short diagnosis in this checkpoint. No unrelated lock code or tests were changed.
- Verification: Architecture 324/324, DocGen 22/22, Debug solution build 0 warnings/errors and diff check. This is an offline decision only; full SQL regression, company transaction service, persisted Posted journal protection, HTTP and UI acceptance remain open in WU-FI-004a2/004a3/004b.

## WU-FI-004a2e physical period schema — 2026-11-05T11:13:32+08:00

- Problem: period rules had no persisted table, so a SQL caller could not retain inclusive dates, state or version. A new real SQL test failed because `gl_period` had no columns. Added `GlPeriod` with audit/version fields, SQL checks and a company/date index through reversible migration `Finance_GlPeriod`. Schema and four invalid-row checks passed 5/5 after migration; `myerp` was updated.
- Review: the initial full suite exposed an architecture test that assumed FI had exactly one model registration. Its focused failure identified the stale assertion; it now checks the two concrete FI models and passes 1/1. Ranked alternatives were duplicate DI registration (would show the same model twice), test-host registration leakage (would affect only the host), and fixture state (would affect SQL only); the two distinct types in the service collection identified the cause. No production code change was needed for this assertion.
- Verification: Debug build 0 warnings/errors; Architecture 323/323, Shared 381/381, DocGen 22/22; isolated consistency 0 Error/580 Warning without SQL schema comparison. Full SQL regression was stopped after existing concurrent tests reported company-lock timeouts and memory gate fell to 2.403/2.380/2.383 GiB (DEFER). The 004a2e targeted SQL 5/5 result is valid, but full SQL regression and transaction behavior remain unverified.

## WU-FI-004a2d persisted identity/version preflight — 2026-11-05T11:02:19+08:00

- Problem: equal zero or negative versions returned `Allowed`, and update accepted a saved period with ID/company zero. Those values cannot describe a persisted company period. Tests first failed with `Allowed`; the pure write decision now rejects invalid versions as `StaleVersion` and invalid saved identity as `IdentityMismatch`, while preserving stale-version precedence. Review found no SQL caller yet; the new check does not substitute for locked persisted reads.
- Verification: Architecture 323/323, DocGen 22/22, Debug solution build zero warnings/errors, diff check. Memory gate 2.126/2.132/2.148 GiB DEFER; independent `sqlcmd` returned 1. No fixture, migration, SQL concurrency or HTTP acceptance was run.

## WU-FI-004a2c composed write preflight — 2026-11-05T10:56:33+08:00

- Problem: the separate date, overlap and Posted-reference helpers did not define a single ordered outcome for create/update/delete. A caller could pass a persisted ID to the create overlap helper and have its own row excluded. Change: compose the pure checks with stale-version precedence and require an unsaved ID plus positive company ID on create. The identity bypass test failed with `Allowed` before the guard and passed afterward. Update checks identity/date retention before overlap; delete checks version before Posted references. This keeps the future SQL transaction's response deterministic without claiming the offline snapshot is current.
- Verification: five focused tests, Architecture 321/321, DocGen 22/22 and Debug build with zero warnings/errors. SQL memory gate was 2.322/2.356/2.374 GiB (DEFER); independent `sqlcmd` returned 1. WU-FI-004a2 must re-read all inputs under the company SQL lock, prove concurrent exclusion and saved version, and run real SQL regression.

## WU-FI-004a2a Posted-date mutation policy — 2026-11-05T06:54:20+08:00

- Problem: BR-FI-023 protected Posted journals from period movement/deletion only in prose. Change: add a pure decision for candidate identity, valid inclusive range, retention of every Posted business date and deletion with no Posted references. Two new tests first failed to compile, then passed 11/11 in the period suite. Review: the helper consumes the supplied dates once with `Any`; the SQL caller must supply saved Posted dates under its company lock and still check version, overlap and commit atomically. No SQL acceptance is claimed.
- Resource checkpoint: memory gate 1.817/1.763/1.778 GiB DEFER; independent `sqlcmd` connection returned 1. SQL fixture, migration, concurrency and product assertions remain WU-FI-004a2.

## WU-FI-004a1 period-date policy review — 2026-11-05T06:47:20+08:00

- Problem: the GL design described inclusive overlap and exactly one Open period but had no executable common rule. Change: add a pure company-scoped interval and resolution policy, with distinct Missing, Closed and Ambiguous outcomes. It reads a maximum of two matching periods, so ambiguity cannot silently select one. Nine targeted tests first failed to compile, then passed; Architecture 312/312 and Debug build had zero warnings/errors. WU-FI-004a2 must use this policy inside its locked SQL transaction, rather than treating an offline result as an exclusion guarantee.
- SQL diagnosis: the initial gate passed at 2.527/2.524/2.559 GiB, but the integration fixture failed before its first assertion at SQL connection open (`Win32Exception: semaphore timeout`). The SQL service was Running; a second gate fell to 1.624/1.650/1.716 GiB. The direct fixture command is the red-capable loop, but this attempt did not reach the new schema assertion. Ranked causes for a later controlled retry are memory pressure (predicts recovery when three gate samples remain above 2.5 GiB), SQL connection exhaustion (predicts active sessions/pool saturation despite sufficient memory), and instance responsiveness (predicts an independent connection also fails). No SQL schema, migration or product pass is claimed; the uncommitted schema test was removed because it could not meet the red/green gate.

## WU-FI-001e form UX review — 2026-11-05

- `web-design-guidelines` review: `credit-limit-page.ts` form labels already had explicit input associations, local field errors and focus after invalid submit. At the form customer/date/amount labels, required state was invisible until failed Save (E4); add visible `*`, native `required` for inputs and `aria-required` for the customer picker. Screenshots `6.17-required-*` inspected in zh-Hant, zh-Hans and en, light/dark; the first dark capture was taken before the modal rendered, so the test now waits for the form to be visible before capture.
- Cancel previously called `closeDialog()` even after an edit; it silently lost input. Reuse `ErpDialogService.confirm` and the shared `unsavedChangesGuard`, plus native `beforeunload`. Keep the immediate close for pristine forms and the direct close after a successful save or stale-version response. The modal intercepts pointer events on the background menu, so the Playwright regression checks Cancel stay/discard and saved-row immutability; the shared guard's unit suite covers route navigation. No API or schema changes.
- The prior overlap E2E timed out at theme selection because its dirty Cancel now opened the expected confirmation. It explicitly confirms discard before continuing. Credit-limit E2E 9/9, frontend 748/748, DocGen 22/22, isolated consistency 0 Error/580 Warning. Review found no remaining P1/P2 issue in the five new screenshots.

## WU-FI-001b1 limit write review — 2026-11-04

- 問題：更新／停用需要客戶編號才能取鎖，但在鎖外讀到的列可能已被他人修改。原因：鎖鍵依客戶而定。修改：鎖外只讀不可變的 `customer_id`（不追蹤），取鎖後在同一交易重讀整列並檢查版本與狀態；效果：舊版本一律 409，不會以鎖外資料寫入。
- 問題：MD 客戶與本位幣檢查若放在交易內，會延長持有信用鍵的時間並阻擋 SD 信用判斷。修改：兩項唯讀檢查在取鎖前完成，交易內只做重疊、版本與寫入；效果：鎖持有時間最短，失敗時亦不會留下新信用鍵（測試已驗證 0 筆）。
- 問題：重疊查詢若包含停用列，停用歷史會永久阻擋同期新額度；若允許重新啟用，則舊列可能悄悄恢復生效。修改：只比對 Active 列，不提供重新啟用（ADR-074）。

## WU-FI-001a implementation review — 2026-11-04T09:21:58+08:00

- 問題：首版 `AcquireCreditLockAsync` 依設計以 `UPDLOCK, HOLDLOCK` 讀取尚不存在的信用鍵。原因：HOLDLOCK 在唯一索引的空隙取 key-range 鎖，第一筆未提交的鍵（客戶 501）令同公司另一客戶 502 等待至 30 秒命令逾時（真實雙連線測試紅燈）。修改：pair applock 已序列化同一對的查找／新增，改為 `UPDLOCK, ROWLOCK` 並以 `SCOPE_IDENTITY()` 取回新鍵（ADR-073）。效果：不同客戶互不阻塞，FI-CREDIT-021 通過，整組 10/10 由約 50 秒降至約 21 秒。
- 問題：初稿以 `SET LOCK_TIMEOUT` 變數設定逾時並在批次尾重設為 -1。原因：會覆寫呼叫端連線的工作階段設定。修改：移除，只用 `sp_getapplock @LockTimeout`；仍把 SQL 1222 對應為 `FI.CREDIT.LOCK_TIMEOUT`。
- 問題：未平衡應收加總可能超過 decimal(19,4) 令讀取溢位。修改：SQL 端超出上限時回傳 -1 哨兵值，服務轉為 `ExposureUnavailable`，不拋未預期例外、不當作零。
- 問題：子表原計劃以代理鍵 `credit_key_id` 指向信用鍵，無法由 SQL 保證子列的公司／客戶與鍵一致。修改：以複合替代鍵 `(company_id, customer_id)` 作 FK，既有查詢索引同時覆蓋 FK，免多一個索引。

## WU-FI-001a first-key concurrency review — 2026-10-29T16:06:35+08:00

Review found that relying on the permanent row's unique index alone leaves a first-use race: the losing insert can raise a duplicate-key error after waiting, and its transaction may no longer be usable for the required locked exposure read. The design now acquires a transaction-owned SQL application lock scoped to the exact company/customer pair before row creation or lookup, then retains the row lock until caller commit or rollback. FI-CREDIT-021 explicitly covers the waiting, rollback and independent-pair paths. No production change is claimed; the real SQL red test remains gated by the 2.5 GB free-memory threshold.

## WU-FI-001a schema naming review — 2026-10-29T15:57:57+08:00

Review found that the provisional `fi_credit_key` and `fi_credit_limit` table names violate the database prefix map, which assigns receivables to `ar_`. Changed the schema assertion and planned data structure to `ar_credit_key` and `ar_credit_limit`, preserving the existing AR receivable name. This prevents the migration from cementing a nonstandard prefix. No migration exists yet. A serial integration build was stopped when free physical memory fell to about 0.40 GB; therefore compilation of the renamed SQL test and its red result remain unverified. The existing credit contract tests passed 3/3 from the prior build.

## WU-FI-001a schema test checkpoint — 2026-10-29T13:22:28+08:00

Review found that the existing value tests omitted the exact SQL decimal ceiling, invalid version and unknown unavailable reason. Added these boundaries; the credit contract suite passes 3/3. The new real SQL schema assertion fixes the minimum permanent key, limit and posted AR tables, unique/lookup indexes and date/amount checks before implementation. Integration project build passes with zero warnings. SQL execution remains gated by available physical memory; the test has not yet demonstrated a red result, and no migration or service has been claimed.

## WU-FI-001a contract checkpoint

Review found that a nullable limit alone could let an SD caller treat missing FI data as zero. The contract uses an explicit availability reason and only creates an available snapshot after checking company/customer identity, ISO currency shape, `decimal(19,4)` range and nonnegative AR. The interface carries the caller's `DbTransaction`, making the lock and read transaction boundary visible. No FI provider is registered, so SD cannot use a placeholder result. A normal test build expanded compiler processes and reduced free memory below 0.2 GB; serial isolated build plus two targeted tests passed. SQL red tests, migration, transaction lock and AR persistence remain required before WU-FI-001a can close.

## WU-FI-000d design review

The existing architecture text permitted deferred FI posting after SD/PUR document completion, while current SD/PUR acceptance requires atomic FI effects. ADR-071 records the transaction rule for financial source posting. No production code was changed in this design unit. The planned contract separates FI open AR from SD unbilled commitments and requires a database credit-key lock, avoiding double counting and process-local race conditions. Real SQL tests remain necessary before this is considered working credit control.

## WU-FI-002d design review

Review found three risks in the initial source concept: trusting an SD-supplied snapshot without checking its saved issuing state, crediting an invoice already fully settled into negative AR, and treating an unknown timeout as permission to post a new FI source. BR-FI-007 requires an SD-owned saved-source verification contract; BR-FI-012 rejects credit below zero until a refund/unapplied-credit flow is designed; BR-FI-008 requires source-key lookup and immutable payload comparison. FI source uniqueness includes soft-deleted history, and FI returns `changed=false` for identical replay. No production code or executable financial test was added. DocGen unit tests passed 7/7; direct artifact generation was blocked by another process holding `MyERP_SRS.docx` open, so generated-document consistency was not claimed. Real SQL and authorised HTTP remain required for 002a/b/c.

## WU-FI-003d design review

The initial proposal risked deriving AP directly from caller totals, posting a stock purchase to an unspecified account and retrying an unknown timeout as a fresh source. BR-FI-015/017 require FI to verify persisted PUR source and saved components; BR-FI-018 rejects missing account policy instead of assuming receipt accrual or changing INV valuation; BR-FI-016 resolves committed source by permanent key. BR-FI-020 fixes lock order and transaction scope. No production code or payable product test exists in this design slice; real SQL and authorised HTTP are mandatory for WU-FI-003a/b/c.

## WU-FI-004d design review

The first GL model could have accepted arbitrary caller-provided lines, selected a period from processing time or treated an unbalanced base journal as a rounding difference. BR-FI-023–027 instead require a saved source date, FI-owned mapping and MD postable-account validation, plus an exact checked base balance. BR-FI-028–029 require permanent source uniqueness and same-transaction rollback with the upstream state. The design separates a reusable internal posting service from public read and period APIs, so an HTTP client cannot create a journal directly. No production code or executable GL test was added; WU-FI-004a/b/c must prove the invariants against real SQL, HTTP and UI before any Posted claim.

## WU-FI-005d design review

Review found that a receipt could be mistaken for settled AR, allowing SD credit to reopen before an invoice is actually paid. BR-FI-034/038 separate unapplied cash from committed receipt allocations and expose only the latter in FI open AR. The initial row-key idea also risked forbidding a legitimate second partial allocation of the same receipt to the same invoice; uniqueness is scoped to a settlement and receivable. BR-FI-036 fixes credit, receipt, receivable, settlement and GL lock order to guard two-connection over-allocation. No product code, migration, UI or executable financial test was added; FI-AR-COLL-001–028 are planned acceptance cases for 005a/b/c.

## WU-FI-006d design review

Review found that an approved payment could incorrectly clear AP before any payable was allocated. BR-FI-043 makes the payment an unapplied clearing balance and reduces open AP only for committed settlements. A per-payment lock alone would permit two payments to over-allocate one payable, so BR-FI-045 uses a common supplier lock before payment and payable keys, with reread under the SQL transaction. Separate partial settlements of the same payment and payable remain valid; row uniqueness is per settlement. BR-FI-047 resolves unknown timeout through a committed source lookup and never treats an in-flight row as success. The FI-owned payable ID prevents trusting a client-supplied PUR invoice number. No production code, migration, UI or executable financial test was added; FI-AP-PAY-001–028 are planned acceptance cases for 006a/b/c.

## WU-FI-007d design review

The first other-receipt concept could have treated a customer-named receipt as AR payment, or posted an unidentified advance directly to income. BR-FI-051/055 require a non-invoice earned-income category and keep AR, SD commitment and unapplied-sales-cash unchanged; an advance needs a separate liability contract. BR-FI-052/053 require FI-owned account mapping, MD validation and one saved-source GL transaction, avoiding client-selected accounts and partial SYS approval. BR-FI-054 preserves source/reference uniqueness through soft deletion and resolves unknown timeouts by committed lookup. No product code, migration, UI or executable financial test was added; FI-AR-OTHER-001–020 are planned acceptance cases for 007a/b/c.

## WU-FI-008d design review

The first other-payment concept could have treated any supplier transfer as settled AP or expensed a supplier advance/prepayment immediately. BR-FI-059/063 constrain it to an incurred non-invoice expense, leaving open AP and PUR unchanged; advances and prepaid assets require separate contracts. BR-FI-060 rejects AP control, payment clearing and prepaid-asset mappings. BR-FI-061/062 fix same-transaction posting, permanent source/reference uniqueness and committed-source timeout recovery. The reference key is scoped to withdrawal direction so a deposit does not collide accidentally; 008a must prove its exact SQL constraint alongside the existing purchase-payment rule. No product code, migration, UI or executable financial test was added; FI-AP-OTHER-001–020 are planned acceptance cases for 008a/b/c.

## WU-FI-009d design review

Review found three risks: using today's open AR/AP as an old opening balance, treating an unapplied receipt/payment as an allocation, and paging by a maximum identity that could include a transaction committed later with a lower identity. BR-FI-068–070 use signed committed source movements, exclude unapplied cash and require a durable cutoff for the exact committed set. FI-STMT-008/009 require two-connection and token tests before BI exposes paging/export. BI retains ownership of the statement reports and cannot read FI tables. No product code, migration, UI or executable financial test was added; SQL-dependent acceptance remains TODO.

## WU-FI-010d design review

Review found that selecting GL bank lines by the current MD account mapping could silently move old transactions to a renamed or remapped fund account. BR-FI-075/076 require a saved fund identity on each cash leg. A second risk was deriving historical opening from today's balance or paging with a maximum identity despite out-of-order commits; BR-FI-078/079 require signed posted history and a proven committed cutoff. BR-FI-082 keeps external statement differences separate from the book and forbids an automatic balancing journal. FI-CASH-009/016/018 cover these boundaries. No product code, migration, UI or executable financial test was added; WU-FI-010a/b and WU-FI-011d retain their distinct acceptance work.

## WU-FI-010a1 foundation review (2026-12-07T18:30:43+08:00)

The initial separate company-scoped FKs could still combine a source key and GL line from different journals. The model now uses composite `(company, source, journal)` and `(company, journal, line, account)` references, so the saved cash leg must point to the same posting. A unique company/line key blocks duplicate projections, while balances remain derived. Real SQL schema test was red before migration and green after; this slice exposes no read API and does not claim cash posting coverage.

Architecture regression initially failed because its fixed FI DbModel registration list still expected 19 models; adding the new projection made 20. The focused red signal was `FinanceModuleTests.ModuleOwnsCreditContractAndArTables`; its expected list now includes `FiCashBookDbModel`, and the full Architecture suite passes 2473/2473. No diagnostic instrumentation remains.

## WU-FI-011d design review

Review found three risks: an import retry could duplicate bank evidence, an automatic match could consume the same FI cash leg twice, and a reviewer might mistake an approved difference for a posted journal. BR-FI-085 fixes durable row identity and per-row outcomes; BR-FI-088–089 require unique eligible one-to-one matches, SQL uniqueness and fixed lock order; BR-FI-090–091 keep approval and accounting adjustments separate. The CSV contract rejects split deposits, FX and unsafe formula-bearing text until explicit policy exists. No product code, migration, UI or executable financial test was added. FI-RECON-001–030 remain planned acceptance for 011a/b/c; real SQL is unavailable while the service is stopped.
## WU-FI-012d design review

Review found that storing an editable card book value would let it diverge from GL; BR-FI-097 derives it only from committed depreciation sources and requires journal reconciliation before period close. Full-month depreciation and last-month residual rounding are explicit in BR-FI-095–096 to avoid cumulative over-depreciation. Disposal can otherwise understate accumulated depreciation or post proceeds twice; BR-FI-099 requires scheduled depreciation through disposal month and a distinct, checked proceeds source. Permanent source keys and the asset/period lock guard retries and concurrent runs. No product code, migration, UI or executable financial test was added; FI-FA-001–029 are planned acceptance for 012a/b/c/e while SQL is unavailable.

## WU-FI-013d design review

Review found four risks: treating an internal approved draft as a government filing, deriving current tax from today''s MD rate, reconciling a tax draft against an unrelated GL period, and using a maximum source ID as a committed cutoff. BR-FI-103–111 bind source treatment and tax point to saved policy, separate approval from external evidence, compare tax detail to the exact Posted GL leg by source/period/account, and require a durable committed set for pagination. FI-TAX-007/011–12/021/027/030 require real SQL and UI proof. Nonrecoverable input remains visible as gross tax but cannot inflate claimable input. No product code, migration, screen or executable financial test was added; WU-FI-013a/b/c retain acceptance. SQL service is stopped.

## WU-FI-014d design review

Review found that applying today's MD rate to a Posted invoice would rewrite history; BR-FI-113–114 and FI-FX-001–002 require immutable rate and base snapshots. A settlement journal could double-count an unrealised valuation if it computes realised gain against the already valued base; BR-FI-115–118 separate historical base, saved settlement base and overlay release, and FI-FX-006–007/015 test partial/full settlement against valuation. A maximum source ID is unsafe under out-of-order SQL commits, so BR-FI-117/121 require a durable committed set and a conflict check when settlement races valuation. Each exposure result is atomic and run counts reflect only committed results. No product code, migration, screen or executable financial test was added; WU-FI-014a/b/c retain acceptance while SQL is stopped.
# WU-FI-015d design review — 2026-10-24T17:45:48+08:00

- 發現：只按 period 的最大 journal ID 判斷月底來源會漏掉先取得 ID、後提交的來源。修改：BR-FI-134 規定可驗證的已提交來源清單及月結前重新比對；FI-CLOSE-011/012 留雙連線驗收。效果待真實 SQL 測試證明。
- 發現：稅務申報、銀行對帳、BI 匯出與 GL 關帳可能被混為一個狀態。修改：BR-FI-141 明確分離；重開要求記錄下游修訂依賴。無產品程式可優化。
- 發現：年結重開若直接刪除結轉分錄將破壞 Posted 不可變性。修改：BR-FI-140 要求新補償來源與反向次序；FI-CLOSE-004/019/021 留驗收。
- 本切片只做設計；編譯、migration、真實 SQL、HTTP 和畫面驗收未執行，不計產品完成。

## WU-FI-001b2 credit limit HTTP (2026-11-04)

- 發現：查詢服務需要與寫入服務相同的「目前公司 + 該動作權限」檢查，複製一份會令兩處 403 規則日後分歧。修改：抽出 `FinanceAccess.RequireAsync`，`CreditLimitCommandService` 與 `CreditLimitQueryService` 共用。效果：寫入既有 `CreditLimitCommandTests` 不變仍通過，查詢 403 測試直接覆蓋同一程式路徑。
- 發現：`CreditLimitStatus` 預設以整數輸出，與資料庫文字及 UI 顯示不一致，HTTP 測試讀 `status` 時失敗。修改：列舉加 `JsonStringEnumConverter`（與 INV／MD 列舉做法一致）。效果：API 回 `"Active"`／`"Deactivated"`，查詢字串 `status=Deactivated` 亦可綁定。
- 發現：列表若靜默忽略 `keyword` 會令使用者以為已搜尋。修改：明確 400 `keyword`（ADR-075），客戶搜尋留給 001c 的 MD 選擇器。
- 發現：分頁排序同值時次序不穩。修改：每種排序都以 id 同方向作最後排序；測試以兩筆同 `effectiveFrom` 證明。

## WU-FI-001c（2026-11-04）

- 發現：API 以 JSON 數字回傳 decimal(19,4)，超過約 9×10¹¹ 的 4 位小數在 JavaScript double 會被四捨五入；若編輯時以此值回填再保存，會靜默改小額度。修改：服務以文字模式讀取回應並保留 `"amount"` 原始字串（`amountText`），顯示以 BigInt 加千分位，寫入以十進位文字送出（ADR-076）；新增 HTTP 測試證明最大值逐位保存。效果：單元與 E2E 證明 999,999,999,999,999.9999 建立、重讀與編輯回填都不失真。
- 發現：文字模式下錯誤本文變成字串，`apiErrorKey` 讀不到 `errorCode`／`traceId`。修改：`jsonErrors()` 把字串本文還原為 JSON 再拋出。效果：409／422／500 具名提示與 traceId 均有單元測試。
- 發現（UX 審查 P1）：版本衝突後對話框仍持有舊版本，每次重按保存都 409。修改：過期版本或已停用時關閉對話框、在列表上方顯示原因並重讀。效果：E2E 斷言對話框關閉、列表顯示對方版本、金額未變且沒有成功訊息。
- 發現（web-design 審查）：成功訊息非即時區域、表單欄位缺 name/autocomplete、驗證失敗未聚焦。修改：成功訊息放入 `role=status` 區域（`display:contents` 避免空白間距）、補 name/autocomplete/spellcheck、驗證失敗聚焦第一個錯誤（未選客戶時聚焦選擇按鈕）。效果：E2E 斷言焦點位置。
# WU-FI-001d customer labels (2026-11-04)

- Problem: credit-limit rows opened without the MD picker showed only `Customer #id`, and a deep-linked filter could not name its customer. Cause: FI responses had only an ID and FI cannot query MD tables. Change: MD added `ICustomerLabels` as one untracked, company-filtered batch read including soft-deleted history; FI enriches only its already scoped page/detail/committed write result; the frontend uses server labels and keeps the picker as a fallback (ADR-077). Effect: real SQL/HTTP, unit and Playwright assertions show names without a picker, historical names, null for foreign/unknown IDs, and no cross-company disclosure.
- Review: the initial label tests reused FI-CREDIT-021, which already names the permanent key race. New tests were renumbered 022/023 and traceability updated. The list sends distinct customer IDs in one call rather than querying once per row. A second check found that storing server labels in the picker cache could leave an obsolete name after MD returned null; separate server/picker maps now revoke an old server value and retain a genuinely selected picker value as fallback, with a unit assertion. Screenshot review (26 images) found no new P1/P2 issue; the pre-existing required-field marker and unsaved-form guard remain WU-FI-001e. Web Interface Guidelines review of the changed label flow found no new accessibility, keyboard, focus, URL, theme or locale issue; existing form findings are tracked in 001e.
- Playwright regression: after the separate server/picker maps, selecting a customer in the create form returned one correct row and the dialog epoch matched, but the DOM still said "not selected" in 3/3 focused runs. Cause: zoneless Angular did not schedule a render for the reactive-form update because server labels had removed the template's dependency on the picker signal. The picker callback now calls `ChangeDetectorRef.markForCheck()` after setting the form control. The existing FI-CREDIT-004/011 Playwright assertion is the regression guard; temporary `[DEBUG-fi-label]` probes were removed.
- Transaction review: the first implementation looked up an MD label after `InLockedTransactionAsync` committed. A real SQL fault-injection test showed a 500-shaped exception with one committed `ar_credit_limit` row (FI-CREDIT-024 red). The command now enriches its result before commit; the same test is green with zero limit/key rows. This keeps the API result aligned with the write outcome. The same transaction and current-company filter guard the read; no MD table is accessed by FI directly.
- 2026-11-04T15:54:44+08:00 verification review: SQL-backed DocGen initially reported 21 errors because FI item columns did not use the parser's `Item` / `Related REQ_F` headings and SD's interface table used a full SRS path rather than the `{module}.{interface}` source ID. Correcting the source tables yielded 0 Error / 581 Warning. Debug build passed. A full backend run then hit a SQL write timeout in `CustomerLabelTests` and a missing JSON property in `AuditLogApiTests` while free physical memory fell to about 1.55 GiB. The run was stopped; neither failure is counted as a product regression or as a passing full suite without isolated reproduction. Resource diagnostics found no safe background process to reclaim; the largest groups were interactive. Next attempt must gate memory, reproduce each targeted test separately, then rerun the full suite.
- 2026-11-04T20:57:27+08:00 third verification attempt: memory gate passed (2.842/2.840/2.776 GiB). The first isolated CustomerLabelTests run timed out in the shared fixture while setting READ_COMMITTED_SNAPSHOT during database creation; it never entered the test method. A SQL DMV query showed no persistent myerp_test session afterward. A second isolated run passed 1/1, and the isolated AuditLogApiTests passed 1/1. The single-thread full solution run passed DocGen, Shared and Architecture, then NumberGeneratorTests.ParallelGenerationFromManyContextsNeverDuplicatesOrSkips timed out at its SQL command after 30 seconds. Free physical memory fell to 1.72 GiB, so the incomplete integration run was stopped. No code or test was changed because the observed failures do not isolate a FI defect; full integration acceptance remains blocked and is recorded in blocked.md.
# WU-FI-004a2b overlap policy — 2026-11-05T06:59:48+08:00

- Resource checkpoint: memory gate 1.802/1.825/1.794 GiB DEFER; independent `sqlcmd` connection returned 1. SQL fixture, migration, company lock and concurrent exclusion remain WU-FI-004a2.
- Review: an edit must exclude its own persisted row while a create must compare with every row. The new pure helper uses the existing inclusive, company-scoped `Overlaps` rule, compares Closed rows too, and short-circuits on the first conflict. Targeted tests failed to compile before implementation and passed 2/2 afterward.

## WU-FI-004a2g review (2026-11-05T11:31:16+08:00)

- Test-first signal: the new real-SQL creation test failed compilation because `GlPeriodWriteService` did not exist, then passed after implementation. A second integration case confirms reversed ranges, company mismatch and zero saved rows.
- The create service locks the company before re-reading periods; its own-row exclusion cannot apply to a new row. The transaction owns the applock until commit/rollback, and the current-company check prevents a caller from selecting another company ID.
- The earlier MD `AccountTests.ConcurrentParentDeleteAndChildCreateNeverOrphanChildren` timeout reproduced in isolation with `dotnet test --project tests/backend.integration/MyERP.IntegrationTests/MyERP.IntegrationTests.csproj --no-build --filter-method '*ConcurrentParentDeleteAndChildCreateNeverOrphanChildren*' --max-threads 2`: `CompanyLock.RunCoreAsync` returned SQL error 51000 after its 15-second applock wait. Ranked causes to investigate: opposing parent/child lock order, a SQL row lock retained while waiting on applock, or an independent lingering transaction. This is not attributed to FI and no MD lock behavior was changed.
- Remaining FI risks: test two concurrent create connections with a barrier; implement update/delete only after a real Posted journal source exists. The service has no HTTP entry point yet, so UI and permission acceptance remain 004b/004c.

## WU-FI-004a2h concurrent creation (2026-11-05T11:58:57+08:00)

- Test: `SimultaneousCreatesSerializeByCompany` releases two same-company creates through one `TaskCompletionSource` barrier, then holds another company's `gl_period` applock in an open transaction and proves a third company's create completes within 5 seconds. The cross-company check was strengthened from two unrelated parallel creates (left by the interrupted previous round), which could not distinguish "not locked" from "locked briefly".
- Diagnosis (diagnosing-bugs): the first three runs failed with error 51020 after the 15-second applock wait; the next six runs passed (single method, a 4-run loop, `--max-threads 1`) and the class passed 8/8 with `--max-threads 2`. The hypothesis "xunit synchronization-context starvation" was falsified because `--max-threads 1` passed. During the failing window an independent `sqlcmd` login to `localhost\MSSQLSERVER2022` timed out with a pre-login delay, so the leading explanation is an intermittent SQL instance stall, not the lock design; this matches the earlier AccountTests/NumberGenerator timeouts. No product code changed.
- Remaining risk: a 15-second applock timeout surfaces as a raw `SqlException`; 004b must map it to a retryable conflict/unavailable error rather than a 500.

## WU-FI-004a3a source replay preflight (2026-11-05T12:07:22+08:00)

- Test-first: the five replay tests initially failed compilation because the source decision types did not exist. The first implementation passed, then a new outer-whitespace case failed (`InvalidSource` expected, `New` actual); canonical text validation made it pass. The rule uses ordinal identity and fingerprint comparison, returns a saved journal ID only for an exact replay, and rejects a mismatched saved row rather than treating it as a new key.
- Review: this is a pure decision over a caller-supplied committed row. It cannot establish that a row committed, reserve the permanent key, validate MD accounts or post GL. These remain 004a3b/004a3. No SQL schema or HTTP/UI changed in this slice.
- Verification: Architecture 329/329, Shared and DocGen test projects passed, Debug solution build had zero warnings/errors. Full SQL integration did not pass: `AccountTests.ConcurrentParentDeleteAndChildCreateNeverOrphanChildren` hit `Company lock was not granted` after 15 s, `NumberGeneratorTests.ParallelGenerationFromManyContextsNeverDuplicatesOrSkips` hit a 29 s post-login timeout, and `SalesOrderAuthorizedHttpTests.AuthorizedManualDraftUsesRealReferencesAndPersistsHttpChanges` saw an unexpected 500. The run was stopped after these failures; independent sqlcmd succeeded before and after, so SQL availability is intermittent. No unrelated test or product code was changed. The existing targeted AccountTests loop and SQL-instance diagnostics in 004a2g/h remain the repro path; full integration acceptance remains open.

## WU-FI-004a3b journal schema review (2026-11-05T12:17:07+08:00)

- Real SQL red showed the three tables absent. The generated migration was checked for a reversible Down, permanent unfiltered source uniqueness, same-company composite FKs, indexed FK columns and the Posted-date index. The initial generated C# triggered CA1861; the repository's migration pragma was applied, after which the focused integration tests passed.
- `gl_journal` and `gl_journal_line` preserve saved business date and account snapshots without direct MD table access. A database check cannot compare header totals with an arbitrary number of lines, so WU-FI-004a3 must validate and write all rows atomically. Current schema does not expose an unsafe posting API.

## WU-FI-004a3n decision review (2026-11-05T21:14:40+08:00)

- Test-first signal: the new decision tests failed compilation with CS0246 for `GlPostingDecision`; the implementation then passed the five initial cases. Two supplementary cases cover changed mapping for a new source and a mismatched saved identity.
- Review finding: a committed replay must bypass current period/account checks, since those conditions can change after posting. A foreign-company caller must be rejected before any saved journal ID is returned. The pure decision exposes one of `JournalId` or `PeriodId`, never both; failed decisions expose neither.
- Verification: Architecture 399/399, DocGen 22/22, Debug solution build zero warnings/errors. SQL memory gate sampled 1.609/1.562/1.563 GiB and returned DEFER; no SQL fixture, migration, HTTP or UI acceptance is claimed. The future writer must still prove its committed lookup and lock order.

## WU-FI-012f depreciation schedule review (2026-11-05T21:31:36+08:00)

- Test-first signal: the new tests failed to compile with CS0246 because `FixedAssetDepreciationInput` did not exist. The first implementation then failed to build with CS1573: a partial `<param>` doc was not allowed under warnings-as-errors. The note was moved into the summary.
- Review finding: a 0-decimal currency with a sub-unit base (cost 1, life 3) produced 0-amount months that were still marked `Allowed`, and a 0 journal would fail BR-FI-026. Added `ZeroAmount` and kept `FullyDepreciated` for months after the cap. A further case (cost 5, life 8, 0 decimals) proves that a rounded-up base is capped and no month goes negative (ADR-078).
- Verification: targeted 28/28, then 29 tests with the life-1/exhausted supplement, Architecture 435/435, DocGen 22/22, Debug solution build 0 warnings/errors. SQL memory gate 2.050/1.971/1.974 GiB returned DEFER, so no SQL, HTTP or UI acceptance is claimed.

## WU-FI-012g depreciation batch outcome review (2026-11-05T21:39:42+08:00)

- Test-first signal: the new tests failed to compile with 18 CS0246 errors because `FixedAssetDepreciationCandidate` and related types did not exist. The first implementation then failed the warnings-as-errors build with CA1859 (`IReadOnlyDictionary` parameter on a private helper); it now takes the concrete `Dictionary`.
- Review finding: a summary could silently accept attempts for skipped or unknown assets, or a rolled-back attempt without an errorCode, which would show a failed asset without a cause (BR-FI-102). `Summarize` now rejects unexpected, duplicate, missing and inconsistent attempts with the asset ID and returns no counts. A supplementary test proves a closed period accepts no posting attempt and keeps asset-ID order.
- Verification: SQL memory gate 1.879/1.887/1.885 GiB DEFER; targeted 11 batch tests, Architecture 446/446, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-012h disposal cutoff rule review (2026-11-05T21:46:18+08:00)

- Test-first signal: the new tests failed to compile (CS0246/CS0103) because `FixedAssetDisposalInput`, `FixedAssetDisposalStatus` and related types did not exist. The first implementation passed all 28 targeted tests.
- Review finding: the gap scan stops at the end of the useful life, so a disposal far after life end (year 9999) costs at most 600 iterations. It must still find a gap inside the life. A supplementary test proves that the gap is reported and that a complete history gives zero book value. Card validation reuses `FixedAssetDepreciationRules`, so field errors cannot drift between depreciation and disposal.
- Verification: SQL memory gate 1.817/1.845/1.844 GiB DEFER; targeted 29 disposal tests, Architecture 475/475, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-012i acquisition Draft field rule review (2026-11-05T21:53:31+08:00)

- Test-first signal: the new tests failed to compile (22 CS0246, 52 CS0103) because `FixedAssetAcquisitionDraftInput` and related types did not exist. The first implementation passed all 47 targeted tests.
- Review finding: with an invalid cost, a residual above the SQL `decimal(19,4)` maximum must still be reported. Otherwise the user fixes cost and only then learns of a second error. A supplementary test proves both errors are returned. Amount scale is skipped when the currency is invalid, so the form shows only the currency error.
- Verification: SQL memory gate 1.945/1.946/1.960 GiB DEFER; targeted 48 Draft tests, Architecture 523/523, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-013e tax detail line component rule review (2026-11-05T22:00:59+08:00)

- Test-first signal: the new tests failed to compile (CS0246/CS0103) because `TaxDetailLineInput`, `TaxRole` and related types did not exist. The first implementation passed 32 of 34 targeted tests; both failures were test inputs that broke two rules at once (a cost account on recoverable input, and an invalid gross next to an invalid tax). The inputs were corrected and a separate assertion now proves both errors are reported together.
- Review finding: when one credit component has a wrong scale, over-credit on another valid component must still be reported, otherwise the user fixes the scale and only then learns the credit is too large. A supplementary test proves both errors are returned. Account checks are skipped while the treatment is missing or invalid, so the form shows only the treatment error.
- Verification: SQL memory gate 1.902/1.891/1.887 GiB DEFER; targeted 35 tax line tests, Architecture 558/558, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-013f tax return period rule review (2026-11-05T22:08:19+08:00)

- Test-first signal: the new tests failed to compile (20 CS0246) because `TaxReturnPeriod`, `TaxReturnSource` and related types did not exist. Before the first test run, review found that a total above the SQL maximum would also blame the derived net, so one cause produced two errors; the net is now checked only when its components fit. The first test run then passed 40 of 40.
- Review finding: two calendar rows with the same period ID covering one date must not be collapsed and silently assigned. Assignment counts covering rows, not distinct IDs, so the date is `Ambiguous`; a supplementary test proves it.
- Verification: SQL memory gate 1.988/2.006/1.995 GiB DEFER; targeted 41 period tests, Architecture 599/599, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-013g tax-to-GL reconciliation rule review (2026-11-05T22:15:42+08:00)

- Test-first signal: the new tests failed to compile (24 CS0246) because `TaxGlReconciliationRules` and its records did not exist. Before the first run, review corrected one test expectation: a nonzero tax without account is a `glAccountId` error even when its amount scale is also wrong, so both fields are reported once each. The first test run then passed 36 of 36.
- Review finding: comparing only account or period totals would let two wrong sources offset each other. Matching is per detail through the stamped tax detail ID, totals are informational only, and a supplementary test proves offsetting differences still block approval.
- Review finding: a manual journal on a tax account or a leg of another period's detail would be invisible to a detail-driven loop. Every untagged or unknown-detail line is reported as `Unmatched` with its GL line and journal IDs.
- Verification: SQL memory gate 2.061/2.063/2.105 GiB DEFER; targeted 36 tests, Architecture 635/635, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-014e realised exchange-difference rule review (2026-11-05T22:24:13+08:00)

- Test-first signal: the new tests failed to compile (CS0246/CS0103) because `FxRealisedDifferenceRules` and its records did not exist. The first test run then passed 35 of 35.
- Design finding (problem → cause → change → effect): per-allocation rounding of a proportional base can over-release at a midpoint (four allocations of 0.005 rounding to 0.01 each exceed a 0.02 base) and leave the final allocation negative. Release is computed cumulatively and the allocation's base is the increment, so every release is non-negative and the total equals the historical base exactly (ADR-084).
- Review finding: `historical base × cumulative original` can exceed the decimal range for `decimal(19,4)` maxima. The rule falls back to multiplying by the ratio (< 1, 28 significant digits); a supplementary test proves the half-way release of a maximum exposure is exact.
- Review finding: 014a will run allocations in separate transactions. A supplementary test proves that continuing from the committed discharge gives the same per-allocation results as one batch, and a committed base that does not match the cumulative formula is rejected as `Inconsistent` instead of being continued.
- Verification: SQL memory gate 2.066/2.066/1.985 GiB DEFER; targeted 37 tests, Architecture 672/672, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-014f period-end valuation and unrealised overlay review (2026-11-05T22:33:32+08:00)

- Test-first signal: the new tests failed to compile (CS0246) because `FxUnrealisedOverlayRules` and its records did not exist. The first run then failed 9 of 36.
- Design finding (problem → cause → change → effect): the "no valuation yet" state `(0, 0, 0)` was rejected as `Inconsistent` because its anchor is below the open original. An anchor of 0 now means no overlay (overlay and release must be 0), so a first valuation and a release before any valuation are valid (ADR-085).
- Test finding: two expectations were derived wrongly (scale case used an anchor above the gross, so `OutOfRange` correctly won; the decimal-overflow case did not overflow). Inputs were corrected, not the assertions weakened, and the overflow case now really exercises the ratio fallback.
- Review finding: per-allocation proportional overlay release could change sign at a midpoint or leave a residual overlay after full settlement. Attached overlay is cumulative `round(anchor overlay × open ÷ anchor open)`, so every release keeps the overlay's sign and full settlement leaves exactly zero; supplementary tests cover a value → revalue → settle round trip and a release recorded without an anchor.
- Verification: SQL memory gate 1.932/1.931/1.932 GiB DEFER; targeted 38 tests, Architecture 710/710, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-014g valuation policy and closing-rate eligibility review (2026-11-05T22:42:52+08:00)

- Test-first signal: the new tests failed to compile (CS0246/CS0103) because `FxValuationEligibilityRules` and its records did not exist. The first run then passed 41/41.
- Design finding (problem → cause → change → effect): BR-FI-117 makes each exposure its own atomic result, so a run with some excluded sources must still post the eligible ones. `PostingAllowed` is therefore "Post mode, resolved policy, at least one eligible", and exclusions are reported per source (ADR-086).
- Review finding: the reversed effective range check sat inside policy resolution, where it could never run (an applicable version always has from ≤ date ≤ to), so a malformed version would be silently ignored. It is now an input error on `policies`; a supplementary test covers it.
- Review finding: rate selection rescanned every rate for every candidate (candidates × rates). Rates of the policy source/type are now indexed by currency pair once per call; a supplementary 400-candidate × 240-rate test checks per-pair resolution.
- Supplementary tests: inclusive effective range on both ends, invalid content winning over unsupported rate type, duplicate policy key across companies, invalid candidate ID/side/company/account.
- Verification: SQL memory gate 1.996/1.991/1.996 GiB DEFER; targeted 48 tests, Architecture 758/758, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-014h FX journal composition review (2026-11-05T22:51:36+08:00)

- Test-first signal: the new tests failed to compile (CS0246) because `FxJournalCompositionRules` and its records did not exist. After one nullable-flow compile fix (CS8602 on the checked `Realised` operand) the first run passed 27/27.
- Design finding (problem → cause → change → effect): BR-FI-118 asks for a *distinct* overlay reversal leg, but folding it into the control discharge line would still balance and hide the reclassification from reconciliation. The reversal is its own `OverlayReversalControl` line plus a reversal of the original unrealised account (ADR-087), so 014b can reconcile historical discharge and overlay separately.
- Review finding: a caller could pass a valuation/release result computed for the other side; line directions would then flip silently while still balancing. The rule re-derives the signed difference from the side and rejects a mismatch as `Inconsistent`; tests cover both sides.
- Review finding: control or clearing reused as a gain/loss account would net lines inside one account and act as a plug. Such collisions are `Duplicate`; shared gain/loss accounts stay allowed because a policy may use one FX difference account.
- Supplementary tests: 128-case settlement grid and ±max valuation grid asserting balance, control movement = historical + overlay (or delta), clearing = settlement base and P&L = signed difference.
- Verification: SQL memory gate 1.827/1.802/1.845 GiB DEFER; targeted 29 tests, Architecture 787/787, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-014i FX valuation run summary review (2026-11-05T22:59:13+08:00)

- Test-first signal: the new tests failed to compile (CS0246) because `FxValuationBatchRules` and its records did not exist; the first run passed 26/26.
- Design finding (problem → cause → change → effect): a zero valuation delta is a valid outcome, but counting it as posted would report a change with no GL journal, while counting it as skipped would hide that it was valued. It is its own `Zero` result with no attempt, and it prevents `Success` (BR-FI-122), so the response never shows unqualified success when some sources produced nothing (ADR-088).
- Design finding: Preview must not claim a Posted valuation (BR-FI-119). Preview sources with lines are `Previewed` with a separate preview net, and any posting attempt in Preview rejects the summary.
- Review finding: the summary trusted `PostingAllowed`, so a Post-mode eligibility claiming no posting (or a Preview claiming posting) would still be summarised. It is now cross-checked against mode and eligible count (`InvalidEligibility`); 2 assertions added.
- Review finding: a journal composed for another delta would be counted with the wrong amount; the rule requires entry ⇔ non-zero delta and journal debit total = |delta| (`InconsistentComputation`).
- Verification: SQL memory gate 2.039/2.006/2.011 GiB DEFER; targeted 26 tests, Architecture 813/813, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-FI-004a3p persisted line account snapshot (2026-11-06T02:53:12+08:00)

- Test-first signal: SQL memory gate 2.798/2.794/2.794 GiB PASS. Baseline AccountTests + Finance* real SQL 25/25 passed. The extended `FinanceJournalSchemaTests` then failed 2/4 on real SQL (missing `account_name`/`account_version`/`mapping_version` columns and check).
- Design finding (problem → cause → change → effect): the offline draft carried account name/version/mapping version but the table could only persist ID/code, so a Posted line could not prove which MD account version or mapping it used after a rename. Added three NOT NULL columns and a positive/non-blank check (ADR-089); history no longer depends on current MD.
- Design finding: EF adds empty/zero defaults when adding NOT NULL columns. Instead of inventing a backfill, the check makes the migration fail if any legacy line exists, so no fabricated snapshot can enter history.
- Verification: migration Up/Down/Up on `myerp`; targeted real SQL (AccountTests, Finance*, MasterDataUsageTests) 30/30; full backend result recorded in progress.

## WU-FI-014j FX difference read／export reconciliation review (2026-11-06T03:13:13+08:00)

- Test-first signal: SQL memory gate 2.430/2.343/2.345 GiB DEFER, so this offline slice was chosen. The new tests failed to compile (CS0246) because `FxDifferenceReconciliationRules` and its records did not exist.
- Test defect (problem → cause → change → effect): the first run failed one test because the source helper used `100 + id` as commit sequence, so 10,001 generated sources passed the cutoff 500 and were rejected as `AfterCutoff`. This showed the cutoff check works; the helper now caps the sequence at the cutoff and 40/40 passed.
- Design finding: a source state could be counted from journal presence, but a deleted draft or rolled-back attempt carrying a GL leg would then look Posted. State is authoritative: only `Posted` sets `CountsAsPosted`, non-Posted sources must have no journal ID, and any leg tagged to them is a `LegOnNonPostedSource` difference (ADR-090).
- Design finding: CSV escaping of every cell would turn negative amounts into text (`'-100`). Only text cells (headers, reference, codes, enum names, ID lists) are escaped; numbers are written invariant and stay numeric. Leading tab／CR is also escaped in addition to the INV `= + - @` rule.
- Review finding: page offset `(pageNumber − 1) × pageSize` could overflow `int` for large page numbers; it is computed as `long` and a page past the end is empty. Two boundary tests added (exact-multiple last page, `int.MaxValue` page) plus a deleted-source leg test; a weak `Assert.False(x is false)` was replaced by explicit assertions.
- Verification: targeted 42 tests, Architecture 855/855, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## WU-BI-001a0 FI AR／AP detail as-of rule review (2026-11-06)

- Test-first signal: SQL memory gate 1.832/1.759/1.697 GiB DEFER, so this offline slice was chosen. The 33 new tests failed to compile (32 × CS0246) because `ArApDetailAsOfRules` and its records did not exist; after implementation they passed on the first run.
- Review finding (problem → cause → change → effect): two principal records for the same FI source (module, type, source ID) passed validation because only the principal ID was checked for duplicates, so a replayed source would be counted twice in rows and totals (FI-RPT-005). A second `sourceId` Duplicate input error was added with a test; the existing duplicate-ID test now uses a distinct source so each error is isolated.
- Design finding: an allocation dated before its principal (including a principal after `asOf`) would reduce a balance that did not yet exist as of that date; it is a named `AllocationBeforePrincipal` incompleteness instead of being silently dropped or counted.
- Design finding: per-principal credit and settlement can each be within `decimal(19,4)` while their sum is not; the overflow check covers the sum as well, and full-set totals are checked separately with a null principal ID.
- Supplementary tests: negative open when zero-open history is off, same-source replay. Verification: targeted 35, Architecture 890/890, Debug solution build 0 warnings/errors. No SQL, HTTP or UI acceptance is claimed.

## 2026-11-06T03:44:44+08:00 WU-BI-001a2 — FI report continuation token rule

- Test-first signal: SQL memory gate 1.498/1.505/1.481 GiB DEFER, so this offline slice was chosen. `FiReportCursorTokenRulesTests` failed to compile (CS0246) because `FiReportCursorTokenRules` and its records did not exist. After implementation all 89 cases passed on the first run.
- Review finding (problem → cause → change → effect): the first draft serialized the page size through a stray conditional on the page number. It was harmless, because the page number is always ≥ 2 after validation, but it obscured the canonical format. It was replaced with a plain `Number(b.PageSize)`, and the exact-payload test pins the format.
- Design finding: `Enum.TryParse` accepts numeric, whitespace and comma forms, and integer parsing would accept alternative spellings. The parsed payload is re-serialized and must equal the signed text byte for byte. Base64url must also be canonical (zero trailing bits). Each signed state therefore has exactly one token text.
- Design finding: check order decides the HTTP code. Request, then format, then MAC, then payload, then binding, then expiry. A tampered or mismatched token is 400 even when the manifest has expired, and a missing or short key is reported as a 500 misconfiguration rather than a client error. The MAC is compared with `CryptographicOperations.FixedTimeEquals`.
- Verification: targeted 89/89, Architecture 1023/1023, DocGen 22/22, Debug solution build 0 warnings/errors. No SQL manifest, permission, HTTP or UI acceptance is claimed.

## 2026-11-06T03:53:23+08:00 WU-BI-001a3 — FI report manifest rule

- Test-first signal: the SQL memory gate returned DEFER (1.876/1.881/1.870 GiB), so this offline slice was chosen. `FiReportManifestRulesTests` failed to compile (CS0246) because `FiReportManifest`／`FiReportManifestRules` did not exist. After implementation, all 63 initial cases passed on the first run.
- Review finding (problem → cause → change → effect): the row-level AR／AP check `open == original − credit − settlement` used unchecked-context decimal arithmetic. A hand-built or corrupt row near `decimal.MaxValue` would throw `OverflowException` instead of returning `Inconsistent`. The check now runs in `checked` with a catch that maps overflow to `rows` Inconsistent, and a supplementary test pins this (64 cases).
- Design finding: binding validation is shared with ADR-093 (`FiReportCursorTokenRules.ValidateBinding` became `internal`), so a manifest can only bind what a token can carry.
- Design finding: the digest uses length-prefixed fields, trailing-zero-free amounts and UTC ticks. SQL `decimal(19,4)` scale or a different stored offset therefore cannot cause a false `Inconsistent`, while a text-boundary shift still changes the digest.
- Design finding: member IDs are compared as an ordered sequence, not as a set. A reordered re-read (for example, a posting-time change) is inconsistent rather than silently re-paged.
- Verification: targeted 64/64, Architecture 1087/1087, DocGen 22/22, Debug solution build with 0 warnings and 0 errors. No SQL manifest, permission, HTTP or UI acceptance is claimed.

## 2026-11-06T04:01:27+08:00 WU-BI-001a4 — FI AR／AP detail export rule

- Test-first signal: the SQL memory gate returned DEFER (1.752/1.758/1.790 GiB), so this offline slice was chosen. `ArApDetailExportRulesTests` failed to build because `ArApDetailAsOfRules.Export` did not exist (CS1574 on the cref, then missing members). After implementation, all 34 initial cases passed on the first run.
- Review finding (problem → cause → change → effect): the row check and the totals sum shared one `checked` block whose overflow catch returned `rows`. Consistent rows whose sum overflows were therefore reported as a bad row instead of bad totals. Row checks now run first (per-row overflow → `rows`), and the totals sum has its own catch (→ `totals`). A supplementary test pins this (35 cases).
- Design finding: `PageArAp` and the new `ExportArAp` share one `ArApRereadErrors` helper, so the export can never accept a re-read that paging would reject.
- Design finding: export ignores the bound page size and renders every manifest member; it is byte-identical to a direct `Export` of the same report, so screen and file cannot diverge.
- Verification: targeted 35/35, Architecture 1122/1122, DocGen 22/22, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06T04:07:12+08:00 WU-BI-001a5 — FI other income／expense manifest-verified export

- Test-first signal: the SQL memory gate returned DEFER (1.882/1.872/1.863 GiB), so this offline slice was chosen. `OtherIncomeExpenseManifestExportRulesTests` failed to build with CS0117 because `FiReportManifestRules.ExportOtherIncomeExpense` did not exist. After implementation, all 13 initial cases passed on the first run.
- Refactor (problem → cause → change → effect): the AR／AP export had its request checks inline, and `PageOtherIncomeExpense` had its re-read checks inline. A second export would have copied both. `ExportInputErrors` is now shared by both exports, and `OtherRereadErrors` by the other income／expense page and export. Page and export therefore cannot diverge, and a test asserts identical errors for one re-read. The existing AR／AP and manifest tests stayed green.
- Review addition: a re-read row whose signed amount disagrees with its gross must return only `Inconsistent` errors without an exception or file. This is now covered (14 cases).
- Verification: targeted 14/14, Architecture 1136/1136, DocGen 22/22, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a6 FI report problem mapping (ADR-096)

- Test-first: the SQL memory gate returned DEFER (1.768/1.762/1.694 GiB), so this offline slice was chosen. `FiReportProblemRulesTests` failed to build with CS0246 (`FiReportProblem` missing). After implementation, all 66 initial cases passed.
- Review finding (problem → cause → change → effect): the rule results put client filters and server-wired inputs in one list, so an endpoint could report a wiring bug as a client 400 or leak `Inconsistent` field names. The cause was that nothing classified which fields the client actually sends. A frozen `ClientFields` whitelist now marks the client filters, and everything else is 500 with details kept for the log only. As a result, a wiring bug can no longer become a client 400 and no internal field name reaches the client. The first draft exposed `ClientFields` as a `HashSet` that a caller could cast and mutate; it is now a `FrozenSet`.
- Added tests: Expired／KeyInvalid／Mismatch in an unexpected collection is 500, and the whitelist is immutable (71 cases).
- Verification: targeted 71/71, Architecture 1207/1207, DocGen 22/22, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a7 FI report actor scope digest (ADR-097)

- Test-first: the previous round wrote `FiReportActorScopeRulesTests` and `FiReportActorScopeRules` but ran out of quota before committing. This round the SQL memory gate returned PASS (3.103/3.097/3.101 GiB). The uncommitted slice was still finished first, as the round rules require. The build was clean and all 36 initial cases passed.
- Review finding (problem → cause → change → effect): the canonical text writes the report kind by enum name, so renaming a `FiReportKind` member would silently change every digest. No test pinned the names. A theory now pins each kind name, and ADR-097 requires a version-prefix bump for any format change. As a result, an accidental rename fails a test instead of silently invalidating live tokens. The digest also includes the granting role IDs, beyond the backlog wording, so a revoked role invalidates tokens too.
- Added tests: kind-name pinning (3 cases, 39 total).
- Verification: targeted 39/39, Architecture 1246/1246, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a8 FI report continuation coordinator (ADR-098)

- Test-first: the SQL memory gate returned DEFER (2.215/2.284/2.294 GiB). `FiReportContinuationRulesTests` was written before the code and failed to build with CS0246 (missing types). After the implementation, 34 of 35 cases passed. The one failure was a defect in the test itself: it compared rows that hold an `AllocationIds` list, and that list is compared by reference. The test now compares principal IDs and totals.
- Review finding 1 (problem → cause → change → effect): the first draft passed the page number through a `[ThreadStatic]` field. The cause was that the per-kind page delegate took only the manifest. That hidden state was fragile under async continuations. The delegate now receives `(manifest, pageNumber)` explicitly, so the coordinator has no static state.
- Review finding 2: the token's expiry cannot be checked before the manifest is loaded. The token is therefore validated twice: once with `DateTimeOffset.MaxValue`, which proves the signature and binding before any I/O, and once with the loaded `ExpiresAt`. This costs one extra HMAC and guarantees that no database read happens for a forged token.
- Added tests: an empty page beyond the last page, and the signed manifest ID carried into the next token (37 total).
- Verification: targeted 37/37, Architecture 1283/1283, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a9 FI report first-page coordinator (ADR-099)

- Test-first: the SQL memory gate returned DEFER (1.982/1.976/2.019 GiB). The 28 new cases in `FiReportContinuationRulesTests.First.cs` (the class became `partial` to reuse the 001a8 fixtures) failed to build with CS0117 (missing `FirstArAp`／`FirstOtherIncomeExpense`), then passed 65/65 after the implementation.
- Review finding 1 (problem → cause → change → effect): `FiReportCursorTokenRules.Issue` only checks the key at the end, so a short key would have been found after an FI read and a manifest save. The coordinator checks the key length (and the TTL and clock) before the read, so a misconfigured server never writes an orphan manifest.
- Review finding 2: the page-1 call after save re-validates a report that `Create*` just verified, so it cannot fail in practice. It is kept as a defensive check (one extra pass over at most 10,000 rows); if it ever failed after save, the saved manifest is orphaned until its TTL and no page is returned. Recorded in ADR-099.
- Verification: targeted 65/65, Architecture 1311/1311, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a10 FI report single-entry dispatch (ADR-100)

- Test-first: the SQL memory gate returned DEFER (1.900/1.951/1.963 GiB). The 21 new cases in `FiReportContinuationRulesTests.Read.cs` failed to build with CS0117 (missing `ReadArAp`／`ReadOtherIncomeExpense`). After the implementation, two cases failed because they compared page rows by record equality: the rows hold nested collections, so records compare them by reference. Those two tests now compare row IDs and totals; the coverage is the same. Then 86/86.
- Review finding 1 (problem → cause → change → effect): if the dispatcher only checked the callbacks of the chosen path, an endpoint that forgot `loadManifest` would pass every first-page check and fail only when a user reached page 2. The entry checks all four callbacks (plus request and actor) before dispatching, so miswiring fails on the first call.
- Review finding 2: dispatching on `string.IsNullOrWhiteSpace(token)` would turn a blank `token` query value into a new first page with a new cutoff, which BR-FI-131 forbids. Dispatch is on `null` only; a blank token reaches `Continue*` and is 400 `token: Required` with no I/O. Recorded in ADR-100.
- Verification: class 86/86, Architecture 1332/1332, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a11 FI report frozen export coordinator (ADR-101)

- Test-first: the SQL memory gate returned DEFER (2.053/2.048/1.979 GiB). I wrote the 27 cases in `FiReportContinuationRulesTests.Export.cs` against the missing `ExportArAp`／`ExportOtherIncomeExpense`／`FiReportExportResult`. A separate red build was not recorded because the implementation was written in the same step. After implementation, one case failed twice because of a wrong assumption in the test about the CSV layout: the CSV has a metadata preamble before the header row, so it does not start with the header and has more than header + 5 lines. That test now checks that the header row and every `INV-n` document appear, and still compares the full content with the direct ADR-095 export. Then 113/113.
- Review finding 1 (problem → cause → change → effect): `Continue*` and `Export*` would each need the digest → token → load → expiry → binding／cutoff chain, and two copies can drift (for example, one copy loading before the token is validated). I extracted the chain into one private `Open` used by both. Continuation behavior is unchanged: all 86 existing continuation, first-page and entry cases still pass.
- Review finding 2: header errors were only detected by `FiReportManifestRules.Export*` after the manifest load and FI re-read. A miswired endpoint would therefore hit the database on every export before failing with 500. Headers (null, a null entry, wrong column count) are now checked with the other wiring inputs before any I/O.
- Review finding 3 (not fixed in this unit): `First*` saves a manifest for a single-page report but issues no token, so that report cannot be exported through the coordinator. Recorded in ADR-101 and as backlog WU-BI-001a12.
- Verification: class 113/113, Architecture 1359/1359, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-BI-001a12 FI report export-only token (ADR-102)

- Test-first: the SQL memory gate returned DEFER (1.938/1.931/1.930 GiB). I wrote `FiReportContinuationRulesTests.ExportToken.cs` (13 cases) and `FiReportCursorTokenRulesTests.Purpose.cs` (10 cases), and made the shared `AssertProblem` also require `ExportToken` to be null. The build failed as expected (CS0246 `FiReportCursorPurpose`). After implementation, the first run passed: FI report classes 399/399.
- Design finding (problem → cause → change → effect): the backlog's example was a page-1 token. ADR-093 continuation tokens reject page 1 at issue and at parse time, so `Continue*` can never repeat page 1. Reusing the page-2 continuation token would let a single-page report answer `Continue*` with an empty page past the end. Instead, the export token is a separate purpose with its own MAC domain (`MyERP.FI.ReportExport.v1\n`) and must point at page 1. Continuation tokens stay byte-identical, so every existing ADR-093 case passes unchanged. `Continue*` now rejects an export token with 400 and loads nothing.
- Review finding: `Export*` must still accept continuation tokens (ADR-101 cases). `Open` tries the export purpose first and falls back to continuation only when the export signature check fails. Any other export-purpose error, such as a malformed payload, a binding mismatch or a misconfigured key, is returned as is, so the token is never validated twice for a different outcome. The cost is one extra HMAC for continuation tokens on export only.
- Verification: FI report classes 399/399, Architecture 1382/1382, Debug solution build with 0 warnings and 0 errors. No SQL, permission, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-FI-004a3x1b2b1 GL posting SQL port offline (ADR-103)

- Test-first: the SQL memory gate returned DEFER (1.847/1.821/1.825 GiB). I wrote `GlPostingTransactionPortTests` (7 tests, 11 cases) first. The build then failed with CS0246 (`GlPostingTransactionPort` missing), before any implementation existed.
- Design finding (problem → cause → change → effect): there is no FI mapping table yet, so "current mapping version" had no source. A constant version would let every draft pass the mapping check. I added `IGlPostingMappingVersionSource` with a single-match rule: no match or an ambiguous match → null authority (500, nothing written). Each source adapter must now declare its mapping explicitly.
- Review finding 1: the first build failed CA1001. The port kept the latest session, which is disposable, in a field so it could read the connection state. It now keeps only a state reader, and the runner stays the only owner of the session.
- Review finding 2: after an attempt failed on a broken connection, a following `BeginAsync` failure would reuse the previous session's Broken state. That reports connection loss before any commit. `BeginAsync` now clears the state reader first.
- Verification: port class 11/11, Architecture 1551/1551, Debug solution build 0 warnings and 0 errors. No SQL, HTTP or UI acceptance is claimed.

## 2026-11-06 WU-FI-004a3x1b2b2 GL posting SQL port real SQL acceptance (ADR-103)

- Gate: the SQL memory gate passed (5.261/5.209/5.203 GiB). The port had been implemented before any SQL test (ADR-103), so this unit records the first real-SQL run instead of a red build.
- First run: `FinancePostingServiceTests` (FI-GL-SQL-001–010, 7 tests) passed 7/7 on its first execution in about 30 s. No product change was needed and `GlPostingTransactionPort` is unchanged.
- The failure paths were checked to be real, not merely green. The deadlock test (FI-GL-SQL-008) builds a genuine 1205 with a global temp table, opposite row order and DEADLOCK_PRIORITY LOW against HIGH. The KILL test (FI-GL-SQL-009) kills the posting SPID from a second connection after the locks are held. Both assert that the mapping source was called exactly twice: attempt 1 failed and one rerun posted. Both assert one journal. This confirms that the 1205 → RetryPosting path and the connection-lost → committed-lookup → rerun path run through the real port.
- Review finding 1 (problem → cause → change → effect): to inject faults into the transaction without a test-only hook in product code, the test uses the production extension point. `IGlPostingMappingVersionSource` is resolved from the attempt's own scope after both locks, so the test source shares the attempt's DbContext and transaction. Product code stays free of test seams.
- Review finding 2 (not changed): the deadlock test sets DEADLOCK_PRIORITY LOW on a pooled connection that is then broken or returned to the pool. It only affects which session is chosen as a victim in a later deadlock, never correctness. It is limited to the test connection string and needs no action.
- Not covered: retry exhaustion through real SQL would take 3 × 15 s lock timeouts. It stays covered offline in FI-GL-RETRY. The 004a2k BLOCKED retry list is not part of this unit.
## 2026-11-12T17:04:16+08:00 WU-FI-004a2 period and posting lock review

- Review: `GlPeriodWriteService` takes an exclusive transaction applock on `GlPostingWriter.PeriodLockResource(companyId)` before rereading saved periods and Posted dates. `GlPostingWriter` takes a shared lock on the same resource before reading posting authority. The lock order is period then source for posting; period writes only take the period lock. No product change was needed.
- SQL evidence: FI-GL-SQL-011 holds a real posting after its shared lock, starts a period move on a second connection, then commits the posting; the move sees the Posted date and rejects without changing the period/version. FI-GL-SQL-012 holds the exclusive period lock and closes the period; the waiting posting then rejects Closed with zero GL rows. Existing FI-GL-SQL-010 proves an uncommitted journal write rolls back and releases its locks.
- Boundary review: invalid ranges, inclusive overlap and adjacent dates, stale versions, foreign company, Posted date retention, delete protection, concurrent create/update/delete, and unchanged update are covered by the existing FI-GL period SQL and pure rule tests. Batch, file and UI error presentation belong to later GL work units.
- Verification: memory gate 4.796/4.774/4.771 GiB PASS; both new targeted SQL tests passed individually, backend full suite 3123/3123, SQL-backed DocGen 0 Error/579 Warning. A first combined `--filter-method` command selected zero tests because this test platform does not interpret `|` as method-name OR; running one method per command corrected the invocation. No debug instrumentation or product code was introduced.

## 2026-11-12T21:16:06+08:00 WU-FI-004b1 GL read API review

- The read service uses `AsNoTracking`, current-company query filters, separate period and journal permissions, stable secondary ID ordering and saved FI source/account labels. Journal detail loads only after a Posted company-scoped header is found. The database trigger still rejects mutation of Posted rows. No query accesses MD tables.
- The initial full suite exposed two architecture tests that asserted the old exact four-permission FI catalogue. The production catalogue correctly includes the two new GL VIEW permissions; the tests now assert all six and the intended seeded FINANCE, MANAGER and VIEWER grants. The targeted architecture regression is 4/4.
- Added HTTP boundary checks for page/size, invalid dates and sort, invalid IDs, maximum page size and empty subsequent page. SQL-backed `GlReadHttpTests` pass 3/3. UI presentation and period mutation remain separate work units.

## 2026-11-13 WU-FI-004c4a demo seed

- **Problem**: In the full backend run, all 10 `FinancePostingServiceTests` failed with `Unable to resolve IHostEnvironment for GlDemoSeedMapping`.
  **Cause**: Those tests build DI from FinanceModule + MasterDataModule only, without a host. The port resolves every `IGlPostingMappingVersionSource`, so the demo mapping's required dependency broke resolution for unrelated sources (SD/Invoice).
  **Change**: `IHostEnvironment` is now an optional constructor parameter. A missing environment returns version 0, the same fail-closed result as outside Development. Added a test that resolves the mapping from host-less DI and gets 0.
  **Effect**: The posting suite passes again (28/28 in the posting, seed and valuation rerun). In the same run, `InventoryValuationTests` had timed out on SQL, a known low-memory issue on the host; it passes when rerun alone.
- **Problem**: An architecture test asserted that no mapping source was registered.
  **Change**: It now asserts that exactly one source is registered, `GlDemoSeedMapping`, and that it is Scoped. This is stricter than before, not weaker.
- **Review**: Each seeder uses a fresh DI scope per company, so one DbContext never tracks entities from two companies. Posting reuses the existing service and rules; the seed adds no direct SQL writes. `SeedCompanyContext` is ignored whenever an HTTP context exists.

## WU-FI-004c4b real-API GL E2E (2026-11-13T23:28:55+08:00)

- **Problem**: Run alone, the new GL spec passed 5/5. In the full real-API run (4 workers), the GL and partner-approval specs failed with 429 `COMMON.REQUEST.RATE_LIMITED`. Together the specs make 11 logins, and the login limit is 5 per IP per minute.
  **Cause**: Each GL test logged in through the UI, and nothing in the specs waited for the limit to reset.
  **Change**: The new `realApiLogin` in `tests/e2e/support/real-api.ts` waits for the server's `Retry-After` on 429 and tries again (up to 4 attempts). The GL spec now logs in once per user for the whole file and stores the real tokens the way AuthService does. The UI login itself is still covered by `real-api-login`. `Invoke-RealApiE2E.ps1` runs with `--workers=1`, because the specs share one database and one rate-limit window. `beforeAll` hooks get 240 s for the wait. The rate limit was not raised or disabled.
  **Effect**: Full real-API run passes 10/10 in 2.0 min.
- **Problem**: sqlcmd 13 ignores `-f o:65001` and writes `NVARCHAR` in the console code page, which garbles account names.
  **Change**: Names are selected as UTF-16 hex and decoded in Node, and decimals are selected as `varchar`, so no digit goes through a JS number.
- **Review**: The spec is read-only on SQL Server. All writes go through the API and are cleaned up in `finally`, and the new period uses a random far-future year. Expected screen formats (grouped decimals, trailing zeros dropped) are derived from SQL values rather than hard-coded.

## WU-FI-002a2c invoice posting races review (2026-11-14T00:31:03+08:00)

- **Review**: `SalesInvoicePostingService` lock order (credit key → FI replay → SD read → GL applock) was checked against two live connections. The waiter is blocked on the credit applock before reading SD or touching GL, so the 15 s GL applock is never the first wait and does not need a setting. No product change was made.
- **Problem**: The tests could not show red before implementation, because the behaviour already existed.
  **Change**: A mutation run removed the `AcquireCreditLockAsync` call; several assertions failed (including INV-012), and the code was restored. The fake SD port gained an `OnRead` hook so tests can hold a connection inside the caller's transaction and record read order.
  **Effect**: FI-SALES-INV-009～013 now guard against a future reordering of locks; all 26 `FinancePostingServiceTests` pass in about 31 s.

## WU-FI-002a4b SD invoice account map maintenance review (2026-11-14T04:22:02+08:00)

- **Problem**: After `FinanceAccountUsage` started reading `gl_sales_invoice_account_map`, three `FinanceAccountUsageTests` failed in the full run with "SalesInvoiceAccountMapping is not included in the model": the test builds a `MyErpDbContext` with only the MD account and GL models. The previous round had only run the new test classes.
  **Change**: The fixture now also registers `SalesInvoiceAccountMapDbModel` (the production context always registers every module model, so product code is unchanged).
  **Effect**: FinanceAccountUsage 4/4 and SalesInvoiceAccountMapHttpTests 7/7 pass; full backend 3236/3236. Lesson: when an `IAccountUsage` implementation reads a new table, search for partial-model test contexts.
- **Review**: `SalesInvoiceAccountMapService` checks version before account validation (409 wins over 422), skips MD lookups for zero-change saves, and maps both duplicate-key (concurrent first save) and EF concurrency failures to the same 409 after clearing the tracker. No further change.

## WU-FI-002a4c1 sales invoice account map screen (2026-11-14T04:37:28+08:00)

- **Problem** (UX review B4): after a refused save (blank field on screen, or 422 from the server) the reason appeared under the field but focus stayed on Save, so on a short screen the user might not see which field failed.
  **Change**: `focusFirstError()` focuses the first `aria-invalid` input after render (client validation and 422 `accountErrors`).
  **Effect**: E2E asserts the receivable input is focused in both cases; 7/7 pass.
- **Problem** (web-design-guidelines): inputs had no `name`; account codes could be machine-translated by the browser.
  **Change**: `[attr.name]` per field; `translate="no"` on saved codes.
  **Effect**: no behaviour change; tests unchanged.
- **Review**: 409 handling first lost the conflict message because the reload reset the form error; fixed before commit by passing the message through `load(conflictKey)` (unit FI-SALES-MAP-UI-009). Late save results after a company switch are dropped by a write epoch (UI-012).

## WU-FI-002a4c2 sales invoice account map demo seed and real API (2026-11-14T05:00:09+08:00)

- **Problem**: the first real-API run aborted at `--seed` with "2141 of HK01 is not postable: MD.ACCOUNT.NOT_FOUND".
  **Cause**: the API binary was still the build from the mutation check (2141 removed from the MD seed); the source had been restored but not rebuilt.
  **Change**: rebuilt and reran; no code change. The failure itself confirmed the seed guard: an unusable demo code stops the seed with company, code and reason instead of saving a map that fails only at posting time.
  **Effect**: seed added 2141 and both maps on `myerp`; real-API finance specs 9/9.
- **Problem**: `real-api-finance-gl.spec.ts` held the `sqlcmd` read-back helpers privately; the new spec would have copied them.
  **Change**: moved `sql`, `utf16`, `companyId` to `tests/e2e/support/real-api-sql.ts`; both specs import it.
  **Effect**: GL real-API spec unchanged in behaviour (5/5).
- **Finding (not fixed here)**: the real screenshot `6.23-real-account-invalid` shows field reasons in a pale pink: `.field-error` uses `--erp-status-error` (#f7b7a3, a status-tag fill; ≈1.7:1 on white) instead of `--erp-color-error-text`. Same rule in four other FI/MD pages. Recorded as backlog `WU-UI-ERRCOLOR` (needs UX review and new screenshots for all five pages).
- **Review**: the seed writes `gl_sales_invoice_account_map` directly (FI's own table) because the maintenance service needs an HTTP user with `GL.SALES_MAP.EDIT`; it reuses `SalesInvoiceAccountMapRules.AccountReason`, so seed and API accept the same accounts. Existing rows are never touched, so a re-seed cannot bump the map version and reject in-flight postings (ADR-109).

## WU-FI-002a3a sales credit posting rules review (2026-11-14T05:11:46+08:00)

- **Reuse**: The amount helpers in `SalesInvoicePostingRules` (`Reconciles`, `IsMoney`, `IsCurrency`, `IsCanonicalFingerprint`) changed from private to internal. The credit rules now reuse them, as well as `AmountsReconcile` for the return header, so the invoice and return paths accept exactly the same amount shapes. The invoice tests are unchanged and still pass.
- **Review**: Only BR-FI-011's per-line cap depends on SD-supplied data, so a second, FI-owned per-invoice cap was added (`CREDIT_EXCEEDS_INVOICE`). An inflated SD line cap therefore cannot credit more than FI posted for the invoice. Running totals are kept per invoice and per receivable in return order, so the reported line is the one that first crosses a limit. That makes the message actionable on the SD return screen.
- **Not done here**: There is no separate sales-returns account in the FI map. The credit debits the mapped revenue account (ADR-113), and a dedicated account is optional future work.

## WU-FI-002a3b sales credit posting service review (2026-11-14T05:25:20+08:00)

- **Reuse**: The invoice service's private account-check/draft loop moved to `SalesJournalDraft.BuildAsync`. Invoice and return posting now check mapped accounts through MD the same way and report the same 1-based invalid leg. The invoice tests (FI-SALES-INV, FI-SALES-MAP) still pass unchanged.
- **Mapping version**: `SalesReturnMappingVersionSource` reports GL `SD/Return` by delegating to `SalesInvoiceAccountMapStore`. Both sources therefore read the same row, so a map edit between the FI draft and the GL lock is rejected as a version change, exactly as for invoices. The test provider that swaps in the `SD/Invoice` test mapping leaves this source registered, and it does not conflict.
- **Review**: Writes happen in two `SaveChanges` calls inside the caller's transaction. The credit source ID is needed as the allocations' FK, and the entities have no navigations. Any failure is a Fault that rolls everything back, including the GL journal. Receivables are loaded tracked in ascending ID order (BR-FI-013) and reduced in memory per line. A return with two lines on one invoice therefore reduces the same row twice before the single save.
- **Not done here**: The two-connection race on the last remainder and rollback after a caller failure are 002a3c.

## WU-FI-002a3c sales credit race review (2026-11-14T05:32:23+08:00)

- **Finding**: No product change was needed. The credit key lock is taken before the replay check and the cumulative allocation/open reads, so a waiter always sees the winner's committed allocation and `open_base_amount`. FI-SALES-CR-I08 proves the last line remainder is credited once (waiter 422 `CREDIT_EXCEEDS_LINE`); I09/I10 prove the same-return waiter replays or conflicts from the FI source key without a second SD read.
- **Rollback**: FI-SALES-CR-I11 shows the caller's failure after Posted (SQL THROW or duplicate-key SaveChanges) rolls back the Return source, the allocations, the credit journal and the open reduction together; the retry succeeds.
- **Test reuse**: The race helper reuses the invoice `Gate`/`RaceTimeout`; `FakeReturns.OnRead` mirrors `FakeInvoices.OnRead`.

## WU-UI-ERRCOLOR field error contrast (2026-11-14T05:47:34+08:00)

- **Problem**: `.field-error` on FI 6.17/6.20/6.21/6.22/6.23 and MD account form errors used `--erp-status-error` (a status-tag background). Measured in the browser: 1.71:1 light, 2.45–2.74:1 dark (AA needs 4.5:1). Invalid inputs had no visual marker besides the text.
- **Cause**: The tag token was copied as a text color; the hard-coded fallback `#cf1322` also broke the "no literal colors" rule.
- **Change**: Error text uses `--erp-color-error-text` (palette `errorText`, light `#a61b29` / dark `#ff9c96`); invalid `nz-input` fields get `[nzStatus]="'error'"`; the MD account form adds `aria-invalid`, error testids and focus on the first invalid field (web-design-guidelines: focus first error on submit).
- **Guard**: `tests/e2e/support/contrast.ts` `expectReadableText()` measures rendered text against the first opaque ancestor background; it failed on all five pages before the fix (9 failures) and passes after (35/35). `macaron-palette.spec.ts` checks `errorText` ≥ 4.5:1 on both backgrounds and that `status.error` is too faint to be text.
- **Not covered here**: the gl-journal filter form has a page-level message only (no per-field red border), which is acceptable; ~30 MD/SYS/login screens still use the tag token as text → backlog WU-UI-ERRCOLOR2.

## WU-FI-004c4c posted-by system label (2026-11-14T06:17:24+08:00)

- **Problem**: The journal detail showed a bare `0` under 「過帳者（用戶 ID）」 for journals posted by the system (demo seed, user 0).
- **Change**: The template shows `fi.glJournal.postedBySystem` (系統／System／系统) when `createdBy === 0`; other users keep the saved ID. No backend change.
- **Guard**: unit FI-GL-JNL-UI-006 (0 → System, 4 → 4; failed before the fix), mock E2E asserts 系統 on journal 31 and 4 on journal 32, real-API E2E compares the screen with `gl_journal.created_by` read by sqlcmd (5/5).
- **Review**: one-line template ternary; no new control or color, so the web-design-guidelines rules (labels, focus, contrast) are unaffected. P3 left as is: the label still says "(user ID)" while the value reads System — understandable, not worth a wording change now.

## 2026-11-14T09:17:14+08:00 WU-FI-004c3a — journal number link, placeholder ellipsis

- **Problem**: (P3 from the WU-FI-004c3 web-design-guidelines review) the journal number in 6.22 was a `<button>`, so Ctrl/Cmd+click or middle click could not open a journal in a new tab and the link could not be copied; the `例如 SD` placeholder had no trailing ellipsis.
- **Change**: the number is an `<a nz-button nzType="link">` whose `href` comes from `Router.createUrlTree` + `LocationStrategy.prepareExternalUrl` (same query as `updateUrl` via the shared `urlParams()`, plus `journal=<id>`). A plain primary click is cancelled and opens the dialog in place; Ctrl/Cmd/Shift/Alt or a non-primary button is left to the browser. `sourceModuleHint` ends with `…` in en/zh-Hans/zh-Hant.
- **Guard**: unit FI-GL-JNL-UI-010 (href with applied query; five modified clicks not cancelled and no detail read; plain click opens and writes the URL; placeholder in three language files) and E2E FI-GL-JNL-UI-010 (Ctrl+click opens a new tab at the same query while the list stays without dialog; plain click opens in place).
- **Review**: link keeps the existing aria-label and link-button styling; screenshots re-shot only for the placeholder text (checked light zh-Hant and dark en). No backend change.

## WU-FI-001f legacy currency checks use a binary collation (2026-11-14T09:26:16+08:00)

- **Problem**: (ADR-106 P3) under the default case-insensitive collation, `ck_ar_credit_limit_currency`, `ck_ar_posted_receivable_currency` and `ck_gl_journal_currency` (`LIKE '[A-Z][A-Z][A-Z]'`) accepted `twd`, `Twd` and `TWd`. The red real SQL test FI-CUR-001–004 failed 4/4.
- **Change**: the EF model and migration `Finance_CurrencyCheckBinaryCollation` use `COLLATE Latin1_General_BIN`, matching `ck_ar_sales_source_currency`. The checks are trusted `WITH CHECK`, saved rows are never rewritten, and `myerp` had 0 non-conforming rows. Down/Up were run on `myerp`, with no pending model changes.
- **Finding during green**: `ÄBC` was still accepted. A direct SQL probe showed that a non-ASCII `nvarchar` value is best-fit converted to code page 950 (`Ä` → `A`) when it is written into the `char(3)` column, before the check runs. This is a column-type behaviour, not a collation gap, so the case was replaced by ASCII `T-D` and documented in ADR-114. MD currency master and API validation remain the guard for non-ASCII input.
- **Effect**: all FI currency checks share one rule (BR-FI-148). No service change was needed, because services already write MD uppercase codes. The full backend suite is the regression guard.

## WU-FI-003a2b purchase invoice posting service review (2026-11-14T10:52:44+08:00)

- **Problem 1**: the account-check helper used by every posting service was called `SalesJournalDraft`. Purchase posting needs the same helper, so under that name it would have looked like FI AP depends on sales code.
- **Change 1**: renamed it to `PostingJournalDraft`, with no behaviour change. The SD invoice and return services now call it under the new name.
- **Problem 2**: unlike SD, AP has no credit key. Without a separate FI lock, two transactions could both pass the replay check before either one writes.
- **Change 2**: FI now takes a transaction-owned applock on `ap_purchase:{company}:{invoice}` before the replay check (ADR-117). FI-PUR-POST-007 checks that this lock is held during the PUR read. The race and timeout tests come in 003a3.
- **Review findings left as is**: `PurchaseInvoicePostingService` and `SalesInvoicePostingService` repeat `FaultAsync`, `SingleOrNull` and the GL-outcome switch, about 40 lines. Their result types differ, so a shared base would need generics across three result records. We'll revisit once 003a3 and the credit-note flow are stable (P3).
- **Effect**: full backend suite 3361/3361, Debug build 0 warnings.

## WU-FI-003a3 purchase posting race, timeout and rollback review (2026-11-14T11:14:36+08:00)

- **Check**: the five new real-SQL tests (FI-PUR-POST-009～013) passed on the first run. To make sure that was not a false green, a temporary mutation skipped the `ap_purchase:{company}:{invoice}` applock. Under that mutation 009, 010 and 013 failed, along with the existing 007. The mutation was reverted before the commit.
- **Finding**: the lock order from 003a2b is already correct. The waiter blocks before the replay check and before the PUR read, so it never reads PUR and never creates a second payable. The lock is per invoice: another invoice from the same supplier is not blocked (011). A timeout leaves the caller transaction open, because `THROW` without `XACT_ABORT` does not doom it (013).
- **Change**: test code only. A new `PurchaseProvider(…, lockTimeoutMilliseconds)` overload builds the service through `ActivatorUtilities` and sets `LockTimeoutMilliseconds`. That property stays `internal set` (an `init` accessor cannot be used after `ActivatorUtilities`), and production keeps the 15 s default.
- **Left as is**: the duplicated `FaultAsync`/`SingleOrNull`/GL-outcome switch noted in 003a2b is still deferred to P3. It should be done together with the credit-note flow so that the shared generic shape covers all three result records.
- **Effect**: integration `FinancePostingServiceTests` 63/63; no product code change.

## WU-FI-003a2d purchase invoice account map screen review (2026-11-14T14:24:47+08:00)

- **Problem 1**: the work was left uncommitted when the previous round ran out of quota. Two tests failed on resume: FI-PUR-MAP-UI-005 expected payable `2101` although the test typed ` 1131 `, and the ArchitectureTests whitelist regex only matched `FI.SALES_*` codes, so the purchase whitelist was read as empty.
- **Change 1**: the unit test now expects the typed `1131` (the screen sends what the user typed, trimmed). The regex now matches `FI.SALES_POSTING`, `FI.SALES_MAP` and `FI.PURCHASE_MAP`. Both tests fail without these fixes and pass with them.
- **Problem 2 (UX review)**: in English the new sidebar item "Purchase invoice accounts" is cut to "Purchase invoice accou…", and the user had no way to read the full name.
- **Change 2**: second-level menu items in `main-layout.html` now carry `title` = translated label, and the rule is in `ui-conventions.md`. FI-PUR-MAP-UI-001 checks the title in zh-Hant and en.
- **Review findings left as is**: `PurchaseMapPage` repeats about 200 lines of `SalesMapPage`; only labels, fields and the API differ. Merging them into one generic account-map component should wait until a third map exists (P3), so the shape is known. The purchase service already reuses `accountUnusable` and the `SalesMappedAccount` type.
- **Effect**: frontend unit tests 847/847, ArchitectureTests 2077/2077, real-API purchase map 4/4. Full mocked E2E 517 passed, 18 skipped, 1 failed: FI-GL-JNL-UI-010, where a Ctrl+click tab opened on `/forbidden` under 4-worker load. On its own `finance-gl-journal.spec.ts --repeat-each 3` passed 24/24. An earlier run also failed MD-ACCOUNT-UI-ERRCOLOR once while the suite was starting; `account.spec.ts` alone passed 3/3. Neither touches the changed code, so both are recorded as load flakes (backlog P3 WU-P0-E2E-FLAKE-NEWTAB). The full backend suite was not re-run: no backend product code changed, and ArchitectureTests were run.

## WU-FI-005a2b collection receipt posting review (2026-11-14T15:48:36+08:00)

- Problem: a pre-insert duplicate check on the bank reference alone could race — two receipts of different customers share neither the credit lock nor the source key, so the loser would hit the unique index after its GL journal and fault with 500. Change: a transaction-owned applock on `(company, fund account, UPPER(reference))` taken after the document read and before the check (ADR-121). Effect: the loser waits and gets 409 `BANK_REFERENCE_DUPLICATE`; FI-COLL-POST-007 pins the lock order, the race itself is proven in 005a3.
- Problem: a fund ledger account equal to the unapplied-cash account would post Dr X / Cr X, which GL accepts but moves no cash. Change: 422 `ACCOUNT_INVALID` on line 2 before GL. Effect: FI-COLL-POST-005.
- Kept: `SingleOrNull`, `FaultAsync` and `Rejected` are now repeated in four posting services (SD invoice, SD credit, PUR invoice, collection). Each returns its own result type; a generic helper would need a result factory per type and was judged not worth it until 005a2c adds a fifth — revisit then.

## WU-FI-005a2c collection write-off posting review (2026-11-14)

- Problem: `SingleOrNull`, the caller-transaction rollback in `FaultAsync`, and (in the two collection services) the applock helper were repeated in five posting services; the 005a2b review said to revisit once a fifth service existed. Change: moved to `PostingServiceSupport` (`SingleOrNull`, `RollbackCallerTransactionAsync`, `TryLockAsync`); each service keeps its own result type and `FaultAsync`/`Rejected` one-liners. Effect: about 120 duplicated lines removed. Behaviour is the same; the SD invoice/credit, PUR invoice, receipt and write-off integration tests still pass.
- Problem: the first draft returned only the first bad settlement line. BR-FI-040 asks for "its row reason", and the 005b UI would need one round trip per bad row. Change: `CheckLines` returns every failing line in document order. Effect: FI-COLL-WO-005 / U05 pin all seven reasons in one result.
- Problem: loading the receipt and receivables tracked before the checks would leave tracked rows in the caller's DbContext after a 422. Change: checks read with `AsNoTracking`; tracked rows are loaded only in `WriteAsync`, after GL accepted. Effect: a rejection keeps the caller's context clean. The cost is one extra read under locks we already hold.
- Problem: REQ_F4115.5.2 limits a settlement to 1000 receivables, and the first draft had no upper bound. Change: `MaxLines = 1000` → 422 `INVALID_SOURCE`. Effect: U02 (1000 accepted) and U03 (1001 rejected).

## WU-FI-005a2d collection account map API review (2026-11-14)

- Problem: `GlDemoSeeder` would have had a third copy of the "create a demo map row if the company has none, after MD postability check" method (SD, PUR, collection). Change: one generic `EnsureMapAsync<TMap>(company, kind, codes, create)` constrained to `BusinessEntity`. Effect: about 35 duplicated lines removed. Seed behaviour is the same: FI-SALES-MAP-SEED / FI-PUR-MAP-SEED / FI-COLL-MAP-SEED pass.
- Problem: the SD-receivable warning could have been stored at save time, but the SD map can change later and the warning would then be stale. Change: it is computed on every read (one indexed single-row query on `gl_sales_invoice_account_map`). Effect: FI-COLL-MAP-HTTP-005 pins the warning appearing after the SD map changes.
- Kept: `SalesCollectionAccountMapService` mirrors the PUR/SD map services rather than sharing a generic base. The field set, error codes, the extra same-account rule and the warning differ, and ADR-118 already rejected a generic map service for the same reason.

## WU-FI-005a2e fund account usage review (2026-11-14)

- Problem: the first contract option (resolve code → ID through a new MD lookup inside FI) needed a second query per MD delete and could disagree with MD if the code lookup excluded the row being deleted. Change: MD passes the ID it already holds (ADR-124). Effect: one `EXISTS` query per delete; FI never calls back into MD while MD holds its `md_account` lock.
- Checked: the `EXISTS` on `ar_collection_receipt` is served by the unique index `(company_id, bank_account_id, bank_reference)` (leading columns match the company filter and ID), so no new index or migration.
- Kept: `FinanceFundAccountUsage` is separate from `FinanceAccountUsage` (different MD contracts and keys: ID vs account code); merging them into one class would only share the DbContext.
- Possible later improvement (not done, needs a UI unit): `MD.FUND_ACCOUNT.IN_USE` shows the generic "資料已被使用。"; a hint "只可停用" like `MD.PROCESS.IN_USE` would help users. Left for the MD/FI QA round.

## WU-FI-005a3 collection race tests review (2026-11-14)

- Checked: write-off posting re-reads the receipt and receivables through a fresh query after taking their keys, so a waiter released from the credit key sees the winner's committed balances (FI-COLL-RACE-001/002 422 outcomes). No EF tracking cache crosses scopes because each posting uses its own scoped DbContext.
- Checked: the credit key, not the receipt key, is what makes the waiter block before its document read; the receipt and receivable keys are a second guard (ADR-125). A write-off for a different customer cannot touch the receipt, because the receipt customer check runs under the receipt key.
- Reuse: the new tests reuse the receipt/write-off fakes and helpers from `CollectionReceipt.cs` / `CollectionWriteOff.cs` and the `Gate` / `RaceTimeout` / `TranCountAsync` helpers; only `CollectionRaceProvider` (lock-timeout override), `HoldAppLockAsync` and `CollectionGlSourceKeysAsync` are new.
- No product change was needed; nothing to optimize in the services for this slice.

## WU-FI-005a2f sales collection account map screen review (2026-11-14T19:55:50+08:00)

- **Design choice**: the page reuses the 6.23／6.24 layout. Two collection-specific additions: (1) the AR control account must differ from the unapplied-cash account, so the form checks it on screen (same trimmed, case-insensitive rule as the server and the SQL check) and shows the reason under the AR field without sending a request; (2) a saved AR account that differs from Sales invoice accounts is shown as a yellow warning naming both codes, so finance can see that applications and invoices hit different AR accounts.
- **Reuse**: the field reason `FI.COLLECTION_MAP.SAME_ACCOUNT` and the warning `RECEIVABLE_DIFFERS_FROM_SALES_MAP` use the `errors.json` texts that the ArchitectureTests already require, instead of a second copy in `fi.json`.
- **UX review (myerp-ux-review, single screen)**: 20 mocked and 5 real screenshots checked (normal in three languages and both themes, unconfigured, validation, created, unchanged, unusable, account-invalid light/dark, receivable-differs light zh-Hant and dark en, stale, server error, network error, view-only). No P1／P2 found: success is green only after a real change, zero change is yellow, every refusal names its field, error text is readable in dark mode, menu label has a `title`. P3 noted, not changed: the sales-map warning only reflects the saved map, not codes still being typed (the warning comes from the server read).
- **Left as is**: `CollectionMapPage` is the third copy of the account-map page (about 200 lines each). The three now differ in field count, a cross-field rule and an extra warning; merging them into one generic component is recorded as backlog P3 WU-FI-MAP-UI-SHARED rather than done in this screen unit.
- **Effect**: ArchitectureTests 2151/2151 (translation tests red 5/21 before the screen, green after); frontend unit tests 863/863 (+16); mocked E2E for 6.24 and 6.25 15/15, full mocked E2E 526/526 (4 workers, no flake this run); real-API 5/5. Backend product code unchanged.
- **web-design-guidelines review** (`collection-map-page.ts`): labels with `for`, `name`, `autocomplete="off"`, `spellcheck=false` on codes, visible `:focus-visible` outline, `aria-live` notices, `…` loading text, inline field errors with first-error focus, unsaved-changes guard and `beforeunload`, `translate="no"` on account codes, `tabular-nums` — pass. Title Case headings/buttons and `Intl` dates are not applied: ui-conventions uses sentence case and the shared `displayTime` yyyy-MM-dd HH:mm format, which take precedence.

## 2026-11-14 WU-FI-005b1 collection receipt document draft (ADR-126)

- **Architecture test finding**: the entity first used the Application enum `FinanceCollectionReceiptState`. `ModuleBoundaryTests` failed it, because Domain may depend only on Shared and its own Domain. **Fix**: added the Domain enum `CollectionReceiptDocumentStatus` (it has no `Deleted` value; delete is `is_deleted`) and an explicit `ToState` mapping in the service. An unknown value throws instead of falling back to a default. **Effect**: Architecture tests pass again, and `FinanceModuleTests` now lists the 10th DbModel.
- **Concurrency**: the duplicate bank-reference pre-check runs outside the row lock. Two concurrent inserts are decided by the filtered unique index, and the 2601/2627 error becomes the same 409. FI-COLL-DOC-005 proves this at the SQL level. A duplicate document number gets no such translation, because SYS numbering in the same transaction does not produce duplicates. If it ever did, that is a defect, and returning 500 is correct.
- **Order**: edit and delete lock the row first, then check 404 → 409 → 422, then call MD. Another company's ID therefore always returns 404, never an MD error caused by the other company's missing base currency (FI-COLL-DOC-008).
- **Kept as is**: Create calls MD before the transaction. The fund account could be deactivated between the check and the commit. That is acceptable, because posting checks MD again (BR-FI-033), and a draft has no GL effect.

## 2026-11-14 WU-FI-005b2 collection settlement document draft (ADR-127)

- **Reuse instead of duplication**: draft checks build a `FinanceCollectionWriteOffSnapshot` and call the existing pure `CollectionWriteOffPostingRules.CheckReceipt` and `CheckLines`. Draft and posting therefore cannot drift apart, and the UI needs one set of translated codes. The constant `MaxAmount` is shared with the receipt service.
- **Fewer inputs, fewer errors**: the customer is not a client field. It comes from the posted receipt, which removes a whole class of "customer differs from receipt" errors. The total is computed from the lines.
- **Edit flow**: old lines are deleted and saved before the new ones are inserted (two `SaveChanges` calls in one transaction). Without this, the unique `(document, line_no)` index could collide while EF orders the statements. Any failure rolls back the whole edit (FI-COLL-SDOC-006: an invalid line leaves the old lines intact).
- **Analyzer**: the test count helper first used interpolated `SqlQueryRaw` and failed EF1002. It now uses parameterized `SqlQuery`.
- **Kept as is**: the draft does not lock the receipt or the receivables. Its checks are advisory, and the locked re-check in posting (005a2c) is authoritative. Locking here would only add contention to draft saves.

## WU-FI-005b3a collection receipt workflow (2026-11-14T21:08:36+08:00)

- **Shared approve-and-post path.** The SYS handler and the zero-step submit both go through `CollectionReceiptApprovalPosting`. The approve, post, Posted order and the failure mapping live in one place.
- **Rollback guard.** When posting returns a Fault, the posting service has already rolled back the caller's transaction. Submit now checks `CurrentTransaction` before it rolls back, so a second rollback does not hide the real FI error code.
- **No re-implemented MD checks.** Submit reuses `CollectionReceiptDocumentService.PrepareAsync`, now internal, so save and submit apply exactly the same customer, fund account and base currency rules.
- **Test hosts.** The real source is now registered in `FinanceModule`, so the shared test `Provider` removes it whenever a test registers a test double for the same port. Without that, there would be two implementations and a 500 `SOURCE_CONTRACT_UNAVAILABLE`. The "host without a source" test now removes every registration, so it still checks for 500.
- **Test helper.** The raw-context checks first used `Set<T>()` and failed because the raw context has no model. They were changed to SQL projections with snake_case column names.
- **Kept as is.** No `approval_instance_id` column was added. SYS's one-pending-round rule together with the Pending status is enough (ADR-128).

## WU-FI-005b3b collection settlement workflow (2026-11-15T00:26:20+08:00)

- **Same shape as 005b3a.** `CollectionSettlementApprovalPosting` is shared by the SYS handler and the zero-step submit, so approve → post → Posted and the failure mapping live in one place.
- **Line errors survive the approval.** A posting `ALLOCATION_INVALID` result is turned into a 422 that keeps `lineErrors` (same extension name as the draft service), so the approver sees which lines no longer fit instead of a bare code.
- **No re-implemented checks.** Submit calls `CollectionSettlementDocumentService.PrepareAsync` (now internal) with the saved lines, so save and submit apply identical rules and codes.
- **Test hosts.** The real write-off source is registered in `FinanceModule`; the shared test `Provider` drops it when a test double is registered and the "no source" test removes every registration (still 500).
- **Test fixes during green.** Two assertions were wrong, not the code: the posted `ar_collection_settlement.receipt_id` is the internal receipt row ID (not the receipt document ID), and a tuple holding arrays compares by reference.
- **Kept as is.** No approval instance column (ADR-128). Lines are read separately from the header; one extra query per approval is negligible next to posting.

## WU-FI-005b4a collection receipt HTTP (2026-11-15T00:54:25+08:00, ADR-129)

- **Detail reads the posted row only when Posted.** `ReadAsync` adds `unappliedAmount` / `journalId`; the extra query runs only for Posted documents, so Draft/Pending reads stay one query plus MD labels.
- **List label lookups are batched per page.** Customers in one `ICustomerLabels` call; fund accounts once per distinct ID on the page (MD has no batch fund lookup; a page usually references one or two accounts). The unapplied balance is a correlated subquery on the unique `(company_id, source_type, source_id)` index, not a per-row round trip.
- **Indexes checked.** Default sort and status filter use `(company_id, status, business_date, id)`; customer filter uses `(company_id, customer_id, business_date)`. No migration needed.
- **Test fixes during green.** Two failures were test errors, not code: a tuple holding arrays compared by reference (split into two asserts), and the second receipt in FI-COLL-HTTP-008 was created after the fund account was deactivated (create correctly refuses it; it is now created first). The approve failure now asserts the exact FI posting code.
- **Kept as is.** No FI reject route — approval decisions stay SYS-owned (ADR-129). Number-rule demo seed deferred to 005c (FI must not write SYS tables).

## WU-FI-005b4b collection settlement HTTP (2026-11-15T01:20:10+08:00, ADR-130)

- **Company filter leak found by test.** Problem: the first list version used `IgnoreQueryFilters()` in the receipt-number subquery (to show numbers of deleted receipts). Cause: EF Core applies `IgnoreQueryFilters` to the whole query, so the settlement rows lost their company and soft-delete filters; FI-COLL-SHTTP-004 saw 5 rows (two from another company) while the count said 3. Change: the subquery uses the normal filters (a settlement only references a posted receipt, and posted receipts cannot be deleted). Effect: the list is company-scoped again; 9/9 pass. Other FI uses of `IgnoreQueryFilters` were checked: they are standalone queries with an explicit company condition (detail read, source ports, demo seeder), so they are safe.
- **One query per page plus one MD batch.** Receipt number and line count are correlated subqueries on indexed keys (receipt document primary key; `(company_id, settlement_doc_id, line_no)` unique index), not per-row round trips. Default sort and status filter use `(company_id, status, business_date, id)`; customer filter `(company_id, customer_id, business_date)`; receipt filter `(company_id, receipt_id)`. No migration needed.
- **No new error plumbing.** `lineErrors` already reaches the body through `ErpException.Extensions`; the tests prove it for create and for a failed SYS approval.

## WU-FI-005c1 collection receipt screens (2026-11-15T01:49:40+08:00, ADR-131)

- **Amount and unapplied columns overlapped; the page scrolled sideways.** Problem: the first screenshots showed a 19-digit amount drawn over the unapplied column, and the actions column was cut off at the right edge. Cause: `nzScroll x` together with `white-space:nowrap` on number cells; the host element was inline, so the table could grow past the layout. Change: removed `nzScroll`; the host is now `display:block;min-width:0`; money cells may wrap with tabular figures; date cells do not wrap. Effect: no overlap and no horizontal scroll in three languages. E2E `expectNoOverflow` now checks the page width and every money cell.
- **Exact money end to end.** Amounts are never turned into a JavaScript `number`: responses are read as text with `parseJsonWithDecimalText`, and the request JSON is written with the validated digits. The unit test and the E2E both check 15 integer digits and 4 decimals.
- **Web interface guidelines.** The keyword placeholder now ends with "…". The search box has `autocomplete="off"` and `spellcheck="false"`. The native select and date inputs have explicit theme colours for Windows dark mode. Title Case for English buttons was not applied, because ui-conventions uses sentence case.

## WU-FI-005c2a open receivable read API (2026-11-15T05:19:06+08:00, ADR-132)

- **Recovered unit.** The previous round stopped (quota) after writing service, route and tests without committing. This round rebuilt, proved red (5/5 failed with the route and registration removed) and green (5/5), then documented.
- **Index checked.** Customer filter uses `ix_ar_posted_receivable_company_id_customer_id`; open > 0 and date filters are residual on a small per-customer set. No migration.
- **Kept as is.** No SD invoice number join (FI must not read SD tables); the screen shows source type and ID. Customer required so the route cannot dump all company receivables.

## WU-FI-005c2b1 collection settlement list screen (2026-11-15T05:54:34+08:00, ADR-133)

- **Unit split.** List, detail and actions came first. The allocation form is WU-FI-005c2b2, because the full 005c2b was about twice the size of 005c1.
- **UX review fixes (screenshots 6.29-*).**
  - In English, collection numbers and amounts broke mid-number (`RC2026110` / `3`). Cause: the shared `.ref` style uses `overflow-wrap:anywhere`. Fix: document numbers and the digits of amounts use `nowrap`, so only the currency may wrap.
  - "Allocation lines" was drawn under the table, because the global table style puts captions at the bottom. Fix: `caption-side:top`.
  - The zh line errors had a space after the full-width colon. Fix: the template no longer adds a space; the English text carries its own trailing space.
  - After a 500 or network error the table said "No settlements yet", which suggested there was no data. Fix: a `listFailed` flag switches the table to "The list could not be loaded". The same gap on the receipt page is backlog WU-FI-005c1-LOADFAIL (P2).
  - Each fix has an E2E guard (CSS `white-space`, caption position above the first line, exact zh line text, load-failed text with no empty text).
- **Line reasons kept exact.** The 422 `lineErrors` are parsed defensively: malformed entries are dropped and lines are sorted. Unknown reasons show a generic line text, never a raw code.
- **Web interface guidelines.** No blocking findings. Two P3 items stay open: filters are not in the URL (same as the receipt list, covered by the P3 WU-FI-MAP-UI-SHARED), and opening the detail does not move focus to it (same pattern as 005c1).

## WU-FI-005c2b2 allocation form review (2026-11-15T06:28:29+08:00, ADR-134)

- **UX review (myerp-ux-review, 13 screenshots of 6.30, all opened and checked).**
  - P1: after a screen check failed and the user corrected the amount, the old messages stayed. The total message is rendered with the current total, so it read "The total (950.1234) is more than the collection's unapplied cash (1,200.5)", which is false. Fix: amount and date changes go through `amountChanged` / `dateChanged`, which drop that line's reason and re-check the total message. Unit FI-SETL-UI-014 and E2E FI-SETL-UI-107 guard it.
  - P2: after a server 422 "exceeds open" (another settlement reduced the receivable meanwhile) the line still showed the stale "Open now" (800), so the user could not see what is left. Fix: on a line refusal the form re-reads the customer's open receivables (200 per page, at most 5 pages) and updates "Open now"; unlisted → 0; typed amounts are not changed. Unit FI-SETL-UI-016 and E2E FI-SETL-UI-108 (screen equals mock open amount) guard it.
  - P3 (backlog WU-FI-005c2b2-P3): lines loaded for edit show only `#id` and "—" for posted on (the detail API has no source fields); the save hint on a read-only Pending settlement still talks about submitting the draft.
- **web-design-guidelines (`collection-settlement-form.ts`).** Labels / `aria-label` on every input and per-line buttons, `aria-invalid` + `role=alert` reasons, first-issue focus, `autocomplete=off`, `inputmode=decimal`, `…` loading text, `:focus-visible` outline, tabular numerals, unsaved-changes guard, disabled buttons with a reason. Fixed: `translate="no"` on the document number, collection number and receivable IDs. Not applied (ui-conventions wins): Title Case, `Intl` number formatting (exact decimal text is shown with en-US grouping like all FI money). Open P3: line table is not virtualized (≤1000 lines; typical settlements have a few).
- **Exactness.** All money arithmetic on the form is BigInt in 1/10000 units; JSON amounts are written from validated digits (same pattern as `receiptJson`).

## WU-FI-005c3a Number-rule seed contract (2026-11-15T06:53:38+08:00, ADR-135)

- **Useless error text.** Problem: the first draft rethrew definition errors with `RequestValidationException.Message`, which is always "One or more validation errors occurred.", so a broken provider would not say which field failed. Cause: the field details live in `Errors`. Change: the seeder message now lists `field: reason` for every error, plus module and document type. Effect: FI-COLL-NRSEED-005/006 assert the field name in the message.
- **All or nothing.** Validation runs over every provider before the transaction opens, and all companies are written in one transaction, so a bad declaration or a failure on the second company leaves no half-seeded state (FI-COLL-NRSEED-005).
- **Queries.** One read per company for the existing document types (covered by the unique index `company_id, document_type`); no N+1.
- **No overwrite.** The seed only inserts; existing rules (changed or inactive) are never touched (FI-COLL-NRSEED-004).

## WU-FI-005c1-REFCOL bank reference column (2026-11-15T07:25:29+08:00)

- **Problem.** Collection list bank reference column was stacked one character per line with real data. **Cause.** `overflow-wrap:anywhere` on a table cell makes its min-content width one character, so the auto table layout squeezed that column. **Change.** `th.ref-col, td.ref { min-width:10em; overflow-wrap:break-word }` in `collection-receipt-page.ts`; the detail panel keeps `anywhere`. **Effect.** Header on one line and references on at most two lines in three languages and both themes; FI-COLL-UI-101 guards it.
- **Rejected.** Making amounts `white-space:nowrap` (as on the settlement list) widened the table beyond the page with 15-digit English amounts; the existing overflow guard in FI-COLL-UI-102/103 failed, so it was reverted.

## WU-FI-005c1-LOADFAIL collection list load failure (2026-11-15T07:34:49+08:00)

- **Problem.** After a 500 or network error the collection list table said "No collections yet", which suggested the company had no collections. **Cause.** `nzNoResult` only chose between empty and search-empty. **Change.** A `listFailed` signal (set on a failed list read, cleared at the start of every read) switches the table to `fi.collectionReceipt.loadFailed` ("The list could not be loaded; see the message above.") in three languages; same pattern as the settlement list (005c2b1). **Effect.** Unit FI-COLL-UI-007 (500 and status 0) and E2E FI-COLL-UI-106 (500 and offline) assert the load-failed text and the absence of the empty text; recovery clears both.
- **UX review.** Screenshots `5.21-server-error-light-zh-Hant` and `5.21-network-error-dark-zh-Hant` opened and checked: the alert gives the reason and next step, the table text points to it, readable in both themes. **web-design-guidelines.** No findings for this change (alert is `aria-live="polite"`; the table text names where the fix is).

## WU-P0-043 source consistency review (2026-11-25T21:44:40+08:00)

- **Problem.** The real-SQL DocGen report rejected 13 source references. **Cause.** PUR reused the FI source ID 189; FI interfaces used abbreviated or ranged REQ_F values that the traceability parser treats as separate undefined IDs; an INV test listed a business-rule ID in its functional-requirement column. **Change.** Allocate PUR ID 211, spell out FI references, and move the INV rule citation to the description. **Effect.** Final isolated real-SQL generation reaches 0 Error / 613 Warning; no schema, product behavior or generated output was hand-edited.
- **Review.** `sal_delivery_line_tracking` already has REQ_DS43.118 on main, so the earlier backlog suspicion needed no edit. Existing ADR-106 keeps FI ID 189. The remaining warnings are visible and do not justify broad changes to unrelated modules in this unit.
# WU-FI-002c2 review (2026-11-26T01:44:03+08:00)

- **Problem:** A slow detail response could arrive after a company switch or filter/pagination change and render the old company's source. **Cause:** list and detail requests had separate generations. **Change:** invalidate the detail generation on each list context change, clear old detail when opening another source, and clear the permanent-key input when the company changes. **Effect:** stale responses cannot overwrite the new context; service/page tests and Playwright verify normal reads.
- **Problem:** Source IDs are SQL `bigint` but a browser Number cannot represent every 64-bit integer. **Change:** customer and permanent-key inputs reject integers outside JavaScript's safe range before a request; the page never silently rounds a typed key. Existing IDs supplied by the API follow the repository's numeric-ID convention; a future migration to string IDs is a separate cross-module design decision.
- **Problem:** A stalled read had no timeout, although timeout text was specified. **Change:** all three reads have a 15-second timeout and translated retry action. A failed list uses a failure empty state and never says there are no committed sources.
- **web-design-guidelines / ui-conventions:** reviewed `sales-source-page.ts`: semantic forms, labels, button actions, visible focus, `aria-live` errors through the shared component, dark select colors and tabular aligned amounts. English headings wrap at 1280 px but amounts and IDs remain intact; no P1/P2 visual issue in the 12 inspected 6.31 captures. The existing project date convention (business date `yyyy-MM-dd`) follows `ui-conventions.md`.
- **Document consistency (2026-11-26T01:54:34+08:00):** isolated DocGen first found six `ITEM_WITHOUT_INTERFACE` errors because the interface table used `No.` instead of the required `Interface No.` header. Corrected the header; regenerated SRS/SDS/workbook/prototypes with 0 Error, 614 existing/incomplete-source Warnings. No generated artifact was hand-edited.
- **web-design-guidelines P3 (2026-11-26T01:57:46+08:00):** current filters, pagination and open detail are local state, so a shared URL loses them. Logged `WU-FI-SRC-URL` for URL state persistence; this does not affect the authorised read, exact values or present error messages.
- **Unrelated full E2E menu flake (2026-11-26T02:14:45+08:00):** full simulated suite: 682 passed, 41 skipped, 1 failed (`FI-COLL-MAP-UI-001`, language dropdown item remained visible after click). This is the exact `WU-P0-E2E-FLAKE-MENU` main-branch symptom; its fix remains on the blocked feature branch. Using diagnosing-bugs, the full suite is a red-capable signal but takes 16.8 minutes, so it is not a tight loop for this FI unit. The failed spec plus all new 6.31 specs passed in a targeted 12/12 run. No menu code or test expectation was changed here; follow-up belongs to the existing BLOCKED work unit.
# WU-FI-006a1 review (2026-11-27T14:41:46+08:00)

- **Finding:** The generated migration omitted the repository's CA1861 suppression, causing a compile error on EF-generated constant index column arrays. Added the same scoped suppression used by the existing FI migrations; the architecture registration test then passed 1/1.
- **Boundary:** The draft model does not post GL, reduce AP, or give a filtered live-reference index authority over Posted history. The future service must check `ap_payment_source` and serialize reference use. SQL constraints, company isolation, rollback and migration Down/Up remain unverified because the single memory gate deferred.
# WU-FI-007a1 review (2026-11-27T18:46:51+08:00)

- **Finding:** The previous round's uncommitted draft model omitted the document-header `custom_fields NVARCHAR(MAX)` + ISJSON check required by MASTER_PROMPT 6.4 (the sibling `ap_purchase_payment_doc` has it). Added the property/check, discarded the unverified migration and regenerated `Finance_OtherCollectionDocument`; added the repository CA1861 suppression for EF-generated arrays. Build 0 warnings/0 errors; architecture 1/1.
- **Boundary:** The filtered live-reference index does not protect against reuse of a reference held by deleted Posted history; that check belongs to the 007a2 transaction service with the permanent source key. SQL constraints, rollback and Down/Up are unverified (memory gate DEFER).

# WU-FI-008a1 review (2026-11-27T18:59:33+08:00)

- **Finding:** Mirrored the reviewed 007a1 shape, so the `custom_fields` + ISJSON check and the CA1861 migration suppression were included from the start; the generated migration only creates `ap_other_payment_doc` (no drift in other tables). Added a reuse test the 007a1 sibling lacked: the same withdrawal reference on another bank or company is accepted and the maximum `decimal(19,4)` amount round-trips exactly.
- **Boundary:** The descriptive supplier ID from the 008d design is intentionally not stored; payee is free text so the table cannot be mistaken for an AP payable or allocation source. The filtered live-reference index does not cover deleted Posted history; 008a2/008a3 must enforce that with the permanent source key under ordered locks.

# WU-FI-008a2 review (2026-11-27T19:20:38+08:00)

- **Finding:** The first green run failed five valid-insert cases: EF Core sent the interpolated `decimal` parameter as `decimal(18,2)`, so the Draft saved `123.46` and the new source trigger correctly rejected `123.4567`. The trigger was right; the test helper now casts an invariant literal to `decimal(19,4)`. Services must use typed EF properties (not raw interpolated decimals) when writing amounts.
- **Finding:** Trigger THROW inside a caller transaction aborts it (XACT_ABORT is on in triggers), so each guard case is a separate Theory row ending with the guard statement, mirroring FinancePurchaseSourceSchemaTests.
- **Design:** The 008a1 boundary (filtered live-reference index does not cover released Posted history) is closed at SQL level by `tr_ap_other_payment_doc_posted_reference` plus the unfiltered source reference index, instead of relying only on service-side locks. The source insert trigger compares the reference in binary so the posted snapshot equals the saved Draft byte for byte.
- **Boundary:** Withdrawal-reference uniqueness across purchase payments (`ap_payment_source`) and other payments is not enforced; BR-FI-062 scopes keys per payment source table. Account category exclusions (AP control, clearing, prepaid) are 008a4 service checks via MD.
# WU-FI-008a3 review (2026-11-27T19:41:01+08:00)

- **Finding:** MD's `IIncomeExpenseCategoryLookup` only looked up by code, but the 008a1 Draft stores a scalar category ID. Added `FindByIdAsync` mirroring `IFundAccountLookup.FindByIdAsync` (ADR-121 pattern) and extracted a shared `ToInfoAsync`, so FI never reads `md_income_expense_category` directly.
- **Finding:** The filtered live-reference index alone cannot see released Posted history; the friendly pre-check also queries `ap_other_payment_source`, and `Translate` maps both trigger 51039 and index 2601/2627 to the same named 409. Real SQL proved both SQL numbers with raw concurrent-style inserts.
- **Design:** A trigger THROW dooms the transaction server-side; the service rollback ignores the `InvalidOperationException` from an already-completed transaction so the original (translated) error surfaces.
- **Test fix:** The first targeted run had a wrong expected count (3 live instead of 2) in FI-OP-DOC-004; the assertion arithmetic was corrected, not weakened (deleted row still counted with `includeDeleted`).
- **Boundary:** Validation constants are shared with the collection receipt rules (reference canonical form, max amount). Permissions are not registered in the role/permission list yet (008b with SUBMIT/APPROVE); no SYS numbering rule for `AP.OTHER_PAYMENT` is seeded yet — 008b must add it before HTTP acceptance. `IIncomeExpenseCategoryUsage` for FI other payments (MD delete guard) is still missing and is tracked for 008b.
# WU-FI-008a4 review (2026-11-27T20:03:14+08:00)

- **Finding:** The FI map stores an MD account ID but `IChartOfAccounts` only searched by code. Added `FindByIdAsync` and moved both lookups onto one private projection (`FindWhereAsync`) so the parent/children/postable logic is not duplicated.
- **Finding:** The GL mapping-version contract is per company, the other payment map per company+category. Instead of widening the GL interface, a scoped `OtherPaymentPostingScope` tells `OtherPaymentMappingVersionSource` which category the scope is posting (ADR-211); with no category it returns 0 and GL rejects, so a stray FI/OtherPayment posting cannot pass.
- **Design:** The unlocked first read only names the bank-reference key; after both applocks the document is re-read under UPDLOCK and a changed bank/reference counts as a stale claim (409), so the key that was locked is always the key that is posted.
- **Design:** The Draft is reloaded tracked only in the write step (after GL), so the joined GL session sees no pending changes and the Posted status and source row are saved by one typed EF SaveChanges (no raw decimal parameters).
- **Test note:** Implementation preceded the first run; a mutation check (always "new posting", no account-type rule) turned FI-OP-POST-002/004/007 red, proving the tests bite. ADR counter in `state.json` was stale (ADR-210 already existed); this unit uses ADR-211.
- **Boundary:** Account-role exclusion relies on MD account type (Expense/Cost only); a prepaid expense booked under an Expense-type account is not detectable without an MD role flag. `InconsistentState` (GL key without FI row) is covered by the shared pattern, not by a dedicated test here.

# WU-FI-008b1 review (2026-11-27T20:32:19+08:00)

- **Finding:** MD asked category usage by code while FI stores category IDs (same gap as ADR-124 for fund accounts). Changed the contract to pass ID and code (ADR-212) instead of adding a code→ID lookup that could race a rename; the only other implementer was an MD test double.
- **Finding:** `FinanceFundAccountUsage` only knew posted collection receipts; other payment Drafts and sources also hold bank account IDs, so MD could delete a bank still referenced by an unposted payment. Added both clauses.
- **Test fix:** The first FI-OP-USAGE-002 draft removed the category map row to isolate the source clause; the SQL trigger forbids map deletes (by design), so the test now asserts the map alone marks usage and the committed posting keeps it. A version that disabled table triggers was discarded because it would race parallel tests on the shared table.
- **Test note:** A duplicate `FundIdAsync` helper (already in the receipt partial) caused CS0111; reused the existing one. During the targeted class run `TwoReturnsRacingForTheLastLineRemainderCreditOnceAndTheWaiterIsRejectedWithTheLine` failed once and passed alone and in the full run (4146/4146) — a pre-existing timing-sensitive race test, not touched here.
- **Boundary:** Other collection (WU-FI-007) income categories are not yet reported; added in 007a2 after the deferred 007a1 SQL verification.

# WU-FI-008b2 review (2026-11-27T20:52:08+08:00)

- **Review:** `OtherPaymentWorkflow.cs` mirrors the receipt workflow (ADR-128 pattern) instead of extracting a generic base: the two share ~60 lines of lock/version/status skeleton, but differ in status enum, allowed source states (other payment also resubmits Rejected), MD re-check and posting contract. A shared generic would need four type parameters and delegates for each difference; deferred until a third document (other collection 007b) adopts the same flow — logged as a candidate, not done.
- **Finding:** `OtherPaymentDocumentService.PrepareAsync` was private; submission must re-check MD category / fund account / base currency exactly as a save does. Made it `internal` instead of duplicating the checks, so a later MD rule change applies to save and submit together.
- **Finding:** the posting service already marks the tracked document Posted; the approval wrapper's own `Status = Posted` is a no-op kept for the Unchanged replay path (no write by the posting service), matching the receipt wrapper.
- **Test note:** written before registration; first run red 2/2 (`No service for type OtherPaymentSubmissionService`); mutation (Rejected not resubmittable, rejection → Draft) turned FI-OP-WF-003 red, restored → green.
- **Boundary:** the rejection reason lives only in SYS approval history (no FI column, same as receipts); 008b3 detail/UI should read it from SYS when showing a Rejected payment.

## WU-FI-008b3a other payment HTTP (2026-11-27)

- **Finding:** `OtherPaymentDocumentStatus` had no JSON converter, so the first green run of the new routes still returned `status` as a number (FI-OP-HTTP-003～007 failed on `GetString`). Added `JsonStringEnumConverter<OtherPaymentDocumentStatus>` on the enum (same as `GlJournalStatus`/`FinanceCollectionReceiptState`), which also makes the `?status=` filter and Swagger use names. EF storage is unchanged (enum-to-string convention).
- **Review:** `OtherPaymentQueryService` mirrors `CollectionReceiptQueryService`: one count + one page query with a correlated sub-select for the Posted journal (no N+1 against FI tables); MD labels are fetched once per distinct category / fund account on the page (≤ page size lookups, usually 1–3). A batch MD label contract would only matter for very mixed pages; not added now (no evidence of slowness).
- **Review:** the controller derives everything server-side; the update request carries only the editable input plus `version`, so journal, account, amount override or AP target cannot be supplied.
- **Test note:** 8/8 red before the controller existed; mutation (keyword no longer matches payee) turned FI-OP-HTTP-004 red, restored → green.

## WU-FI-008b3b other payment account map API

The interrupted implementation initially reused the general sales-map postability check; a Liability account was accepted by the maintenance API although posting would reject it. The failing HTTP case exposed the mismatch. The save and list now share `OtherPaymentPostingRules.IsExpenseAccount` after the MD availability check, so AP control, clearing, prepaid, bank and Revenue accounts return a named 422 reason. The HTTP suite then passed 6/6. The mapping list reads MD categories/accounts only through their public contracts; FI persists only FI rows. `FinanceAccountUsage` maps the current MD code to its ID before checking the FI map, so MD deletion rejects a referenced account. The original other-payment fixture now writes its map through the public API.

## WU-FI-008c2 other payment UI review (2026-11-27T22:34:11+08:00)

- `other-payment-editor.ts`: required fields lacked visible markers; category/fund search, button and select were nested inside one label. Added visible required marks, separate `for` labels and search `aria-label`s. First invalid field receives focus; the route guard and browser unload warn for changed input.
- `other-payment-map-editor.ts`: unchanged mapping initially used an undefined warning text token and looked like plain text in dark mode. Replaced it with the shared ng-zorro warning alert; mock E2E now asserts the warning and unchanged data, and light/dark screenshots show contrast.
- `other-payment-editor.ts`: create/update initially copied the JSON response directly, which could round `decimal(19,4)` in JavaScript. It now re-reads the saved detail as decimal text before display; the browser sends decimal text and the backend DTO explicitly accepts that format. Real HTTP test proves an amount beyond binary64 integer precision survives create/update.
- `other-payment-page.ts`: resetting filters initially closed the inline editor, losing unsaved input. Filter reset now preserves it; company switch clears cross-company context and route leave uses the shared unsaved guard. Unit test covers dirty editor and filter reset.
- `ui-spec.md`: first DocGen run found 6.11/6.12 conflicted with the reserved Create/Edit interface names and rejected range-form requirement references. Corrected to Create 6.11, Edit 6.12, new mapping 6.32 with explicit requirement IDs; second SQL-backed DocGen run had 0 Error, 614 existing Warning.
- Web Interface Guidelines review of the three changed UI files: form controls have labels, focus-visible rings, autocomplete hints, semantic actions and meaningful loading/errors; 1–100 row lists are paged. The pre-existing 6.10 filter query is local component state rather than URL state; this is a P3 navigation improvement for a later list refinement, not a blocker to the payment write flow.

## WU-FI-008c3 other payment real API E2E (2026-11-28T00:33:43+08:00)

- **Finding (UX, deferred to 008c4):** when SYS has no applicable step, submit approves and posts in the same request, but the editor notice is the generic「已送審，請查看下方最新狀態。」. The status below is correct (「已過帳」, journal shown), yet the message does not say the payment was posted. 008c4 should choose the notice from `OtherPaymentWorkflowResult.status` (Pending vs Posted), as the sales collection screen does (「已核准並過帳…」).
- **Finding (UX, 008c4):** after a 409/422 the「重新載入付款」button stretches the full editor width; consider a normal-width button next to the error.
- **Review:** the spec arranges data only through public APIs (MD fund account/categories, GL map PUT, SYS flow) and reads SQL only to assert; the AP.OTHER_PAYMENT flow is restored in `afterAll`. AP invariance is checked on `ap_posted_payable` count/open base sum, `ap_payment_allocation` and `ap_payment_source` counts before and after each posting.

## WU-FI-008c4 other payment UX QA (2026-11-28T00:54:18+08:00)

- **Problem:** zero-step submit notice did not say the payment was posted; delete gave no confirmation; validation messages sat in the wrong grid column; duplicate-reference 409 offered a reload that would discard input; reload button full width.
- **Cause:** the editor used one fixed notice key regardless of `OtherPaymentWorkflowResult.status`; the list had no message slot for an editor that closes itself; `<small>` errors were direct children of a two-column grid; reload was rendered for every write error.
- **Change:** notice key and `{{no}}` parameter from the returned status (Posted/Approved → posted text), `deleted` output to a list-level success alert, errors moved into their field containers, `reloadHelps()` limits reload to version/missing/status/server errors, duplicate reference marks the field and focuses it.
- **Effect:** unit tests 12/12 for the two components (red first: `deleted` output missing, TS2339), frontend 1326/1326, mocked E2E 4/4, real API 6/6 with the new texts asserted against SQL status.

## WU-FI-003b PUR POST ↔ FI integration gap review (2026-11-30T04:58:46+08:00)

- **Problem:** the backlog still listed 003b as TODO although PUR-008b4／b6 had shipped the POST endpoint and the same-transaction FI call; the only HTTP test of the endpoint (PUR-POST-007) covered guards, and the success path was proved at service level or through Playwright only.
- **Cause:** 003b and PUR-008b were split from different sides (FI vs PUR) of the same integration; 008b closed first and nobody reconciled 003b.
- **Change:** added `FinancePostingServiceTests.PurchaseInvoicePostHttp.cs` (FI-PUR-HTTP-001／002) using a real `WebApplicationFactory` against the test database, with FI/MD seeded through the formal services and PUR driven entirely through its API (create → match → resolve → post). Updated FI-PUR-001/002/007/008/011/013/015/017/019 status to point at existing evidence. Both tests passed in the targeted run, but the full run failed FI-PUR-HTTP-001 once: the replay `postedAt` differed from the first response below one microsecond.
- **Effect:** the PUR→FI path now has authorised HTTP evidence that (a) the FI amount equals the saved order baseline plus the saved accepted difference at the order rate snapshot, (b) FI refusal leaves PUR Matched with its reservation and the same version retryable, (c) saved evidence is re-read at POST time.
- **Defect found and fixed:** `PurchaseInvoicePostService` set `PostedAt = clock.LocalNow` (100 ns ticks) while `pur_purchase_invoice.posted_at` is `datetime2(6)`, so the first POST response showed a time the database never held; replay/detail returned the rounded value. Service tests used a whole-second FixedClock and missed it. Added deterministic PUR-POST-109 (red: .1234567 vs .1234560), then rounded down to whole microseconds before saving; PUR-POST-* and FI-PUR-HTTP-* 13/13.
- **Follow-up (not changed here):** 13 other `*At = clock.LocalNow` assignments in modules may show the same response/saved mismatch when returned directly. Logged as P3 WU-P0-CLOCK-PRECISION in the backlog.

## WU-FI-003c1 purchase source read API review (2026-11-30)

- **Problem:** the analogous sales source list (002c1) projects the receivable ID and open amount through two correlated subqueries per row; copying that shape to the purchase list would double the payable lookups, and a detail with a missing payable would silently show "no balance".
- **Cause:** the sales read allows a null receivable because returns have none; purchase sources always have exactly one payable (BR-FI-019, unique `ux_ap_posted_payable_company_id_purchase_source_id`).
- **Change:** the purchase list uses one LEFT JOIN to `ap_posted_payable` (filter `openOnly` on the joined row, count and page in the same query); the detail treats a missing payable as 500 `FI.PURCHASE_SOURCE.INCONSISTENT_STATE` instead of a partial success. The sales list was left unchanged (out of scope, no defect).
- **Effect:** one SQL query per list page plus count; inconsistent data is surfaced with a traceId. FI-PUR-READ-001/002 cover both paths (8/8 in `GlReadHttpTests`).

## WU-FI-003c2 purchase source screen review (2026-11-30T05:54:59+08:00)

- **Problem:** `real-api-purchase-invoice.spec.ts` beforeAll failed before any test: `sqlcmd` INSERT into `pur_purchase_order` raised error 1934 (QUOTED_IDENTIFIER).
- **Cause:** later PUR slices added `document_no` with filtered unique indexes; sqlcmd defaults QUOTED_IDENTIFIER OFF. The newer invoice-form spec already set it, this older spec was never updated.
- **Change:** `arrangeSource` now starts with `SET QUOTED_IDENTIFIER ON` and writes per-run `document_no` / `business_date` for the order and receipt, matching the form spec.
- **Effect:** PUR-INV-REAL-001～007 and the new FI-PSRC-REAL-001 run again (7/7) against SQL Server.
- **Screen:** 6.33 reuses the 6.31 layout but has no source-type dropdown (only `PurchaseInvoice` exists) and routes both detail loaders through one `openDetail` helper with a shared generation counter, so a late response after a company switch or a newer lookup is dropped (unit-tested). A row whose payable is missing never displays 0.

## WU-FI-009a1 statement arithmetic review (2026-12-04)

- **Problem:** the existing open AR KPI returns one aggregate, so it cannot supply dated statement lines or running balances.
- **Change:** an isolated pure ledger rule consumes already verified FI evidence, orders dated lines and calculates checked four-place balances. Invalid company, partner, currency, posting state, line identity, precision or range fails the whole calculation.
- **Effect:** five tests first failed on the missing type and then passed; the Architecture suite passed 2443/2443. No SQL source, cutoff or public statement result is exposed by this slice.
## 2026-12-04T03:07:27+08:00 — WU-FI-009a2 SQL store checkpoint

- Problem: the offline codec and immutable SQL table had no application persistence path or two-connection readback regression.
- Change: add a narrow FI store that accepts only codec-verified captures, reads by company/customer, and returns recalculated balances. The caller still owns Snapshot and actor authorisation.
- Evidence: missing store produced CS0246 before implementation; real SQL two-connection saved-set test passed after implementation, including wrong partner/company and corrupt digest refusal. One malformed combined class filter ran zero tests and was replaced by the correct single-class filter.
- Remaining risk: no Posted source gathering, concurrent source transaction, grant recheck or statement route exists. Do not treat this checkpoint as completed REQ_F4115.11.1/.11.3.

## 2026-12-04T06:56:34+08:00 — WU-FI-009a2 manifest read guard

- Problem: the internal SQL store accepted a company and customer match alone, leaving an earlier actor or scope able to replay a saved capture if a future caller omitted reauthorisation.
- Change: require the current actor ID, scope digest and time on every store read; refuse an actor/scope mismatch or an expired manifest before recalculating balances. Keep the store internal; the future owner must obtain those values from a fresh `ICurrentAuthorization` and `IClock` read.
- Evidence: the new seven-argument test first failed with CS1501, then real SQL 1/1 passed for matching, wrong actor, changed scope, expiry and wrong company/customer. Debug build had 0 warnings/errors; Architecture 2446/2446 passed.
- Remaining risk: no `AR.STATEMENT.VIEW` permission, MD customer existence check, Posted source capture or user-facing paging yet; these must be completed before exposing a statement.
# WU-FI-009a2 SQL reader checkpoint — 2026-12-04T07:07:15+08:00

## 2026-12-04T17:26:36+08:00 — WU-FI-009a2 FI-STMT-019 evidence boundary

Review: `FiCustomerStatementOwner.ReadAsync` resolves current authorisation, customer visibility and the immutable manifest, then maps a page; its direct path has no `SaveChanges`. Existing SQL tests prove manifest immutability and paging conservation, and HTTP rejection tests prove no extra manifest. These do not establish a full no-mutation result across FI, GL, workflow and audit tables. An offline boundary test draft and its single-project build both stalled without output on this VM; the unverified test draft was removed. The next checkpoint needs a successful saved-read before/after database comparison and a rejected-read comparison, with print/export deferred to WU-FI-009b. No product code changed.

## 2026-12-04T07:15:11+08:00 — WU-FI-009a2 currency isolation

- Problem: a valid USD Posted invoice in the same company/customer caused a CNY source read to fail with `FI.STATEMENT.SOURCE_INCOMPLETE`.
- Cause: source completeness used company-wide rows while the requested statement has one base currency.
- Change: filter FI source/AR/settlement rows by requested currency and skip other-currency journals before validating same-currency Posted identity. Added a real SQL regression containing invoice, credit, partial allocation, unapplied receipt, another currency and missing same-currency source.
- Effect: regression failed before the change and passed after; missing CNY source still fails closed. Debug solution build passed with zero warnings/errors. Authorised owner and actual committed cutoff remain open.

The first SQL test failed before reaching the reader because the fixture omitted the required `ar_credit_key` foreign-key target. Added the key and a separate Posted receipt GL source, then verified the invoice contributes one charge while the unapplied receipt contributes none. The reader rejects a dated Posted GL journal without matching FI source. Review found repeated scans of receivables in credit and settlement validation; an ID dictionary now gives constant-time lookups. The owner, current permission, customer scope and manifest write remain open, so this checkpoint does not claim a usable statement or fixed paging.

## 2026-12-04T08:08:41+08:00 — WU-FI-009a2 allocation ID lookup bound

- Problem: a single settlement can have more than 2,100 distinct receivable IDs, while the statement reader previously put every ID into one `Contains` SQL expression.
- Change: de-duplicate allocation receivable IDs and query Posted AR in 100-ID batches inside the existing Snapshot; merge by AR identity before source verification. Invoice AR lookup remains bounded by the 100-key source page.
- Evidence: FI-STMT-023 first failed to compile (CS0117), then passed for 2,205 IDs across 23 batches. The real SQL statement store suite passed 11/11 and the Debug solution build had zero warnings/errors. The SQL memory gate passed once at 12.075/12.073/12.076 GiB.
- Remaining risk: the reader still materializes all allocation lines for a single settlement and all target movements before serializing the manifest. Measure a large single-settlement SQL fixture and peak managed memory, then bound allocation line handling while retaining whole-company completeness and atomic refusal. Product authorization and field/error contract remain open.

## 2026-12-04T08:15:04+08:00 — WU-FI-009a2 allocation page review

Problem: a single Posted credit or settlement could load all allocation rows despite bounded source-key pages. Cause: the reader materialized every allocation for the source page. Change: seek immutable allocation IDs in 100-row pages, validate referenced AR per page, and check the complete source amount before accepting capture. Existing FI statement real SQL 11/11 and Debug build with zero warnings/errors pass. Remaining: 2,205-line single-settlement real SQL, peak managed memory, SQL parameter count, elapsed time, and product boundaries.

## 2026-12-04T12:22:26+08:00 — WU-FI-009a2 FI-STMT-017 offline error review

Owner re-reads current SYS authorization on every call: an invalid manifest ID gives Validation while a later revoked grant gives Forbidden before validation. An unexpected authorization-store exception propagates for the global 500 handler; FI does not turn it into a business 422. Directed tests 2/2 and Architecture 2459/2459 passed. The HTTP ProblemDetails status/traceId contract and timeout/network UI remain unverified; no product route was changed.
## 2026-12-04T12:29:08+08:00 — WU-FI-009a2 HTTP route checkpoint

Problem: FI's verified customer statement owner had no product HTTP entry, so the planned 400/403/409/422/500 boundary could not be exercised through ASP.NET Core. Added POST capture and GET saved-page routes that call the existing scoped FI contract; permission attributes and OpenAPI status metadata are covered by a red-then-green architecture test. POST avoids creating a manifest on GET. Debug solution build has 0 warnings/errors and Architecture 2460/2460 passes. Review risk: authenticated HTTP status/traceId, client timeout/network and large-settlement SQL remain unverified; no frontend behavior is claimed.

## 2026-12-04T12:55:57+08:00 — WU-FI-009a2 HTTP source review
The new integration case initially expected 403 for another authorised actor; the manifest store intentionally returns 409 FI.STATEMENT.MANIFEST_INVALID for a binding mismatch. Corrected the assertion to the existing contract. OpenAPI enumerates both routes and eight response codes. No product code changed. Targeted real SQL/HTTP test passes 1/1; full backend remains subject to deferred BI-SD GROUP BY failure.

2026-12-04T12:58:50+08:00 follow-up: the three FI-STMT-017 HTTP cases exposed a test-isolation defect: existing manifest-count assertions queried all test companies. Scoped the counts by company; targeted combined run now passes 3/3. Product code and assertions about unchanged data are intact.
# WU-FI-009a2 Posted HTTP fixture review (2026-12-04T17:03:51+08:00)

The existing HTTP suite checked saved empty sets but did not prove a nonzero Posted statement remained fixed when another posting arrived. Added a focused Posted invoice fixture and a read sequence that checks saved and fresh totals, role identity conflict and narrowed scope refusal. The test is company-isolated and checks manifest count after rejected reads. Review found no product-code change needed; offline IntegrationTests build passed with zero warnings. The real SQL run was stopped at 0.881 GiB available physical memory and is deferred, so no runtime result is asserted.
# 2026-12-04T17:09:44+08:00 WU-FI-009a2 traceability review

FI-STMT-006/012/013/019 rows in the scenario matrix still described authenticated HTTP and saved-page checks as TODO after those assertions had passed. Updated the matrix to distinguish proven empty-manifest HTTP cases from the deferred Posted HTTP regression. The year-end boundary remains a specific untested case. A new offline unit test was drafted, but the test process made no progress while free physical memory was 1.107 GiB; the unverified test edit was removed. No product code changed and no new PASS is claimed. The existing FI-STMT-008 and FI-STMT-024 SQL verifications stay deferred.
## 2026-12-04T17:20:27+08:00 — WU-FI-009a2 HTTP date binding and read-only audit

FI-STMT-006: inspected the controller's `DateOnly` JSON body and query parameters and the owner's default-date validation. Drafted eight real HTTP cases for missing/malformed `from` and `through` on POST and GET, each requiring 400 with its field key and zero new manifests. The sole memory gate passed at 4.372/4.370/4.368 GiB, but free physical memory fell to 1.707 GiB while the targeted test started; stopped it without a result and removed the unverified draft. No product code or passing test changed. The exact HTTP verification is deferred, with no PASS claim.

FI-STMT-019: static review confirms capture has one intended `SaveVerifiedAsync` of the immutable manifest inside the Snapshot transaction, while `ReadAsync` uses the manifest store and `AsNoTracking` and contains no `SaveChanges` call. Existing real HTTP checks prove rejected reads do not increase manifest count; they do not yet prove all FI/GL/workflow/audit rows remain unchanged. Print and export are later BI work, so their no-mutation assertion remains TODO.

## 2026-12-07T18:48:02+08:00 — WU-FI-010a2r receipt cash-leg review

The initial real SQL assertion failed because approved receipt posting created the GL journal and receipt but no cash-book row. The adapter now loads only the just-posted journal and sequence-one GL line, verifies date/currency/debit shape, then saves the cash projection and receipt with one `SaveChanges` in the caller's transaction. The projection stores the validated source fund ID and GL's original IDs; no current MD account lookup is used to rewrite history. An inconsistent new GL line rolls back the caller transaction. Replays exit before the writer, and database uniqueness also prevents a second row for one journal line. Targeted real SQL commit/rollback, replay/conflict, foreign-company rejection and GL-fault tests passed 4/4; Debug build 0 warnings/errors, Architecture 2473/2473 and DocGen 22/22 passed. Other posting adapters and the read contract remain TODO. Existing unrelated BI/SD full-suite SQL failures stay deferred.
## WU-FI-010a3a (2026-12-07T19:09:05+08:00)

Review found two balance risks: silently treating absent opening history as zero and paginating after discarding earlier running lines. The rule requires `openingVerified`; the codec validates the entire saved digest and recalculates all lines before slicing a page. It also uses `long` for page offset so an extreme positive page returns empty with unchanged totals. Focused tests first failed to compile because `FiCashBookMovement` did not exist, then passed 6/6. This offline envelope is deliberately not a SQL cutoff or authenticated token; those remain WU-FI-010a3b.

2026-12-07T23:01:31+08:00 review: FI-CASH-007 added a deterministic maximum UTC capture-time case. It failed because `DateTime.AddMinutes(10)` threw `ArgumentOutOfRangeException` before the codec could classify invalid capture metadata. The codec now rejects timestamps beyond the representable expiry boundary; the same focused class passes 6/6. No debug instrumentation was needed.
# 2026-12-07T23:15:45+08:00 WU-FI-012a1 Draft asset foundation review

The first real-SQL test failed because `fa_asset` was absent, then the generated migration introduced the card and permanent `(company_id, asset_code)` uniqueness. Review found the generated migration's three inline index arrays violated CA1861, so they were changed to static arrays; Debug build returned zero warnings/errors. The architecture model registration list was extended to assert the new model. A connected DocGen run initially reported one `UNKNOWN_REQ_F` because the new data row used a requirement range; listing the three IDs individually gave 0 Error/613 Warning. Additional real-SQL cases reject invalid code, MD scalar ID, acquisition/service date order, currency scale and amount, while a Draft insert leaves GL journal count unchanged. This foundation has no product API or posting source: WU-FI-012a2 must add final approval, source key, journal linkage, AP clearing and rollback/replay proof before a card can be capitalised. Existing BI/SD currency GROUP BY full-suite failures remain in deferred verification and are not evidence for this slice.
## 2026-12-07T23:50:44+08:00 — WU-FI-012a2 source constraint review

The initial duplicate test reused both asset and journal, so it could not prove journal identity was independently unique. Added a distinct-asset/same-journal rejection and asserted the named unique index. A foreign-company insert now proves the composite FK rejects references even when the IDs exist. Four malformed fingerprint/source-type inputs assert their named SQL CHECK constraint and leave zero acquisition sources. The real SQL source class passes 7/7, and the integration project builds without warnings. No production code changed. Two-connection, soft-delete, authorised API and joined GL posting remain open.
# 2026-12-08T04:30:06+08:00 WU-FI-012a2 MD asset class HTTP failure boundary

FI-FA-CLASS-009 review: the existing global exception handler returns a traceId and hides the unexpected SQL read exception. A test-only EF command interceptor injects the failure only for asset-class reads; normal HTTP reread proves the saved class is unchanged. The first fixture response was 401 because a second WebApplicationFactory has its own ephemeral JWT key; the test now signs in on that host before arming the interceptor. No product code changed. Targeted HTTP/SQL 1/1 and asset-class suite 4/4 pass. Timeout, UI and FI Draft/GL effects remain open.

# 2026-12-08T04:36:40+08:00 WU-FI-012a2 asset class page checkpoint

Reused the MD category list for paging, URL search/sort, form validation and stale version handling. Added a config flag so this class has no delete action while FI reference protection is absent. Focused unit 2/2 and simulated E2E 1/1 pass; four normal screenshots inspected in light/dark and three languages. The English row still contains Chinese fixture data, which is expected user data. Empty/error/modal states and timeout remain for the next checkpoint. Web Interface Guidelines review: labels, keyboard buttons, focus and URL state are inherited from CategoryList; no new P1/P2 finding in the four inspected screenshots. Source: https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md

# 2026-12-08T04:45:03+08:00 WU-FI-012a2 asset class state review

Added six focused Playwright cases for empty/no-result lists, validation, 400/409/500, network failure with retry, edit form and VIEW-only authority in both themes. Twenty new state screenshots were opened individually; messages, trace IDs, retained form data and dark contrast match the saved mock rows. The first run failed twice because the test selected a nonexistent CSS class for Cancel; a role/name selector fixed only the test, and the focused rerun passed 2/2. Other four focused cases passed; E2E typecheck passes. No product code changed. Web Interface Guidelines review of `CategoryList` found labels, keyboard buttons, visible focus, stateful URL filters, retry and responsive alert text; no new P1/P2 finding. The read-only table retains an empty Actions column (P3, shared category layout), so a later shared UI polish may hide that column for VIEW-only users. FI Draft and posting remain open.
# 2026-12-08T04:57:28+08:00 WU-FI-012a2 Draft entry checkpoint

FI now registers a company-authorised acquisition Draft service and GET/POST/PUT routes. It validates MD class and company base currency only through public contracts, keeps the asset code permanent, uses a row lock and version for edits, and writes no GL source. The real SQL service case passes create, edit, inactive class, duplicate code, stale version and zero GL change. Review found that `DateOnly` default was accepted as a present date; a focused test failed first, then the rule rejects it as missing and passes. The permission catalogue changed by three entries, so its exact role tests were updated and the architecture suite passes 2485/2485. Authenticated HTTP 401/403/404/422/500, SYS final approval, mapping, GL capitalisation, AP, rollback and replay remain unverified and are not claimed by this checkpoint.

# 2026-12-08T05:15:16+08:00 WU-FI-012a2 Draft HTTP boundary review

The first real HTTP request returned named `baseCurrency` 400 because the fixture company had no MD base currency; the fixture now creates one, with no product change. The focused case passes 1/1 for Draft create/read/edit, separate grants, cross-company denial, zero ID, absent ID, duplicate/stale code, immutable code and Pending edit. It compares company-scoped asset, GL and audit counts after rejected calls, and checks an authorised edit adds audit without GL. Remaining HTTP cases include deleted/inactive class, Posted/deleted card, error trace IDs and forced 500. No production code changed.

# 2026-12-08T21:06:19+08:00 WU-FI-012a2 Draft HTTP failure review

Review found that the existing error-path tests asserted status and error fields but usually omitted traceId. Added assertions for 400/404/409/422 and a test-only EF reader fault on fa_asset. The fault host signs in with its own JWT key before arming the interceptor. Real HTTP/SQL 3/3 pass: 500 returns traceId without the injected exception text, asset/GL/audit counts stay unchanged, and the normal host rereads the saved card. No product code changed. Two-connection editing and final approval posting remain open.
# 2026-12-08T21:28:52+08:00 WU-FI-012a2 取得來源唯讀查詢

- 問題：已過帳資產的詳情原先只含卡片欄位，無法核對取得來源與 GL 傳票。
- 修改：只對 Posted／Disposed 查詢公司範圍內的永久取得來源、Posted 傳票與 GL 來源鍵，核對模組、類型、資產 ID、版本及指紋後回傳保存的傳票日期與金額；Draft 不查詢或顯示連結。
- 驗證：真實 SQL 案例先因缺 `Posting` 欄位編譯紅；第一次執行發現查詢誤放在建立方法，移至讀取方法後定向 1/1 通過。覆核時加上 GL 來源鍵身分核對，避免異常同公司傳票被當作取得傳票；再次定向 1/1 通過。來源鍵不一致負例仍待補。

# 2026-12-09T02:16:38+08:00 WU-FI-012a2 映射輸入邊界審查

審查 FixedAssetAccountMapInput.Validate 與受權 GET/PUT 路徑後，未發現產品缺陷。新增真實 SQL／HTTP 邊界回歸，確認四種無效 PUT 逐欄回 400 和 traceId，GET 零類別 ID 亦回 400；拒絕不變更資產、GL、audit 或映射。定向 1/1 通過。尚未驗證帳戶狀態、故障注入、同版本雙客戶端與最終審批過帳。

# 2026-12-09T02:54:34+08:00 WU-FI-012a2 取得過帳請求建構檢查點

問題：既有取得指紋與 MD 科目解析尚未轉成 GL 同交易可接受的來源身分與借貸兩行。修改：新增純請求建構器，要求已核准保存卡、同公司同類別正版本映射、MD Asset 借方及 Liability 清算貸方，建立取得日、本位幣、固定來源版本與指紋及平衡的成本借貸；錯狀態、錯映射或錯科目具名拒絕。測試先因缺型別編譯紅燈，後建置 0 警告／錯誤、定向 2/2、Architecture 2518/2518 通過。審查後補直接傳入錯類型科目與 Draft 的拒絕測試；因目前未有 SYS／GL 接線，此建構器尚不會執行，不能視為已資本化。下一步在 SYS 交易中重讀並鎖卡、MD 類別／映射／科目，接 IGlJoinedPostingService、永久來源及審批 handler，真實 SQL 驗回滾與重放。

# 2026-12-09T06:59:54+08:00 WU-FI-012a2 GL 映射版本來源審查

GL 版本來源介面只接受公司 ID，資產映射卻按公司與類別保存；審查後選擇與既有其他付款相同的 scoped hand-off，讓最終核准交易設定資產類別，GL 在同一 scope／交易重讀該類別版本。缺類別、跨公司或缺映射回 0，交由 GL 拒絕。先紅 CS0246，後 Debug 建置 0 警告／錯誤、架構定向 12/12 與全量通過、真實 SQL 1/1。已審查來源選取唯一性和公司隔離；下一步必須在 handler 鎖卡及重驗後設定 scope，且不可把此來源單獨視為完成資本化。
# 2026-12-09T07:56:26+08:00 WU-FI-012a2 最終核准並行檢查

問題：雙客戶端同版最終核准若都寫入，會重複資本化或留下 SYS、FI、GL 不一致。先加入真實受權 HTTP／SQL 回歸，兩個獨立客戶端同時送出版本 1；一份 200、一份具名 409 且含 traceId。審查後補卡片 Posted、審批 Approved v2、永久來源唯一、借貸科目各 1000 及重放後 audit／GL 計數不變。初版測試錯估單次過帳只新增兩筆 audit，實際 GL、SYS、FI 各有稽核；改驗拒絕重放不新增後，定向 1/1、資本化 HTTP 專項 5/5，Debug 整合建置 0 警告／錯誤。既有產品交易與鎖已滿足，無須修改產品碼。逐表完整摘要、期間關閉、映射變更、GL／audit 故障與 AP 清算仍待驗；SDK 10.0.301 不在本機，以 SDK 11 關閉分析器編譯 net10 測試。

## WU-FI-006a2 Draft checkpoint (2026-12-09T18:16:41+08:00)

- Review: Draft writes derive company, currency, number, status and actor on the server; MD supplier and fund are checked through public contracts. UPDLOCK protects versioned edit/delete, the live reference index remains the concurrent-write backstop, and posted sources are checked before reuse. No GL or AP write is made by the service.
- Test finding: the first HTTP test expected a string status, while the API serialises the enum as a number. Corrected the test to assert the actual API contract; the product response was already 201.
- Verification: five input tests, two real HTTP/SQL tests, one Draft schema SQL test and 2534 architecture tests passed. Full build with analyzers reports five existing fixed-asset test errors; disabling analyzers builds the full solution with zero warnings/errors. Remaining duplicate, relation, rollback and state cases stay open in test-plan.

## WU-FI-006a2 Draft concurrency and state review (2026-12-09T18:29:37+08:00)

- Finding: existing HTTP coverage proved only exact-reference duplicate and Pending state; it did not prove case-folded duplicate, parallel create or Approved/Posted immutability. The service's unique live-reference index, conflict translation and status guard were reviewed and needed no product change after the new real SQL tests passed.
- Test correction: an initial loop interpolated a table name into `SqlQueryRaw`, which failed EF1002 at build time. Replaced it with fixed SQL text and parameterised company IDs; the Draft class then passed 4/4.
- Effect and limit: Draft writes leave GL, posted payment, payable, settlement and cash-book tables empty for the new company. Audit contents, other bank/company, committed Posted source, MD status boundaries and fault rollback still need cases. The normal solution build remains blocked by five existing FI-012 test analyzer errors; no full-suite success is claimed.

## WU-FI-006a2 Draft relation, scope, audit and rollback review (2026-12-09T18:41:18+08:00)

- Review: the remaining Draft risks were posted-source reuse, cross-fund/company isolation, MD status at write time, audit atomicity and partial writes after number allocation. Added real HTTP/SQL cases: committed `ap_payment_source` blocks the same fund/reference on create and edit (case-folded) while another fund or company may reuse it; CREATE-only GET 403, foreign-company GET/PUT/DELETE 404, forged `X-Company-Id` 403; pending/inactive/foreign supplier and inactive/USD/foreign fund reject with named codes and no row or audit; Rejected delete keeps status and soft-deletes; CREATE/UPDATE/DELETE audit order; an inactive number rule and an injected insert-trigger failure leave no Draft, number or DATA audit, and the next create still gets sequence 0001; 500 responses carry traceId without SQL text.
- Result: all new cases passed against the existing service on first run, so no product change was needed. The test setup helper was extracted so additional MD rows reuse one audited context.
- Build gate: five pre-existing analyzer errors in fixed-asset unit tests (xUnit1051 missing `TestContext.Current.CancellationToken`, CA1305 culture-less `long.ToString()`) blocked the normal full build. Added the token and `CultureInfo.InvariantCulture` only; assertions and FI-012 product code are unchanged. Normal Debug build now 0 warnings/0 errors.

## WU-FI-006a3 payment write-off Draft review (2026-12-09)

- Review: the service mirrors the AR settlement Draft (ADR-127) but keeps AP rules as public pure functions (`Validate`, `CheckPayment`, `CheckLines`) so 006a4 posting can reuse the same codes and line reasons. Company, supplier (from the Posted payment), currency, total, number, status and actor are server-derived; the Draft row is locked with UPDLOCK before the version check; MD supplier labels are read through the public `ISupplierSelectionOptions` contract and PUR tables are not read.
- Finding: the first migration build failed on CA1861 (EF-generated constant arrays). Added the same file-level suppression used by earlier FI migrations; no other change to generated code.
- Finding: one helper in the new HTTP test needed `static` (CA1822). No product effect.
- Line reason codes were aligned to the AR convention (`FI.PAYMENT_SETTLEMENT.LINE.*`) before the first test run, so clients get fully qualified codes in `lineErrors`.
- Result: rules unit 5/5 and real HTTP/SQL 6/6 passed on the first green run; no product defect found. Drafts deliberately reserve no balance (BR-FI-043); concurrent over-allocation is prevented at final approval in 006a4.

## WU-FI-006a4a purchase payment account map review — 2026-12-09

- Problem: 006a4 assumed an "unapplied-payment clearing" account (BR-FI-042/046) but no FI map held it; posting would have had to hard-code an account or reuse the purchase invoice map, whose version belongs to `PUR/PurchaseInvoice`. Change: separate `gl_purchase_payment_account_map` with one row/one version for `FI/PurchasePayment` and `FI/PaymentWriteOff`, mirroring ADR-120 (ADR-251). Effect: both future postings are invalidated together by any map change (409 `MAPPING_CHANGED`), FI-AP-PAY-MAP-005.
- Review: the distinct-code CHECK prevents a write-off that debits and credits the same account; `FinanceAccountUsage` now protects both codes so MD cannot delete or re-type them while mapped (FI-GL-USAGE-009). No caching, company scope fail-closed. No product defect found; tests first red (no migration) then 9/9 green.

## WU-FI-006a4c purchase payment write-off posting review — 2026-12-09

- Problem: `ap_posted_payable` keeps both document-currency and base open amounts under `ck_ap_posted_payable_amounts` (both zero or both positive), but write-off allocations are base currency only; decrementing only the base amount (as the AR service does, whose receivables are base-only) would break the CHECK when a foreign payable is fully settled. Change: `PurchasePaymentWriteOffPostingRules.NextOpenAmount` keeps the open ratio for foreign payables, closes both together, never reaches 0 early (ADR-253). Effect: FI-AP-PAY-WO-006 posts 1,000 then 2,000 on a USD 100 / 3,000 payable without a fault.
- Review: the posting re-uses the 006a3 `CheckPayment`/`CheckLines` instead of copying them, so Draft and posting reject the same lines with the same reasons; tracked entities are loaded only after every check, so rejections leave no tracked rows; the settlement/allocation `payment_id` is the source row ID required by the existing FKs (the document ID is kept in the receipt). Payable rows are read with `Contains` (one query) — no N+1. No defect found; tests first red against a 501 stub.

## WU-FI-006a4d purchase payment account map API review — 2026-12-09

- Problem: the uncommitted rules test from the interrupted round expected `Normalize(" 1191", "1131\t")` to return payable `2101`, which contradicts trimming; corrected to `1131` (test fixed, not weakened: it still asserts trimming of both fields).
- Review: `PurchasePaymentAccountMapService` mirrors `SalesCollectionAccountMapService` (ADR-123) line for line and reuses `SalesInvoiceAccountMapRules.VersionMatches/AccountReason`; the two-field map shape is now shared by two services. A generic two-account map base was considered but not extracted: the field names, error-code prefixes and warning source differ, and a generic would hide the per-map Swagger contract. Revisit if a third two-account map appears.
- Permission prefix kept as `GL.PAYMENT_MAP.*` (ADR-254) instead of the backlog's `AP.PAYMENT_MAP.*` for consistency with the other four FI map permissions.
- Result: rules 5 cases + HTTP 9 + seed tests pass on real SQL; no product defect found.

## WU-FI-010a2p purchase payment cash leg review — 2026-12-10

- Problem: a Posted purchase payment had its GL fund credit but no FI cash-book line, so the later cash report (P2) would need back-filling.
- Change: `PurchasePaymentPostingService.WriteAsync` adds one `fi_cash_book_line` credit in the same `SaveChanges` as `ap_payment_source` and the Posted status, reusing the already verified journal and line 2 (same shape as 010a2o1). Faults still clear the change tracker and roll back the caller transaction, so no orphan cash line can survive.
- Tests: FI-AP-PAY-POST-001 now asserts the full cash identity and zero rows after caller rollback; 002/008 assert one line after replay and race; 003/004 assert zero after every rejection and for the foreign company; FI-AP-PAY-WO-001 asserts write-offs add no cash leg.
- Review: the cash-line construction is now duplicated in three posting services (receipt, other payment, purchase payment). A shared helper was considered; kept inline because each service validates its own side (debit vs credit) before building, and the block is 12 lines. Revisit when 010a2o2 adds the fourth copy.
- Result: FinancePostingServiceTests 205/205 on real SQL; no product defect found.

## WU-FI-006b1 purchase payment submit/withdraw and SYS final approval (2026-12-10T00:31:36+08:00)

- Problem: no caller moved a purchase payment from Draft to Approved, so the posting service (006a4b) could not run outside tests. The status also serialized as a number (`0`), unlike other payments (`"Draft"`).
- Change: `PurchasePaymentWorkflow.cs` (submission service, approval posting, SYS `AP.PAYMENT` result handler) follows the other payment workflow (008b2). Submit re-runs the Draft MD checks by reusing `PurchasePaymentDraftService.PrepareAsync` (now internal), not a copy. The status enum is serialized by name (ADR-255).
- Review: the three submission services (collection receipt, other payment, purchase payment) are about 80% the same code: lock, version check, status check, SYS verify, rollback. A shared generic base was considered and rejected for now. The bodies differ in their MD re-check, their posting result types and their status enums, and the write-off workflow (006b2) adds a fourth case with line results. Revisit after 006b2, behind the existing HTTP tests. The race test (FI-AP-PAY-WF-005) confirmed that UPDLOCK on the document turns the second same-version submit into 409, with no extra SYS round.
- Result: FI-AP-PAY-WF-001～005 5/5 on real HTTP/SQL/SYS; PurchasePayment* + FinancePostingServiceTests 235/235; Architecture 2557/2557. No product defect found.

## WU-FI-006b2 payment write-off submit/withdraw and SYS final approval (2026-12-10T01:00:24+08:00)

- Problem: no caller moved a payment write-off from Draft to Approved, so the write-off posting service (006a4c) could not run outside tests; the status serialized as a number.
- Change: `PurchasePaymentSettlementWorkflow.cs` (submission service, approval posting, SYS `AP.SETTLEMENT` result handler) follows the collection settlement workflow (005b3b). Submit re-runs the Draft checks by reusing `PurchasePaymentSettlementDraftService.PrepareAsync` (now internal), so a stale Draft fails before a SYS round is created. Posting line errors travel as `lineErrors`, like collection settlements. Status serialized by name; the two Draft HTTP assertions now expect `"Draft"`.
- Review: this is the fourth near-identical submission service (collection receipt, other payment, purchase payment, payment write-off). The shared part is lock → 404 → 409 → 422 → action → save/commit → rollback. A generic helper remains possible but the result, status and receipt types differ per document; deferred to a refactor slice behind the existing HTTP tests rather than mixed into an acceptance unit. FI-AP-SETTLE-WF-004 confirmed that a posting rejection inside the SYS approve call rolls back the SYS step as well (instance still Pending).
- Result: FI-AP-SETTLE-WF-001～006 6/6 plus Draft 6/6 on real HTTP/SQL/SYS; Architecture 2557/2557. No product defect found.

## WU-FI-006c2 payment write-off screens review (2026-12-10T04:48:44+08:00)

- Problem: the AP write-off API had no screen, and AP has no open-payables endpoint like AR's `open-receivables`.
- Change: `payment-settlement.service.ts`, `-page.ts`, `-form.ts` follow the AR 6.29/6.30 screens. The payable picker reuses the purchase source list (`openOnly`, ADR-257) instead of adding a backend endpoint. The exact-decimal helpers (`amountUnits`, `unitsText`) are imported from the AR service rather than copied.
- Review: the AR and AP settlement services and forms are ~80% the same (draft issues, JSON writer, 400/422 mapping, refresh of open amounts), differing in field names (receivable/receipt vs payable/payment). A generic settlement form was not extracted this round: the two screens have different pickers and permissions, and a shared base would touch a tested AR screen. Noted for the FI module review.
- UX review found two P3 (edit form shows "—" for saved lines' posting date and invoice; list filters not in the URL), both inherited from 6.29/6.30 → backlog WU-FI-006c5. English placeholder "no.…" fixed in this round.
- Result: unit 25/25 first run, front-end full 1552/1552, mocked Playwright 2/2. Tests were written after the components in this round (following the AR test pattern); they passed on the first run, so there is no red/green record.

# WU-FI-007a2 review (2026-12-10T05:20:55+08:00)

- **Design:** Mirrors the 008a2 other payment source exactly (same column set, indexes, FKs and three triggers) with its own guard number SQL 51073, so 007a3/007a4 can translate collection errors without confusing them with other payment (51039). Kept as a separate pair of tables rather than a shared "other income/expense source" table: BR-FI-054/062 scope bank-reference keys per direction, and a shared table would need a direction column inside every unique key.
- **Finding:** The 007a1 boundary (filtered live-reference index does not cover released Posted history) is now closed at SQL level by `tr_ar_other_collection_doc_posted_reference` plus the unfiltered source reference index.
- **Added test:** direction scoping — an other payment Draft with the same bank/reference does not block an other collection Posted source.
- **Boundary:** Income account category exclusions (AR control, unapplied cash clearing) are 007a4 service checks via MD, not SQL.

# WU-FI-007a3 review (2026-12-10T05:43:22+08:00)

- **Design:** `OtherCollectionDocumentService` mirrors the 008a3 `OtherPaymentDocumentService` (same lock → version → status order, same validation constants shared with collection receipts, same trigger-doomed rollback handling) so 007a4/007b can reuse the 008a4/008b patterns one-to-one. MD `IIncomeExpenseCategoryLookup.FindByIdAsync` already existed (008a3), so no MD contract change was needed.
- **Finding:** The 008a3 friendly pre-check against the Posted source did not exclude the document's own source, while the SQL trigger does (`s.source_id <> i.id`). Collections exclude `SourceId == selfId` so the pre-check and trigger agree; unreachable today (Posted cannot be edited) but keeps the rule identical if a future flow re-saves a document that owns a source.
- **Test fix:** The first draft of the no-ledger assertion named tables that do not exist (`ar_receivable`, `ar_unapplied_cash`); replaced with the real AR tables (`ar_posted_receivable`, `ar_collection_allocation`, `ar_collection_receipt`, `ar_credit_allocation`) before the first run, and EF1002/EF1003 forced FormattableString queries instead of concatenated table names.
- **Boundary:** Permissions are not registered in the role/permission list, no SYS numbering rule for `AR.OTHER_COLLECTION` is seeded, and FI `IIncomeExpenseCategoryUsage`／`IFundAccountUsage` (FinanceIncomeExpenseCategoryUsage／FinanceFundAccountUsage) do not yet count other collection Drafts/sources/maps for the MD delete guards — all are 007b items, matching how 008b closed them for other payments.

# WU-FI-007a4 review (2026-12-10T06:10:19+08:00)

- **Design:** `OtherCollectionPostingService` mirrors the 008a4 `OtherPaymentPostingService` with the opposite journal sides (ADR-258), so 007b can copy the 008b approval/submission wiring. The cash-book debit (WU-FI-010a2o2) is in the same SaveChanges; the cash leg is line 1 (debit), so the post-GL consistency check reads sequence 1 and requires Credit = 0.
- **Finding:** The Revenue-only account rule is stricter than the payment side (Expense or Cost): BR-FI-055 forbids AR control and unapplied clearing, and an Equity/Asset target would simulate a capital or advance receipt that needs its own contract. An invalid income account reports line 2 (the credit line) instead of copying the payment's line 1.
- **Added tests:** a saved Draft whose category was switched to an Expense category bypassing the Draft service is rejected 422 CATEGORY_INVALID (the payment side has no equivalent test); the other payment withdrawal applock on the same bank/reference does not block a collection (direction-scoped keys).
- **Boundary:** a sales collection receipt and an other collection on the same bank may share a deposit reference (separate key families, matching the 007a2 tables); recorded in ADR-258 for P2 reconciliation.

# WU-FI-007b2a review (2026-12-10)

- **Design:** `OtherCollectionsController`／`OtherCollectionQueryService` mirror the 008b3a other payment HTTP slice one-to-one (same filters, sort whitelist, MD label lookup per distinct ID, journal sub-select from the permanent source), so 007c can copy the 008c UI client. `OtherCollectionDocumentStatus` now serializes by name like the payment enum; the workflow result and detail already used it, so the SYS approval responses are unchanged.
- **Split:** 007b2 was split into b2a (document API) and b2b (income map API) up front, following the 008b3 precedent and the nextAction 90-minute rule; the HTTP tests write the MISCINC→4101 map with SQL until b2b exists.
- **Added coverage vs. 008b3a:** 400 responses now also assert `traceId` and that the failing filter name appears in `errors`; sort `-amount`／`businessDate` ascending; other-company DELETE 404; Draft withdraw 422; Posted PUT 422; the posted collection writes exactly one cash-book line and no AR receivable／receipt rows; reject and Draft create leave zero GL／cash／source rows.
- **Finding:** none in product code — the 007a3／007b1 services already enforced every HTTP-level rule; the first green run had no failures.
- **Mutation:** removing the payer match from the keyword filter turned FI-OC-HTTP-005 red (1 of 9); restored → 9/9 green. Full backend 4766/4774, the 8 failures are the existing baseline (BI SD currency GROUP BY ×7, FI_STMT_024).

## WU-FI-007b2b other collection income account map API

- **Approach:** mirrored `OtherPaymentAccountMapService`／Controller (008b3b) so the maintenance rule cannot drift from posting: `OtherCollectionAccountMapRules.AccountReason` = MD availability reason, then `OtherCollectionPostingRules.IsIncomeAccount` (Revenue, leaf). The 008b3b lesson (a generic postability check accepted a Liability account) was applied up front; FI-OC-MAP-HTTP-005 checks AR control, unapplied clearing, bank, cost and expense accounts.
- **Finding:** `FinanceAccountUsage` did not consider `gl_other_collection_account_map`, so MD could delete or re-parent a revenue account that an other collection category still mapped to; posting would then fail with MAPPING account errors. Fixed by checking both ID-based maps after one MD code→ID lookup (no extra MD call). FI-GL-USAGE-010 and FI-OC-MAP-HTTP-006 cover it; a negated-ID mutation turned both red.
- **Test fixture:** `OtherCollectionHttpTests` now creates its map through the public API rather than raw SQL, so the document suite also exercises the map contract.
- **Not changed:** concurrency is still enforced by the unique index plus EF version token (409); an explicit two-client race test remains a future focused verification, as for 008b3b.

## WU-FI-007c1 other collection list

- **Approach:** mirrored the 008c1 other-payment list (service, page, mock E2E) with income-side names, so readiness rules and error states stay consistent between the two non-invoice documents; reused the later 008c5 sticky-pagination fix from the start.
- **UX review (14 screenshots, `6.4-*`):** P3 retry button stretched full width inside the grid layout → `justify-self:start`; P3 income category column wrapped "MISCINC · Misc income" into three lines in zh → min-width 170px. Re-captured and re-viewed. No P1/P2.
- **web-design-guidelines:** only finding is filter/page/sort not in the URL — deferred to WU-FI-007c5 (same as 008c5). Hardcoded `en-US` money format follows ui-conventions decimal rule shared with other FI lists.
- **Not changed:** generic `OtherPayment`/`OtherCollection` list extraction was considered but rejected for now; the two pages diverge in c2 (different labels, reference semantics) and 008c pages already carry URL/deep-link features — revisit after 007c5 if duplication remains.

## WU-FI-007c2 other collection create / edit

- **Approach:** mirrored the current 008c2 + 008c3/c4 other-payment editor (including later UX fixes: status-true submit notice, delete confirmation on the list, field-adjacent duplicate reference, natural-width reload) with income-side names; categories filtered `direction=Income`.
- **Found while implementing:** the payment page reuses one editor instance when another row is opened (`@if` keeps the view; the editor reads its id only in `ngOnInit`). The collection page keys the editor by a sequence (`@for … track seq`) so each open creates a fresh editor, and asks before replacing unsaved input (FI-OC-UI-022). Other payment keeps its URL-driven behaviour; checking it for the same stale-editor case is a candidate follow-up (no failing test written yet).
- **UX review (28 screenshots, `6.5-*`, `6.6-*`):** P3 wording — new messages said 「存款參考」 while the list column says 「存入參考」; aligned zh-Hant/zh-Hans. No P1/P2.
- **web-design-guidelines:** document number is a `<button>` (no URL yet) → WU-FI-007c5 deep link; `en-US` money format shared with other FI pages per ui-conventions. Otherwise pass (labels, inline errors focus first, ellipsis placeholders, focus-visible, touch-action, unsaved-change warning).
- **Verification:** frontend 189 files / 1578 tests, production build, mock E2E 6/6 (collection list + editor, payment editor regression). Backend unchanged.


## 2026-12-10T11:22:51+08:00 WU-FI-007c3 other collection income account maintenance panel (6.35)

- **Approach:** mirrored the 6.32 other-payment map panel, but (a) account refusals (400 code, 422 `ACCOUNT_INVALID` with MD/FI `reason`) are shown under the field with the input kept, instead of a generic banner; (b) 409 and 404 use mapping-specific wording ("another user changed this account mapping") instead of the document's "changed this collection"; (c) the readiness rule is one exported function `otherCollectionMapStateKey` used by both the list column and the panel, so they cannot disagree.
- **Test harness finding:** jsdom does not submit a detached form on button click, and NgModel inside a form registers in a microtask; specs submit the form element and `await whenStable()` before typing. Mutation (unchanged as success, field reasons dropped) turned 3 tests red; restored.
- **UX review (17 screenshots, `6.35-*`):** P2 — a failed map read in the panel showed no trace ID (checklist B2); page now keeps the read's trace ID and the panel uses the shared `ApiErrorDisplay`; E2E asserts it. No P1. P3 none recorded.
- **web-design-guidelines:** row action aria-label did not contain the visible text (label-in-name) → now "Edit/Set up + category"; save button now shows a spinner (`nzLoading`). Panel open state is not in the URL → WU-FI-007c5. Otherwise pass (label for input, autocomplete off, spellcheck off for codes, inline errors with focus, `translate="no"` on codes, loading text with …).
- **Verification:** frontend 190 files / 1592 tests; mock E2E 6/6 (map 2 + list 2 + editor 2, production build). Backend unchanged, so backend full suite not rerun.

## 2026-12-10T11:33:47+08:00 WU-FI-007c4 Other collection real-API / SQL E2E

- **Scope:** `tests/e2e/specs/real-api-finance-other-collection.spec.ts` FI-OC-REAL-001–007, mirroring the other-payment spec (008c3) but arranging the income map on screen (6.35) instead of through the API, so the panel's 422 zero-write and changed=false paths are proven against SQL Server.
- **Extra checks over 008c3:** the posted source records the fund account; `fi_cash_book_line` has exactly one debit line for the journal (fund account, ledger 1102, same amount); AR receivables / allocations / customer collections are unchanged; a duplicate deposit reference is refused beside the field with no extra row; viewer's map PUT is also 403.
- **Result:** 7/7 on the first run (no product change needed). The UX three-language light/dark QA was split to WU-FI-007c4b (unit would exceed one round).
- **Finding for 007c4b (P3):** the duplicate-reference 409 is shown twice (page-level error banner and field message, same text); 008c4 already reduced the other-payment form to the field message only.

## 2026-12-10T14:53:34+08:00 WU-FI-007c5 other collection list URL state and deep link

- **Approach:** ported 008c5/008c6 from the other-payment page (applied-filter snapshot, `nextTableState`, `sortOrderOf`-bound headers, page-size options, replaceUrl, link with modifier-click passthrough). Kept 007c2's seq-keyed editor and dirty confirm; the URL changes only after a switch is accepted. Added `map=1` for the income account panel (guideline: expanded panels in the URL), restored only with map VIEW.
- **Fixed along the way:** the date header had a hard-coded `nzSortOrder="descend"`, so after sorting by amount both headers looked active; headers now follow the single sort signal (FI-OC-UI-030 asserts it). The page-size selector now uses the shared 10/20/50/100/200 options, matching the URL whitelist.
- **UX review (10 screenshots `6.4-url-restored-*`, `6.4-collection-open-*`):** no P1/P2. Pre-existing P3 wording: zh-Hant column 「付款對象」 for the payer of a collection; left as is (shared with the 007c2 editor labels, out of scope).
- **web-design-guidelines:** pass — number is an `<a href>` with a focus-visible ring, the panel button keeps aria-expanded, the URL holds filters, pagination and the panel.
- **Verification:** page spec 31/31 (red first: TS2341/TS2339), frontend full 190 files / 1612 tests, mock E2E list 4/4 and editor + map 4/4. Backend unchanged, so the backend full suite was not rerun.
- **Not changed:** a shared list-URL helper for the two near-identical pages — candidate refactor after WU-FI-008c7 settles the payment editor-instance question.

## 2026-12-10T15:02:13+08:00 WU-FI-008c7 other payment editor replaced when another row opens

- **Problem (confirmed):** with one payment open, opening another row kept the same `OtherPaymentEditor` instance (`@if` keeps the view; the editor reads `paymentId` only in `ngOnInit`), so payment 8 never loaded and the screen still showed payment 7 while the URL said `payment=8`. Opening another row or Add also discarded unsaved input without asking.
- **Red first:** FI-OP-UI-011 (no request for /8), FI-OP-UI-012 ×2 (no confirm), FI-OP-UI-037 (URL changed after refusal) — 4 failed of 25.
- **Change:** ported 007c2's pattern — `editor` carries a `seq`, rendered through `@for (… ; track seq)` so each open creates a fresh editor; `switchEditor` asks the editor's new `confirmDiscard()` when dirty and changes nothing (state or URL) on refusal. The editor's three inline `window.confirm` calls now share `confirmDiscard()`.
- **Verification:** page spec 25/25, frontend full 190 files / 1616 tests, production build, mock E2E other payment list + editor 7/7 (new FI-OP-UI-109). Backend unchanged, so the backend full suite was not rerun.
- **UX:** behaviour-only change (no new text, layout or colour); existing 6.10/6.11 screenshots still represent the screens. The confirm uses the existing `fi.otherPayment.discard` wording in all three languages.
- **Still open:** a shared list-URL/editor-slot helper for the near-identical other collection and other payment pages (now behaviourally aligned) — low priority, not scheduled.

## 2026-12-10T15:36:10+08:00 WU-FI-006c4 — payment detail unapplied amount and journal

- **Problem:** 6.9 detail had no unapplied amount or journal (006c1 P3); the user had to return to the list to see how much remained for write-off.
- **Change:** `PurchasePaymentDraftDetail` gains init-only `UnappliedAmount`/`JournalId`, read from `ap_payment_source` only when the payment is Posted (same source as the list; Create/Replace responses stay null). Editor summary shows both, "Not posted"/"—" otherwise; existing i18n keys reused.
- **Red first:** FI-AP-LIST-004 (property missing), FI-PP-UI-015 (no field) — then green.
- **Verification:** backend PurchasePayment* 44/44 (real SQL/HTTP), frontend full 190 files / 1617 tests, mock E2E finance-purchase-payment 3/3 (production build) with detail assertions; 6.8-created / 6.9-posted light zh-Hant and dark en re-captured, UX no P1/P2.
- **Review:** extra query is one indexed lookup per detail read and skipped before Posted; no further change.

## 2026-12-10T15:50:23+08:00 WU-FI-006c5a — write-off edit lines show posting date and purchase invoice

- **Problem:** reopening a saved payment write-off (6.16) showed "—" for "Posted on" and no purchase invoice, because the detail API lines only had payable ID, amount and open amount; the picker had these fields but they were lost after saving.
- **Change:** `PurchasePaymentSettlementLineDetail` adds `PostingDate` (ap_posted_payable) and `PurchaseInvoiceId` (ap_purchase_source.source_id, inner join on the composite company FK, so no line can drop); frontend maps them into the draft line; E2E mock detail carries them.
- **Red first:** FI-AP-SETTLE-DRAFT-007 (KeyNotFound on `postingDate`), FI-PSET-UI-016 (row text "#10—100Remove") — then green.
- **Verification:** backend PurchasePayment* integration 41/41 (real SQL/HTTP), frontend full 190 files / 1617 tests, mock E2E finance-payment-settlement 2/2 (production build) with new edit-row assertions; 6.16-edit light/dark en re-captured and viewed, UX no P1/P2.
- **Review:** one extra join on the source table's unique key per detail read; no further change. 006c5 split: 6.15 URL state and narrow header wrap go to 006c5b.

## 2026-12-10T16:23:31+08:00 WU-FI-009a3 — supplier statement source owner

- **Risk found in design:** `ar_statement_manifest` was keyed only by company + `partner_id`; MD customer and supplier IDs are independent, so a supplier capture with ID 42 could have been reread by the customer owner for customer 42. Added `partner_kind` (CHECK, index before `partner_id`), every saved read filters on it, and AR/AP actor digests use different domain prefixes. FI-STMT-009/013 test proves both directions return 409. Migration Down deletes supplier captures instead of silently relabelling them.
- **Duplication avoided:** grant check, field/page validation, base-currency check, paging and actor digest moved from `FiCustomerStatementOwner` to `FiStatementOwnerSupport`; the customer owner keeps its error order and digest bytes (customer statement regression 25/26, only the pre-existing FI_STMT_024 fixture failure).
- **Not counted as zero:** a Posted PUR invoice GL journal without FI source/payable, a write-off without payment/allocations, or count mismatches reject the whole capture (FI-STMT-010/015). Unapplied payments are never read as AP movements (BR-FI-068).
- **Red first:** `FiSupplierStatementTests` 6/6 failed on the pending model change (no migration), then 6/6 green; real HTTP 1/1; architecture 2559/2559 after adding `AP.STATEMENT.VIEW` to the expected FI read permissions (FINANCE/MANAGER/VIEWER, same as `AR.STATEMENT.VIEW`).
- **Left as is:** allocation evidence is read per settlement in 100-row keyset pages, like the customer reader; a single settlement with thousands of lines costs one query per 100 lines (same bound as FI-STMT-023/024). Purchase returns have no FI source yet (BR-FI-022) and will need a `Credit` branch when introduced.

## 2026-12-11T06:32:30+08:00 WU-BI-001a13 AR detail as-of SQL source review

- **Issue found before coding:** `ArApDetailAsOfRules` rejects duplicate allocation IDs. Credit allocations (`ar_credit_allocation`) and collection allocations come from different identity columns, so they could collide in real data. That would fail the read with a 400-class input error. **Change:** report allocation key 2·id (credit) or 2·id+1 (settlement), with a decode helper (ADR-270 §5). **Effect:** IDs stay unique and the kind and FI row ID can be recovered. `FI_RPT_001` asserts both.
- **Review finding:** the verified set must not shrink with the partner filter. Otherwise a gap for another customer would go unnoticed. All customers are verified first and the filter is applied afterwards. `FI_RPT_004` (missing GL source) relies on this.
- **Review finding:** the 422 message lists at most 20 source IDs plus a count of the rest, so a badly broken ledger does not produce an unbounded message.
- **Left as is:** the evidence chain overlaps `FinanceOpenArSource.CaptureAsync`. Extracting a shared reader would change the tested open-AR capture during a reporting slice. It is deferred to the FI module review. Whole-set loads use EF parameter collections, as open AR does. The size bound will be the 10,000-member manifest limit (001a14).
- **Tests:** red CS0246, then 5/5. The review added the negative-open, credit-total and unlabelled cases, for 8/8. Architecture 2666/2666. FiOpenAr and FiStatement regression: 15/16, and the only failure is the known FI_STMT_024 (receipt fixture trigger).

## WU-BI-001a14 AR detail manifest store and paging (2026-12-11, ADR-271)

- **Review finding:** a continuation deserialised the saved `report_json` twice (once for the ADR-094 re-read and once to echo `IncludeZeroOpen`); with up to 10,000 rows that doubles the JSON cost of every page. **Change:** the re-read callback keeps its result and the echo reuses it. **Effect:** one deserialisation per page; tests unchanged (14/14).
- **Review finding:** the manifest lookup must not use the token's manifest ID across companies. **Change:** the load filters by ID and the caller's company, so a foreign ID reads as gone, and the actor digest (company-bound) already rejects foreign tokens with 400. Covered by `FI_RPT_009`.
- **Left as is:** the ADR-098 callbacks are synchronous, so save／load use synchronous EF on one row per request (ADR-271 §6). Making the coordinator async would change 113 tested rule cases; revisit only if profiling shows thread-pool pressure.
- **Tests:** red CS0246, then 10/14 (four test-side counts were not filtered by company while tests share the table), fixed to 14/14. Architecture 2666/2666 (Finance module DbModel list and scoped service registration updated).

## 2026-12-14T19:17:13+08:00 WU-BI-001a15 AP detail checkpoint (ADR-272)

- **Issue found:** the initial real-SQL fixture inserted an already partly applied payment. `tr_ap_payment_source_origin` rejected it because a Posted payment must begin fully unapplied. **Change:** insert the full unapplied amount, then lower it in the same step as the Posted write-off allocation and payable open amount. **Effect:** the targeted AP as-of test moved from trigger failure to PASS; product trigger remains unchanged.
- **Review finding:** reusing the supplier statement SQL verifier avoids a second GL/source/settlement implementation and verifies all suppliers before applying the AP report's supplier filter. `ReadAllVerifiedAsync` shares the existing verifier. A known GL key gap now includes its source ID in the error; AP maps the statement error to `FI.AP_DETAIL.SOURCE_INCOMPLETE`. A saved FI base-currency mismatch is checked explicitly before reading so it cannot disappear as an empty report.
- **Review finding:** AR and AP manifest services are nearly identical except direction, partner field and permission. Keeping the AP service separate makes its binding visible during this checkpoint. Extract a shared coordinator only after the remaining credit source and AP regressions are tested.
- **Remaining:** BR-FI-022 forbids invoiced stock returns and FI has no Posted purchase credit-note source. AP credit is therefore zero. The credit posting and allocation, plus inactive supplier/history and full table audit assertions, remain before 001a15 can close.
- **Verification:** `FiArDetailSourceTests` real SQL 20/20; `FiSupplierStatementTests` real SQL 6/6; Architecture 2666/2666; solution Debug build 0 warnings/errors. Backend full 4921/4929; all eight failures are the existing SD currency GROUP BY seven and `FI_STMT_024` receipt-fixture trigger. No new AP regression failure; `main` merge remains gated.
# WU-FI-003e1 purchase credit allocation preflight (2026-12-14T19:41:42+08:00)

- **Review:** FI owns the eventual credit and Posted payable, so the pure preflight uses only FI snapshots. It does not cross into PUR tables or infer a credit from a stock return. The caller must lock and reread balances in the later posting transaction; this function cannot prevent a race by itself.
- **Finding:** A line-level failure could otherwise leave a valid subset that a caller might post. `Check` returns an empty allocation plan whenever any header, line or target is invalid, with exact field paths for user feedback. Targets are sorted only after all checks pass.
- **Additional tests:** Added 1000/1001-line and four-decimal limits, impossible saved balance and DECIMAL(19,4) upper bound. Final focused tests 9/9, Architecture 2675/2675 and Debug solution build zero warnings/errors. Real SQL belongs to WU-FI-003e2/e3; existing backend full-suite eight failures still block merging the feature branch.
2026-12-15T00:16:12+08:00 WU-FI-003e2 Draft API review checkpoint: company and soft-delete EF filters guard GET/PUT/DELETE after explicit company permission checks; line replacement is one database transaction and revalidates saved payable evidence. Added cross-company, Pending-state, audit, whole-document rejection and unchanged GL/AP assertions. The first overlapping SQL test runs hit transient SQL login 18456 across unrelated tests; isolated sqlcmd SELECT 1 and number-rule tests passed, followed by targeted credit rejection 1/1. Serial class rerun remains the gate. Fault-injection rollback and complete status/permission matrix are still required before closing this unit.

## 2026-12-15T00:47:33+08:00 WU-FI-003e2 concurrency and target validation checkpoint

- Added two real HTTP/SQL scenarios: concurrent clients creating the same Draft input receive distinct reserved numbers, and a stale delete returns 409 without deleting the newer version; inactive suppliers and a non-base-currency payable each reject the entire request with 422. The first targeted tests passed 1/1 each; the Draft regression passed 11/11 and the Debug solution build had zero warnings/errors.
- Test fixture diagnosis: direct UPDATE of a posted payable currency failed with `Posted FI payable origin is immutable.` This is the intended SQL guard. The fixture now creates the currency-mismatched source and payable at insertion, preserving immutability. No production code or existing assertion was weakened.
- Review: Draft target validation reads the configured company base currency and approved supplier before allocation checks; version checking occurs under an update lock. Remaining acceptance is 1000 distinct valid payable lines and a response-timeout/read-before-retry scenario. Full backend regression still has the previously recorded SD GROUP BY and FI_STMT_024 failures, so this branch cannot merge to main.

## 2026-12-15T00:37:58+08:00 WU-FI-003e2 Draft acceptance checkpoint

- **Review:** `PurchaseCreditDraftService.CreateAsync` keeps number generation, header and lines in one transaction. A temporary SQL trigger on line insertion proved rollback after the header had been saved: no document, line, number advancement, audit, GL or AP effect; retry obtained sequence 0001. The 500 response carried a traceId without SQL exception text. No product code change was needed.
- **Supplemental tests:** HTTP cases cover negative amount, 1001 lines, duplicate payable, deleted number reservation, mixed valid/invalid replacement preserving the saved Draft, and Rejected edit followed by delete. The real SQL class passed 14/14; Debug solution build had zero warnings/errors.
- **Remaining:** concurrency, inactive supplier, foreign-currency target, 1000 distinct valid HTTP lines, stale delete and timeout simulation. Existing full-suite SD GROUP BY seven and `FI_STMT_024` failure continue to block merge to `main`.

## 2026-12-15T05:17:47+08:00 WU-FI-003e3a committed evidence schema review

- **Review:** The new source and allocation entities register with FI only. Composite company keys link the source to its Draft and GL journal and link allocations to FI Posted payables. Unique keys reserve one source per document and journal and one allocation per payable/source. The migration creates empty tables and reversible immutability triggers; no posting route or AP report reader sees Draft rows.
- **Finding and supplemental test:** The inherited schema test checked catalog names but did not execute a rejection. Added a real SQL test for zero amount and missing company-scoped document/journal references; both return constraint error 547. Decimal columns alone may round excess input precision, so the posting service must reject it before insertion in WU-FI-003e3b. The same unit must exercise valid committed rows, duplicate keys and immutable-trigger refusal; catalog presence is not evidence those writes were tested.
- **Verification:** Debug solution build had zero warnings/errors, the targeted real-SQL class passed 3/3 and EF reports no pending model changes. The full backend suite passed 4947/4955. The same seven SD currency GROUP BY cases and deferred FI_STMT_024 failed as the prior baseline; none points to the new credit tables. Diagnosis stays with the sprint's later full-suite repair unit, and the branch cannot merge to main.

## 2026-12-15T18:15:36+08:00 WU-FI-003e3b integration host diagnosis checkpoint

- **Reproduction:** `dotnet test --project tests/backend.integration/MyERP.IntegrationTests/MyERP.IntegrationTests.csproj --no-build --filter-method '*FI_AP_CREDIT_018_InactiveSupplierAndForeignCurrencyPayableRejectWholeDraft*' --max-threads 2` completed test database deletion, migration and fixture setup, then stopped making progress after the fixture disabled the supplier and before the POST returned. The same run had 13.3 GiB free physical memory. `sys.dm_exec_requests` showed no active request in `myerp_test`; the test process CPU stopped increasing. The previously passing `FI_AP_CREDIT_029` also failed to finish in an isolated run after fixture setup. Both runs were interrupted; neither is a test PASS or a product failure verdict.
- **Candidate causes, in order:** (1) request dispatch or authorization waits before opening a SQL request; (2) a managed lock or exhausted thread pool in the in-memory host; (3) a connection-pool wait before SQL registers an active request; (4) an intermittent fixture lifecycle interaction. These remain hypotheses, not conclusions. Next run should use a bounded HTTP cancellation token and focused instrumentation at controller entry, authorization completion and `ValidateTargetsAsync` entry, then capture managed thread stacks if no boundary fires. Inspect SQL sessions and thread-pool counters at the exact stall.
- **Cleanup and verification:** Removed the previous round's file-writing diagnostics from `TestDatabase` and the credit test class. The committed USD document currency/TWD base-currency check and FI-AP-CREDIT-036 assertion remain in source awaiting a valid green run. Debug solution build passed with zero warnings and errors. No new test result was claimed; do not merge this branch until 018, 029–031, the Draft class and the backend suite can execute and pass.

WU-BI-001a16 first-phase review note: `FiOtherIncomeExpenseSource` currently materializes all company GL keys, Posted journals, journal lines and other documents to verify the bounded date-range sources. This is correct for a small company but can consume excessive memory as accounting history grows. In the second-phase optimization pass, query only relevant source keys/journal IDs and batch large ID sets below SQL Server parameter limits; preserve the full-company evidence check and Snapshot isolation. No performance claim is made from this build-only round.

WU-BI-001a17 first-phase review note: `FiArDetailReportService`, `FiApDetailReportService` and `FiOtherIncomeExpenseReportService` repeat actor check, key derivation, manifest load and problem mapping (about 120 lines each). In the second phase, extract a shared internal FI report manifest coordinator once real SQL acceptance (BI-FIN-021～031) is green. The Other service also re-renders the verified export from decoded rows (ADR-274). A future manifest rule that accepts composite (kind, ID) members would remove that extra pass, but it needs a test update approved under the test rules.

WU-BI-001b first-phase findings (2026-12-18T18:40:02+08:00, ADR-275):
1. `FI.OTHER_REPORT.VIEW` broke the permission catalog at start-up (prefix not owned by FI). It is renamed to `GL.OTHER_REPORT.VIEW` and the architecture permission lists are extended.
2. Real AP detail on `myerp` returns 500 `InvalidScale`: posted payables store 8.4000 TWD while TWD has 0 decimal places. Decide one scale policy (round on posting, or report at the stored 4 places) under WU-FI-AP-SCALE.
3. Real other income／expense returns 422 `MissingCategorySnapshot` for documents posted before the 001a16 migration. Backfill the snapshots under WU-FI-OTHER-SNAPSHOT-BACKFILL.
4. `SOURCE_INVALID` now logs the rule field errors, so the next diagnosis does not need a debugger. The 500 body is unchanged.

WU-FI-STMT024-FIXTURE (first-phase order 6, 2026-12-18, diagnosing-bugs):
1. Problem: `FI_STMT_024` failed while setting up test data (`FiStatementStoreTests.cs:88`) with SQL error 51029 "A posted FI collection receipt starts fully unapplied." It never reached the 2,205-line assertions, so the backend full suite was 4958/4959.
2. Cause: the fixture inserted the receipt with `UnappliedAmount = 0`. The BR-FI-033/034 trigger `tr_ar_collection_receipt_origin` requires a newly posted receipt to have unapplied = amount, and only allows unapplied to go down later. The product rule is correct; the test data was wrong.
3. Change: the fixture inserts the receipt fully unapplied (2,205.0000), adds the settlement and the 2,205 allocations, and then reduces unapplied to 0 in the same save. This matches the real posting order. No assertion was changed or removed.
4. Effect: FI_STMT_024 targeted run 1/1 passes. Backend full suite is 4959/4959. The deferred FI-STMT-024 entry is cleared.

WU-FI-004c2a (P3 from WU-FI-004c2 UX review, 2026-12-19T02:02:24+08:00):
1. Problem: on `/gl/periods` the row buttons ("Change dates", "Close", "Reopen", "Delete") repeat on every row, so a screen reader hears the same label without knowing which period; a stale-version refusal said "Reload and try again" although the page had already re-read the list.
2. Change: each row button has an aria-label with the period dates (`fi.glPeriod.editAria/closeAria/reopenAria/deleteAria`, three languages). A 409 `COMMON.CONCURRENCY.CONFLICT` now shows the shared `errors.COMMON.CONCURRENCY.CONFLICT_RELOADED` text; the check was split out of `isStaleRowError` as `isConcurrencyConflict` (shared/list-page/stale-row.ts) without changing `isStaleRowError`.
3. Effect: build succeeds; GL period unit 20/20 and E2E 9/9 with the stale assertions tightened to the reloaded wording; `6.21-stale-*` light/dark retaken and reviewed.

WU-FI-010a3b1d first-phase review note (2026-12-19T14:59:07+08:00): (1) the opening page needs MD fund-account and chart VIEW rights for its option lists; a user holding only CM.CASH_OPENING.* sees the option error. Phase 2 may add an FI-owned option endpoint scoped to cash-opening rights. (2) Amounts are grouped with en-US separators like the other FI editors; locale-aware number formatting is a shared phase-2 item. (3) FI-CASH-038～055 (page states, 409 reload, zero opening, offset 422 field mapping) still need executable tests. No change made in this round.

WU-FI-SETTLE-BANNER-T (2026-12-25T15:27:02+08:00):

1. Problem: after the list showed an awaited collection settlement as Posted, the page stopped tracking it before the details read returned. A failed read or a second search then lost the posted notice for good, and a late answer could show it while another action was running.
2. Change: the settlement stays awaited until its details return; a company switch or another action stops the tracking, and a late answer is ignored (`collection-settlement-page.ts`, `settleAwaiting`).
3. Effect: FI-SETBNR-010 to 012 failed before the change and pass after it. Interface guideline review of the change: no markup changed and the notice is already in a polite live region; no new finding.

WU-FI-SETTLE-PICKER-LABEL-T (2026-12-25T15:41:45+08:00):

1. No defect in the invoice labels was found and no product behavior changed. The purchasing project now lets the integration test project see its internal types, as the finance, sales and system projects already do.
2. Findings from the screenshot and code review, not changed here: the open-receivable picker shows a search box whose text is never sent, so searching has no effect (WU-FI-SETTLE-PICKER-SEARCH, P2); the receivable picker shows the raw source type, the payable picker searches by internal invoice ID although it shows the supplier invoice number, and the posted payable reductions still show the payable ID (WU-FI-SETTLE-LABEL-REST-P3).

WU-FI-006a deferred verification (2026-12-25):

1. No product defect was found in the payment source, settlement and allocation tables, and no product code changed.
2. Problem: the first full run had one failure outside the new tests, P0_CLOCK_005 (`FI invoice posting failed (Fault, 503)`). Three repeat runs of the posting tests did not reproduce it. The SQL Server deadlock graph of 18:40:35 shows the cause: purchase invoice posting is serializable and holds `md_currency` before it reads `gl_period`, while the fixture of `PurchasePaymentSettlementDraftHttpTests` inserted the period and then the currency in one transaction.
3. Change: the fixture saves the currency first, in its own transaction. No assertion changed. Product code does not write both tables in one transaction, and posting reports this case as 503 so the caller can retry.
4. Not changed: the triggers of the payment, purchase and collection source tables do not protect `created_at` and `created_by`, unlike the other payment source (WU-FI-SOURCE-AUDIT-COLS-P3).

WU-FI-006a1 deferred verification (2026-12-25):

1. No product defect was found in the payment Draft table, and no product code changed. Each refusal test also checks the constraint name, so a row stopped by a different rule does not count as a pass.
2. Migration Down/Up on a temporary database with data kept every posted row and rebuilt an identical table. The temporary database was dropped.

WU-FI-009a2 deferred verification, FI-STMT-006 capture metadata (2026-12-25):

1. Problem: `FiStatementManifestCodec.Create` accepted any 64-character text as the scope digest, and a capture time in the last ten minutes of the supported range raised `ArgumentOutOfRangeException` instead of the named refusal.
2. Cause: the guard checked only the digest length, and nothing checked the expiry before it was added.
3. Change: the guard requires 64 lowercase hex digits and an expiry that fits in both local and UTC time. The ten-minute lifetime is now one named value.
4. Effect: ten new cases failed before the change and pass after it. Both statement owners already create lowercase SHA-256 digests, so normal captures are unchanged.

WU-FI-009a2 deferred verification, FI-STMT-006 capture inputs (2026-12-25):

1. Problem: `FiStatementManifestCodec.Create` raised `NullReferenceException` or `ArgumentNullException` when the scope digest, the movement set or one movement row was missing.
2. Cause: the guard read these inputs before it checked that they were present.
3. Change: the same guard now refuses all three with the capture metadata message.
4. Effect: four new cases failed before the change and pass after it. An empty movement set still saves a zero statement.

WU-FI-009a2 deferred verification, FI-STMT-009 saved-read classification (2026-12-25):

1. Problem: reading a saved statement with a null movement row, or comparing a null scope digest, raised `NullReferenceException`. Two identical malformed digests were accepted as the same scope.
2. Cause: the row check read each row before checking it was present, and the store compared only digest length and bytes.
3. Change: `FiStatementManifestCodec.Read` treats a null row as incomplete. The scope comparison moved to `FiStatementManifestCodec.MatchesScope`, which requires two valid lowercase SHA-256 digests.
4. Effect: fourteen unit cases and one real SQL case failed before the change and pass after it. Normal saved reads are unchanged.

WU-FI-009a2 deferred verification, FI-STMT-009 missing capture (2026-12-25):

1. Problem: the owner refusal of an absent manifest ID had no test, because the owner created its store directly and could not run without SQL Server.
2. Change: `IFiStatementManifestReader` holds the single saved-capture query. `FiStatementManifestStore` uses it, and an internal `FiCustomerStatementOwner` constructor accepts a replacement. The public constructor and registration are unchanged.
3. Effect: eight unit cases and one real SQL case pass. The behaviour was already correct; no product defect was found. `FiSupplierStatementOwner` was not changed.

WU-FI-009a2 deferred verification, FI-STMT-012/017 saved-page GET permission matrix (2026-12-25):

1. Problem: the refusal order of a saved-page read was tested for a revoked grant only. Company, actor and scope refusals had no offline test.
2. Change: tests only. Twenty-one unit cases use the existing capture lookup replacement and record every customer and capture lookup.
3. Effect: all cases pass. The behaviour was already correct; no product defect was found. `FiSupplierStatementOwner` shares the same authorization check but has no replaceable capture lookup, so its saved-page read was not covered by this matrix.

WU-FI-009a2 deferred verification, FI-STMT-019 extreme page (2026-12-25):

1. Problem: reading a saved statement at a very large page number had no test, so an offset overflow could have returned the first page without notice.
2. Change: tests only. Eleven unit cases read a two-line saved capture through the owner and the published contract.
3. Effect: all cases pass. The 64-bit offset calculation was already correct; no product defect was found. `FiSupplierStatementOwner` uses the same paging function but was not tested separately.

WU-FI-009a2 deferred verification, FI-STMT-019 fifteen-table comparison (2026-12-25):

1. Problem: only the capture count was checked around saved statement reads. A write to another FI, GL, workflow or audit table would not have been noticed.
2. Change: tests only. One real HTTP test compares row counts and full-column digests of fifteen tables after a full read, a paged read and seven kinds of rejected read.
3. Effect: the test passes. The read path was already free of writes; no product defect was found. `FiSupplierStatementOwner`, print and export were not compared.

WU-FI-009a2 deferred verification, FI-STMT-006 HTTP dates (2026-12-25):

1. Problem: missing and malformed statement dates were only checked below the HTTP layer.
2. Change: tests only. Eight real HTTP cases cover both dates on the POST body and the GET query.
3. Effect: all cases pass; no product defect was found.
4. Observation, not changed: a 400 raised by request binding has no `errorCode`, and a JSON body error is keyed by its JSON path (`$.from`). This applies to every API. The first test draft expected an `errorCode` here and failed; the API conventions require one only for 422, so the test was corrected. Whether to align the format is left for phase 2.

WU-FI-009a2 deferred verification, FI-STMT-008 Posted source (2026-12-25T23:33:51+08:00):

1. Problem: the real HTTP case was written on 2026-12-04 but never finished because of low memory.
2. Change: none to tests or product code. The case was checked against the deferred list, run, and proven able to fail with four temporary faults.
3. Effect: the case passes and no product defect was found. This was the last deferred verification.

QA follow-up, readable sources on 5.17 / 5.26 / 5.28 and the 5.8 unsaved-changes report (2026-12-29):

1. 5.8 report (a pristine Add other payment form asks about unsaved changes on leave): not reproduced. Loops tried: a unit test with loaded active category and fund options (FI-OP-UI-038, `dirty()` false and `beforeunload` not prevented, a real edit is dirty), and headless Chromium against the production build with mocked API and with the real API and demo data (create from the list, create after opening a row, after reload, after focusing every field, Edit of a Draft, sidebar navigation, page navigation): `beforeunload` was never prevented and no leave dialog appeared. By code, the draft changes only through `emptyDraft`/`copy` or input/change events, and an untouched control writes back the same value. No fix was made; FI-OP-UI-038 stays as the regression guard. A browser/version, extension or recording of the steps is needed to continue.
2. 5.17: rows showed `module / type #id vN`. The journal read now returns display-only `sourceDocumentNo` resolved per owning module through the document number ports (FI documents from FI tables; SD/PUR through their ports); the screen shows the translated type plus the number, the type only when there is none ("Manual journal" for seeded demo journals), and "Other source" for an unknown type. The detail dialog shows type and document number instead of module/type/ID/version.
3. 5.26 / 5.28: tables showed FI IDs, SD/PUR IDs, partner IDs and payable IDs. Reads now add document numbers and Master Data partner code/name; the screens link the document number, show code · name ("—" when unavailable), and payable state instead of the payable ID. The GL journal keeps its journal number (#id), as on 5.17, because journals have no separate number.

Intermittent integration failure, FI-COLL-WO-001 "Currency code already exists in this company" (2026-12-29):

1. Problem: in the full suite (`--max-threads 2`) `WriteOffPostsClearingDebitArCreditAndReducesBalancesOnlyWhenTheCallerCommits` sometimes failed in `SeedAsync` with 409 on creating TWD; alone it passed. Line 217 in the stack is the end of the async method, not a retry.
2. Cause: `FinancePostingServiceTests.NewCompany()` drew a random company ID from 800,000 values, and the class calls it about 250 times per run. Two tests receiving the same company is a birthday collision of roughly 4% per full run; the second test then seeds TWD into a company that already has it. Tests that use `companyId + 1` as "another company" could collide the same way.
3. Change: `NewCompany()` now hands out IDs from a process-wide counter starting at 200,000,000 with step 2 (no other test uses that range; the database is rebuilt for each run), so IDs never repeat and `companyId + 1` is never another test's company. No assertion changed.
4. Effect: all 231 `FinancePostingServiceTests` pass with `--max-threads 2`; a collision is no longer possible by construction.

Fund account opening, two defects found while checking the documents against the code (2026-12-30, ADR-308):

1. Problem: `/cm/cash-openings` never offered Edit, Submit or Withdraw. Cause: the API sent `status` as a number, and the page compares names. Change: `FiCashOpeningStatus` is serialized by name, as in the other FI documents.
2. Problem: approving a Pending opening in the approval inbox always returned 500 `FI.GL_POSTING.WRITE_FAILED` and rolled back. Cause: the approval step and round were still unsaved in the shared database context, and the GL writer refuses to start with pending changes. Change: the approval handler saves them first, inside the same transaction, as the other FI documents do. An opening without approval steps posts at submission and does not use this handler, so it was never affected.
3. Effect: `CashOpeningHttpTests` (6 real HTTP and SQL cases) failed on both before the change and passes now. The page itself still has no automated E2E test.
