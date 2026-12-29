# BI test plan

2026-12-03T11:42:01+08:00 offline handoff: BI-SD-PERF-023 was added for case-sensitive currency grouping. Sales and IntegrationTests projects compile; SQL execution, the existing view/token regression set, 100,000-row HTTP measurement, backend full suite and DocGen consistency remain deferred under the Runner's 0.987 GiB memory precheck. Prior PASS entries below refer to the previous source state.

### WU-BI-002a4p2c — SD saved-row SQL views (2026-12-03T07:22:45+08:00)

Traceability: REQ_F4116.2.2–2.4 → SD `sal_report_manifest` / `sal_report_movement_row` → three SD owner API views → BI-SD-PERF-019/021 and BI-SD-FREEZE-014. This is a read-only report; there is no batch mutation or file input in this unit.

| ID | Category | Scenario and assertion | Level | Requirement | Result |
|---|---|---|---|---|---|
| BI-SD-PERF-021 | Normal | Saved 5-row set gives detail page 2, complete source counts, one product group and one client group from the same saved rows. | I | REQ_F4116.2.2–4 | PASS |
| BI-SD-PERF-019 | Boundary | Saved 100,000 rows retain bounded read memory, 200-row last page, exact full-set count and money totals; measure writer and three-view read time. Empty set, page 1/200 and over-tail remain covered by BI-SD-PERF-010/021 and existing report tests. | I | PASS: writer 1m48.71s, three views 7.35s, retained +388,128 bytes |
| BI-SD-PERF-022 | Normal / boundary / permission | An actor with SD VIEW reads 100,000 saved rows through all three SD owner HTTP views with one source token. Each response reconciles counts, TWD net and item count, returns only the requested page, and records elapsed time and retained managed memory. BI facade routes for these views are a separate WU-BI-002c delivery. | I | REQ_F4116.2.2–4 | PASS: 7.41s three HTTP views, retained +992,768 bytes |
| BI-SD-PERF-023 | Boundary / conflict | Saved currencies that differ only by case stay separate in totals and both summary groupings, matching legacy ordinal JSON grouping despite the database's default case-insensitive collation. | I | REQ_F4116.2.2–4 | PENDING |
| BI-SD-FREEZE-014 | Conflict / fixed set | Detail, product and client share one sourceSetToken; each nextToken remains view-bound; later backdated sources do not enter the saved set. | I | REQ_F4116.2.2–4 | PASS (existing; rerun pending) |
| BI-SD-PERF-016/020 | Partial / error | Row/header/ordinal/column corruption is rejected, and a capture failure after one batch rolls back rows and manifest without a token. No partial report is returned. | I | REQ_F4116.2.2–4 | PASS (existing) |
| BI-SD-PERF-021 / BI-SD-FREEZE-014 | Permission | Cross-company binding returns no rows; HTTP rechecks SAL and BI VIEW, actor, role and SYS scope before each saved page. | I | REQ_F4116.2.2–4 | PASS (existing; rerun pending) |
| BI-SD-MOVE-001/002 | State / relation | Only Approved order and Posted delivery, return, invoice rows contribute; historical saved item/customer labels and currencies survive later reference edits. | I | REQ_F4116.2.2–4 | PASS (existing; rerun pending) |
| BI-SD-FREEZE-008 | Request errors | Invalid filter/token 400, expired/corrupt manifest 409, revoked permission 403, write fault 500; timeout has no success token. 422 is not applicable to this read-only API: invalid filters use 400. | I | REQ_F4116.2.2–4 | PASS (existing; rerun pending) |
| BI-SD-PERF-FILE | File / UI | Not applicable: this owner read has no upload, export or new page; BI report presentation belongs to WU-BI-002c. | — | REQ_F4116.2.2–4 | N/A |

### WU-BI-002a4p2b bounded capture (REQ_F4116.2.2–4)

| Test Case ID | Class | Scenario and assertion | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-PERF-010 | Normal | Bounded writer saves 200 ordered rows; row-store reader returns identical rows and keeps the legacy reader compatible. HTTP first page persists all four sorted source kinds. | I | PASS: 0/200 rows, four-source HTTP, legacy JSON manifest read (017) | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-011 | Boundary | Zero rows and leap-day date persist; 100,000 streamed rows stay within measured memory/time limits. | I | PASS isolated: 100,000 writer rows, 1m 51s, process managed peak 60.3 MiB. Regression checks persisted row counts at 200/10,000/50,000/99,800 boundaries before the next source row and caps writer time at 5m; process-wide heap is diagnostic, not a full-suite limit. End-to-end 100,000-row response remains p2c. | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-012 | Duplicate/conflict | Duplicate source key rejects a later batch and rolls back all rows and manifest; tampered row JSON rejects the saved set. | I | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-013 | Partial result | A write failure never exposes a partial manifest or token. | I | PASS: 018 throws after first 200-row flush and rolls back; 020 injects SQL row insert failure through HTTP, returns 500 with no token or saved rows. | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-014 | Permission | Changed company or actor/scope digest cannot load a saved set; narrowed scope and changed permission fail at authorized HTTP layer. | I | PASS: store binding and HTTP 014 reject other actor, foreign company, changed scope and role; permission removal returns 403. | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-015 | State/relation | Only approved orders and posted delivery, return and invoice rows join the same snapshot; backdated posting does not change saved rows. | I | PASS: four-source HTTP 002 and frozen source HTTP 014 retain old saved rows after a later posting; new first page sees the later row. | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-016 | Error/file/UI | Damaged header, ordinal, row count, row SHA and column mismatch reject; invalid token 400, expired/corrupt token 409. File/UI scenarios do not apply to this storage-only slice. | I | PASS: all five tamper variants and HTTP token/manifest outcomes. No file or UI in this slice. | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

The source queries sort before projecting into detail DTOs because EF cannot translate sorting a projected record's properties. The four streams are merged in managed code while the writer flushes at most 200 rows at a time. The response still loads the saved set into memory; p2c must replace that with SQL-side totals and pages before claiming end-to-end bounded memory. No file, edit, soft-delete or batch partial-success path exists for this read-only report. Traceability: REQ_F4116.2.2–4 → BR-BI-014, 017–019 → BI-SD-PERF-010–020, BI_SD_MOVE_002 and BI_SD_FREEZE_014.

## WU-BI-002c5 sales movement BI facade (REQ_F4116.2.2–4, ADR-266)

| Test Case ID | Category | Scenario | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-FACADE-002a | Normal | Detail, by-product and by-client pass the whole `SalesMovementQuery` to SD once and return the owner object unchanged; no other owner call. | U | PASS `BiSalesMovementReportFacadeTests` | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FACADE-002b | Permission | Anonymous 401; BI-only 403; SAL-only 403; foreign company 403 on all three routes. Every action carries both `RequirePermission` attributes. | U,I | PASS unit 4 theory rows; PASS `BI_SD_FACADE_002` real SQL/HTTP | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FACADE-002c | Boundary/conflict | Leap day, page size 1, two pages via `continuationToken` without duplicate; changed filter with old cursor 400; `sort` 400 on all routes. | I | PASS `BI_SD_FACADE_002` | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FACADE-002d | Error | Owner exception propagates without fallback rows; summaries return the same status as the SD routes (parity), currently affected by the order-6 GROUP BY defect. | U,I | PASS; summary content verified by `BI_SD_MOVE_001` after order 6 | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FACADE-002e | File/UI | No upload or UI here; export 002c6, page 002c7. | - | N/A | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

Traceability: REQ_F4116.2.2–4 → BR-BI-014, 017–019 → BI-SD-FACADE-002a–e.

## WU-BI-002c3 sales tracking BI facade (REQ_F4116.2.1)

| Test Case ID | Category | Scenario | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-BI-001 | Normal | BI returns SD's saved Approved tracking rows and full-set totals; continuation excludes a later backdated commit while a fresh read includes it. | I | BI_SD_FACADE_001 written; SQL run SKIP due memory | REQ_F4116.2.1 |
| BI-SD-BI-002 | Boundary | Inclusive leap day and page size 1, empty set, 366-day limit, max page size and invalid dates/sort/filter retain SD owner validation. | I | BI facade leap day/page/sort/filter pending; remaining owner tests already present | REQ_F4116.2.1 |
| BI-SD-BI-003 | Duplicate/conflict | Cursor rejects changed filter, actor, role or scope; tamper returns 400, expired/corrupt manifest 409. No duplicate row on continuation. | I | BI facade changed filter/scope pending; owner continuation tests present | REQ_F4116.2.1 |
| BI-SD-BI-004 | Permission | Anonymous 401; either BI or SAL permission missing 403; foreign company denied; SYS Self/Branch/Department scope is rechecked. | I | BI_SD_FACADE_001 written; SQL run SKIP due memory; owner scope tests present | REQ_F4116.2.1 |
| BI-SD-BI-005 | State/reference | Draft/Pending/Rejected/deleted orders excluded; Cancelled open is zero; saved customer/item names remain stable. | I | SD owner tests present; BI delegates unchanged | REQ_F4116.2.1 |
| BI-SD-BI-006 | Partial/error | Read-only route has no batch or partial success; invalid query/token 400 and expired manifest 409 propagate as ProblemDetails. UI 500/timeout handling belongs to BI page work. | I,E | Owner tests present; BI page pending | REQ_F4116.2.1 |
| BI-SD-BI-007 | File/UI | No upload, download or UI in this work unit; report export and translated presentation belong to later BI work. | - | N/A | REQ_F4116.2.1 |

Traceability: REQ_F4116.2.1 → BR-BI-012,014,017–019 → BI-SD-BI-001–007. The owner controls all row and snapshot semantics; BI adds its independent VIEW gate.

## WU-BI-002c2 purchase movement BI facade (REQ_F4116.1.2–4)

| Test Case ID | Category | Scenario | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-PUR-BI-002 | Normal | All three BI routes return the PUR saved detail/group rows, full-set totals and distinct view continuations; one detail sourceSetToken can feed both summaries after a backdated commit. | I | BI_PUR_FACADE_002 passed 1/1; full regression deferred for low memory | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-BI-003 | Boundary | Empty set, inclusive leap-day and 366-day span, page 1 and 200 are inherited from the owner contract; invalid date, sort, filter, page size and combined tokens return 400. | I | Owner PurchaseMovementReportHttpTests; BI delegation checked in 002 | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-BI-004 | Conflict | Changed filter, cross-view nextToken, altered token, other actor or changed scope return 400; expired/corrupt saved set returns 409. | I | Owner PurchaseMovementReportHttpTests; BI routing checked in 002 | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-BI-005 | Permission | Anonymous 401; either BI or PUR permission absent, foreign company or current SYS scope denied; each continuation is rechecked. | I | BI_PUR_FACADE_002 passed 1/1 | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-BI-006 | State/reference | Only Approved order and Posted receipt/return lines count; inactive saved MD identities remain visible. | I | Owner PurchaseMovementReportHttpTests | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-BI-007 | Partial/relationship/file | Not applicable: read-only endpoint performs no batch, edit, upload or download. | I | Design | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-BI-008 | Error | Owner validation 400 and manifest 409 propagate as ProblemDetails; unexpected 500 includes traceId. UI timeout and message checks belong to later BI page work. | I/E | Owner existing tests; page pending WU-BI-002c | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |


## WU-BI-002c1 purchase tracking BI facade (REQ_F4116.1.1)

| ID | Class | Scenario and assertion | Level | Status |
|---|---|---|---|---|
| BI-PUR-BI-001 | Normal | BI route returns the same saved PUR row IDs, quantities, full-set totals and continuation as the owner; a backdated commit changes only a new first page. | I | PASS BI_PUR_FACADE_001 |
| BI-PUR-BI-002 | Boundary/conflict | Empty and leap-day range, page size 1/200 and invalid date, page, sort, changed filter or token retain PUR's 400/409 semantics. No duplicate rows across pages. | I | BI facade: leap day, page size 1, invalid range/sort/filter and expired set tested; empty/max size and malformed token covered by owner tests; additional high-volume belongs to 002a4p |
| BI-PUR-BI-003 | Permission | Anonymous 401; either BI or PUR VIEW missing 403; foreign company denied; Self/Branch/Department scope and actor change cannot reuse a cursor. | I | BI facade: anonymous, both missing-permission cases, foreign company, actor change tested; owner tests cover Self/Branch/Department and scope change |
| BI-PUR-BI-004 | State/relation | Draft/Pending/Rejected/deleted orders remain excluded; inactive supplier/material saved labels and Cancelled rows retain PUR semantics. | I | Owner tests already cover source; BI route must prove delegation |
| BI-PUR-BI-005 | Partial/error | Empty set is a valid zero result, never partial success. PUR invalid/expired/corrupt manifest gives 400/409; 422/500/timeout UI handling belongs to later BI page unit. | I,E | Expired 409 tested; remaining owner cases covered by owner tests; UI deferred to BI page |
| BI-PUR-BI-006 | File/read | No upload or export route in this slice. Repeated BI GET creates no business mutation; Swagger describes both permissions and cursor rules. | I | Swagger XML/response annotations added; owner read non-mutation tested; no file route applies |

Traceability: REQ_F4116.1.1 → BR-BI-012–13,017–19 → BI-PUR-BI-001–006. This slice has no frontend page; three-language, theme and screenshot acceptance belongs to the later BI page work unit.

## WU-BI-002a5d3 SD movement frozen source (REQ_F4116.2.2–4)

### WU-BI-002a4p2a SQL row-store foundation (REQ_F4116.2.2–4)

| ID | Class | Scenario and assertion | Level | Status |
|---|---|---|---|---|
| BI-SD-PERF-008 | Normal/boundary | The SD row store has the full saved-row and SQL grouping columns, a same-company parent FK, stable ordinal and unique source identity indexes. Zero rows are valid on the parent; 200 and 100,000 row capture belongs to p2b. | I | PASS 1/1; table absent red, migration green |
| BI-SD-PERF-009 | Duplicate/conflict/permission | A duplicate ordinal, foreign-company manifest reference and negative saved amount are rejected by SQL. Actor scope and revoked permission are checked by the existing manifest reader; the p2b reader must repeat them for row storage. | I | PASS 1/1 for schema; p2b authority still TODO |
| BI-SD-PERF-010 | Partial/state/relation | An incomplete or invalid four-source capture must roll back the manifest and all rows; only Approved/Posted source rows enter. | I | TODO p2b; no writer uses the new table yet |
| BI-SD-PERF-011 | Error/file/UI | Invalid query/token 400, expired or corrupt row set 409, source failure 422 and server failure 500 must not return partial totals. There is no upload; UI translation/export belongs to BI-002c. | I,E | Existing JSON-path coverage retained; row-path TODO p2b/p2c |

2026-12-03T02:49:38+08:00: schema tests 2/2 pass after an expected absent-table red; full backend 4403/4403, production migration Up, test database Down/Up and SQL DocGen 0 Error. The new table is dormant. Performance and 100,000-row evidence are explicitly p2b/p2c.

### WU-BI-002a4p1 source scan memory slice (REQ_F4116.2.2–4)

| Test Case ID | Class | Scenario and assertion | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-PERF-001 | Normal | Four source kinds retain their own dates, amounts, saved labels and stable sort; detail and both summary views reconcile. | I | PASS BI_SD_MOVE_002; existing behavior regression | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-002 | Boundary | Empty source set, leap-day inclusive range, one-page and max page size 200; 100,000 source rows measure SQL cost, managed peak memory and full-set reconciliation. | I | Leap day PASS BI_SD_MOVE_002; 100,000-row pressure and max page belong to 002a4p2 | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-003 | Duplicate/conflict | Backdated commit does not alter saved continuation; duplicate source identities and damaged manifest reject the whole result. | I | PASS BI_SD_FREEZE_014; 100,000-row continuation belongs to 002a4p2 | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-004 | Partial result | No batch writes or partial success exist; failed source query must return no partial page or totals. | I | Existing SQL transaction and API error path; pressure failure injection belongs to 002a4p2 | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-005 | Permission | Anonymous, foreign company and narrower Branch/Department/Self authority cannot see or reuse another saved set. | I | Existing owner tests; pressure-specific cases belong to 002a4p2 | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-006 | State/relation | Only Approved order and Posted delivery/return/invoice enter; historical labels remain from saved documents. | I | PASS BI_SD_MOVE_002 and BI_SD_FREEZE_014 | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-PERF-007 | Error/file/UI | Invalid query/token returns 400, expired/corrupt manifest returns 409; 422/500/timeout display is BI UI scope. No file upload exists. | I,E | PASS existing owner tests for 400/409; UI and file export are separate work units | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

This allocation-only slice does not change the API contract or add a new requirement ID. It preserves the existing complete-set manifest. 002a4p2 must prove lower peak memory at 100,000 rows and move count, currency totals and both group computations into SQL without changing saved-set semantics.

2026-12-03T02:27:14+08:00 completion: Debug build 0 warnings/errors; BI-SD-PERF-001/003 directed real SQL 2/2; full backend retry 4401/4401. The first full run exposed an unrelated flaky INV corrupt-manifest test selector; the selector now uses the created record ID, and its original corruption assertion passes 1/1. SQL aggregation and 100,000-row pressure remain scoped to 002a4p2.

| Test Case ID | Class | Scenario and assertion | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-FREEZE-014 | Normal/conflict | Detail pages and product/client groups share exactly the saved four-kind source; a backdated new commit appears only in a new source set. Full currency totals and source links reconcile on every page. | I | Core 1/1 red→green; extended four-source test and final extra assertions deferred after memory fell below 2.5 GiB | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FREEZE-015 | Boundary/duplicate/partial | Zero rows, one page, page size 200 and duplicate source line reject invalid sets; source rows never partially return. No batch partial success semantics apply. | U,I | Store duplicate guard implemented; zero and max-size verification belongs to BI-002a4p | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FREEZE-016 | Permission/state/relation | Recheck SAL.REPORT.VIEW, company, actor, role and effective Self/Branch/Department scope for each token; only Approved/Posted saved source rows enter; saved labels survive later changes. | I | Actor and scope assertions added but latest run deferred; existing four-source owner and tracking permission tests passed earlier | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FREEZE-017 | Error | Changed filter, page, view or tampered token returns 400; expired/missing/corrupt saved set returns 409. 422/500/timeout display belongs to BI page WU-BI-002c. | I,E | Token/filter/expiry/SHA assertions added but latest run deferred; translated UI errors belong to BI-002c | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-FREEZE-018 | File/UI | Read-only owner API has no upload or UI; export and translated messages belong to WU-BI-002c. | - | N/A | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

Traceability: REQ_F4116.2.2–4 → BR-BI-015–019 → BI-SD-FREEZE-014–018.

## WU-BI-002a5d2 SD tracking continuation (REQ_F4116.2.1)

| Test Case ID | Class | Scenario and assertion | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-FREEZE-008 | Normal/conflict | Two pages preserve stable line IDs and full-set totals after a backdated committed order; a new first page sees it. | I | PASS BI_SD_FREEZE_008 | REQ_F4116.2.1 |
| BI-SD-FREEZE-009 | Boundary/partial | Empty set, one page and max page size return no cursor; zero rows are valid and no batch partial result exists. | I | PASS existing owner query/store; max-page cursor edge remains BI-002a4p | REQ_F4116.2.1 |
| BI-SD-FREEZE-010 | Permission | Anonymous, missing SAL.REPORT.VIEW, changed role and changed Self/Branch/Department scope cannot reuse a saved cursor; other company or actor cannot read it. | I | PASS existing auth plus BI_SD_FREEZE_008 other actor and role/scope change; Branch/Department detailed continuation remains BI-002a4p | REQ_F4116.2.1 |
| BI-SD-FREEZE-011 | State/relation | Only Approved/Cancelled saved lines enter set; historical saved labels remain, later source changes do not alter old pages. | I | PASS existing BI_SD_TRACK_001/002 and saved-set continuation | REQ_F4116.2.1 |
| BI-SD-FREEZE-012 | Error | Tampered or changed-filter/page cursor returns 400; expired, missing, corrupt JSON/SHA or inconsistent totals returns 409 without a partial page. | I | PASS tamper/filter/expiry HTTP and existing store corruption checks; explicit HTTP corrupt-payload case remains BI-002a4p | REQ_F4116.2.1 |
| BI-SD-FREEZE-013 | File/UI | No file or UI in this owner API slice. Export and translated 400/409/500/timeout presentation belong to WU-BI-002c. | E | N/A for this slice | REQ_F4116.2.1 |

Traceability: REQ_F4116.2.1 → BR-BI-014,017,019 → BI-SD-FREEZE-008–013. SQL/HTTP tests assert the saved page and aggregate data; BI page and export remain separate units.

## WU-BI-002a5d1 SD owner manifest foundation

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-SD-FREEZE-001 | Normal | Complete tracking rows round-trip through SQL with stable page one/two IDs and full-set status counts. | I | REQ_F4116.2.1 | PASS store 1/1 |
| BI-SD-FREEZE-002 | Boundary | Empty JSON and leap-day range are accepted; reversed or 367-day dates reject. Invalid page/count/ID and malformed JSON are constrained by schema, with explicit mutation tests in 002a5d2. | I | REQ_F4116.2.1 | PASS schema 1/1, store 1/1; extra mutations TODO |
| BI-SD-FREEZE-003 | Duplicate/conflict | Duplicate or non-positive source line ID is rejected before saving; changed binding or expired manifest cannot be read. | U,I | REQ_F4116.2.1 | PASS duplicate/zero ID, changed binding and expiry |
| BI-SD-FREEZE-004 | Partial result | A changed saved payload or digest fails closed; no partial totals are returned. No batch result exists. | I | REQ_F4116.2.1 | PASS SQL JSON tamper and valid digest with mismatched count; digest mutation TODO 002a5d2 |
| BI-SD-FREEZE-005 | Permission/state/relation | Store checks company/actor digest and filters; endpoint must recheck SAL.REPORT.VIEW and scope, and include only Approved/Cancelled saved rows. | I | REQ_F4116.2.1 | PASS store binding; HTTP TODO 002a5d2 |
| BI-SD-FREEZE-006 | Error | Malformed/expired token 400/409, backend 422/500/timeout presentation belong to 002a5d2 and BI page 002c. | I,E | REQ_F4116.2.1 | TODO 002a5d2/002c |
| BI-SD-FREEZE-007 | File | N/A: no file route; frozen export belongs to 002c. | - | REQ_F4116.2.1 | N/A |

## WU-BI-000d financial read scenarios (design; product tests TODO)

The `myerp-test-scenarios` categories are covered below. U=unit, I=real SQL and authorized HTTP, E=Playwright. Every E test must assert translated text, severity, row count and cutoff against a fresh authorized API read of the same FI source. Implementation units write failing product tests first. No executable product test is claimed in this design unit.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| BI-FIN-001 | Normal | Cash book opening, Posted debits/credits and closing equal FI source at one cutoff. | I,E | REQ_F4116.4.1 | DONE (BI-CB-REAL-001) |
| BI-FIN-002 | Normal | AP and AR details show Posted principal, committed allocations and exact open amount. | I,E | REQ_F4116.4.2–3 | TODO |
| BI-FIN-003 | Normal | Client and supplier statement pages preserve opening, ordered signed lines and closing. | I,E | REQ_F4116.4.4–5 | TODO |
| BI-FIN-004 | Normal | Other income/expense report distinguishes Posted receipt/payment and excludes AR/AP settlement. | I,E | REQ_F4116.4.6 | TODO |
| BI-FIN-005 | Normal | Frozen Excel export rows, totals, order, cutoff and filters equal the view; no mutation. | I,E | REQ_F4116.4.7 | TODO |
| BI-FIN-006 | Boundary | Empty period retains opening = closing; empty account has zero rows and clear empty state. | U,I,E | REQ_F4116.4.1–5 | TODO |
| BI-FIN-007 | Boundary | Invalid/empty account, partner or dates; 366/367-day and leap/year boundary; maximum page size and decimal overflow. | U,I,E | REQ_F4116.4.1–6 | TODO |
| BI-FIN-008 | Duplicate/conflict | Backdated post during paging/export stays out of frozen set, appears on fresh cutoff. | I,E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-009 | Duplicate/conflict | Tampered, expired or changed-filter token fails; repeated read/export has no duplicate row. | U,I,E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-010 | Partial result | Missing FI source, mixed eligible/invalid source and inconsistent GL totals show named incomplete reason, never a guessed balance. | I,E | REQ_F4116.4.1–6 | TODO |
| BI-FIN-011 | Partial result | All excluded, zero eligible or failed export shows accurate zero/incomplete message and no partial file. | I,E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-012 | Permission | Anonymous 401, missing per-report VIEW or EXPORT 403, missing FI source authority 403. | I,E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-013 | Permission | Forged company, foreign partner/account and SYS out-of-scope record are hidden as 404. | I,E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-014 | State | Draft, Pending, Rejected, rolled-back and unapplied money do not enter Posted accounting totals. | I,E | REQ_F4116.4.1–6 | TODO |
| BI-FIN-015 | Relation | Inactive or soft-deleted partner/account stays in saved historical source, but cannot be used to broaden scope or create a new posting. | I | REQ_F4116.4.1–6 | TODO |
| BI-FIN-016 | Error | 400/409/422/500 with traceId, timeout and network failure show translated specific outcome; retry never silently changes cutoff. | I,E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-017 | File | Empty result exports header plus zero totals; formula-leading text is escaped; oversized/failed export has no partial download. | I,E | REQ_F4116.4.7 | TODO |
| BI-FIN-018 | File | Import upload cases are not applicable because this report slice has no import route. | - | REQ_F4116.4.1–7 | N/A |
| BI-FIN-019 | Read/UI | Three languages, light/dark, loading, empty, search-empty, denied and server-error states show correct source, cutoff and disabled reason. | E | REQ_F4116.4.1–7 | TODO |
| BI-FIN-020 | Boundary | View, pagination, print and export change no FI/GL/business audit rows. | I,E | REQ_F4116.4.1–7 | TODO |

Traceability: REQ_F4116.4.1 → BR-BI-001–8, BR-FI-075–082 → BI-FIN-001,006–16,019–20; REQ_F4116.4.2–5 → BR-BI-001–8, BR-FI-067–074 → BI-FIN-002–3,006–16,019–20; REQ_F4116.4.6–7 → BR-BI-001–8, BR-FI-059–066 → BI-FIN-004–5,008–20. All product tests remain TODO.

## WU-BI-001d focused source binding scenarios (design; product tests TODO)

FI-RPT-001–015 covers FI's owner-side normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories. BI tests below exercise its own binding and rendered outcome. For every E test, compare message/severity, visible rows and full-set totals with the saved FI-backed API response at the same cutoff; no UI-only count assertion suffices.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| BI-FIN-021 | Normal | AR/AP detail shows FI as-of saved original, credit, settled, open and source links; totals cover all pages, not the current page. | I,E | REQ_F4116.4.2–3 | TODO |

| BI-FIN-022 | Normal | Other-source view separates FI positive income/expense and signed net; Excel matches frozen set and order. | I,E | REQ_F4116.4.6–7 | TODO |
| BI-FIN-023 | Boundary | As-of midnight/leap/year boundary and 366-day other range are exact; empty and zero-open history have distinct labels and correct totals. | U,I,E | REQ_F4116.4.2–3,4.6 | TODO |
| BI-FIN-024 | Duplicate/conflict | Backdated/out-of-order commit and duplicate replay do not change existing pages or export; fresh cutoff changes once. | I,E | REQ_F4116.4.2–3,4.6–7 | TODO |
| BI-FIN-025 | Partial result | FI missing provenance, mixed eligible/incomplete or all-excluded result shows named reason/count; no guessed amount or partial download. | I,E | REQ_F4116.4.2–3,4.6–7 | TODO |
| BI-FIN-026 | Permission | BI VIEW/EXPORT and FI source permissions are separately required; revoked role between pages gives 403, foreign partner/company 404 and no cached row leak. | I,E | REQ_F4116.4.2–3,4.6–7 | TODO |
| BI-FIN-027 | State | Draft/Pending/Rejected and unapplied money are absent; Posted rows remain visible with historic saved labels after MD inactivation. | I,E | REQ_F4116.4.2–3,4.6 | TODO |
| BI-FIN-028 | Error | 400/409/422/500 with traceId, timeout and network failure show translated cause; retry retains or explicitly refreshes cutoff. | I,E | REQ_F4116.4.2–3,4.6–7 | TODO |
| BI-FIN-029 | File | Export escapes formula text, includes cutoff/currency/filters and no partial file; empty set has header/zero totals. Upload N/A: no import route. | I,E | REQ_F4116.4.7 | TODO |
| BI-FIN-030 | Read/UI | Three languages and both themes show loading, empty, denied, incomplete, expired and success states with correct source and disabled reason. | E | REQ_F4116.4.2–3,4.6–7 | TODO |
| BI-FIN-031 | Read/audit | Repeated view, page and export leave FI/GL/workflow/business audit counts and versions unchanged. | I,E | REQ_F4116.4.2–3,4.6–7 | TODO |

Traceability: BR-BI-009 → BI-FIN-021,023–28,030–31; BR-BI-010 → BI-FIN-022,024–31; BR-BI-011 → BI-FIN-024–31. All are planned product tests; the design unit has no runtime implementation.

WU-BI-001a15c checkpoint (2026-12-18T04:32:35+08:00): the first-phase sprint pauses new automated tests. Existing `FiArDetailSourceTests` passed 20/20 after its model fixture registered the already migrated purchase-credit evidence model; the initial run's four AP failures were `PurchaseCreditSource` missing from that fixture model, not product schema errors. Existing cases cover AP as-of date, supplier filter, zero-open history, missing invoice source, grant revocation, saved manifest continuation/export and expiry. The new credit path is statically checked for all-company source/key/journal/version/date/currency and allocation-sum evidence, same-supplier Posted payable, credit key `2·id`, and rules-level negative-open rejection. A dedicated posted-credit-to-AP read remains untested under the sprint pause; BI-FIN-021 remains TODO for full automated acceptance. The Debug backend and frontend production builds passed; no migration, route or screen changed.

WU-BI-001a16 checkpoint (2026-12-18T18:05:28+08:00): FI now exposes an authorized one-request `IFinanceOtherIncomeExpenseSource` SQL Snapshot with Posted source/document/GL/account/category verification. Existing pure `OtherIncomeExpenseRulesTests` passed 44/44, backend Debug and frontend production builds passed, and the nullable historical category-label migration passed Up/Down/Up. BI-FIN-021–031 remain TODO for true SQL/HTTP, manifest, export and page acceptance; WU-BI-001a17 is required before BI routes or UI can offer frozen continuation.

WU-BI-001a17 checkpoint (2026-12-18T18:15:09+08:00): FI `FiOtherIncomeExpenseReportService` saves the Other Snapshot in `ar_report_manifest` and serves signed continuation and frozen export through `FiReportContinuationRules.ReadOtherIncomeExpense／ExportOtherIncomeExpense` (ADR-274, kind-keyed members). Existing manifest, continuation and other income/expense unit tests passed 248/248; backend Debug 0 warnings/errors and frontend production build passed. No new tests under first-phase §14. BI-FIN-021–031 stay TODO for real SQL/HTTP; BI routes, EXPORT permission and audit are WU-BI-001b.

## WU-BI-002d operational report scenarios (design; product tests TODO)

`myerp-test-scenarios` categories are all considered. U=unit, I=real SQL plus authorized HTTP, E=Playwright. Each E test must assert translated message, severity, cutoff, row count and visible values against an independent authorized owner-backed API read of the same frozen source set; check that reads do not mutate owner rows. Implementation units write failing product tests first. PP source tests remain pending until its module exists.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| BI-OPS-001 | Normal | PUR order tracking shows ordered, Posted received, Posted returned and open separately; Pending receipt is labelled but not added. | I,E | REQ_F4116.1.1 | I DONE (BI-PUR-TRACK-001, WU-BI-002a1); E TODO |
| BI-OPS-002 | Normal | PUR detail links each saved order/receipt/return once; product and supplier summaries reconcile by currency/base unit across all pages. | I,E | REQ_F4116.1.2–4 | I DONE (BI-PUR-MOVE-001, WU-BI-002a2); E TODO |
| BI-OPS-003 | Normal | SD tracking separates order, Posted delivery, return and invoice; detail keeps delivery and invoice dates and saved prices distinct. | I,E | REQ_F4116.2.1–2 | I DONE (BI-SD-TRACK-001/002, BI-SD-MOVE-001/002); E TODO |
| BI-SD-TRACK-001 | Normal/boundary/permission/state/read | SD owner read returns Approved/Cancelled order lines, exact Posted delivery/return/invoice and Pending delivery quantities separately, open = approved ordered − Posted delivery; full-set counts, inclusive leap-day range, filters, paging and stable sort. Anonymous, missing SAL.REPORT.VIEW, other company and self scope deny/hide data; Draft/Pending/Rejected and deleted documents do not contribute; invalid dates/IDs/page/sort return field errors; repeated reads leave source versions unchanged. | I | REQ_F4116.2.1 | DONE at owner level: real SQL/authorized HTTP 2/2 covers Posted delivery 6, Posted return 1 versus Pending return 3, Posted invoice 2 versus Issuing invoice 2, Cancelled open 0, other company and Self/Branch/Department scope, `openOnly`/`itemId`, source versions unchanged, leap-day boundary, empty/filter/page and named 400 fields. A Pending-return aggregation mutation failed as expected. Cross-page manifest/UI/export remain 002a5/002c. |
| BI-OPS-004 | Normal | SD product/client summaries reconcile with full detail, grouped by currency and base unit. | I,E | REQ_F4116.2.3–4 | I PARTIAL (BI-SD-MOVE-001/002; high-volume and all page boundaries TODO); E TODO |
| BI-OPS-005 | Normal | PP planning, requisition and completion detail/summary match saved PP status and confirmed Posted INV references once implemented. | I,E | REQ_F4116.6.1–5 | TODO |
| BI-OPS-006 | Normal | INV opening plus interval in minus out equals closing; transfer legs remain separately visible and summary matches every detail page. | I,E | REQ_F4116.3.1–3 | I DONE (INV owner) 2026-12-10 WU-BI-002b2: `BI_INV_FREEZE_005` real SQL/HTTP — balance opening 5 + in − out = closing per item/warehouse/location, both transfer legs as separate detail rows, summary In/Out quantities equal all detail pages and balance inbound. E TODO (002c). |
| BI-OPS-007 | Boundary | Empty range and zero eligible rows show zero counts; opening may be nonzero. Month/year/leap boundary and 366-day maximum include both end dates; 367 days fails. | U,I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-008 | Boundary | Empty/invalid item, partner, warehouse, location, page and maximum page size fail specifically; six-decimal quantity and maximum saved monetary scale are exact, overflow fails. | U,I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-009 | Duplicate/conflict | Same source line replay and both transfer legs do not duplicate totals; repeated page/export is read-only. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-010 | Duplicate/conflict | Concurrent backdated commit cannot enter an old page/summary; fresh manifest includes it once. Tampered, expired or changed-filter continuation gets named 400/409. | I,E | REQ_F4116.1.1–3.3 | I PARTIAL: BI-INV-FREEZE-001 owner set; 2026-12-10 WU-BI-002b2 `BI_INV_FREEZE_005` (INV): backdated commit after capture absent from every continued detail/balance/summary page, fresh request has it once; tampered, cross-view, other page, changed location/warehouse, both tokens and other actor → 400; edited saved JSON → 422 `INV.REPORT.SOURCE_INCOMPLETE`; expired → 409 `INV.REPORT.MANIFEST_EXPIRED`. PUR/SD per their units; E TODO. |

| BI-OPS-011 | Partial result | One missing movement reference amid valid rows yields named incomplete source IDs/count, not a plausible partial total; all unavailable PP sources yield unavailable, not empty. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-012 | Partial result | All rows excluded by state/scope shows accurate zero eligible with exclusion reason where permitted; failed future export yields no partial file. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-013 | Permission | Anonymous 401, missing BI VIEW 403, missing owner source VIEW 403 and revoked authority between pages deny new reads. | I,E | REQ_F4116.1.1–3.3 | I PARTIAL: INV owner 2026-12-10 WU-BI-002b2 — anonymous 401, `INV.MOVEMENT.VIEW` only 403, branch scope 403, scope narrowed between pages 403 on the next continuation. BI VIEW in 002c. |
| BI-OPS-014 | Permission | Cross-company or out-of-scope partner/warehouse/source ID is hidden as 404; no cached prior page leaks after role/scope change. | I,E | REQ_F4116.1.1–3.3 | I PARTIAL: INV owner 2026-12-10 WU-BI-002b2 — other company 403, other actor's source set 400, role/scope change makes old tokens unusable (ADR-263: INV filters are not identity lookups, so no 404 applies). |
| BI-OPS-015 | State | Draft/Pending/Rejected/Void receipts, deliveries and completions cannot become Posted flow; cancelled orders stay traceable without implying open authority. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-016 | Relation | Soft-deleted/inactive item, partner or warehouse keeps saved historical identity but is not selectable for new work; owner source links remain intact. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-017 | Error | 400/409/422/500 with traceId, timeout and network failure show translated named outcomes; retry preserves or explicitly refreshes manifest. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-018 | File | Planned export equals frozen full set and totals, escapes formula-leading text, has safe filename/currency/cutoff, rejects oversize without truncation; empty file has header/zero totals. | I,E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-019 | File | Import cases (empty, malformed, oversize, wrong encoding) are N/A because these reports have no upload route. | - | REQ_F4116.1.1–3.3 | N/A |
| BI-OPS-020 | Read/UI | Three languages and both themes show loading, empty, denied, unavailable, incomplete, expired and success, with disabled reason and no false success toast. | E | REQ_F4116.1.1–3.3 | TODO |
| BI-OPS-021 | Read/audit | View, page, print and future export leave PUR/SD/PP/INV rows, GL, workflow and business audit versions/counts unchanged. | I,E | REQ_F4116.1.1–3.3 | TODO |

### WU-BI-002b1 INV fixed-source cases

| Test Case ID | Category | Expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-INV-FREEZE-001 | Normal/state | Snapshot captures pre-period opening and both Posted transfer legs, then excludes a later backdated commit; source IDs stay unique. | I | REQ_F4116.3.1, REQ_F4116.3.2 | DONE 2026-12-10T20:53:49+08:00: SQL guard PASS 13.37 GiB; final real SQL 1/1 on the audit schema. Scratch-DB Up → data → Down → Up: valid row kept, 4 bad rows (version 2, set updated_at/by, UPDATE to version 2, non-JSON rows) rejected by `ck_inv_report_manifest_audit`/`_rows` both times; Down drops the table and history row. Official `myerp` has no pending migration. |
| BI-INV-FREEZE-002 | Boundary | Inclusive end, leap day, empty source, 366-day limit, 200-page limit and 100,000-source-row bound. | I | REQ_F4116.3.1, REQ_F4116.3.2 | PARTIAL 2026-12-10 WU-BI-002b2 `BI_INV_FREEZE_002`/`005` HTTP: leap-day inclusive end, 365-day span to 2028-02-29 accepted, 367-day span, through < from, missing dates, pageSize 0/201, page 0, non-positive IDs, sort and bad token → 400 with no manifest saved; empty company → 0 rows, null next token, signed source set. DONE 2026-12-11 WU-BI-002b3 `InventoryFlowReportBoundaryTests.BI_INV_FREEZE_002_…` real SQL/HTTP (ADR-264): exactly 100,000 in-range rows (1,000 opening) captured in about 4 s; 3 detail pages (600 unique IDs in date/ID order), every 1-row summary and balance page reconcile to an independent SQL ledger oracle (counts, in/out quantities, opening + in − out = closing); a movement after the end date does not count; one more Posted row in range → 422 `INV.REPORT.SOURCE_LIMIT` on all three views, no manifest saved, while the earlier 100,000-row set keeps paging (page 4) and a narrower location filter still fits; ledger fingerprint unchanged by reads. |
| BI-INV-FREEZE-003 | Duplicate/conflict | Changed actor, digest, filter, company, expiry or saved SHA never replays old rows. | I | REQ_F4116.3.1, REQ_F4116.3.2 | DONE 2026-12-10 in BI_INV_FREEZE_001 real SQL: other actor ID, other digest, extra warehouse filter, other company and 10-minute expiry return null; edited `rows_json` fails with InvalidDataException. |
| BI-INV-FREEZE-004 | Partial result | All rows excluded yields an empty saved set; over-limit or malformed source rejects the whole request with a named reason. | I | REQ_F4116.3.1, REQ_F4116.3.2 | DONE 2026-12-11 WU-BI-002b3 `BI_INV_FREEZE_004_006` real SQL/HTTP (ADR-264): all-excluded period saves a signed `[]` set (0 rows, null next token); filter with no match → 0; opening-only period gives empty detail/summary and balance carrying the closing forward. Saved source rewritten with a matching SHA (duplicate, order, zero quantity, after end date, undefined direction, item/warehouse/location outside the saved filter, JSON object, count mismatch) → 422 `INV.REPORT.SOURCE_INCOMPLETE` with traceId, no partial page. Over-limit: see 002. |
| BI-INV-FREEZE-005 | Permission | Current owner VIEW, BI VIEW, data scope and cross-company authority are checked before every HTTP page. | I,E | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 | I DONE (INV owner) 2026-12-10 WU-BI-002b2 `BI_INV_FREEZE_005`: every first, continued and source-set request rechecks `INV.REPORT.VIEW`, company data scope and company membership (ADR-263). BI VIEW belongs to the 002c facade. BI facade I DONE 2026-12-11 WU-BI-002c4 (ADR-265): `BiInventoryFlowReportHttpTests` real SQL/HTTP 1/1 (red 404 then green): three BI routes 401 anonymous, 403 BI-only / INV-only / Branch scope, 403 other company, 400 before capture with no manifest saved; BI rows equal INV rows from the BI-issued sourceSetToken; backdated commit excluded; BI revoked between pages 403 and cursor 400 at INV; unit `BiInventoryFlowReportFacadeTests` 5/5 (dual permission, whole query delegated, statuses documented). E (UI) pending 002c7. |
| BI-INV-FREEZE-006 | Relation | Inactive or soft-deleted MD references retain historical IDs; missing original movement reference yields incomplete result. | I | REQ_F4116.3.1, REQ_F4116.3.2 | DONE 2026-12-11 WU-BI-002b3 `BI_INV_FREEZE_004_006` real SQL/HTTP (ADR-264): after deactivating item X and soft-deleting item Y, totals and item IDs are unchanged and the balance keeps Y's 3.5 closing. Saved rows without source type, source ID, line number, item, warehouse, valid location or movement ID → 422 `INV.REPORT.SOURCE_INCOMPLETE` (red before the fix: an out-of-filter row returned 200). |
| BI-INV-FREEZE-007 | Error | 400/409/422/500 and timeout have named user-facing results and no false success. | I,E | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 | I PARTIAL 2026-12-10 WU-BI-002b2: named 400 `COMMON.REQUEST.VALIDATION_FAILED`, 403 `COMMON.PERMISSION.DENIED`, 409 `INV.REPORT.MANIFEST_EXPIRED`, 422 `INV.REPORT.SOURCE_INCOMPLETE`, all with traceId; Swagger lists 400/401/403/409/422/500. UI outcomes and timeout in 002c. BI facade I 2026-12-11 WU-BI-002c4: BI routes pass through owner 400 `COMMON.REQUEST.VALIDATION_FAILED` and 409 `INV.REPORT.MANIFEST_EXPIRED` with traceId; owner exception propagates with no fallback rows (unit). UI named states pending 002c7. |
| BI-INV-FREEZE-008 | File | Export is not part of this internal source contract; frozen export and oversized output are tested in 002c. Import is not applicable because reports have no upload. | I,E | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 | API DONE 2026-12-11T01:58:53+08:00 WU-BI-002c6c (ADR-269, BI-INV-EXP-001–009: frozen set, no new capture, 10,000-row 422, inconsistent pages 422, three languages, formula-safe) / UI download 002c7 / N/A import |

Traceability: 7.1.1–4 → BI-OPS-001–2,007–21; 7.2.1–4 → 003–4,007–21; 7.3.1–5 → 005,007–21; 7.4.1–3 → 006–21. Source-specific integration and E2E cases are split into later implementation work units; this design has no executable product test.

### WU-BI-002a2 PUR owner evidence (BI-PUR-MOVE-001)

`PurchaseMovementReportHttpTests.DetailListsEachMovementOnceAndSummariesReconcileByCurrency` uses real SQL and authorized HTTP for REQ_F4116.1.2–4. Its first compilation failed before implementation was complete; after implementation the test fixture initially failed the immutable Posted-return trigger, then passed after creating Draft lines before changing document status. This proves the SQL-backed report behavior, not a BI page.

| Class | Owner-level assertion | Level | Result |
|---|---|---|---|
| Normal | Each order/receipt/return source line appears once; product and supplier groups reconcile with full-set currency totals. | I | PASS |
| Boundary | Inclusive leap-day/366-day interval, six-decimal quantity, empty result, page 2, missing dates, reversed/367-day range, bad IDs/page/pageSize/sort. Maximum monetary scale and overflow remain TODO. | I | PASS for listed cases |
| Duplicate/conflict | Distinct source IDs and repeated page read do not alter saved rows; concurrent backdated commit and continuation conflict belong to WU-BI-002a5. | I | PASS for source identity/read only |
| Partial result | Empty eligible set has zero counts; missing movement provenance and all-excluded reason remain TODO. | I | PASS for empty set |
| Permission | Anonymous 401, missing report permission 403, foreign company 403 and Self scope exclusion. Role revocation between pages belongs to WU-BI-002a5. | I | PASS |
| State | Cancelled/Draft/PendingApproval/Rejected orders, Pending receipt and Draft return are excluded; only Posted movement lines count. | I | PASS |
| Relation | Inactive supplier and material retain historical code/name via MD saved-reference contract. Deleted MD reference behavior remains TODO. | I | PASS for inactive |
| Error | Field-specific 400 checked; 409/422/500/timeout UI behavior belongs to manifest and BI page units. | I | PASS for 400 |
| File | N/A: owner reads have neither upload nor export route. | - | N/A |

The E2E and UI assertions in BI-OPS-002,007–21 remain TODO until WU-BI-002c. Each future E2E case must compare displayed values and message severity with an independent authorized owner read.

## WU-BI-003d dashboard scenarios (design; product tests TODO)

WU-BI-003b1 FI delivery scenario register (2026-12-03T21:16:42+08:00). The existing BI-KPI-001/003/005–017 remain cross-owner acceptance cases; this slice covers only FI and leaves SD/INV rows pending. U = offline unit, I = real SQL/HTTP, E = Playwright.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-KPI-FI-UI-001 | Normal | Revenue and AR cards match independently saved FI manifest amounts, currency, dates and cutoffs; prior revenue uses equal-length interval, prior AR uses day before From; three languages and light/dark. | U,E | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: controller 2/2, E2E 1/1 |
| BI-KPI-FI-UI-002 | Partial/empty | FI revenue incomplete remains a named error while a genuine zero AR manifest stays visible; two independently empty manifests show exact zero, source count zero and distinct cutoffs in light/dark; no success toast. | E | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: E2E 2/2; both empty screenshots reviewed |
| BI-KPI-FI-UI-003 | Boundary | Empty/reversed/overlong interval is rejected; exact decimal string and negative amount survive; leap/day/year boundaries use calendar days. | U,E | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: zero and exact four-decimal HTTP, reversed interval and leap/year boundary E2E; both cards preserve negative saved amounts and exact current/prior source requests |
| BI-KPI-FI-UI-004 | Duplicate/conflict | Backdated FI commit does not change old manifest; changed filter, expired or tampered manifest is rejected on re-read. | I | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: BI HTTP 002 backdated posting and frozen reread; HTTP 001 changed filter; owner expiry/integrity tests |
| BI-KPI-FI-UI-005 | Permission/state/relation | Anonymous, absent BI or FI grant, changed company/role/scope cannot reuse a value; only Posted FI evidence counts; historical deleted reference stays in manifest. | I,E | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: BI HTTP 001 grants/cross-company/revocation; E2E date/company/grant/scope late reply and denied page |
| BI-KPI-FI-UI-006 | Error | 400/409/422/500 with traceId, timeout and network failure show translated reason and allow retry, independently per card. | E | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: 422 partial, 400/409/500 trace and timed-out network retry, E2E 7/7 |
| BI-KPI-FI-UI-007 | Read/audit | Repeated manifest reads leave FI/GL/AR/business audit rows and versions unchanged. | I | REQ_F4116.5.1, REQ_F4116.5.2 | PASS: BI HTTP 002 saved amount and business versions, AR row count and sys_audit_log count unchanged |
| BI-KPI-FI-UI-008 | File | No upload/export exists for these cards. | - | REQ_F4116.5.1, REQ_F4116.5.2 | N/A |

`myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories are covered below. U=unit, I=real SQL plus authorized HTTP, E=Playwright. Each E test compares visible value, unit, severity and cutoff with an independently authorized owner read of the same manifest; reads must leave saved rows and business audit unchanged. Implementation writes failing product tests first.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| BI-KPI-001 | Normal | FI Posted sales invoice less credit revenue equals saved base-currency source lines; tax, receipt and non-sales journal excluded. | I,E | REQ_F4116.5.1 | TODO |
| BI-KPI-002 | Normal | SD counts distinct first approvals once; reapproval, second line and duplicate event do not increase count. | I,E | REQ_F4116.5.3 | PASS (BI-KPI-SD-001, BI-KPI-CNT-E2E-001) |
| BI-KPI-003 | Normal | FI open AR as-of date matches Posted invoices, credits and committed allocations; unapplied collection separate. | I,E | REQ_F4116.5.2 | TODO |

| BI-KPI-004 | Normal | INV low-stock count matches distinct item/warehouse keys below positive thresholds; transfer legs change correct warehouses. | I,E | REQ_F4116.5.4 | PASS (BI-KPI-INV-001, BI-KPI-CNT-E2E-001) |
| BI-KPI-005 | Boundary | Empty eligible set yields genuine zero; leap day, year boundary, one-day and 366-day inclusive interval work; zero-day or 367-day interval fails 400. | U,I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-006 | Boundary | Decimal money and six-decimal stock are exact, counts are integers, overflow is named 422; previous zero or unavailable produces no percentage. | U,I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-007 | Duplicate/conflict | Concurrent backdated commit is absent from old manifest and present once in new; tampered, changed-filter and expired manifest fail explicitly. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-008 | Partial result | One owner unavailable/incomplete leaves authorized other cards valid with separate cutoff and reason; none unavailable is shown as fake zero. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-009 | Partial result | All owners unavailable shows four named reasons and no apparent successful dashboard; zero eligible with available source remains distinguishable. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-010 | Permission | Anonymous 401, missing BI VIEW 403, missing/revoked owner VIEW denied; role or company switch invalidates old visible values. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-011 | Permission | Cross-company and out-of-scope partner/warehouse IDs never leak values or existence; every owner applies current SYS scope. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-012 | State | Draft, Pending, Rejected, Void and unposted documents cannot contribute Posted/approved metrics; reapproval does not shift first-approval date. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-013 | Relation | Soft-deleted historical item/customer keeps source provenance; absent or zero threshold is excluded with named explanation. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-014 | Error | 400, 409, 422, 500 with traceId, timeout and network loss show translated card or request errors and safe retry. | I,E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-015 | File | Upload and export cases are N/A: the dashboard KPI route has no file operation. | - | REQ_F4116.5.1–4 | N/A |
| BI-KPI-016 | UI/read | Three languages, light/dark, loading, empty, denied, unavailable, incomplete, expired and success show correct unit/date/cutoff and no false success toast. | E | REQ_F4116.5.1–4 | TODO |
| BI-KPI-017 | Read/audit | Repeat and comparison reads change no FI/SD/INV/GL/workflow/business audit rows, counts or versions. | I,E | REQ_F4116.5.1–4 | TODO |

WU-BI-003a3c as-of owner source: `FiOpenArKpiRulesTests` covers the unit layer of BI-KPI-003/005/006/007; `FiOpenArManifestTests` covers the FI owner real SQL layer. BI HTTP and card E2E remain WU-BI-003b.

### WU-BI-003a2a first-approved order count, fixed-source rule

This slice receives rows already captured by the SD owner. It does not grant visibility or establish a committed SQL cutoff. `U` denotes offline unit tests; `I` and `E` remain WU-BI-003a2b and WU-BI-003b2.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-SD-KPI-U01 | Normal | Count each eligible Approved order once by saved first approval local date; later approval time does not shift it. | U | REQ_F4116.5.3 | DONE U |
| BI-SD-KPI-U02 | Boundary | Empty set is ready zero; inclusive one day, leap day and 366 days pass; reversed or 367-day ranges reject. | U | REQ_F4116.5.3 | DONE U |
| BI-SD-KPI-U03 | Duplicate/conflict | Duplicate eligible order identity, even with a different approval time, fails incomplete; old versus new SQL cutoff is tested by 003a2b. | U/I | REQ_F4116.5.3 | DONE U; I PASS (BI-KPI-SD-001) |
| BI-SD-KPI-U04 | Partial result | A row with missing first approval evidence fails the whole captured count instead of returning partial zero; empty captured set remains ready zero. | U | REQ_F4116.5.3 | DONE U |
| BI-SD-KPI-U05 | Permission | Foreign company identity in an eligible captured row fails closed; actor grant and narrower scopes are checked by the later owner. | U/I | REQ_F4116.5.3 | DONE U; I PASS (BI-KPI-SD-002–003) |
| BI-SD-KPI-U06 | State | Draft, Pending, Rejected and Cancelled never count; an Approved row missing first approval evidence is incomplete. | U | REQ_F4116.5.3 | DONE U |
| BI-SD-KPI-U07 | Relation | Soft-deleted historical approved order retains its first-approval evidence and counts if still Approved; no reference is deleted by this read. | U | REQ_F4116.5.3 | DONE U |
| BI-SD-KPI-U08 | Error | Bad company/range/input is a named invalid request; incomplete source is named incomplete. HTTP 400/409/422/500, timeout and translated UI belong to 003a2b/003b2. | U/I/E | REQ_F4116.5.3 | DONE U; I/E PASS (BI-KPI-SD-003–004, BI-KPI-CNT-HTTP-001–002, BI-KPI-CNT-E2E-002) |
| BI-SD-KPI-U09 | File | N/A: count calculation has no upload or export. | - | REQ_F4116.5.3 | N/A |

### WU-BI-003a4 INV owner source scenarios

| Test Case ID | Class | Scenario and expected result | Layer | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-KPI-INV-001 | Normal | Snapshot includes each positive live threshold once; signed Posted movements through the as-of day aggregate across locations by item/warehouse, including both transfer legs. | I | REQ_F4116.5.4 | PASS |
| BI-KPI-INV-002 | Boundary | No threshold is a genuine zero; a threshold with no movements has zero on-hand; equality is not low; six-place quantity is exact; prior day uses its own capture. | I | REQ_F4116.5.4 | PASS: owner SQL assertions |
| BI-KPI-INV-003 | Duplicate/conflict | Later backdated movement or threshold edit changes a new capture only; old capture remains fixed. Duplicate threshold key and duplicate movement evidence fail as incomplete. | I | REQ_F4116.5.4 | PASS: duplicate threshold payload, backdated and soft-delete; movement uniqueness is protected by ledger primary key and reader check |
| BI-KPI-INV-004 | Partial result | A missing or zero threshold is excluded; an incomplete source fails the entire INV card, never masquerading as zero. Other owners remain independent in 003b. | U,I,E | REQ_F4116.5.4 | PASS (BI-KPI-CNT-UI-001, BI-KPI-CNT-E2E-002) |
| BI-KPI-INV-005 | Permission | Missing/revoked INV view, wrong company/actor/role/scope or altered warehouse filter cannot read; narrow scope fails closed because threshold and movement rows lack a persisted branch/owner dimension. | I | REQ_F4116.5.4 | PASS |
| BI-KPI-INV-006 | State/relation | Only committed Posted movement rows count; soft-deleted threshold is excluded. Historical item/warehouse references remain valid without live MD lookup. | I | REQ_F4116.5.4 | PARTIAL: Posted and soft-delete; historical MD change TODO |
| BI-KPI-INV-007 | Error | Invalid as-of/filter is 400, expired or changed manifest is 409, corrupted JSON/SHA/count is a named incomplete error. HTTP 500/timeout and translated card messages remain 003b. | I,E | REQ_F4116.5.4 | PARTIAL: 400, 409, SHA, duplicate/count; malformed JSON and UI TODO |
| BI-KPI-INV-008 | File/read | Upload/export N/A for owner capture. Repeated read changes no manifest or business row. | I | REQ_F4116.5.4 | PASS: repeated read and manifest count |

Traceability: BR-BI-023–25 → BI-KPI-INV-001–008 → INV owner Contracts and real SQL tests. BI HTTP and visual E2E remain WU-BI-003b.

WU-BI-003a4 execution: `InventoryLowStockSourceTests` first failed to compile without the owner type, then passed 2/2 on real SQL. The full backend run passed 4401/4401 before the final six-place, role-switch, duplicate-payload and no-movement/repeated-read assertions; the final targeted and full-suite results are recorded in progress.md. Formal `myerp` migration Up, `myerp_test` Down/Up and SQL-backed DocGen consistency (0 Error, 613 Warning) passed. HTTP/card-only cases stay with 003b.

| Test Case ID | 類別 | 情境與預期 | 層級 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| BI-FI-AR-001 | 正常 | 已過帳發票原始本位幣總額減已過帳信用與收款核銷；未分配收款不減 AR。 | U,I | REQ_F4116.5.2 | U 先紅後綠 |
| BI-FI-AR-002 | 邊界 | 空來源為真實零；截止日含當日，前期為 `from-1`，跨年與閏日；decimal(19,4) 上限與溢位明確拒絕。 | U,I | REQ_F4116.5.2 | U 先紅後綠 |
| BI-FI-AR-003 | 重複與衝突 | 重複發票或分配 ID、超額分配、缺 GL／來源身分、信用分配指向錯誤應收一律拒絕；新倒填過帳不改舊 manifest。 | U,I | REQ_F4116.5.2 | U 通過；I 倒填與缺來源通過；SQL 唯一鍵沿用 FI schema 測試 |
| BI-FI-AR-004 | 部分結果 | 任一來源不完整時整張 AR 卡無數值；全來源完整而零筆時才顯示零。批次部分成功／略過不適用，唯讀擷取為原子操作。 | U,I,E | REQ_F4116.5.2 | U 先紅後綠 |
| BI-FI-AR-005 | 權限 | 每次擷取與讀取重驗 FI 權限、公司、actor、角色及 scope；跨公司和 scope 外資料不可洩漏。 | I,E | REQ_F4116.5.2 | TODO |
| BI-FI-AR-006 | 狀態與關聯 | Draft／Pending／回滾發票或分配不得納入；未核銷收款與非銷售收入不算 AR；信用與核銷須指向同公司已過帳應收。 | U,I | REQ_F4116.5.2 | U 通過；I Posted／unapplied 已驗，其他來源受 FI FK／CHECK 與 Snapshot 核對 |
| BI-FI-AR-007 | 錯誤 | 非法日期 400，來源不完整 422，改篩選／過期 manifest 409；產品 HTTP 500、逾時呈三語錯誤及 traceId。 | U,I,E | REQ_F4116.5.2 | U 部分通過；I/E 待辦 |
| BI-FI-AR-008 | 檔案 | 不適用：FI owner 來源只讀，無上傳或下載檔案。 | — | REQ_F4116.5.2 | N/A |

FI owner SQL evidence (2026-12-02T21:26:32+08:00): `BI_FI_AR_009` proves an empty complete capture is durable, actor/date/permission/expiry bound, SHA checked and SQL immutable. `BI_FI_AR_010` proves Posted invoice gross 105, dated credit 21 and dated collection allocation 30 yield 105/84/54; a backdated credit changes a new capture but not the old manifest. `BI_FI_AR_011` proves a Posted GL invoice without FI AR source fails 422 and saves no manifest; narrower SYS scope is denied. Targeted real SQL 3/3; full integration 1548/1548. The FI owner is internal; BI HTTP/card/E2E cases remain WU-BI-003b.

WU-BI-003a3a coverage (FI revenue calculation only; all SQL/HTTP/E2E cases above remain TODO):

WU-BI-003a3b schema slice (2026-12-02T16:22:37+08:00): `BI_FI_REVENUE_001` is a real-SQL integration test for durable owner/company/actor/date storage and immutable UPDATE rejection. The test was written before the type existed and observed red at compilation. It does not establish source completeness, Snapshot cutoff, read authorization, scope, expiry, digest validation or comparison intervals; BI-KPI-001/005/007/010/011/012/017 remain TODO. Partial-result, HTTP/UI error and file categories are not applicable to this schema-only slice; they remain required for the owner reader and dashboard units.

WU-BI-003a3b reader slice (2026-12-02T16:47:08+08:00), REQ_F4116.5.1, BR-BI-020–22/24–25:

| Test Case ID | Category | Scenario and assertion | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-FI-REVENUE-002 | Normal/boundary | Empty eligible SQL set commits a durable zero manifest; actor, interval and expiry are bound on read. | I | PASS 1/1, compile red then SQL green | REQ_F4116.5.1 |
| BI-FI-REVENUE-003 | State/relation/partial | Posted SD GL key without matching FI source fails incomplete and saves no manifest; saved invoice net is exact; backdated Posted credit changes only the new capture. | I | PASS 1/1 | REQ_F4116.5.1 |
| BI-FI-REVENUE-004 | Permission/conflict | Changed actor or date, revoked permission and expired manifest cannot be replayed. | I | PASS in 002 | REQ_F4116.5.1 |
| BI-FI-REVENUE-005 | Integrity | A malformed manifest SHA fails closed; changed effective scope cannot replay; current and prior periods have separate saved sets. SQL unique keys prevent duplicate GL and AR source identities, while the owner rejects missing or mismatched pairs. | I | PASS in 002/003; additional duplicate-key SQL rejection remains covered by FI schema tests | REQ_F4116.5.1 |
| BI-FI-REVENUE-006 | Error/file/UI | No HTTP or UI exists in this owner reader; 400/409/422/500/timeout user messages and file cases belong to BI dashboard unit (file upload/export is N/A). | E | N/A here | REQ_F4116.5.1 |

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-KPI-FI-001 | Normal/state | Posted invoice less credit uses saved base net, excludes receipt, other journal and non-Posted row. | U | REQ_F4116.5.1 | PASS |
| BI-KPI-FI-002 | Boundary/partial | Empty set is genuine zero; credit-only result stays negative; out-of-range and after-cutoff rows excluded; decimal is exact. | U | REQ_F4116.5.1 | PASS |
| BI-KPI-FI-003 | Duplicate/relation | Duplicate eligible source, missing journal, foreign company or currency fails incomplete. | U | REQ_F4116.5.1 | PASS |
| BI-KPI-FI-004 | Error | Reversed or overlong interval fails invalid request; decimal overflow has named failure. | U | REQ_F4116.5.1 | PASS |
| BI-KPI-FI-005 | Permission/file | N/A to pure calculation: owner reader must enforce permissions; no upload or export here. | - | REQ_F4116.5.1 | N/A |

Traceability: BR-BI-020–25 → BI-KPI-001–17; owner-specific assertions 001→6.1, 002→6.2, 003→6.3, 004→6.4; common cases 005–17→6.1–4. No executable BI product test exists in this design slice.

## WU-BI-004d comparison, drill and schedule scenarios (design; product tests TODO)

`myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories are covered. U=unit, I=real SQL plus authorized HTTP and worker, E=Playwright. Every E case must compare translated message, severity, cutoffs, rows/counts and downloadable result with independently authorized owner-backed saved data from the same manifests. Implementation units write failing product tests first; none is executable in this design unit.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| BI-ADV-001 | Normal | Two eligible periods use same metric/group/unit with independent manifests; difference, signed totals and percentage reconcile to each owner set. | I,E | REQ_F4116.7.1 | TODO |
| BI-ADV-002 | Normal | Drill all pages for one group returns each immutable source ID once; full-set detail sum equals selected aggregate. | I,E | REQ_F4116.7.2 | TODO |
| BI-ADV-003 | Normal | Create daily/weekly schedule, claim due occurrence once, freeze complete owner set and download exact safe file with count, totals and cutoff. | I,E | REQ_F4116.7.3–4 | TODO |
| BI-ADV-004 | Normal | Comparison/drill export retains both or selected manifest, deterministic order and complete totals from view. | I,E | REQ_F4116.7.5 | TODO |
| BI-ADV-005 | Boundary | Empty/zero comparison, zero prior denominator and negative baseline show undefined or signed percentage as specified; no divide-by-zero. | U,I,E | REQ_F4116.7.1 | TODO |
| BI-ADV-006 | Boundary | One-day, leap/year boundary, 366-day maximum accepted; empty dates, reversed or 367-day range, maximum page/row/file limit rejected exactly. | U,I,E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-007 | Boundary | Schedule nonexistent local time is skipped; ambiguous local time selects earlier instant once; next run and occurrence key are auditable. | U,I,E | REQ_F4116.7.3–4 | TODO |
| BI-ADV-008 | Duplicate/conflict | Two workers and timeout retry claim one occurrence and yield at most one completed artifact; failed lease can be recovered without double delivery. | I | REQ_F4116.7.4 | TODO |
| BI-ADV-009 | Duplicate/conflict | Concurrent schedule edit/pause/delete returns 409 for stale version; pause/delete prevents future run but preserves prior history. | I,E | REQ_F4116.7.3–4 | TODO |
| BI-ADV-010 | Duplicate/conflict | Backdated source commit changes only fresh manifests; changed group/filter/tampered or expired token cannot enter old comparison/drill/export. | I,E | REQ_F4116.7.1–2,7.5 | TODO |
| BI-ADV-011 | Partial result | One comparison side or one drilled source incomplete blocks difference/export with named source IDs; no plausible partial total. | I,E | REQ_F4116.7.1–2,7.5 | TODO |
| BI-ADV-012 | Partial result | Due batch with completed, skipped and failed schedules shows each count/reason; all skipped or all failed shows warning/error, not success. | I,E | REQ_F4116.7.4 | TODO |
| BI-ADV-013 | Partial result | Complete zero-row run is explicitly empty with safe header/zero totals; unavailable/partial generation leaves no downloadable artifact. | I,E | REQ_F4116.7.4 | TODO |
| BI-ADV-014 | Permission | Anonymous 401, missing BI VIEW/CREATE/EDIT/DELETE/DOWNLOAD/EXPORT or owner VIEW 403; revoked authority at due time and download denies file. | I,E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-015 | Permission | Forged company/recipient, out-of-scope drill source and cross-company artifact hidden as 404; role/company switch clears cached rows and links. | I,E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-016 | State | Paused/deleted schedule creates no future run; pending/running/failed artifact cannot download; Draft/Pending owner facts stay out of Posted source set. | I,E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-017 | Relation | Historical soft-deleted item/partner remains in frozen source; removed recipient or owner permission stops future delivery without erasing prior audit. | I,E | REQ_F4116.7.2–4 | TODO |
| BI-ADV-018 | Error | 400/409/422/500 with traceId, worker timeout/network loss and unknown outcome show specific translated state; retry uses occurrence key. | I,E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-019 | File | Formula-leading text escaped, filename/MIME/digest safe; oversize/expired/failed file yields no partial download and no leaked rows. | I,E | REQ_F4116.7.4–5 | TODO |
| BI-ADV-020 | File | Import empty/malformed/encoding/column cases are N/A: no upload route in comparison, drill or scheduling. | - | REQ_F4116.7.1–5 | N/A |
| BI-ADV-021 | UI | Three languages and both themes show loading, empty, denied, unavailable, incomplete, expired and success with cutoff, unit and disabled reason; messages match saved rows. | E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-022 | Read/audit | Compare, drill, scheduled export and download leave owner business rows, GL, stock, workflow and their audit versions unchanged; BI run audit is recorded. | I,E | REQ_F4116.7.1–5 | TODO |
| BI-ADV-023 | Security | Schedule contains no credential or external address; artifact link/notification contains no report rows, and digest/retention check prevents stale or modified file delivery. | U,I,E | REQ_F4116.7.3–4 | TODO |

Traceability: 7.1 → BR-BI-026–27,029 and BI-ADV-001,005–6,010–11,014–16,018,021–22; 7.2 → BR-BI-028–29 and 002,010–11,014–18,021–22; 7.3 → BR-BI-030–31,033 and 003,007–9,012,014–18,021–23; 7.4 → BR-BI-031–34 and 003,007–9,012–19,021–23; 7.5 → BR-BI-026–29,032–33 and 004,010–11,014–15,018–19,021–22. All product tests remain TODO.

## WU-BI-002a1 PUR order tracking owner tests (executed)

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-PUR-TRACK-001 | Normal/boundary/permission/state/relation/read-only | `PurchaseOrderTrackingReportHttpTests`. Anonymous 401; order/receipt/return VIEW without `PUR.REPORT.VIEW` 403; unassigned company 403. Only Approved/Cancelled non-deleted current-company orders inside 2027-03-01..2028-02-29 (366 days including the leap day; 02-28 and 03-01 neighbors excluded). Draft/PendingApproval/Rejected/deleted/other company excluded. Ordered 10, Posted received 6, Posted returned 2 (two Posted receipts), pending 1.5, open 4. Cancelled line open 0. Six-decimal quantity exact. Full-set totals 4/2/1 on page 2. Supplier, material and openOnly filters work. Empty range returns zeros. Self scope sees only owned orders. Inactive supplier/material keep saved code/name. PUR row versions/quantities unchanged after reads. 400 field errors for missing from/through, reversed and 367-day ranges, non-positive IDs, pageSize 201 and sort. | I | REQ_F4116.1.1 | PASS 1/1 (red CS0117 first; mutation on cancelled open caught) |

Not covered here: E (WU-BI-002c), cross-page fixed set and backdated commits (WU-BI-002a5, BI-OPS-010), and export (BI-OPS-018).

## WU-BI-002a4 SD sales detail owner tests

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-SD-MOVE-001 | Normal/permission/currency | Approved saved USD and EUR orders appear once each in detail, product and client summaries, separated by currency with original gross 33 and 44; anonymous 401, another Self user sees zero. | I | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | PASS 1/1; initial route 404 red |
| BI-SD-MOVE-002 | Normal/boundary/state/read-only | Approved order, Posted delivery, Posted return and Posted invoice each appear once on their own consecutive business dates across leap day. Draft delivery excluded. Delivery amount null while return/invoice saved gross is 11 each; ordered gross 22 and invoiced gross 11 remain separate. A one-day leap-day query returns only delivery; repeated read leaves saved SD versions unchanged. | I | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | PASS 1/1 |
| BI-SD-MOVE-003 | Boundary | Empty/reversed/367-day range, invalid customer/item/page/pageSize/sort; empty page; six-decimal quantity and currency grouping. | I | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | TODO; add before WU-BI-002a5 integration |
| BI-SD-MOVE-004 | Duplicate/conflict | Source line replay and concurrent backdated commit do not duplicate a frozen continuation. | I | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | WU-BI-002a5 |
| BI-SD-MOVE-005 | Partial result | Missing source link or arithmetic overflow yields an explicit incomplete result without a partial total. | I | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | TODO; owner integrity gate |
| BI-SD-MOVE-006 | Permission/relation | Company, Branch, Department and Self scope; hidden company; inactive saved item/client labels persist. | I | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | Self covered; remaining TODO |
| BI-SD-MOVE-007 | Error/file/UI | 400/409/422/500/timeout translated state, frozen export and three-language dark/light screenshots. Import file cases N/A because these are read-only reports with no upload route. | E | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | WU-BI-002c |

Existing BI-OPS-003–004,007–21 remain the full acceptance matrix. The two executed owner tests cover only the stated subcases. Cross-page manifest and BI UI are separate work units.

## WU-BI-002a5a shared owner cursor tests

ADR-242 defines a pure token rule. U tests ran red (missing `MyERP.Shared.Reporting`) before implementation, then green. SQL and authorized HTTP acceptance remains with the owner manifest units.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-OPS-CURSOR-001 | Normal | Signed token round-trips owner cutoff, manifest and next page without exposing readable source data. | U | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | PASS |
| BI-OPS-CURSOR-002 | Boundary | Missing/oversized/noncanonical token, invalid date/filter/page/key and exact expiry boundary reject with the correct status. | U | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | PASS |
| BI-OPS-CURSOR-003 | Duplicate/conflict | Tampered token fails before expiry; company, actor, kind, filter and page-size changes reject; missing/expired manifest is conflict. | U | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | PASS |
| BI-OPS-CURSOR-004 | Partial result | No row or batch operation in this pure rule; manifest completeness is BI-OPS-010 I. | I | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | TODO 002a5b–d |
| BI-OPS-CURSOR-005 | Permission/state/relation | Token grants no authority. Owner rechecks permission/scope; Draft/Posted and deleted-reference behavior stays in SQL/HTTP tests. | I | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | TODO 002a5b–d |
| BI-OPS-CURSOR-006 | Error | HTTP 400/409/422/500, timeout and localized UI belong to owner HTTP and BI pages. | I,E | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | TODO 002a5b–d/002c |
| BI-OPS-CURSOR-007 | File | N/A: no file route; frozen export belongs to WU-BI-002c. | - | REQ_F4116.1.1, REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4, REQ_F4116.2.1, REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 | N/A |

### WU-BI-002a5b（PUR 追蹤，部分實作；2026-11-30T23:58:29+08:00）

| Test Case ID | 類別 | 情境及斷言 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| BI-PUR-FREEZE-001 | 正常／邊界 | 完整來源先固定排序，頁 1／2 不重不漏；來源容器改動後舊集合仍完整，全集合計一致；空集合及超尾頁安全。 | U | REQ_F4116.1.1 | PASS 2/2（缺型別先紅） |
| BI-PUR-FREEZE-002 | 重複／衝突 | 同一來源行 ID 重複或無效時拒絕封存；頁碼 0、頁長 201 拒絕。 | U | REQ_F4116.1.1 | PASS（同上） |
| BI-PUR-FREEZE-003 | 權限／狀態／關聯 | PUR.REPORT.VIEW、公司與角色資料範圍每次續頁重驗；只封存 Approved／Cancelled，保存停用引用顯示。 | I | REQ_F4116.1.1 | PASS：受權 SQL／HTTP；角色與 actor 摘要重驗 |
| BI-PUR-FREEZE-004 | 部分結果／錯誤 | 倒填提交不入舊 manifest；篡改／篩選或角色變更 400，缺失／過期 409，持久化失敗不發 token；跨頁全集合計與 SQL 對帳。 | I | REQ_F4116.1.1 | PASS：SQL store 1/1、HTTP 1/1（紅→綠，倒填、簽名、篩選、actor、範圍、到期）；保存故障不發 token 由交易提交後簽發順序保證，未注入故障 |
| BI-PUR-FREEZE-005 | 檔案／畫面 | 本單元沒有匯入、匯出與前端畫面；匯出及三語亮暗介面在 WU-BI-002c。 | E | REQ_F4116.1.1 | N/A |
| BI-PUR-FREEZE-006 | 正常／錯誤 | 完整排序行集合序列化後還原，兩頁的來源 ID 與全集合計一致；保存 JSON 或 SHA-256 摘要任一改動均拒絕讀取。 | U,I | REQ_F4116.1.1 | 純規則 1/1；真實 SQL store 1/1（JSON 篡改、綁定／到期拒絕） |

2026-12-01T04:39:14+08:00 更新：`PurchaseOrderTrackingReportHttpTests.ContinuationKeepsCompleteCommittedSetWhenEarlierDatedOrderArrives` 先紅（首頁無 token）後綠；同一測試驗兩頁不重漏、倒填新提交只入新 manifest、全集合計、變更篩選／篡改／換 actor／變更角色範圍 400、到期 409。`PurchaseReportActorDigestTests` 驗角色順序正規化與角色／actor／範圍變更。BI-PUR-FREEZE-003／004 的 PUR tracking HTTP 部分完成；BI 頁 E2E／匯出仍在 002c，PUR 明細與匯總在 002a5c。

### WU-BI-002a5c（PUR 明細與匯總固定來源）

| Test Case ID | 類別 | 情境及斷言 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| BI-PUR-MOVE-FREEZE-001 | 正常／關聯／狀態 | 同一 SQL Snapshot 的 Approved 訂單、Posted 收貨及 Posted 退貨來源行各一次；保存訂單／收貨連結、幣別與停用引用名稱；Draft／Pending／Cancelled／已刪來源不入集合。明細與按物料／供應商分組全集合計對帳。 | U,I | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 | PASS：原 BI-PUR-MOVE-001 真實 SQL／HTTP＋新增固定四來源連結及跨視圖重用斷言 |
| BI-PUR-MOVE-FREEZE-002 | 邊界／重複 | 空集合、閏日、頁長 1／200、尾頁，重複來源 ID、非法日期／ID／sort 拒絕；每組固定排序，跨頁不重不漏。 | U,I | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 | PASS：純規則 2/2、原 BI-PUR-MOVE-001 篩選／日期；跨頁 1/1 |
| BI-PUR-MOVE-FREEZE-003 | 權限／衝突 | 每次續頁重驗 PUR.REPORT.VIEW、公司、actor、有效角色／Self／Branch／Department 範圍、來源種類與全部篩選；換角色／範圍或混用三種視圖 token 拒絕。 | I | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 | PASS：原路由 401／403／公司及 Self、續頁換 actor／角色及混用 token 400；Branch／Department 由共用 `RequireScopeAsync` 既有測試覆蓋 |
| BI-PUR-MOVE-FREEZE-004 | 部分結果／錯誤 | 倒填新提交只入新 manifest；舊頁及按幣別全集合計不變。篡改／篩選不符回 400、缺失／過期回 409；損壞 JSON／SHA 拒絕，保存失敗不發 token。 | I | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 | PASS：真實 SQL／HTTP 倒填、篡改、變篩選、過期及 SHA 損壞；保存失敗不發 token 由交易提交後簽發順序保證，未注入故障 |
| BI-PUR-MOVE-FREEZE-005 | 檔案／畫面 | 本單元沒有批次操作或檔案；前端、三語錯誤呈現與凍結匯出屬 WU-BI-002c。 | E | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 | N/A |

## WU-FI-009b1 BI statement facade scenarios

Categories per `myerp-test-scenarios`. U=controller unit with mocked FI contract, I=real SQL and authorized HTTP. Pages and Playwright are WU-FI-009b2/009b3.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-STMT-001 | Normal | `client-statement` without `manifestId` captures through `IFinanceCustomerStatementSource` and returns FI's page unchanged; with `manifestId` rereads the same saved set (identical JSON, no new manifest). | U,I | REQ_F4116.4.4 | PASS：U `BI_STMT_001`；I `BI_STMT_HTTP_001`（同 JSON 重讀、manifest 只 1 筆） |
| BI-STMT-002 | Normal | `supplier-statement` does the same through `IFinanceSupplierStatementSource`; Posted payable line, charges and closing equal FI. | U,I | REQ_F4116.4.5 | PASS：U `BI_STMT_002`；I `BI_STMT_HTTP_002`（Posted payable 100、404 透傳） |
| BI-STMT-003 | Boundary | First request asking page ≠ 1 or pageSize ≠ FI first-page size captures once, then reads that page from the new manifest; page 0 / pageSize 201 and 0 partner / 367-day range return FI's 400 without BI fallback. | U,I | REQ_F4116.4.4, REQ_F4116.4.5 | PASS：U 首頁外頁 2 例、非法 page／pageSize 3 例於 capture 前拒絕；I pageSize=201 400 且不留 manifest |
| BI-STMT-004 | Permission | Anonymous 401; BI VIEW only 403; FI STATEMENT.VIEW only 403; other company 403; export additionally needs BI EXPORT (VIEW+FI without EXPORT 403). Rechecked on every request. | U,I | REQ_F4116.4.4, REQ_F4116.4.5 | PASS：U 四個 action 權限及 8 狀態屬性；I 401、BI-only／FI-only／他公司 403、無 EXPORT 403、AR 授權讀 AP 403 |
| BI-STMT-005 | Conflict | Saved manifest reread with changed range or by another actor returns FI's 409 `FI.STATEMENT.MANIFEST_INVALID`; export with that manifest also 409 and writes no CSV. | I | REQ_F4116.4.4, REQ_F4116.4.5 | PASS：I 換日期重讀及匯出均 409 `FI.STATEMENT.MANIFEST_INVALID`，匯出不回 CSV |
| BI-STMT-006 | File | Export with `manifestId` streams UTF-8 BOM CSV (text localized since 009b4, see BI-STMT-009): header, opening, every saved line in FI order, `Closing`, base currency on each row; text cells formula-safe; `X-Export-Row-Count` and `X-Statement-Manifest-Id` headers. Empty statement yields Opening and Closing only. | U,I | REQ_F4116.4.4, REQ_F4116.4.5 | PASS：U 201 行兩頁、公式安全、空集合；I 客戶及供應商真實 CSV 4 行 |
| BI-STMT-007 | File/Error | Export without `manifestId` 400; total lines above 10,000 422 `BI.STATEMENT.EXPORT_TOO_LARGE` before any byte; page reporting a different manifest/total or short line set 422 `BI.STATEMENT.SOURCE_INCONSISTENT` with no partial file. | U | REQ_F4116.4.4, REQ_F4116.4.5 | PASS：U 缺 manifest 400、10,001 行 422、換 manifest／短頁 422 均無輸出；I 缺 manifest 400 |
| BI-STMT-008 | Partial/State/Relation | Not applicable: read-only, no batch; Posted-only, draft exclusion and partner existence (404) are FI owner rules covered by FI_STMT tests and passed through unchanged. | — | REQ_F4116.4.4, REQ_F4116.4.5 | N/A |
| BI-STMT-009 | i18n/File | Export follows `Accept-Language`: none/zh-Hant → 列類型…／期初餘額／異動／期末餘額 and 應收／貸項／收款核銷; zh-CN/zh-Hans → simplified; en → Row type…／Opening balance／Movement／Closing balance and Charge／Credit／Collection applied; supplier → 應付／付款核銷 (Payable／Payment applied); unknown kind kept as formula-safe code; `Content-Language` echoed; row-count and manifest headers and all values identical across languages. Frontend export check accepts localized files by row count and still rejects a missing closing row. | U,I,F | REQ_F4116.4.4, REQ_F4116.4.5 | PASS：U `BI_STMT_009_*` 8 例（客戶四語言、供應商三語言、表頭唯一且公式安全）；I `BI_STMT_HTTP_001` 無標頭／zh-CN／en 同一 manifest 值相同、`BI_STMT_HTTP_002` en／zh-Hans；F Vitest BI-STMT-UI-013 |

## WU-FI-009b2 client statement page scenarios (interface 6.15)

Categories per `myerp-test-scenarios`. U = Vitest `src/app/pages/bi/client-statement.page.spec.ts`; E = mocked-API Playwright `tests/e2e/specs/bi-client-statement.spec.ts` (screenshots `tests/qa/BI/screenshots/7.20-*`). Real-API E2E for both statements belongs to WU-FI-009b3.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-STMT-UI-001 | Normal | First load sends customerId/from/through/page=1/pageSize=50 without manifestId; shows customer, currency, cutoff and expiry with server offset, exact 19,4 opening/closing (no double rounding), translated movement kinds in FI order. | U,E | REQ_F4116.4.4 | PASS：U 001、E E2E-001 |
| BI-STMT-UI-002 | Normal | Page 2 rereads with the returned manifestId and unchanged criteria. | U | REQ_F4116.4.4 | PASS |
| BI-STMT-UI-003 | Boundary/Validation | No customer, 367-day range, through < from, impossible date → inline reason, no request; 366 days (leap year) accepted. | U,E | REQ_F4116.4.4 | PASS：U 003、E E2E-002 validation |
| BI-STMT-UI-004 | Conflict | 409 on reread or export hides the old summary/lines, table says no statement, "Load again" captures without manifestId and clears the error. | U,E | REQ_F4116.4.4 | PASS：U 004/010、E E2E-002 |
| BI-STMT-UI-005 | Error | 404, 422 incomplete, 400, 403, 500 with trace, network: named error, no statement, no success notice. | U,E | REQ_F4116.4.4 | PASS：U 005、E E2E-003 |
| BI-STMT-UI-006 | Boundary | Empty period shows "closing equals opening" explanation and zero lines. | U,E | REQ_F4116.4.4 | PASS |
| BI-STMT-UI-007 | Conflict | Changing customer/dates/company/grant cancels the in-flight capture and clears the shown statement. | U | REQ_F4116.4.4 | PASS |
| BI-STMT-UI-008 | Permission | Without BI EXPORT: export disabled with reason; BI VIEW without FI AR.STATEMENT.VIEW → /forbidden with no API call. | U,E | REQ_F4116.4.4 | PASS：U 008、E E2E-004/005 |
| BI-STMT-UI-009 | File | Export uses the viewed manifestId; downloads client-statement-<id>.csv only when manifest header matches and rows = count + 2; mismatch → "incomplete, nothing downloaded". | U,E | REQ_F4116.4.4 | PASS：U 009/012、E E2E-001 |
| BI-STMT-UI-010 | File/Error | Export 422 too large and 409 name the reason and download nothing. | U | REQ_F4116.4.4 | PASS |
| BI-STMT-UI-011 | i18n/Theme | zh-Hant, zh-Hans, en labels and movement kinds; export notice follows a later language switch; light/dark screenshots reviewed. | U,E | REQ_F4116.4.4 | PASS |
| BI-STMT-UI-012 | Partial/State/Relation | Not applicable: read-only, no batch or document status; customer existence is FI's 404 (covered in 005). | — | REQ_F4116.4.4 | N/A |

## WU-FI-009b3 supplier statement page scenarios (interface 6.16)

Categories per `myerp-test-scenarios`. U = Vitest `src/app/pages/bi/supplier-statement.page.spec.ts` (shared helpers also in client spec 012); E = mocked-API Playwright `tests/e2e/specs/bi-supplier-statement.spec.ts` (screenshots `7.21-*`); R = real API + SQL read-back `tests/e2e/specs/real-api-bi-statements.spec.ts`.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-SSTMT-UI-001 | Normal | First load sends supplierId (never customerId) without manifestId; shows supplier, payables, signed payments applied, closing, Payable/Payment applied lines, no credits row; picker titled "Choose supplier". | U,E | REQ_F4116.4.5 | PASS：U 001、E E2E-001 |
| BI-SSTMT-UI-002 | Normal/File | Page 2 and export reuse manifestId with supplierId; downloads supplier-statement-<id>.csv only on header/row-count match. | U,E | REQ_F4116.4.5 | PASS：U 002、E E2E-001 |
| BI-SSTMT-UI-003 | Validation/Error | No supplier → "Choose a supplier first." with no request; 404 says the supplier (not customer) was not found; no statement shown. | U,E | REQ_F4116.4.5 | PASS：U 003、E E2E-002 |
| BI-SSTMT-UI-004 | Permission | Client export grant does not enable supplier export (disabled with supplier reason); supplier user sees no client menu; BI VIEW without FI AP.STATEMENT.VIEW (even with AR) → /forbidden, no API call. | U,E | REQ_F4116.4.5 | PASS：U 004、E E2E-003/004 |
| BI-SSTMT-UI-005 | Boundary | Unknown movement kind is shown as sent (not hidden); same page is not refetched. Empty period explains closing = opening. | U,E | REQ_F4116.4.5 | PASS：U 005、E E2E-002 |
| BI-SSTMT-UI-006 | Conflict | 409 on export hides the summary, "Load again" captures a new manifest and clears the error. | E | REQ_F4116.4.5 | PASS：E E2E-002 |
| BI-SSTMT-UI-007 | i18n/Theme | zh-Hant, zh-Hans, en titles, prompt and movement kinds; light/dark screenshots reviewed (UX P2 summary sign fixed). | U,E | REQ_F4116.4.5 | PASS：U 006、E E2E-001 |
| BI-SSTMT-UI-008 | Partial/State/Relation | Not applicable: read-only, no batch or document status; supplier existence is FI's 404 (003). | — | REQ_F4116.4.5 | N/A |
| BI-SSTMT-REAL-001 | Normal (real) | manager opens client statement from the menu, loads the first customer 2026-01-01～2026-12-10; ar_statement_manifest row (kind Customer, partner, company TW01, dates) matches the screen currency and line count; shown opening + charges + credits + allocations = closing; export names the same manifest. | R | REQ_F4116.4.4 | PASS 2026-12-10 |
| BI-SSTMT-REAL-002 | Normal (real) | Same for supplier statement (kind Supplier, no credits row); demo supplier with 14 Posted lines. | R | REQ_F4116.4.5 | PASS 2026-12-10 |

## WU-BI-002c6a purchase report frozen CSV export (REQ_F4116.1.2–4, ADR-267)

| Test Case ID | Category | Scenario | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-PUR-EXP-001 | Normal | Detail export reopens the viewed source set, follows nextToken across pages in owner order, writes 16 translated columns, formula-safe names, blank deleted MD names and blank receipt amounts, then one total row per currency; headers, filename and row count. | U | PASS `BiPurchaseReportExportTests` | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-002 | Normal | By-product and by-supplier exports: zh-Hant default and zh-Hans titles, quoted comma text, formula-safe names, per-currency total rows not summed across currencies. | U | PASS | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-003 | Boundary | Missing/blank sourceSetToken, a continuationToken, or page 2 → 400 on all three routes before any owner read. | U,I | PASS (U four rows; I missing token 400 with errorCode) | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-004 | Boundary | 10,001 rows → 422 `BI.REPORT.EXPORT_TOO_LARGE` after one read and no byte. Above 500 owner reads (pageSize 1 × 501, 19 × 9,501) → same 422. 20 × 10,000 is allowed. | U | PASS | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-005 | Duplicate/conflict | A second page with changed totals, total count, source set, dates or page number, a short page, an extra or a missing continuation → 422 `BI.REPORT.SOURCE_INCONSISTENT` and no partial file. | U | PASS (8 cases) | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-006 | Permission | Every export action carries BI VIEW, BI EXPORT and PUR VIEW and documents 200/400/401/403/409/422/500. Real HTTP: anonymous 401, BI VIEW + PUR VIEW without EXPORT 403, another actor's source set 400, changed page size with the token 400. | U,I | PASS | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-007 | Partial result | Empty source set: header only, row count 0, no total rows. | U | PASS | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-008 | File | All three languages have distinct, formula-safe titles for each view and distinct source-type/status/total wording; unknown codes are written formula-safe. | U | PASS | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-009 | Normal/read-only | Real SQL/HTTP: view detail at pageSize 1, commit a backdated order, export all three views in en → BOM, text/csv, Content-Language, 2 rows (not 3), TWD and USD totals with saved scale; default language zh-Hant wording; PUR rows/versions unchanged. | I | PASS `BI_PUR_EXP_009` (PurchaseMovementReportHttpTests 4/4) | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-010 | State/relation | Draft/Pending/Cancelled exclusion and saved MD identity are the owner's (BI-OPS-015/016 via BI-PUR-MOVE tests); the export only copies the saved rows. | - | N/A (owner-covered) | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-EXP-011 | Error/UI | 409 expiry, network failure and translated UI outcomes belong to the BI page. | U,E | DONE 2026-12-11T02:14:25+08:00 WU-BI-002c7a (BI-PUR-UI-008／009／010, E2E-002) | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |

Traceability: REQ_F4116.1.2–4 → BR-BI-037 → BI-PUR-EXP-001–011; BI-OPS-018 PUR part done (SD c6b, INV c6c).

## WU-BI-002c6b sales report frozen CSV export (REQ_F4116.2.2–4, ADR-268)

| Test Case ID | Category | Scenario | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-EXP-001 | Normal | Detail export follows nextToken across two pages; four source types translated; formula-safe and blank customer names; blank outbound amounts; ordered/returned/invoiced total rows per currency (zero rows kept); headers, filename, row count. | U | PASS `BiSalesReportExportTests` | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-002 | Normal | By-product (zh-Hant default) and by-client (zh-CN → zh-Hans): 20/16 columns, quoted comma text, formula-safe names, one nine-amount total row per currency. | U | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-003 | Boundary | Missing/blank sourceSetToken, continuationToken or page 3 → 400 on all three routes, no owner read. | U,I | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-004 | Boundary | 10,001 rows → 422 `BI.REPORT.EXPORT_TOO_LARGE` after one read, no byte (500-read cap is shared code, BI-PUR-EXP-004). | U | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-005 | Duplicate/conflict | Second page with changed invoiced total, delivery count, total count, source set, through date or page number, a short page or extra continuation → 422 `BI.REPORT.SOURCE_INCONSISTENT`; summary pages checked the same way. | U | PASS (9 cases) | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-006 | Permission | Each action carries BI VIEW + BI EXPORT + SAL VIEW and documents 200/400/401/403/409/422/500; permission registered. Real HTTP: anonymous 401, no EXPORT 403 (all three routes), another actor's set 400, changed page size 400. | U,I | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-007 | Partial result | Empty set in zh-TW: zh-Hant header only, row count 0, no total rows. | U | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-008 | File | Three languages: distinct formula-safe titles per view, distinct source-type and total wording; unknown type formula-safe. | U | PASS | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-009 | Normal/read-only | Real SQL/HTTP: view detail at pageSize 1, commit another order, export in en → BOM, text/csv, 2 rows (not 3), USD 33 and EUR 44 ordered totals, formula-safe customer; default zh-Hant wording; SD saved versions unchanged. Summary exports return the same status as SD's summary for the same set. | I | PASS `BI_SD_EXP_009` | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-010 | State/relation | Status/date inclusion and saved MD identity are SD-owned (BI-SD-MOVE-001/002); export copies saved rows. | - | N/A (owner-covered) | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-011 | Error/UI | 409 expiry, network failure, translated UI outcomes. | U,E | DONE 2026-12-11T05:39:55+08:00 WU-BI-002c7b (BI-SD-UI-008／009／010, E2E-002) | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-EXP-012 | Normal (real) | Saved two-currency product and client summaries both export two rows plus two currency totals; original EUR 44 and USD 33 gross persist after a later USD order. BI CSV row counts, owner HTTP 200 and export permission agree. | I | PASS: `BI_SD_EXP_009` enhanced in WU-BI-SD-GROUPBY-P1, real SQL/HTTP 1/1. | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

WU-BI-SD-GROUPBY-P1 scenario inventory (REQ_F4116.2.3–4; myerp-test-scenarios): normal and full-set totals `BI_SD_PERF_021` (I); case-sensitive currency and per-view group counts `BI_SD_PERF_023` (I); numeric page boundaries and legacy JSON `BI_SD_PERF_017/021/022` (I); duplicate/conflict and frozen continuation `BI_SD_FREEZE_008/014` (I); partial result and source integrity `BI_SD_PERF_011` (I); permission, company and actor scope `BI_SD_EXP_009` and owner cases (I); state and relation (saved rows only, late order excluded) `BI_SD_EXP_009` (I); error 400/403/409/422/500 and UI feedback are covered by BI-SD-EXP-003–011 (U/E); file CSV data, totals and no partial output `BI_SD_EXP_009/012` (I). Import file cases do not apply to a read-only report.

Traceability: REQ_F4116.2.2–4 → BR-BI-037, BR-BI-038 → BI-SD-EXP-001–012; BI-OPS-018 SD part done (INV c6c).

## WU-BI-002c6c inventory report frozen CSV export (REQ_F4116.3.1–3, ADR-269)

| Test Case ID | Category | Scenario | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| BI-INV-EXP-001 | Normal | Detail export follows nextToken across two pages in owner order; source types translated (transfer both legs), unknown `=CMD` type formula-safe, blank location, local posted time; headers, filename, row count. | U | PASS `BiInventoryReportExportTests` | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-002 | Normal | Balance (zh-Hant default, negative closing 是/否, blank location) and summary (zh-CN → zh-Hans, 入库/出库, 0.000001 quantity kept); no total row. | U | PASS | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-003 | Boundary | Missing/blank sourceSetToken, continuationToken or page 3 → 400 on all three routes, no owner read. | U,I | PASS | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-004 | Boundary | 10,001 rows → 422 `BI.REPORT.EXPORT_TOO_LARGE` after one read, no byte (500-read cap is shared code, BI-PUR-EXP-004). | U | PASS | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-005 | Duplicate/conflict | Second page with changed source-row/opening/inbound/negative count, total count, source set, through date or page number, a short page or extra continuation → 422 `BI.REPORT.SOURCE_INCONSISTENT`; balance and summary pages checked the same way. | U | PASS (10 + 2 cases) | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-006 | Permission | Each action carries BI VIEW + BI EXPORT + INV VIEW and documents 200/400/401/403/409/422/500; permission registered. Real HTTP: anonymous 401, no EXPORT 403 (all three routes), another actor's set 400, changed page size 400. | U,I | PASS | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-007 | Partial result | Empty set in zh-TW: zh-Hant header only, row count 0. | U | PASS | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-008 | File | Three languages: distinct formula-safe titles per view; eleven source types distinct and translated; directions and yes/no distinct; unknown codes formula-safe. | U | PASS | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-009 | Normal/read-only | Real SQL/HTTP: view detail at pageSize 1, post another movement, export in en → BOM, text/csv, 3 rows (not 4), both transfer legs, unknown source code kept; balance zh-Hant 2 rows (A 5+1.25−2=4.25, B 2) with no total row; summary zh-Hans counts sum to 3; no new `inv_report_manifest` row. | I | PASS `BI_INV_EXP_009` | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-010 | State/relation | Opening, status/date inclusion and historical MD IDs are INV-owned (BI-INV-FREEZE-001/004/006); export copies saved rows. | - | N/A (owner-covered) | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-EXP-011 | Error/UI | 409 expiry, network failure, translated UI outcomes, ID → name display. | E | TODO 002c7c | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |

BI-INV-FREEZE-008: API export DONE 2026-12-11T01:58:53+08:00 (BI-INV-EXP-001–009); import N/A; UI part in 002c7.

Traceability: REQ_F4116.3.1–3 → BR-BI-037, BR-BI-039 → BI-INV-EXP-001–011; BI-OPS-018 PUR/SD/INV API parts done (UI 002c7).

## WU-BI-002c7a Purchase report page (interfaces 6.2–6.4, 2026-12-11T02:14:25+08:00)

Scenario categories (myerp-test-scenarios): normal, boundary, conflict, partial, permission, state, relation, error, file. Unit `src/frontend/src/app/pages/bi/purchase-report.page.spec.ts` 14/14; mocked Playwright `tests/e2e/specs/bi-purchase-report.spec.ts` 2/2 with screenshots `tests/qa/BI/screenshots/7.2-*`.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-PUR-UI-001 | Normal | Fresh capture (no token) shows period, cutoff, order/receipt/return counts, per-currency order totals as exact decimal text, translated source type/status; receipt/return amounts show "—" (not 0); deleted MD reference shows `#id`. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-002 | Boundary | Empty dates, > 366 days, through < from: inline reason, no request. | U,E | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-003 | Relation | Switching view reopens the same saved set with `sourceSetToken`, page 1; before any read no request. | U,E | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-004 | Boundary | Next follows the view `nextToken` (page N); Previous rereads page N−1 with the stored token or page 1 with `sourceSetToken`; never a fresh capture. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-005 | File | Export sends the viewed `sourceSetToken` + same filters/page size; download only when data rows = `X-Export-Row-Count` + currency total rows; success names rows and currencies. | U,E | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-006 | File | Short/unclosed file or missing header: no download, "incomplete" error. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-007 | Permission | Without `BI.PURCHASE_REPORT.EXPORT` the button is disabled with a visible reason; route guard needs BI and PUR VIEW. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-008 | Conflict | 409 expired set hides the old page and "Run again" captures fresh with the same criteria. | U,E | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-009 | Error | 400 rejected token → stale message + rerun; 403 permission denied (no rerun); 500 shows trace ID. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-010 | Error | Export 422 EXPORT_TOO_LARGE / SOURCE_INCONSISTENT named, nothing downloaded; inconsistent offers rerun. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-011 | Normal | Optional supplier/material picker IDs sent; changing a filter clears the shown report. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-012 | Partial | Empty set: "no rows" and "no order amounts"; export disabled (no header-only file). | U,E | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-013 | State | zh-Hant / zh-Hans / en labels; light/dark screenshots. | U,E | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-014 | Boundary | Decimal text parsing beyond double precision, file name, export row check helpers. | U | DONE | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-015 | State | Not applicable: read-only report has no draft/approve/post actions. | - | N/A | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| BI-PUR-UI-016 | Real data | Real-API Playwright (screen ↔ saved PUR rows) not in this unit; owner/facade data already asserted by BI_PUR_EXP_009 real SQL/HTTP. | E | TODO (with 002c7b/c real-API run) | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |

## WU-BI-002c7b Sales report page (interfaces 6.6–6.8, 2026-12-11T05:39:55+08:00)

Scenario categories (myerp-test-scenarios): normal, boundary, conflict, partial, permission, state, relation, error, file. Unit `src/frontend/src/app/pages/bi/sales-report.page.spec.ts` 14/14; mocked Playwright `tests/e2e/specs/bi-sales-report.spec.ts` 2/2 (BI-SD-UI-E2E-001／002) with screenshots `tests/qa/BI/screenshots/7.6-*`.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-SD-UI-001 | Normal | Fresh capture shows period, cutoff, order/outbound/return/invoice line counts, per-currency ordered/returned/invoiced net/tax/gross as exact decimal text, translated source type; outbound amounts show "—" (not 0); deleted MD reference shows `#id`. | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-002 | Boundary | Empty dates, > 366 days, through < from: inline reason, no request. | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-003 | Relation | Switching view reopens the same saved set with `sourceSetToken`, page 1; before any read no request. | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-004 | Boundary | Next follows the view `nextToken`; Previous rereads stored token or page 1 with `sourceSetToken`; never a fresh capture. | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-005 | File | Detail export downloads only when data rows = `X-Export-Row-Count` + 3 total rows per currency (ordered/returned/invoiced, ADR-268). | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-006 | File | Detail file with one total row per currency rejected; summaries need exactly one per currency (E2E by-client export). | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-007 | Permission | Without `BI.SALES_REPORT.EXPORT` the button is disabled with a visible reason; route guard needs BI and SAL VIEW. | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-008 | Conflict | 409 expired set hides the old page and "Run again" captures fresh with the same criteria. | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-009 | Error | 400 rejected token → stale + rerun; 403 permission denied; 500 shows trace ID. | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-010 | Error | Export 422 EXPORT_TOO_LARGE / SOURCE_INCONSISTENT named, nothing downloaded; inconsistent offers rerun. | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-011 | Normal | Optional customer/product picker IDs sent; changing a filter clears the shown report. | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-012 | Partial | Empty set: "no rows" and "no amounts"; export disabled. | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-013 | State | zh-Hant / zh-Hans / en labels; unknown source type shown as sent; light/dark screenshots. | U,E | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-014 | Boundary | Decimal text parsing beyond double precision, file name, total rows per view, export row check helpers. | U | DONE | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-015 | State | Not applicable: read-only report has no draft/approve/post actions. | - | N/A | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| BI-SD-UI-016 | Real data | Real-API Playwright (screen ↔ saved SD rows); summary views blocked by SD currency GROUP BY defect (sprint order 6, with BI-SD-EXP-012). | E | TODO (order 6) | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

## WU-BI-002c7c Inventory report page (interfaces 6.9–6.11, 2026-12-11T05:53:50+08:00)

Scenario categories (myerp-test-scenarios): normal, boundary, conflict, partial, permission, state, relation, error, file. Unit `src/frontend/src/app/pages/bi/inventory-report.page.spec.ts` 14/14; mocked Playwright `tests/e2e/specs/bi-inventory-report.spec.ts` 2/2 (BI-INV-UI-E2E-001／002) with screenshots `tests/qa/BI/screenshots/7.14-*` (16, viewed).

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-INV-UI-001 | Normal | Fresh capture (balance view) shows period, cutoff, opening/movement/in/out counts, keys with negative count; MD names; exact base-unit quantities beyond double precision; negative closing in error color with label; no-location "—"; inactive/unknown item shows `#id`; locations loaded only for warehouses with a location row. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-002 | Boundary | Empty dates, > 366 days, through < from: inline reason, no request. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-003 | Relation | Switching view reopens the same saved set with `sourceSetToken`; transfer legs both shown; source type and direction translated; names load once per company. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-004 | Boundary | Next follows the view `nextToken`; Previous rereads stored token or page 1 with `sourceSetToken`; never a fresh capture. | U | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-005 | File | Export downloads only when data rows = `X-Export-Row-Count` (no total row, ADR-269); file name `<view>-<from>-<through>.csv`. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-006 | File | Extra (total) row or missing count header rejected; nothing downloaded. | U | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-007 | Permission | Without `BI.INVENTORY_REPORT.EXPORT` the button is disabled with a visible reason; route guard needs BI and INV VIEW. | U | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-008 | Conflict | 409 `INV.REPORT.MANIFEST_EXPIRED` hides the old page; "Run again" captures fresh with the same criteria. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-009 | Error | 400 → stale + rerun; 403 denied, no rerun; 500 trace ID; 422 `INV.REPORT.SOURCE_LIMIT` and `SOURCE_INCOMPLETE` named. | U | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-010 | Error | Export 422 EXPORT_TOO_LARGE / SOURCE_INCONSISTENT named, nothing downloaded, viewed page kept; inconsistent offers rerun. | U | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-011 | Normal/state | Item, warehouse, location IDs sent; location disabled with a reason until a warehouse is chosen; clearing the warehouse clears the location and the shown report. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-012 | Partial | Empty set: balance and movement views state their own reason; export disabled. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-013 | State | zh-Hant / zh-Hans / en labels; unknown source type and direction shown as sent; name lookup failure keeps IDs with a note; light/dark screenshots. | U,E | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-014 | Boundary | Decimal text parsing (incl. negative), file name, export row check helpers. | U | DONE | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-015 | State | Not applicable: read-only report has no draft/approve/post actions. | - | N/A | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| BI-INV-UI-016 | Real data | Real-API Playwright (screen ↔ saved INV rows) not in this unit; owner/facade data asserted by BI_INV_FREEZE_005 and BI_INV_EXP_009 real SQL/HTTP. Run with the BI real-API E2E (BI-PUR-UI-016, BI-SD-UI-016). | E | TODO | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |

Traceability: REQ_F4116.3.1–3 → REQ_IO_A6.9.1–8 → BI-INV-UI-001～016; BI-INV-FREEZE-005/007/008 UI parts and BI-OPS-006 E (mocked) covered here.

## WU-BI-002c7e1 Purchase order tracking page (interface 6.1, 2026-12-11T06:05:17+08:00)

Scenario categories (myerp-test-scenarios): normal, boundary, conflict, partial, permission, state, relation, error, file. Unit `src/frontend/src/app/pages/bi/purchase-order-tracking.page.spec.ts` 10/10; mocked Playwright `tests/e2e/specs/bi-purchase-order-tracking.spec.ts` 2/2 with screenshots `tests/qa/BI/screenshots/7.1-*`. The PUR tracking set has no shareable `sourceSetToken`: page 1 is the capture, later pages follow `nextToken`.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-POT-UI-001 | Normal | Fresh capture (no token) shows period, cutoff, full-set line/open/cancelled counts, translated status, exact base-unit quantities beyond double precision, separate Posted received / Posted returned / pending receipt / open; deleted MD reference shows `#id`; null gross shows "—". | U,E | DONE | REQ_F4116.1.1 |
| BI-POT-UI-002 | Boundary | Empty dates, > 366 days, through < from: inline reason, no request. | U,E | DONE | REQ_F4116.1.1 |
| BI-POT-UI-003 | Normal | Optional supplier/material IDs and `openOnly=true` sent only when chosen; changing any filter (incl. open only) clears the shown report. | U | DONE | REQ_F4116.1.1 |
| BI-POT-UI-004 | Boundary | Next sends `continuationToken` + page N with unchanged filters; Previous to page N−1 > 1 rereads its stored token; Previous to page 1 shows the kept capture page with no request (never a fresh capture). | U | DONE | REQ_F4116.1.1 |
| BI-POT-UI-005 | Partial | Empty set: "no lines" message; with open only, the open-only reason. | U,E | DONE | REQ_F4116.1.1 |
| BI-POT-UI-006 | Conflict | 409 `PUR.REPORT.MANIFEST_EXPIRED` on a continuation hides the old page; "Run again" captures fresh with the same criteria. | U,E | DONE | REQ_F4116.1.1 |
| BI-POT-UI-007 | Error | 400 rejected token → stale + rerun; 403 denied, no rerun; 500 shows trace ID. | U | DONE | REQ_F4116.1.1 |
| BI-POT-UI-008 | Permission | Route guard needs `BI.PURCHASE_REPORT.VIEW` and `PUR.REPORT.VIEW`; menu entry needs BI VIEW (company/grant change clears the report via the same effect as c7a). | U | DONE | REQ_F4116.1.1 |
| BI-POT-UI-009 | File | Before a report is loaded, export is disabled with a visible empty-data reason; without BI EXPORT it is disabled with a permission reason. The same-set export contract is BI-TRACK-EXP-001～008. | U,E | DONE (UI gate; export scenarios BI-TRACK-EXP DONE) | REQ_F4116.1.1 |
| BI-POT-UI-010 | State | zh-Hant / zh-Hans / en labels; unknown status shown as sent; cancelled rows de-emphasized; light/dark screenshots. | U,E | DONE | REQ_F4116.1.1 |
| BI-POT-UI-011 | State | Not applicable: read-only report has no draft/approve/post actions. | - | N/A | REQ_F4116.1.1 |
| BI-POT-UI-012 | Relation | Not applicable: no write, nothing is referenced or deleted; deleted MD references covered by 001. | - | N/A | REQ_F4116.1.1 |
| BI-POT-UI-013 | Real data | Real-API Playwright (screen ↔ saved PUR rows) runs with the BI real-API E2E (BI-PUR-UI-016); owner/facade data asserted by BI-PUR-TRACK-001 and WU-BI-002c1 real SQL/HTTP. | E | TODO | REQ_F4116.1.1 |

Traceability: REQ_F4116.1.1 → REQ_IO_A6.1.1–7 → BI-POT-UI-001～013.

## WU-BI-002c7e2 Sales order tracking page (interface 6.5, 2026-12-11T06:11:44+08:00)

Scenario categories (myerp-test-scenarios): normal, boundary, conflict, partial, permission, state, relation, error, file. Unit `src/frontend/src/app/pages/bi/sales-order-tracking.page.spec.ts` 10/10; mocked Playwright `tests/e2e/specs/bi-sales-order-tracking.spec.ts` 2/2 with screenshots `tests/qa/BI/screenshots/7.5-*`. The SD tracking set has no shareable `sourceSetToken`: page 1 is the capture, later pages follow `nextToken`.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-SOT-UI-001 | Normal | Fresh capture shows period, cutoff, full-set line/open/cancelled counts, translated status, exact base-unit quantities beyond double precision in separate columns (ordered, Posted delivered, Posted returned, pending delivery, Posted invoiced, open); deleted MD reference shows `#id`; null gross shows "—". | U,E | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-002 | Boundary | Empty dates, > 366 days, through < from: inline reason, no request. | U,E | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-003 | Normal | Optional customerId/itemId and `openOnly=true` sent only when chosen; changing a filter clears the shown report. | U | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-004 | Boundary | Next sends `continuationToken` + page N; Previous to page N−1 > 1 rereads its stored token; Previous to page 1 shows the kept capture with no request. | U,E | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-005 | Partial | Empty set message; open-only reason when filtered. | U,E | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-006 | Conflict | 409 `SAL.REPORT.MANIFEST_EXPIRED` on a continuation hides the old page; "Run again" captures fresh with the same criteria. | U,E | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-007 | Error | 400 rejected token → stale + rerun; 403 denied, no rerun; 500 shows trace ID. | U | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-008 | Permission | Route guard needs `BI.SALES_REPORT.VIEW` and `SAL.REPORT.VIEW`; menu entry needs BI VIEW; company/grant change clears the report. | U | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-009 | File | Before a report is loaded, export is disabled with a visible empty-data reason; without BI EXPORT it is disabled with a permission reason. The same-set export contract is BI-TRACK-EXP-001～008. | U,E | DONE (UI gate; export scenarios BI-TRACK-EXP DONE) | REQ_F4116.2.1 |
| BI-SOT-UI-010 | State | zh-Hant / zh-Hans / en; unknown status shown as sent; cancelled rows de-emphasized; light/dark screenshots. | U,E | DONE | REQ_F4116.2.1 |
| BI-SOT-UI-011 | State | Not applicable: read-only report has no draft/approve/post actions. | - | N/A | REQ_F4116.2.1 |
| BI-SOT-UI-012 | Relation | Not applicable: no write; deleted MD references covered by 001. | - | N/A | REQ_F4116.2.1 |
| BI-SOT-UI-013 | Real data | Real-API Playwright (screen ↔ saved SD rows) runs with the BI real-API E2E (BI-SD-UI-016, BI-POT-UI-013); owner/facade data asserted by WU-BI-002a5d2 and WU-BI-002c3 real SQL/HTTP. | E | TODO | REQ_F4116.2.1 |

Traceability: REQ_F4116.2.1 → REQ_IO_A6.5.1–7 → BI-SOT-UI-001～013.

## WU-BI-002c6d Tracking frozen CSV (ADR-281)

Covered by WU-BI-002c6d-T (2026-12-25): unit `BiOrderTrackingExportTests` (22, both BI controllers with a mocked owner source and real export audit), integration `BI_TRACK_EXP_PurchaseExport…` / `BI_TRACK_EXP_SalesExport…` (real SQL + authorised HTTP through the BI routes and owner manifests), frontend `order-tracking-export.page.spec.ts` (20, both pages) and mocked E2E `bi-order-tracking-export.spec.ts` (4, both pages). No product defect was found.

| Test Case ID | Category | Scenario and acceptance | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| BI-TRACK-EXP-001 | Normal | Page 1 returns a first-page sourceSetToken; a later Posted movement does not alter the exported old set. CSV rows, saved totals and UI row count agree. | I,E | DONE (later Posted receipt and new orders excluded; export from page 2 sends page 1's token) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-002 | Boundary | Empty and one-page sets still have a token; UI disables empty export with a reason; 10,000 rows and 500 pages are accepted, the next row/page is 422 before bytes. Date span 366 days including leap day is accepted; 367 and malformed dates are 400. | U,I,E | DONE (empty and no-token disabled with reasons; 10,000 rows/500 pages accepted, 10,001 rows and 501 pages 422 before bytes; 366 days with 29 Feb accepted, 367 days and 2028-02-30 are 400) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-003 | Duplicate/conflict | Repeating one export returns the same rows; mismatched actor/filter/pageSize or both source and continuation tokens returns 400. Expired or corrupt owner manifest returns 409. Changed totals, row count, page sequence or set token returns 422 without a file. | U,I | DONE (repeat export byte-identical; other actor, changed filter/page size/from, both tokens, page 2, missing or tampered token 400; expired 409; changed totals/count/set/page/next/period 422 without file or audit) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-004 | Partial result | Export is atomic: partial page failure, all failed and zero-row cases never report a successful download. Partial success/skip does not apply because this read-only export does not mutate individual rows. | U,E | DONE (owner failure on a later page, short/unclosed/no-count/header-only files: no download, no success notice) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-005 | Permission | Missing BI VIEW, BI EXPORT or owner VIEW is 403; anonymous 401. Cross-company or out-of-scope token cannot reveal rows, and each page rechecks current SYS scope. | I,E | DONE (missing BI VIEW, BI EXPORT or owner VIEW 403; anonymous 401; foreign company 403; narrowed scope 400; UI disabled with reason) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-006 | State/relation | Only Approved/Cancelled order lines appear; Draft/Pending/Rejected are excluded by owner. Soft-deleted historical MD references use saved identity; no business row is modified. Deletion/stop actions are not applicable to a read-only export. | I | DONE (Draft/Pending/Rejected, deleted and foreign orders excluded; owner rows and saved versions unchanged; MD saved identity is the owner manifest row covered by owner tests) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-007 | Error | UI names 400, 409, 422 size/inconsistency, 500 with trace ID, network timeout and permission loss; failure has no success notice or downloaded file. | U,E | DONE (400/409 discard with rerun, 422 too large/inconsistent, 403, 500 with trace ID, network timeout, filter change cancels export; no file) | REQ_F4116.1.5, REQ_F4116.2.5 |
| BI-TRACK-EXP-008 | File | Three languages have distinct headings; dates ISO, exact decimal text and formula-safe codes/names; UTF-8 BOM, row-count header and actual CSV rows agree, including quoted commas/newlines. Upload format, excess columns and invalid input encoding are not applicable: no upload endpoint. | U,I,E | DONE (three languages, ISO dates, decimal text, formula-safe quoted comma/line break, UTF-8 BOM, X-Export-Row-Count equals rows, audit rowCount) | REQ_F4116.1.5, REQ_F4116.2.5 |

Traceability: REQ_F4116.1.5 / REQ_F4116.2.5 → BR-BI-040 → BI-TRACK-EXP-001～008. E2E must assert both the notice/file rows and the saved owner data, with no business mutations.

## WU-BI-001c-T Finance report pages (6.13, 6.14, 6.17)

2026-12-25T17:43:17+08:00: unit `finance-report.page.spec.ts` (20), mocked E2E `bi-finance-report.spec.ts` (6) and real API/SQL E2E `real-api-bi-finance-reports.spec.ts` (4). The first run failed 7 unit cases: 007, 008, 010, 012 (defects) and 016 in three languages (planned source labels).

| Test Case ID | Category | Scenario and acceptance | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-FIN-UI-001 | Normal | AR first read sends the filters without a token; exact full-set totals, rows and page count. | U,E | REQ_F4116.4.3 | DONE |
| BI-FIN-UI-002 | Normal | AP sends the supplier; other income/expense sends its range and direction; kind by name or ordinal; expense is negative. | U,E | REQ_F4116.4.2, REQ_F4116.4.6 | DONE |
| BI-FIN-UI-003 | Normal | Next follows the token; Previous and an already read page send nothing. | U,E | REQ_F4116.4.2, REQ_F4116.4.3 | DONE |
| BI-FIN-UI-004 | Boundary | Empty or impossible dates, reversed range and 367 days send nothing; 366 days in a leap year is accepted. | U,E | REQ_F4116.4.2, REQ_F4116.4.3, REQ_F4116.4.6 | DONE |
| BI-FIN-UI-005 | File | Each report downloads only when the file holds the header count plus its scope and trailer rows. | U,E | REQ_F4116.4.7 | DONE |
| BI-FIN-UI-006 | File | Export from page 2 sends the first page's token. | U,E | REQ_F4116.4.7 | DONE |
| BI-FIN-UI-007 | Conflict | Turning the page during an export still delivers the file and frees the button. | U,E | REQ_F4116.4.7 | DONE (defect fixed) |
| BI-FIN-UI-008 | Conflict | A set that expires during an export drops the late file; the new set can be exported. | U | REQ_F4116.4.7 | DONE (defect fixed) |
| BI-FIN-UI-009 | Error | 400 and 409 hide the old page; Run again starts a new set. | U,E | REQ_F4116.4.2, REQ_F4116.4.3 | DONE |
| BI-FIN-UI-010 | Permission | 403 on the next page hides the rows already shown; 403 on export keeps them. | U,E (E: next page) | REQ_F4116.4.2, REQ_F4116.4.3 | DONE (defect fixed) |
| BI-FIN-UI-011 | Error | 404 and each 422 name the cause; 500 shows the trace ID; network failure is an error. | U,E | REQ_F4116.4.2, REQ_F4116.4.3 | DONE |
| BI-FIN-UI-012 | Error | A 500 on a later page keeps the shown page; Previous clears the message. | U | REQ_F4116.4.2, REQ_F4116.4.3 | DONE (defect fixed) |
| BI-FIN-UI-013 | Permission | Without EXPORT the button is disabled with a reason and nothing is sent. | U,E | REQ_F4116.4.7 | DONE |
| BI-FIN-UI-014 | Partial result | An empty set states its reason and cannot be exported. | U,E | REQ_F4116.4.2, REQ_F4116.4.3 | DONE |
| BI-FIN-UI-015 | State | A criteria or company change cancels the read and clears partner, rows and tokens. | U | REQ_F4116.4.2, REQ_F4116.4.3 | DONE |
| BI-FIN-UI-016 | Read/UI | The source column names the document in three languages; an unknown code is shown as sent. | U,E | REQ_F4116.4.2, REQ_F4116.4.3 | DONE |
| BI-FIN-UI-017 | Read/UI | The wide table scrolls inside itself and does not widen the page. | E | REQ_F4116.4.2, REQ_F4116.4.3 | DONE (defect fixed) |
| BI-FIN-REAL-001 | Normal | AP detail: totals and counts equal SQL sums of the posted tables, one saved set holds every row, the file has every row, one export audit row is written and no posted row changes. | E (real) | REQ_F4116.4.2, REQ_F4115.13.2 | DONE |
| BI-FIN-REAL-002 | Normal | AR detail: totals and counts equal SQL sums of the posted tables, one saved set holds every row, the file has every row, one export audit row is written and no posted row changes. | E (real) | REQ_F4116.4.3, REQ_F4115.13.1 | DONE |
| BI-FIN-REAL-003 | Normal | Other income/expense detail: totals and counts equal SQL sums of the posted tables, one saved set holds every row, the file has every row, one export audit row is written and no posted row changes. | E (real) | REQ_F4116.4.6, REQ_F4116.4.7, REQ_F4115.13.3 | DONE |
| BI-FIN-REAL-004 | Permission | A manager reads AP detail but cannot export it: disabled on the page, 403 from the API, no audit row. | E (real) | REQ_F4116.4.7 | DONE |

Not applicable: duplicate codes, soft-deleted code reuse, approval states and import files; the pages are read-only and have no upload.

## BI report readability: document numbers, finance dashboard, unbroken document column (2026-12-29T12:00:00+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-DOCNO-001 | Normal | The resolver asks each owning module only for its own distinct references in the current company and merges the numbers. | U | REQ_F4116.3.2, REQ_F4116.4.1, REQ_F4116.4.4, REQ_F4116.4.5 | DONE |
| BI-DOCNO-002 | Security | Without a company context no owning module is asked. | U | REQ_F4116.4.1 | DONE |
| BI-DOCNO-003 | Normal | Cash book lines get owner document numbers; every FI figure is unchanged; a fund account opening has none. | U | REQ_F4116.4.1 | DONE |
| BI-DOCNO-004 | Normal | Statement lines map Charge/Credit/Allocation to SD invoice, SD return, FI collection settlement (client) and PUR supplier invoice, FI payment write-off (supplier). | U | REQ_F4116.4.4, REQ_F4116.4.5 | DONE |
| BI-DOCNO-005 | Normal | Inventory movements ask PUR for PURCHASE_*, SD for SALES_* and INV for its own types; opening stock has no number. | U | REQ_F4116.3.2 | DONE |
| BI-DOCNO-006 | Boundary | With no number found (or no resolver) the owner page is returned as the same object. | U | REQ_F4116.4.1 | DONE |
| BI-DOCNO-007 | Security | The SD port answers only SD types of the current company; foreign, missing, non-positive and other-module references give nothing. | I | REQ_F4116.4.4 | WRITTEN (run centrally) |
| BI-STMT-UI-015 | Read/UI | The statement source column shows the document number, else the translated document type; an unknown source is shown as sent. | U,E | REQ_F4116.4.4, REQ_F4116.4.5 | DONE |
| BI-CB-UI-020 | Read/UI | The cash book source column shows the document number with its translated type, or the type alone. | U | REQ_F4116.4.1 | DONE |
| BI-KPI-FI-UI-009 | Format | Dashboard amounts use the currency precision (MYR 2) and keep non-zero saved digits beyond it. | U,E | REQ_F4116.5.1, REQ_F4116.5.2 | DONE |
| BI-KPI-FI-UI-010 | Read/UI | Styled date inputs and primary button; the prior cutoff is shown only when it differs from the current one. | U | REQ_F4116.5.1, REQ_F4116.5.2 | DONE |

## Dashboard count cards (interface 6.18, REQ_F4116.5.3–4; 2026-12-29, ADR-306)

Backend integration `SalesApprovedOrderSourceTests` (4, real SQL), `DashboardFinanceHttpTests.Counts` (2, HTTP), existing `InventoryLowStockSourceTests`; unit `SalesApprovedOrderKpiRulesTests`; frontend unit `finance-dashboard.page.spec.ts` (3 new); mocked E2E `bi-finance-dashboard.spec.ts` (2 new; the FI tests now run with FI grants only).

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-KPI-SD-001 | Normal/boundary/relation | SD capture counts distinct orders first approved on the first and last interval day; earlier/later first approval, Cancelled, Pending and other-company orders are excluded; a later approval does not change the saved set but a new capture sees it; an empty interval is a genuine zero; expiry is capture + 10 minutes. | I | REQ_F4116.5.3 | PASS |
| BI-KPI-SD-002 | Duplicate/conflict | Reread with another actor, changed roles, changed interval, at expiry, unknown or zero manifest ID, or from another company is 409 `SAL.APPROVED_ORDER_KPI.MANIFEST_INVALID`. | I | REQ_F4116.5.3 | PASS |
| BI-KPI-SD-003 | Permission/boundary | Missing grant or Self scope is 403; reversed, 367-day and missing dates are 400 without saving; a 366-day leap-year interval is accepted. | I | REQ_F4116.5.3 | PASS |
| BI-KPI-SD-004 | Error/state | A saved row set whose digest no longer matches is 422 `SOURCE_INCOMPLETE`; UPDATE and DELETE of saved evidence are refused by the trigger. | I | REQ_F4116.5.3 | PASS |
| BI-KPI-CNT-HTTP-001 | Permission/read | Anonymous 401; BI-only, owner-only and other-company 403 on both routes; empty sets return count 0 with no amount field; manifest reread returns the identical card; changed interval/as-of 409; revoked owner grant 403. | I | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-HTTP-002 | Boundary/error | Reversed, 367-day and missing-date requests are 400; OpenAPI lists both routes. | I | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-UI-001 | Normal | Approved orders use the interval and the equal-length prior interval, low stock the as-of date and the day before; integer digit grouping, source/threshold counts, threshold note, prior cutoff only when different, no currency. | U | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-UI-002 | Partial/error | 409 on one card names expiry while the other card keeps its value; 422 prior names incomplete; clearing the dates removes shown values. | U | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-UI-003 | Permission | Without any owner grant no card is shown or requested and the denied message appears. | U | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-E2E-001 | Normal/UI | Full access shows four cards; the count cards show saved counts, dates, cutoffs, prior values, threshold note; requests cover current and prior for both count routes (8 requests in total); zh-Hant light/dark, zh-Hans and en. | E | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-E2E-002 | Partial/permission | With only SD and INV grants the FI cards are neither shown nor requested; an incomplete low-stock source shows a named error while the approved order count (genuine 0) stays visible. | E | REQ_F4116.5.3, REQ_F4116.5.4 | PASS |
| BI-KPI-CNT-FILE | File | N/A: the count cards have no upload or export. | - | REQ_F4116.5.3, REQ_F4116.5.4 | N/A |

## Cash & Bank Report (interface 6.12, REQ_F4116.4.1; 2026-12-29)

Backend unit `BiCashBookReportTests` (15), frontend unit `cash-book.page.spec.ts` (14, including BI-CB-UI-020), mocked E2E `bi-cash-book.spec.ts` (4) and real API/SQL E2E `real-api-bi-cash-book.spec.ts` (4). The first run failed BI-CB-UI-007, 009 and 010 (defects in the page).

| Test Case ID | Category | Scenario and acceptance | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-CB-001 | Normal | The page request (account, dates, page size, token) reaches FI unchanged and the FI page is returned as is. | U | REQ_F4116.4.1 | DONE |
| BI-CB-002 | File | CSV holds opening, every movement and closing with exact amounts, formula-safe text and headers; one export audit event is written. | U | REQ_F4116.4.1 | DONE |
| BI-CB-003 | File | 201 movements are read over two pages of one frozen set, each once and in order. | U | REQ_F4116.4.1 | DONE |
| BI-CB-004 | Boundary | An empty period exports opening equal to closing; titles follow the request language. | U | REQ_F4116.4.1 | DONE |
| BI-CB-005 | Partial result | Totals, closing, expiry or page number that do not belong to one book write no file and no audit event. | U | REQ_F4116.4.1 | DONE |
| BI-CB-006 | Error | More than 10,000 rows or an FI refusal on a later page writes no file and no audit event. | U | REQ_F4116.4.1 | DONE |
| BI-CB-007 | Permission | Each route requires its BI grant and the FI cash book grant. | U | REQ_F4116.4.1 | DONE |
| BI-CB-UI-001 | Normal | A load sends the filters without a token and shows exact opening, totals, closing and movements; negative and inactive are marked. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-002 | Boundary | Missing account, empty, reversed or impossible dates and 367 days send nothing; 366 days with a leap day is accepted. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-003 | Normal | Next follows the token; Previous and an already read page send nothing. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-004 | Boundary | An empty period says closing equals opening and shows no pager. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-005 | Error | 400, 403, 404, each FI 422 reason, 500 (trace ID) and network failure are named and never show a balance. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-006 | Conflict | 409 hides every page; Load again starts a new book without a token. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-007 | Permission | A next page refused with 400, 403, 404 or 422 hides the rows already shown; a 500 keeps them. | U,E | REQ_F4116.4.1 | DONE (defect fixed) |
| BI-CB-UI-008 | File | Only a complete file is downloaded; a newer cutoff is a warning. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-009 | Conflict | Turning the page during an export still delivers the file and frees the button. | U,E | REQ_F4116.4.1 | DONE (defect fixed) |
| BI-CB-UI-010 | Conflict | A set that expires during an export drops the late file and frees the button. | U | REQ_F4116.4.1 | DONE (defect fixed) |
| BI-CB-UI-011 | Error | A refused export keeps the book on screen and downloads nothing. | U | REQ_F4116.4.1 | DONE |
| BI-CB-UI-012 | Permission | Without EXPORT the button is disabled with a reason and nothing is sent. | U,E | REQ_F4116.4.1 | DONE |
| BI-CB-UI-013 | State | A criteria or company change cancels the read and clears account and rows. | U | REQ_F4116.4.1 | DONE |
| BI-CB-REAL-001 | Normal | Screen and file equal the SQL sums of the saved cash-book lines; a draft is excluded; one frozen set and one audit row are written and no posted row changes. | E (real) | REQ_F4116.4.1 | DONE |
| BI-CB-REAL-002 | Conflict | A posting made while paging stays out of the frozen pages and appears in a new book and in the export; changed, tampered or foreign tokens give 400. | E (real) | REQ_F4116.4.1 | DONE |
| BI-CB-REAL-003 | Permission | View without export gives 403 on export; no grant 403, no sign-in 401, another company or unknown account 404; no audit row. | E (real) | REQ_F4116.4.1 | DONE |
| BI-CB-REAL-004 | Boundary | Missing opening and a start before the opening give a named 422, invalid input 400; no balance and no saved set. | E (real) | REQ_F4116.4.1 | DONE |

Not applicable: duplicate codes, soft-deleted code reuse, approval states and import files; the report is read-only and has no upload.
