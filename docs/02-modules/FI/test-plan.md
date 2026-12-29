PASS: U restore, fallback, page past end. |PASS: U 400/403/500/network; E 500 trace ID, network retry. |PASS: U/E Closed hint, no row write controls. |PASS: E menu hidden + 403 without read; view-only role reads; company switch re-reads and clears filters. |PASS: U and E empty vs search-empty. |PASS: U invalid/reversed/leap-day window, stale response; E one-day window and URL. |PASS: U 1/1, E three languages × light/dark with saved-row assertions. |# FI test plan

WU-P0-E2E-TYPECHECK（2026-12-03T12:46:37+08:00）：`FI-SRC-UI-001～008` 既有正常、邊界、衝突、零結果、權限、狀態、錯誤與檔案不適用情境不變；發票／退貨 mock 的 nullable 應收欄位改用聯集型別。全域 E2E TypeScript 檢查與相關模擬 E2E 已通過，原有畫面／資料斷言保留。

WU-FI-001d blocked retry (2026-11-12T16:54:08+08:00): SQL memory gate PASS (5.130/5.028/5.133 GiB). Previously timing-out SYS number generation passed alone 1/1; backend full suite passed 3121/3121 with `--max-threads 1`. FI-CREDIT-024 `CustomerLabelFailureRollsBackTheCreditWrite` passed alone 1/1 (no committed FI key/limit after MD label failure). The production `myerp` schema lacked seven previously committed PUR tables; after `dotnet ef database update`, SQL DocGen passed with 0 Error/579 Warning. FI-CREDIT-022–024 remain PASS; WU-FI-001d is unblocked and complete.

WU-FI-001e (2026-11-05): `myerp-test-scenarios` applied to the UI-only form change. The existing FI-CREDIT-004–024 scenarios retain server validation, conflict, permission, state and network coverage. FI-CREDIT-025 checks visible required marks, dirty cancel stay/discard, route/browser leave protection and zero writes; no file or batch mode exists. The unit test was red because the required marks and unsaved methods were absent, then green. API and data structure are unchanged.

WU-FI-001d checkpoint (2026-11-04, ADR-077): `myerp-test-scenarios` was applied to the label read path. Real SQL `CustomerLabelTests` proves one-company labels for active, inactive and soft-deleted customers, with foreign/unknown IDs absent, empty input and no tracked MD entities. `CreditLimitQueryTests` checks one batch for the distinct IDs of a page, detail null on a missing label, and `CreditLimitHttpTests` checks create/list/detail/deactivate responses through the real API without foreign-company disclosure. Frontend unit and Playwright tests assert server labels override the picker, a deep-linked customer filter gains its label, and missing labels use the translated ID. Screenshots: `tests/qa/FI/screenshots/6.17-*` (26; new label states in light zh-Hant and dark en). This is read-only enrichment of existing FI results: there is no file or batch write, no partial success, and credit-limit write permissions and state checks remain as in FI-CREDIT-004–019. Frontend full 738/738, E2E full 457 passed/5 skipped, targeted SQL/HTTP green. SQL-backed isolated DocGen reached 0 Error / 581 Warning; Debug build had 0 warnings/errors. On the third full-backend acceptance attempt at 2026-11-04T20:57:27+08:00, the memory gate passed and the two prior failing tests each passed in isolation (1/1); the first CustomerLabelTests invocation had instead timed out during shared fixture database creation. Full solution testing passed DocGen, Shared and Architecture but NumberGeneratorTests timed out in SQL after 30 seconds; free physical memory fell to 1.72 GiB and integration was stopped. Full backend acceptance is BLOCKED under the three-attempt rule; see blocked.md for the retry sequence. FI-CREDIT-022–024 targeted PASS status does not imply full-suite PASS.

WU-FI-001c result (2026-11-04): memory gate PASS (≈4.0 GiB ×3). The Credit Limit page (interfaces 5.12–5.14) was built test-first from the scenarios below. Unit: `credit-limit.service.spec.ts` (4) and `credit-limit-page.spec.ts` (8). HTTP: `CreditLimitHttpTests.DecimalTextAmountKeepsEveryDigitOnCreateAndUpdate` (amount sent as text; the maximum value is stored exactly; `"12,5"` is 400 with no write). E2E: `tests/e2e/specs/finance-credit-limit.spec.ts` (7) with 24 screenshots in `tests/qa/FI/screenshots/6.17-*`. Every E2E write asserts the visible message and the mock store's saved row plus the re-read list. The UX review found one P1, fixed here: a stale edit used to keep the dialog open with a version that could never succeed; it now closes, shows the reason and re-reads the list. P2 customer labels moved to WU-FI-001d (ADR-076). P3 required-field markers moved to the backlog. Frontend 737/737.

WU-FI-001b2 result (2026-11-04): memory gate PASS (≈3.7 GiB ×3). New `CreditLimitHttpTests` (4, real login/roles/MD customer and base currency through `/api/v1/ar/credit-limits`), `CreditLimitQueryTests` (11 incl. theory rows: customer/status/inclusive date-window filters, default `-effectiveFrom` with id tie-break, paging, company-bound detail with history, missing company / VIEW → 403, other-company authorization → 403, seven field-specific 400s incl. rejected keyword) and two new `FinanceModuleTests` (permission catalog; FINANCE all four, MANAGER/VIEWER VIEW only, SALES none). Credit and seed suites 54/54. Evidence added to FI-CREDIT-007/009/012/013/017 below.

WU-FI-001b1 result (2026-11-04T09:46:41+08:00): memory gate PASS (≈3.0 GiB free ×3). The scenarios already listed in this plan (from `myerp-test-scenarios`, WU-FI-000d) drove the new real-SQL `CreditLimitCommandTests` for `CreditLimitCommandService`, which all pass (FI credit suites 32/32). They cover: server base currency and adjacent periods (001/005/007), four inclusive-overlap shapes including touching endpoints with zero rows changed (007/011), per-customer/per-company independence, edit by version and stale edit/deactivate 409 with the saved row unchanged (009), self-exclusion on edit but no overlap with another active row (007), immutable customer (400), deactivated history kept, not editable or re-deactivatable, and not blocking a new identity (008), inactive MD customer and missing base currency leaving no key or limit (015/011), changed base currency blocking edit but allowing deactivation (015), seven field-specific 400 cases with no key written (004/005/011), maximum amount on a leap-day single-day period (004/005), per-action permission and other-company 404 at service level (012/013), and a two-connection proof that the write waits for the credit key lock and then rejects the overlap the holder committed (007/010). Full backend suite: 1359/1359. HTTP, Swagger and permission catalog evidence remain in WU-FI-001b2.

WU-FI-001a result (2026-11-04T09:21:58+08:00): memory gate PASS (≈14.8 GiB free). `FinanceCreditSchemaTests` observed red (tables absent) and then green after `Finance_CreditFoundation`. New `CustomerCreditServiceTests` (9 real-SQL tests) all pass: first-use race with rollback and with commit (FI-CREDIT-021, PASS), different customer independent while a pair is locked (FI-CREDIT-003/021 lock part), named retryable `FI.CREDIT.LOCK_TIMEOUT` and no snapshot without the lock (FI-CREDIT-010/016 lock part), rollback leaves no key (FI-CREDIT-018 FI part), active limit with only open posted AR, version and `ObservedAt` (FI-CREDIT-001/002/014 service part), zero limit available versus deactivated/expired/unseen `MissingLimit` (FI-CREDIT-004/014/016), overlapping active rows `AmbiguousLimit` and foreign-currency exposure `ExposureUnavailable` (FI-CREDIT-016), SQL rejection of reversed interval, negative amount, open > original, orphan limit, duplicate source and duplicate key (FI-CREDIT-004/005/008 SQL part), argument validation. `FinanceModuleTests` checks the composition root. Backend full suite 1336/1336 before the module test was added; architecture suite 234/234 after. Rows below stay TODO where the authorized HTTP, limit write path (overlap 409 FI-CREDIT-007, stale version FI-CREDIT-009), MD/SYS checks, SD consumption or UI still belongs to WU-FI-001b/001c, WU-FI-002a or WU-SD-006b.

WU-FI-001a checkpoint (2026-10-29T16:06:35+08:00): reviewed the first-use key race and specified a transaction-owned SQL application lock for the exact company/customer pair before finding or inserting the permanent row. FI-CREDIT-021 now asserts the second connection waits before insertion, rollback permits it to create the row, and a different pair proceeds independently. The existing credit contract tests passed 3/3; available memory was about 0.95 GB, so no integration build, SQL red result or migration is claimed. Next, once free physical memory is stable at 2.5 GB, compile and run the schema red test and add/run FI-CREDIT-007/009/010/018/021 before implementing the schema/service.

WU-FI-001a checkpoint (2026-10-29T16:02:08+08:00): FI-CREDIT-021 now covers first-use key creation across two SQL connections, loser lock acquisition, rollback and independence of different customers. The matching `data-structure.md` lock protocol is explicit. Free physical memory was approximately 0.77 GB during verification, below the 2.5 GB gate. Previously built credit contract tests passed 3/3 and `git diff --check` passed; no new integration build or SQL red result is claimed. Next, observe the schema red test and add/run FI-CREDIT-007/009/010/018/021 before migration.

WU-FI-001a checkpoint (2026-10-29T15:57:57+08:00): schema acceptance now uses the permitted `ar_` ownership prefix for `ar_credit_key` and `ar_credit_limit` (with `ar_posted_receivable`), correcting the provisional `fi_` names before migration. The existing SQL test still needs an observed red result. This round did not execute SQL: available physical memory was 0.64 GB and fell to about 0.40 GB during an attempted serial integration build, below the 2.5 GB gate. The build was stopped without an outcome; the already built credit contract tests passed 3/3. Next, when memory is stable above the gate, run the schema red test, then add period overlap, two-connection lock and rollback tests before migration.

WU-FI-001a checkpoint (2026-10-29T15:52:06+08:00): the SQL acceptance model now names the permanent key, limit and receivable columns, FK/index paths, row checks and lock order in `data-structure.md`. The worktree started clean. After stopping idle .NET build servers, free physical memory was about 0.69 GB, below the documented 2.5 GB threshold; no SQL test, migration, service or product verification was attempted. The previously compiled schema test still requires an observed red result before implementation. The next tests must exercise FI-CREDIT-007 (inclusive overlap), 010 (two connections and distinct keys) and 018 (rollback), then stale version under FI-CREDIT-009. These tests must assert persisted rows as well as returned errors.

WU-FI-001a checkpoint (2026-10-29T13:22:28+08:00): `CustomerCreditContractTests` now has three passing assertions toward FI-CREDIT-004/016, including the exact decimal(19,4) maximum, invalid version and unknown unavailable reason. `FinanceCreditSchemaTests` defines the first real SQL migration assertion for the permanent credit key, effective limit and posted AR source tables, unique keys, lookup indexes and amount/date checks. The integration project compiles with zero warnings. The schema test has not been executed because available physical memory remained below the established 2.5 GB SQL test threshold; its expected red result must be observed before migration/service implementation. The two-connection lock, interval overlap and rollback tests still need to be written and observed red. FI-CREDIT-001–019 remain TODO because the FI provider, SQL schema and authorized HTTP/UI do not exist.

## WU-FI-000d credit scenarios (design; all product tests TODO)

The `myerp-test-scenarios` checklist covers normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file cases. U=unit, I=real SQL/authorized HTTP integration, E=Playwright. E cases must assert both the displayed result and a fresh read of saved data. WU-FI-001a/b/c first write failing tests, then implement. WU-FI-000d adds scenarios only.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-CREDIT-001 | Normal | Create a dated TWD limit; snapshot returns same company/customer, base currency, limit, zero posted AR, date and version. | I,E | REQ_F4115.7.1, REQ_F4115.7.2 | TODO |
| FI-CREDIT-002 | Normal | Post and allocate AR; snapshot reports committed open balance only, and SD can add its own commitment without FI counting it. | I | REQ_F4115.7.2 | TODO |
| FI-CREDIT-003 | Normal | Limit edit and two order approvals for different customers can proceed independently; same customer serializes. | I | REQ_F4115.7.3 | TODO |
| FI-CREDIT-004 | Boundary | Empty customer/currency, zero/negative ID, negative amount, over DECIMAL(19,4), fifth fractional digit and maximum valid amount return field-specific results; zero limit is valid. | U,I,E | REQ_F4115.7.1 | I service PASS (001b1); I HTTP decimal text PASS, U PASS and E PASS (001c: local errors send nothing, maximum saved and re-read exactly) |
| FI-CREDIT-005 | Boundary | Inclusive dates at month end, year end and leap day select exactly one limit; invalid/reversed date interval returns 400. | U,I | REQ_F4115.7.1, REQ_F4115.7.2 | TODO |
| FI-CREDIT-006 | Boundary | Evaluation of backdated SD order uses server `IClock.Today`, never order or client date; expired limit fails closed. | I | REQ_F4115.7.2 | TODO |
| FI-CREDIT-007 | Duplicate/conflict | Overlapping approved periods, including touching endpoints, reject with 409; adjacent nonoverlapping periods work. | I | REQ_F4115.7.1 | I service PASS (001b1); HTTP PASS (001b2) |
| FI-CREDIT-008 | Duplicate/conflict | Soft-deleted/deactivated history and same customer key cannot silently resurrect or reuse a conflicting interval. | I | REQ_F4115.7.1 | I PASS (001b1) |
| FI-CREDIT-009 | Duplicate/conflict | Stale edit/deactivate version returns 409 and preserves the saved limit and audit. | I,E | REQ_F4115.7.1 | I service PASS (001b1); HTTP PASS (001b2); E PASS (001c: stale edit closes the dialog with a named reason, the list re-reads the other version, amount unchanged) |
| FI-CREDIT-010 | Duplicate/conflict | Two SQL connections contend on one credit key: at most one approval consumes final headroom; lock timeout is named and retryable. | I | REQ_F4115.7.2, REQ_F4115.7.3 | TODO |
| FI-CREDIT-011 | Partial result | One invalid field/interval causes the single limit write to roll back fully; zero changed rows and no success message. Batch and partial-success modes are not offered. | I,E | REQ_F4115.7.1 | I service PASS (001b1); E PASS (001c: invalid create and overlap send/keep zero writes and show no success) |
| FI-CREDIT-012 | Permission | Anonymous 401; VIEW/CREATE/EDIT/DEACTIVATE are separate permissions, and denied action returns 403 without mutation. | I,E | REQ_F4115.7.1, REQ_F4115.7.2 | I HTTP PASS (001b2: anonymous 401 on all 5 routes, VIEW-only 403 ×3 and CREATE-only read 403 with row/amount/version unchanged; catalog and seed grants in FinanceModuleTests); E PASS (001c: VIEW-only hides create/edit/deactivate; no permission → /forbidden, no menu, zero reads) |
| FI-CREDIT-013 | Permission | Cross-company and SYS out-of-scope customer/limit IDs return 404; forged company ID or base currency is ignored or rejected. | I,E | REQ_F4115.7.1, REQ_F4115.7.2 | I HTTP PASS (001b2: foreign company GET/PUT/deactivate 404 and empty list, home customer 404 in foreign company, forged companyId/baseCurrency/status ignored; query service other-company 404); E TODO (001c) |
| FI-CREDIT-014 | State | Draft/Pending/failed AR has no exposure; Posted AR does; deactivated limit is unavailable, not a zero limit. | I | REQ_F4115.7.1, REQ_F4115.7.2 | TODO |
| FI-CREDIT-015 | Relation | Disabled/deleted MD customer or missing company base currency blocks new limit and snapshot; existing historical AR remains traceable. | I | REQ_F4115.7.1, REQ_F4115.7.2 | Limit write PASS (001b1); snapshot MD/SYS check TODO (SD consumer) |
| FI-CREDIT-016 | Error | Missing/ambiguous limit, mismatched identity/currency, negative/overflowed AR, stale snapshot and unavailable FI all fail closed with distinct codes. | U,I | REQ_F4115.7.2 | TODO |
| FI-CREDIT-017 | Error | HTTP 400/409/422/500, timeout and network interruption show localized reason or traceId; reread saved data before claiming success. | I,E | REQ_F4115.7.1, REQ_F4115.7.2 | I HTTP PASS (001b2: 400 field errors, 409 overlap and stale version, 422 not active, 404, each with errorCode and traceId; generic 500 traceId covered by ProblemDetailsTests); E PASS (001c: list 500 traceId and retry, network loss and retry, 409 overlap/stale and 422 not-active named in dialog or above list, no success message); client timeout uses the shared HTTP interceptor (network message) |
| FI-CREDIT-018 | Transaction | Inject failure after FI lock/limit or AR update: FI, SD, SYS and audit changes all roll back; replay does not double count. | I | REQ_F4115.7.2, REQ_F4115.7.3 | TODO |
| FI-CREDIT-019 | UI | Normal, empty/search-empty, no permission, validation, server error and success in three languages and light/dark modes; message agrees with saved limit. | E | REQ_F4115.7.1, REQ_F4115.7.2 | E PASS (001c: normal ×3 languages ×2 themes, empty, search-empty, invalid window, validation, overlap, stale, created, deactivated, 500 traceId, network, view-only, no permission) |
| FI-CREDIT-020 | File | No upload/export is in this credit slice; empty file, format, size, row count and encoding cases are not applicable until a separately specified file feature exists. | — | REQ_F4115.7.1 | N/A |
| FI-CREDIT-021 | Duplicate/conflict | On a previously unseen company/customer, two SQL connections race to create the permanent key: the second waits on the transaction-owned pair lock before insertion, exactly one committed key survives, and both acquire that row before reading exposure. Roll back the first insert and prove the waiting caller can establish a key; a different customer remains independent while the first pair is locked. A duplicate-key exception or negative application-lock result never yields approval. | I | REQ_F4115.7.3 | PASS (CustomerCreditServiceTests, 2026-11-04) |
| FI-CREDIT-022 | Normal, state, relation | A credit-limit page, detail and saved write result show the MD customer code/name without first using the picker. Inactive and soft-deleted customers retain historical labels; an unknown ID has null labels and the UI displays a translated ID. FI reads MD through one read-only batch contract per page, with no tracking or writes. | U,I,E | REQ_F4115.7.1 | PASS (CustomerLabelTests, CreditLimitQueryTests, CreditLimitHttpTests, frontend unit, Playwright; 001d) |
| FI-CREDIT-023 | Boundary, permission, error | Empty input returns no MD labels; repeated IDs are deduplicated; another company's customer ID is absent even if requested beside a visible one. Missing company yields no labels. A deep-linked customer filter recovers a server label, and server values override a stale picker label. No public MD label route or new permission exists. | U,I,E | REQ_F4115.7.1 | PASS (CustomerLabelTests, CreditLimitQueryTests, CreditLimitHttpTests, frontend unit, Playwright; 001d) |
| FI-CREDIT-024 | Error, transaction | If MD label lookup fails during a credit-limit write, the API must not report failure after a committed limit. The FI key, limit and audit remain rolled back when label enrichment fails before commit; no misleading success is shown. | I | REQ_F4115.7.1 | PASS (real SQL red: 1 committed limit; green: 0 limits/keys, 001d) |
| FI-CREDIT-025 | UI, boundary, conflict, permission, state, error | Create/Edit show required marks before input; pristine Cancel closes directly; changed Cancel offers stay/discard, route leave and browser unload warn. Staying keeps input, discard sends no write and saved row is unchanged. Existing 400/409/422/500 handling, active/history visibility and permission gating remain covered by FI-CREDIT-009/012/017/019; batch/partial and file cases are N/A because this is one form with no upload. | U,E | REQ_F4115.7.1 | PASS (001e: frontend unit and Playwright with saved-row assertion, three languages and light/dark screenshots) |

Traceability: REQ_F4115.7.1 → BR-FI-002/004/006a–006b → FI-CREDIT-001,004–009,011–15,17,19,022–025; REQ_F4115.7.2 → BR-FI-001/002/005/006 → FI-CREDIT-001–002,006,010,012–19; REQ_F4115.7.3 → BR-FI-003/006 → FI-CREDIT-003,010,018,021. The earlier WU-FI-000d design-only statement does not apply to completed 001a–e slices.

## WU-FI-003a2c purchase invoice account map API (2026-11-14, ADR-118)

`myerp-test-scenarios` applied to REQ_F4115.9.5 / BR-FI-150. Real SQL + real API in `PurchaseInvoiceAccountMapHttpTests.cs`; usage in `FinanceAccountUsageTests.cs`; seed in `DemoSeedTests.cs`; pure rules in `PurchaseInvoiceAccountMapRulesTests.cs`. Red first: the solution did not compile (`PurchaseInvoiceAccountMapService`, `PurchaseInvoiceAccountMapRules`, `PurchaseInvoiceAccountMapInput` missing); after implementation targeted unit 11/11 and integration 25/25 (with the SD map HTTP tests as regression).

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-PUR-MAP-U01 | Normal, boundary | Codes are trimmed (spaces, tab) | U | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-U02 | Boundary | Null, blank, 31 characters and negative version report all four fields; 30 characters accepted | U | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-U03 ×5 | Zero change | Same codes → same; any one of the three codes different (including trailing space) → changed | U | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-001 | Permission, documentation | GET/PUT anonymous 401; OpenAPI has GET and PUT, no POST/DELETE | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-002 | Missing, permission | Unconfigured → 200 `configured=false`, version 0, null accounts; VIEW-only PUT 403; EDIT-only GET 403; 0 rows | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-003 | Normal, zero change, conflict, audit | Create (version 0, padded code) → v1 with MD names; same codes → `changed=false` v1; change → v2; versions 1, 0, 3 → 409 `FI.PURCHASE_MAP.VERSION_CONFLICT`; SQL row v2; audit CREATE,UPDATE | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-004 | Boundary, relation, error | Blank/31-char/null → 400 naming three fields; version −1 → 400; missing/parent/inactive → one 422 `ACCOUNT_INVALID` with all three `accountErrors`; 0 rows; invalid change of existing map → 422, row unchanged | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-005 | Permission (company isolation) | Other company sees `configured=false` and creates its own v1; owner row unchanged | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-006 | Relation (in use) | Mapped account delete → 409 `MD.ACCOUNT.IN_USE`; child under mapped payable → 422 `MD.ACCOUNT.PARENT_IN_USE`; unmapped account deletes; deactivating mapped purchase account allowed and GET shows `isActive/isPostable=false`, version unchanged | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-007 | Concurrency | Two simultaneous version-0 saves → one 200, one 409; exactly one row at v1 | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-HTTP-008 | Relation, permission | Purchase map create + update leave the SD map at v1 (purchase v2); `GL.PURCHASE_MAP.VIEW` alone cannot read the SD map (403) | I | Pass | REQ_F4115.9.5 |
| FI-GL-USAGE-007 | Relation, permission (company) | The three purchase map codes are in use; other company's purchase map codes, prefixes, children and unmapped codes are not | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-SEED-001 | Normal | MD demo 1151 進項稅額 (Asset, Debit) and 5111 進貨 (Cost, Debit) active without children; TW01/HK01 map 2101/5111/1151 v1; MD seed 40 accounts, FI 2 purchase maps, rerun 0 | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-SEED-002 | Duplicate (user data kept) | User-changed HK01 map (v2, 6102) is not overwritten by a reseed, 0 rows added | I | Pass | REQ_F4115.9.5 |
| FI-PUR-MAP-ARCH | Configuration | FinanceModule registers `PurchaseInvoiceAccountMapService` scoped and permissions `GL.PURCHASE_MAP.VIEW/EDIT`; FINANCE gets both, MANAGER/VIEWER VIEW only | U | Pass | REQ_F4115.9.5 |

Not applicable: partial/batch results and files (single resource, no import); document state (no status; deletion impossible by design, SQL 51027 covered by FI-PUR-MAP-002); soft-deleted MD account codes behave as missing (`FindAsync` excludes them, same path as NOT_FOUND). Front end: none in this unit (003a2d screen, error translations).

Traceability: ADR-118 → REQ_F4115.9.5 → BR-FI-150 → `PurchaseInvoiceAccountMapController`, `PurchaseInvoiceAccountMapService`, `FinanceAccountUsage`, `GlDemoSeeder`, `MasterDataDemoSeeder` → FI-PUR-MAP-U01–U03, HTTP-001–008, FI-GL-USAGE-007, FI-PUR-MAP-SEED-001–002.

## WU-FI-003a2d Purchase Invoice Account Map Interface 5.19 (2026-11-14T14:24:47+08:00, ADR-118)

Requirement REQ_F4115.9.6. U = Vitest (`purchase-map-page.spec.ts`), A = ArchitectureTests (`SalesPostingErrorTranslationTests`, PURCHASE_MAP rows), E = Playwright with mocked API (`finance-gl-purchase-map.spec.ts`; the mock enforces version, zero change and MD validity like ADR-118 and every test compares saved mock data with the screen), R = Playwright against the running API and SQL Server (`real-api-finance-purchase-map.spec.ts`, values read back with `sqlcmd`).

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-PUR-MAP-UI-001 | Normal | Saved accounts with MD names, version, last change; form prefilled; three languages, both themes, menu navigation; menu item `title` holds the full translated label | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-002 | Missing | Unconfigured company: "purchase invoices cannot be posted" alert, empty "Set up accounts" form | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-003 | Permission | No permission: menu hidden, route 403, no read; VIEW only: map shown, no input/form; unconfigured view-only text asks finance | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-004 | Relation (MD state) | Saved account missing / inactive / has children: per-field tag and "posting will fail" warning | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-005 | Normal | Create sends version 0 with trimmed codes; green notice version 1; saved data = screen | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-006 | Zero change | Same accounts → yellow "nothing changed", version kept; real change → green v+1 with new MD name | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-007 | Boundary | Blank, spaces only, 31 characters refused on screen without a request; focus on the first invalid field | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-008 | Error 422 | One 422 shows each field's reason, focus first; saved map unchanged; editing a field clears only its reason; error text readable in both themes | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-009 | Conflict 409 | Stale version re-reads the other user's map, replaces input, keeps the conflict message | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-010 | Error 400/403/500 | 400 field details, 500 trace ID, 403 translated; saved block and input kept | U | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-011 | Error read | 500 with trace ID, network loss, Retry recovers; no form while the read failed | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-012 | Permission (company) | Company switch reads the other company's map, drops input/feedback; late save result ignored | U, E | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-013 | Normal | Undo restores saved codes and clears field errors | U | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-014 | Error mapping | `accountErrors` keeps only the three purchase fields; unknown reason → generic; unusable detection | U | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-015 | Wording | Title, labels and hints name purchase invoices, never sales / receivable / revenue / output tax | U | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-I01 | Translation | `FI.PURCHASE_MAP` (2) in three errors.json equal backend constants, non-empty | A | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-I02 | Translation | zh-Hant / zh-Hans differ from English | A | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-UI-I03 | Translation | `purchase-map.service.ts` whitelist equals backend constants | A | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-REAL-001 | Normal | finance opens the screen from the menu; TW01 seeded row (2101／5111／1151) codes, MD names and version equal SQL; HK01 after company switch | R | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-REAL-002 | Normal / zero change | Purchases account changed (with spaces) → green v+1, SQL trimmed code and v+1; saving again → yellow, SQL unchanged; restored in `finally` | R | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-REAL-003 | Error 422 | Payable 9999 (not in MD) and input tax 1 (asset root): each field's reason, focus first, purchases field no error, SQL unchanged | R | Pass | REQ_F4115.9.6 |
| FI-PUR-MAP-REAL-004 | Permission | viewer reads the saved row; no form, input or save button | R | Pass | REQ_F4115.9.6 |

Not applicable: partial/batch results and files (single resource, no import); document state (no status, cannot be deleted); timeout is the network-loss path. 409 and 5xx against the real API cannot be produced on demand (covered by E and FI-PUR-MAP-HTTP-*).

Traceability: REQ_F4115.9.4–9.6 → BR-FI-150 / ADR-118 → `PurchaseInvoiceAccountMapController` → `PurchaseMapPage`, `PurchaseMapService` → FI-PUR-MAP-UI-001–015, I01–I03, FI-PUR-MAP-REAL-001–004.

## WU-FI-003a2b purchase invoice payable posting service (2026-11-14T10:52:44+08:00, ADR-117)

`myerp-test-scenarios` applied to FI-PUR-001–003, 004–008, 012, 014–016 and 019 (service part). Real SQL in `FinancePostingServiceTests.PurchaseInvoice.cs` (`myerp_test`, production FinanceModule, real `gl_purchase_invoice_account_map`, PUR source = test fake). Pure rules in `MyERP.ArchitectureTests/PurchaseInvoicePostingRulesTests.cs`. Red first: with the contract, rules and service compiled but not registered, all 6 `*Purchase*`-named posting tests failed (`IPurchaseInvoicePostingService` not registered). After registration, 58/58 `FinancePostingServiceTests` passed (8 new). The rule tests were written together with the rules: 29/29.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-PUR-POST-U01 | Format | Non-positive company/invoice/supplier/version, blank, padded, spaced or non-ASCII fingerprint, null command, 128/129-character fingerprint | U | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-U02 | State, relation | Check order 404 (missing, other company/invoice) → 422 (Draft, Disputed, Rejected, Deleted, Posted) → 409 (supplier, version, fingerprint case) → 422 amounts; leap-day USD invoice with a zero-tax line passes | U | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-U03 ×15 | Boundary | Header: default date, lowercase/short/invalid currencies, rate 0 / 9 dp / above max, net+tax≠gross (original and base), zero gross, negative tax, 5 dp, overflow, base-currency invoice with rate ≠ 1 or different base amounts → 422 without a line number | U | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-U04 | Boundary | Maximum decimal(19,4) amounts and decimal(19,8) rate; base-currency invoice pass | U | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-U05 | Partial result (atomic) | One bad line (gross off by 0.0001, base tax off, all-zero line, 5 dp, line number 0, duplicate line number, base ≠ original in a base-currency invoice) rejects the whole invoice and names the PUR line | U | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-U06 | Boundary | No lines / null lines; lines summing 0.0001 away from the header in original or base → 422 without a plug; three rounded lines with an exact remainder pass | U | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-001 | Normal | Caller rollback leaves 0 rows; commit → one source, one payable (open = original in both currencies), journal Dr 5101 net / Dr 1151 tax / Cr 2141 gross with the map row version, GL key `PUR/PurchaseInvoice` (FI-PUR-001) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-002 | Normal, boundary | Zero tax omits the tax leg; USD invoice keeps original amounts, saved rate 32.12345678, version and fingerprint, posts base amounts, payable in USD + TWD (FI-PUR-002/005) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-003 | Duplicate/conflict | Same claim after PUR marks Posted → Unchanged with the committed receipt, PUR not read, 0 new rows; other fingerprint, version or supplier → 409 `SOURCE_CONFLICT` (FI-PUR-007/008/016) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-004 | State, relation, permission | Draft/Disputed/Rejected/Deleted/Posted-without-FI-source → 422; stale fingerprint/version/supplier → 409 `SOURCE_MISMATCH`; header mismatch → 422; bad line 2 → 422 with `InvalidSourceLine=2`; other company source/command or missing → 404; malformed/null → 400; 0 rows (FI-PUR-004/012/014/015) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-005 | Error, missing | No map row → 422 `MAPPING_MISSING`; no PUR contract → 500 `SOURCE_CONTRACT_UNAVAILABLE`; missing purchase account → 422 line 1; inactive input tax → 422 line 2; GL period missing passed through with the caller transaction still open; 0 rows (FI-PUR-006/019) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-006 | Error, partial result | No caller transaction → `InvalidOperationException`; caller's unsaved change makes GL fail → Fault 500, caller transaction rolled back, 0 rows, then the same invoice posts (FI-PUR-011/019 part) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-007 | Concurrency (lock order) | Inside the PUR read, `APPLOCK_MODE` of `ap_purchase:{company}:{invoice}` is `Exclusive` for the caller transaction (BR-FI-020) | I | Pass | REQ_F4115.9.1 |
| FI-PUR-POST-008 | State (immutable history) | After a map change to 5102 the first journal keeps 5101 and the old version; the next invoice uses 5102 and the new version (FI-PUR-005/016) | I | Pass | REQ_F4115.9.1 |

Not covered here: two-connection races, lock timeout 409 and caller rollback after FI writes (see WU-FI-003a3 below); PUR receipt/dispute checks (PUR-008a, FI-PUR-010/017/018); HTTP, permissions and UI (003b/003c, FI-PUR-013/020–022); file (N/A).

## WU-FI-003a3 purchase invoice posting race, timeout and rollback tests (2026-11-14T11:14:36+08:00, ADR-117)

File: `FinancePostingServiceTests.PurchaseInvoiceRace.cs`. The first connection is held inside the PUR read. At that point it holds the FI source key and has written nothing. The test then starts the second connection and checks that it waits without reading PUR.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-PUR-POST-009 | Duplicate/conflict (concurrency) | Two connections post the same claim: one Posted, the waiter returns Unchanged with the same receipt, PUR read once, one source, one payable, one journal (FI-PUR-009) | I | Pass | REQ_F4115.9.1, REQ_F4115.9.2 |
| FI-PUR-POST-010 | Duplicate/conflict (concurrency) | Two connections, the second with another fingerprint and version: first Posted, waiter 409 `SOURCE_CONFLICT`, PUR read once, one payable (FI-PUR-009) | I | Pass | REQ_F4115.9.1, REQ_F4115.9.2 |
| FI-PUR-POST-011 | Concurrency (lock grain) | While invoice 962 holds its source key, invoice 963 of the same supplier posts at once; then 962 posts; two payables, no deadlock (BR-FI-020) | I | Pass | REQ_F4115.9.1, REQ_F4115.9.2 |
| FI-PUR-POST-012 | Partial result (rollback) | After FI posts in the caller transaction, (a) a PUR-side `THROW` or (b) a duplicate-key save fails and the caller rolls back → 0 sources, payables, journals and PUR GL source keys; the same invoice then posts (FI-PUR-011, FI side) | I | Pass | REQ_F4115.9.1, REQ_F4115.9.2 |
| FI-PUR-POST-013 | Error (timeout 409) | Another transaction holds `ap_purchase:{company}:{invoice}`; with a 300 ms timeout the post returns 409 `LOCK_TIMEOUT`, PUR not read, caller transaction still open (`@@TRANCOUNT`=1), 0 rows; after the holder ends the post succeeds | I | Pass | REQ_F4115.9.1, REQ_F4115.9.2 |

Mutation check: with the source-key applock skipped, 009, 010 and 013 fail, along with 007. 011 and 012 check lock grain and rollback, which do not depend on that lock. The service needed no change because the lock order from 003a2b was already right.

Not applicable: boundary and file (no new input); permission (no HTTP, see 003b). The PUR receipt-quantity race and PUR state/number allocation in the same transaction need the real PUR adapter (PUR-008a: FI-PUR-010, and the PUR side of FI-PUR-011).

## WU-FI-003a2a purchase invoice account map tests (2026-11-14T10:32:51+08:00, ADR-116)

`myerp-test-scenarios` applied. Real SQL in `FinancePostingServiceTests.PurchaseInvoiceMapping.cs` (`myerp_test`, production FinanceModule registration). Red first: with the entity registered but no migration, all 31 `*Purchase*` tests failed on the pending model change; green 31/31 after the migration (8 new + 23 schema). Each trigger case runs in its own transaction because a trigger `THROW` dooms it.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-PUR-MAP-001 | Boundary, duplicate | Unique company index; three non-null `varchar(30)` codes; guard trigger exists; second row for a company, blank code in each of the three columns, 31-character code, company 0, version 0 (insert and update) rejected; 30-character code and a version-2 update saved | I | Pass | REQ_F4115.9.4 |
| FI-PUR-MAP-002 ×4 | State (no delete / rewind), relation | DELETE, update without version change, update keeping version 1 and company change each rejected by trigger 51027 with nothing left | I | Pass | REQ_F4115.9.4 |
| FI-PUR-MAP-003 | Configuration | FinanceModule registers exactly one `IPurchaseInvoiceAccountMapSource` and the `PUR/PurchaseInvoice` GL version source, both `PurchaseInvoiceAccountMapStore`; SD/Invoice still resolves to its own store | I | Pass | REQ_F4115.9.4 |
| FI-PUR-MAP-004 | Normal, permission (company isolation), missing | No row → null / 0; another company's purchase row and the same company's SD map are invisible; create → version 1; update → version 2; both interfaces report the same version; another company ID or 0 from this scope → null / 0 | I | Pass | REQ_F4115.9.4 |
| FI-PUR-MAP-005 | Concurrency | Inside the caller's transaction the account read sees version 1; another connection updates to version 2; the GL version source reads 2 (no cache) and the caller transaction stays open | I | Pass | REQ_F4115.9.4 |

Not applicable here: partial result and file (single-row configuration, no batch or upload); 400/422/500 HTTP errors and permissions (no API until 003a2c); posting with the map (003a2b, FI-PUR-001/006).

## WU-FI-003a1 purchase source schema tests (2026-11-14T10:18:33+08:00)

`tests/backend.integration/MyERP.IntegrationTests/Database/FinancePurchaseSourceSchemaTests.cs`, real SQL (`myerp_test`). `myerp-test-scenarios` was applied to the schema part of FI-PUR-001–024. Each rejection must raise a constraint error: 547 (check or FK), 2601/2627 (unique) or 51026 (AP triggers). Any other error, including 208 for a missing table, fails the test. Red 23/23 before the migration, green 23/23 after it.

| Test | Covers | Result |
|---|---|---|
| `PurchaseSourceTablesHavePermanentKeysForeignKeysAndLookupIndexes` | Tables, unique/lookup indexes, two composite FKs, both triggers, decimal(19,4)/(19,8), no `is_deleted` (FI-PUR-008/023 permanent key) | Pass |
| `SourceKeyIsPermanentAndOneSourcePerJournal` | Duplicate (company, type, source) with another version/fingerprint rejected; one source per journal; exact saved amounts read back (FI-PUR-007/008 schema part) | Pass |
| `SqlRejectsInvalidSourceRows` ×8 | Type other than `PurchaseInvoice` (FI-PUR-018), original/base net+tax≠gross, zero, negative tax, rate ≤ 0, lowercase currency, 2-letter base currency (FI-PUR-004/006 schema part) | Pass |
| `SqlRejectsBlankIdentityAndForeignCompanyJournal` | Blank fingerprint, zero version/source/supplier; another company's journal (FI-PUR-014 schema part) | Pass |
| `PayableMustMatchItsSourceOriginAndStayWithinOriginal` | Payable equal to source saved; second payable for one source rejected; another company's source rejected; fully cleared payable (both open zero) accepted (BR-FI-019) | Pass |
| `PayableOriginMismatchWithSourceIsRejected` ×6 | Original/base gross, currency, date or supplier differing from the source → 51026; lowercase currency → 547 (FI-PUR-014/017 schema part) | Pass |
| `PayableOpenAmountsAreBoundedAndConsistent` ×4 | Open > original, negative open, one currency cleared while the other is open → 547 (no negative AP, FI-PUR-018) | Pass |
| `SavedSourceIsImmutableAndPayableOnlyChangesOpenAmounts` | Source UPDATE/DELETE → 51026; reducing open amounts with a version bump allowed; changing original amounts, supplier, currencies or posting date → 51026; payable DELETE → 51026 (FI-PUR-016 schema part) | Pass |

Partial-result, permission, state, error and file scenarios do not apply to a schema-only slice; they stay with 003a2/003a3/003b/003c. The FI-PUR rows below remain TODO.

## WU-FI-002a1 sales source schema tests (2026-11-13T23:47:09+08:00)

`tests/backend.integration/MyERP.IntegrationTests/Database/FinanceSalesSourceSchemaTests.cs`, real SQL (`myerp_test`). Each rejection must raise a constraint error: 547 (check or FK), 2601/2627 (unique) or 51024 (immutable trigger). Any other error, including 208 for a missing table, fails the test. Red 13/13 before the migration, green 13/13 after it.

| Test | Covers | Result |
|---|---|---|
| `SalesSourceTablesHavePermanentKeysForeignKeysAndLookupIndexes` | Tables, unique/lookup indexes, four composite FKs, decimal(19,4)/(19,8)/(19,6), no `is_deleted` (FI-SALES-010 permanent key) | Pass |
| `SourceKeyIsPermanentAndComponentTotalsMustReconcile` | Duplicate (company, type, source) with another version/fingerprint rejected; one source per journal; exact saved amounts read back (FI-SALES-009/010 schema part) | Pass |
| `SqlRejectsInvalidSourceRows` ×8 | Bad type, original/base net+tax≠gross, zero, negative tax, rate ≤ 0, lowercase currency, 2-letter base currency (FI-SALES-006 schema part) | Pass |
| `SqlRejectsBlankIdentityMissingCreditKeyAndForeignCompanyJournal` | Blank fingerprint, zero version/source; customer without credit key; another company's journal (FI-SALES-015/018 schema part) | Pass |
| `CreditAllocationIsUniquePerLineSameCompanyAndReconciled` | 6-dp quantity kept; duplicate invoice line per credit rejected; cross-company receivable rejected; zero/negative quantity, unbalanced, zero amount, line ID 0 (FI-SALES-006/018 schema part) | Pass |
| `SavedSourceAndAllocationAreImmutable` | UPDATE/DELETE on source and allocation raise 51024 (FI-SALES-017 schema part) | Pass |

The FI-SALES rows below remain TODO. The schema now enforces part of what they require. The service, lock, replay and HTTP assertions belong to WU-FI-002a2/002a3/002b/002c.

## WU-FI-002a3a sales credit posting rules (2026-11-14T05:11:46+08:00, ADR-113)

`SalesCreditPostingRulesTests` (unit, pure; red 31/31 with stub, then green 31/31). The service and real SQL are in 002a3b/002a3c.

| Test Case ID | Type | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-CR-U01 | Boundary | Command 400: zero company/return/customer/version, blank or padded fingerprint, null command | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U02 | Permission, state, conflict | Snapshot order: 404 missing/other company/other return → 422 Draft/Pending/Rejected/Deleted → 409 customer/version/fingerprint (case-sensitive); Issuing and Posted pass; leap-day date | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U03 | Boundary | 17 invalid cases → 422 `INVALID_AMOUNTS`: no lines; header ≠ Σ lines (net, base tax); unbalanced header; lowercase currency; with the line number: zero/negative/7-dp quantity, 5-dp amount, line net+tax≠gross (both currencies), zero gross, invoice/line ID 0, missing cap, zero cap quantity, negative cap tax (FI-SALES-006) | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U04 | Duplicate | Same invoice line twice in one return → 422 `DUPLICATE_LINE` at the second occurrence (FI-SALES-018) | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U05 | Normal | One return, two invoices, three lines within caps and open balances passes (FI-SALES-004) | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U06 | Relation | Original not posted → `ORIGINAL_NOT_POSTED`; other customer, currency or base currency → `ORIGINAL_MISMATCH`, each with the line (FI-SALES-018) | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U07 | Boundary | Prior 8/800/40 of 10/1000/50: exact remainder passes; +0.000001 quantity or +0.0001 net, tax, base net or base tax → `CREDIT_EXCEEDS_LINE` (FI-SALES-007) | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U08 | Boundary | Lines within their caps but cumulative invoice net/tax over FI-saved totals → `CREDIT_EXCEEDS_INVOICE` at the crossing line; exact total passes | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U09 | Boundary | Return base gross per receivable vs current open: exact 9922.5 passes; 9922.4999 fails at line 2; open 0 (fully collected) fails at line 1 → `CREDIT_EXCEEDS_OPEN` (FI-SALES-019) | U | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-U10 | Normal | Credit journal Dr revenue base net / Dr output tax base tax / Cr AR base gross; zero tax omits the tax leg (BR-FI-012) | U | Pass | REQ_F4115.8.2 |

## WU-FI-002a3b sales credit posting service (2026-11-14T05:25:20+08:00, ADR-113)

`FinancePostingServiceTests.SalesCredit` (integration, real SQL, single connection; SD invoice and return sources are test fakes, account map is the real `gl_sales_invoice_account_map`). Red 7/7 (service not registered), then green 7/7. Two-connection races are 002a3c.

| Test Case ID | Type | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-CR-I01 | Normal, transaction | One return, two invoices, three lines (one 0.000001 qty / 0.0001 net) → Posted; caller rollback leaves 0 rows; after commit 1 Return source, 3 allocations, GL Dr 4101 350.0001 / Dr 2171 17.5 / Cr 1131 367.5001 with the map row version, `SD/Return` source key; open 1050→839.9999 and 2100→1942.5 only (FI-SALES-004/005) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I02 | Boundary | Prior 8 of 10 committed; +0.000001 qty or +0.0001 net → `CREDIT_EXCEEDS_LINE` line 1; inflated SD cap still stopped by FI invoice total → `CREDIT_EXCEEDS_INVOICE`; exact remainder passes, open 0; another line on the fully credited invoice → `CREDIT_EXCEEDS_INVOICE` (FI-SALES-007) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I03 | Duplicate, conflict | Same claim after SD marks Posted → Unchanged with identical receipt and allocations, no SD read; other fingerprint, version or customer → 409 `SOURCE_CONFLICT`; rows unchanged (FI-SALES-009/010) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I04 | Relation | Unposted invoice → `ORIGINAL_NOT_POSTED` line 2; another customer's posted invoice → `ORIGINAL_MISMATCH` line 2; USD return on TWD invoice → `ORIGINAL_MISMATCH` line 1; 0 rows (FI-SALES-018) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I05 | Boundary | Open reduced to 100 (simulated receipt): 100.0001 → `CREDIT_EXCEEDS_OPEN` line 2; exactly 100 passes, open 0 (FI-SALES-019) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I06 | Error, state, permission | null/padded fingerprint 400; unknown return or other-company command 404; Pending 422; stale fingerprint 409 `SOURCE_MISMATCH`; duplicate line 422 line 2; no SD return contract 500; no caller transaction → `InvalidOperationException`; 0 rows | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I07 | Relation | GL `SD/Return` version source reports the invoice map row version (0 for another company); map pointing at a missing account → 422 `ACCOUNT_INVALID` line 1; after fixing the map the journal lines carry the new version | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I08 | Concurrency, boundary | Line already credited 8 of 10; two returns each claim the last 2 on two connections: the second waits on the credit key without reading SD; first Posted, waiter 422 `CREDIT_EXCEEDS_LINE` line 1 after reading the committed allocation; 2 sources / 2 allocations / 3 journals, open 0, 1 credit key (FI-SALES-011 credit part, 007) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I09 | Duplicate, concurrency | Same return, same claim on two connections: waiter replays Unchanged with the identical receipt and allocations; SD read once; 1/1/2, open 735 (FI-SALES-011 credit part, 009) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I10 | Conflict, concurrency | Same return, different fingerprint on two connections: first Posted, waiter 409 `SOURCE_CONFLICT`; SD read once; 1/1/2, open 945 (FI-SALES-011 credit part, 010) | I | Pass | REQ_F4115.8.2 |
| FI-SALES-CR-I11 | Partial result, transaction | After Posted the caller's SD write (`THROW`) or audit SaveChanges (duplicate credit key) fails and the caller rolls back → 0 Return sources, 0 allocations, only the 2 invoice journals, open restored 1050/525, credit key unchanged; a retry then posts 1/2/3, open 840/420 (FI-SALES-012) | I | Pass | REQ_F4115.8.2 |

## WU-FI-002a4a SD invoice account map tests (2026-11-14T01:03:01+08:00)

`myerp-test-scenarios` applied. Real SQL in `FinancePostingServiceTests.SalesInvoiceMapping.cs` (`myerp_test`, production FinanceModule registration, fake SD invoice source). Red first: the build failed on the missing entity, then all 31 FI posting tests failed on the pending model change; green after the migration (31/31). The first green attempt exposed that a trigger `THROW` dooms the transaction, so each trigger case now runs in its own transaction.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-MAP-001 | Boundary, duplicate, deleted record, state | Unique company index; account codes `varchar(30)`; second row for a company, blank code (space, empty, two spaces), company 0, version 0 (insert and update) rejected; DELETE, unchanged version and company change rejected by trigger 51025 with nothing left; a valid update to version 2 is saved | I | Pass | REQ_F4115.8.4 |
| FI-SALES-MAP-002 | Configuration | FinanceModule registers exactly one `ISalesInvoiceAccountMapSource` and one SD/Invoice `IGlPostingMappingVersionSource`, both `SalesInvoiceAccountMapStore` | I | Pass | REQ_F4115.8.4 |
| FI-SALES-MAP-003 | Normal, permission (company isolation), missing | No row → null / 0; another company's row is invisible; create → version 1; update → version 2 with new code; both interfaces report the same version; asking for another company ID from this scope → null / 0 | I | Pass | REQ_F4115.8.4 |
| FI-SALES-MAP-004 | Normal, missing, end-to-end | Real map: without a row invoice posting is 422 `MAPPING_MISSING` with 0 rows; after two saves (version 2) it posts 1/1/1/3 and every journal line snapshots mapping version 2 | I | Pass | REQ_F4115.8.4 |
| FI-SALES-MAP-005 | Concurrency | Inside the caller's transaction the account read sees version 1; another connection updates to version 2; the GL version source then reads 2 (no cache), so the existing GL check (FI-GL-SQL rejects) refuses to post with stale accounts | I | Pass | REQ_F4115.8.4 |
| FI-GL-SQL-006 (extended) | Configuration, missing | With the production source removed there is no SD/Invoice source → 500 `INVALID_DECISION`; with the production source but no company row → 409 `MAPPING_CHANGED`, 0 rows | I | Pass | REQ_F4115.8.4 |

Not applicable in this slice: HTTP permission, input validation messages, optimistic-version 409 and audit of maintenance (002a4b); screen states and translations (002a4c); file import and batch (none).

## WU-FI-002a2c invoice posting races and full rollback (2026-11-14T00:31:03+08:00)

ADR-108 (consequence closed). Real SQL in `FinancePostingServiceTests.SalesInvoiceRace.cs`. The fake SD port gained an `OnRead` hook that runs inside the caller's transaction after the credit key is locked; a gate holds the first connection there while the test proves the second connection waits (no SD read after 700 ms) and then releases it. Honest red/green note: no product code was needed — ADR-108's lock order already serialises; the five tests passed on their first run. To prove they bite, the credit key lock call was removed from `SalesInvoicePostingService` (mutation): the file then failed several assertions (including INV-012); the code was restored and all 26 `FinancePostingServiceTests` pass. The GL joined applock timeout did not need to be configurable: the waiter blocks on the FI credit key, before any GL applock.

| Test Case ID | Class | Scenario and assertion | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-INV-009 | Duplicate, concurrency | Two connections, same claim: second waits on the credit key, then replays Unchanged with the first receipt; SD read once; rows 1/1/1/3, 1 credit key (FI-SALES-011) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-010 | Conflict, concurrency | Same invoice, different fingerprint: first Posted, waiter 409 `SOURCE_CONFLICT`; SD read once; rows 1/1/1/3 (FI-SALES-011) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-011 | Concurrency | Same customer, different invoices serialise: the second SD read happens only after the first committed (2 sources visible); another customer posts while the first lock is held; rows 3/3/3/8, 2 credit keys (FI-SALES-011, FI-CREDIT-021) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-012 | Partial result, transaction | After Posted the caller's SD write (`THROW`) or audit SaveChanges (duplicate key) fails and the caller rolls back → 0 rows and 0 credit key each time; a later post succeeds 1/1/1/3 (FI-SALES-012) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-013 | Error, timeout | Credit key held by another transaction, 300 ms timeout → Rejected 409 `FI.CREDIT.LOCK_TIMEOUT`, caller transaction still open (`@@TRANCOUNT` 1), no SD read, 0 rows; after release the post succeeds (FI-SALES-020) | I | Pass | REQ_F4115.8.1 |

Not applicable: boundary values, permission and file (covered by INV-U01～004; no new input); batch partial results (one atomic source per call). Still open: SD commitment release (SD-007a), last creditable portion race (002a3).

## WU-FI-002a2b invoice receivable posting tests (2026-11-14T00:21:28+08:00)

ADR-108. Honest red/green note: the tests were written together with the service and passed on their first run (unit 24/24, real SQL 7/7). To prove they bite, two mutations were applied (skip the FI replay check; keep a zero tax leg) and 3 real SQL tests went red; restored. Unit tests: `MyERP.ArchitectureTests/SalesInvoicePostingRulesTests`. Real SQL: `FinancePostingServiceTests.SalesInvoice.cs` (`myerp_test`, fake SD source and account map).

| Test Case ID | Class | Scenario and assertion | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-INV-U01 | Boundary | Command 400: zero company/invoice/customer/version, blank, padded, spaced, non-ASCII, 129-char fingerprint; 128 chars allowed; null command | U | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-U02 | Permission, state, conflict | Snapshot order: 404 missing/other company/other invoice → 422 Draft/Pending/Rejected/Deleted → 409 customer/version/fingerprint (case-sensitive) → 422 amounts; Issuing and Posted pass; leap-day date | U | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-U03 | Boundary | 13 invalid amount cases: net+tax≠gross (both currencies), zero gross, negative tax, 5 decimals, over decimal(19,4), lowercase/2-letter currency, rate 0 or 9 decimals, default date, base-currency invoice with rate≠1 or different amounts | U | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-U04 | Boundary | Maximum decimal(19,4) with zero tax, base-currency invoice, minimum rate 0.00000001 reconcile | U | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-001 | Normal, transaction | Caller rollback → 0 source/receivable/journal/line and 0 credit key. Commit → receipt equals saved snapshot; journal Dr 1131 1050.13 / Cr 4101 1000.1234 / Cr 2171 50.0066; source, receivable (open = original), GL key SD/Invoice/version/fingerprint; 1 credit key (FI-SALES-001) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-002 | Normal | Zero tax → two legs only (FI-SALES-002 zero-tax part) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-003 | Duplicate, conflict | Same claim after SD marks Posted → Unchanged with the same receipt and no SD read; other fingerprint, version or customer → 409 `SOURCE_CONFLICT`; rows stay 1/1/1/3 (FI-SALES-009/010) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-004 | State, permission, boundary | Draft/Pending/Rejected/Deleted 422; stale fingerprint/version/customer 409 `SOURCE_MISMATCH`; unbalanced 422; other-company source or command and unknown invoice 404; padded fingerprint and null 400; 0 rows (FI-SALES-006/015/016) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-006 | Error, relation | No map 422 `MAPPING_MISSING`; no SD port 500 `SOURCE_CONTRACT_UNAVAILABLE`; missing AR account line 1 and inactive tax account line 3 → 422 `ACCOUNT_INVALID`; GL 422 `PERIOD_MISSING` passes through and the transaction stays open; 0 rows (FI-SALES-020) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-007 | Error, transaction | No transaction → `InvalidOperationException`; GL Fault (unsaved caller change) → Fault 500 `WRITE_FAILED`, caller transaction gone, credit key rolled back, 0 rows (FI-SALES-012 part) | I | Pass | REQ_F4115.8.1 |
| FI-SALES-INV-008 | Normal | USD invoice at 32.12345678: source keeps original 10/0.5/10.5, receivable and journal use base 337.2963 TWD | I | Pass | REQ_F4115.8.1 |

Partial batch outcomes: not applicable (one atomic source per call). File: not applicable. Not covered here: SD commitment release (SD-007a); two-connection races and SD/audit failure rollback are covered by 002a2c (INV-009～013); FI-SALES-INV-005 is folded into 001 (caller rollback).

## WU-FI-002a2a joined GL posting tests (2026-11-14T00:04:28+08:00)

ADR-107. Red: the tests did not compile, because `IGlJoinedPostingService`, `GlPostingAttemptRunner.PostJoinedAsync`, `GlPostingFailureRules.ClassifyJoined` and `GlPostingErrors.TransactionAborted` did not exist yet. Green after implementation. Unit tests are in `MyERP.ArchitectureTests` (`GlPostingAttemptRunnerTests`, `GlPostingFailureRulesTests`). Real SQL tests are in `FinancePostingServiceTests.Joined.cs` (`myerp_test`).

| Test Case ID | Class | Scenario and assertion | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-GL-JOIN-U-001 | Normal | One attempt in order begin→lock→read→write→commit(no-op)→dispose, Posted `changed=true` | U | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-U-002 | Duplicate, conflict, boundary | Replay Unchanged and 409 conflict stop before write; company 0 is 400 with no port call | U | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-U-003 | Error | 1205/1222/51021/-2 → 503 `TRANSACTION_ABORTED`; 2601/547/51022 → 500 `WRITE_FAILED`; exactly one begin, no lookup, no commit | U | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-U-004 | Error | Lost connection → 503; null session → 500 `INVALID_DECISION`; other exception → 500 `WRITE_FAILED` | U | Pass | REQ_F4115.10.2 |
| ClassifyJoined ×13 | Error | Same mapping as a pure rule; null or undefined phase → 500 `INVALID_DECISION`; never changed or success | U | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-001 | Normal, transaction | Credit key + joined post in one transaction: Posted, the same transaction is still current, `@@TRANCOUNT`=1, lines are visible inside. Caller rollback → 0 keys/journals/lines and 0 credit keys. A later standalone post still succeeds (the source key was not consumed) | I | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-002 | Duplicate, conflict, transaction | Rows are committed only by the caller (1/1/2 + 1 credit key). In a later transaction: same fingerprint → Unchanged with the same journal; another fingerprint → 409, and the transaction stays open | I | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-003 | Permission, boundary, state | No transaction → `InvalidOperationException`. Another company → 404, a date outside the periods → 422 `PERIOD_MISSING`, company 0 → 400; the transaction stays open; 0 rows | I | Pass | REQ_F4115.10.2 |
| FI-GL-JOIN-004 | Error, transaction | The caller leaves an unsaved tracked change → 500 `WRITE_FAILED`. The whole caller transaction is rolled back (no current transaction, `@@TRANCOUNT`=0), including the credit key it had locked; 0 rows | I | Pass | REQ_F4115.10.2 |

Not covered here: real lock contention (the 15 s applock wait) is classified by unit tests; two-connection races belong to 002a2c. Frontend: the `gl-posting-errors` whitelist is now 23 codes, `TRANSACTION_ABORTED` is translated in three languages, states "no journal was posted" and is a certain (not "result unknown") error.

## WU-FI-002d sales source scenarios (design; all product tests TODO)

The `myerp-test-scenarios` checklist covers normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file cases. U=unit, I=two-connection real SQL and authorized HTTP integration, E=Playwright. Every E case asserts both visible message and fresh persisted FI/SD/GL data. WU-FI-002d adds scenarios only; WU-FI-002a/b/c write failing product tests before implementation.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-SALES-001 | Normal | Saved SD invoice posts one balanced AR/revenue/output-tax journal; source, original/open AR and FI result equal SD snapshots. | I,E | REQ_F4115.8.1, REQ_F4115.8.3 | Partial (002a2b invoice service, FI-SALES-INV) |
| FI-SALES-002 | Normal | Several invoice lines and tax rates aggregate by saved mapping; zero tax omits a zero leg, journal remains balanced. | U,I | REQ_F4115.8.1 | Partial (002a2b invoice service, FI-SALES-INV) |
| FI-SALES-003 | Normal | Under one credit key lock, invoice adds base gross to AR and releases the same approved SD commitment; total exposure is unchanged. | I | REQ_F4115.8.1 | TODO |
| FI-SALES-004 | Normal | Billed return referencing two invoice postings creates one balanced FI credit source and reduces only their credited open AR. | I,E | REQ_F4115.8.2 | Partial (002a3a rules FI-SALES-CR-U; 002a3b service FI-SALES-CR-I; race 002a3c) |
| FI-SALES-005 | Normal | Mixed billed/unbilled return credits billed AR and SD releases only unbilled commitment; FI creates no credit for unbilled portion. | I,E | REQ_F4115.8.2 | Partial (002a3b FI credits only billed lines, FI-SALES-CR-I01; SD release in SD-008a) |
| FI-SALES-006 | Boundary | Empty source/lines, zero or negative quantity, >6 quantity decimals, >4 amount decimals, maximum DECIMAL(19,4), overflow and net+tax mismatch fail by field with zero writes. | U,I,E | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a2b invoice service, FI-SALES-INV; 002a3a return rules FI-SALES-CR-U03) |
| FI-SALES-007 | Boundary | Exact final partial invoice/credit uses saved remainder; repeated portions reconcile original/base net, tax and gross without rounding plug. | U,I | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a3a rules FI-SALES-CR-U; 002a3b service FI-SALES-CR-I; race 002a3c) |
| FI-SALES-008 | Boundary | Month/year/leap-day business date, later MD rate/account changes and disabled reference do not rewrite historical posted source; current ineligible account blocks new post. | U,I | REQ_F4115.8.1, REQ_F4115.8.2 | TODO |
| FI-SALES-009 | Duplicate/conflict | Same source and fingerprint replays stable result with changed=false; new number/journal/AR/credit/audit count is zero. | I,E | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a2b invoice FI-SALES-INV; 002a3b return FI-SALES-CR-I03) |
| FI-SALES-010 | Duplicate/conflict | Same source with different fingerprint or stale source version returns 409; soft-deleted history cannot free the source key. | I,E | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a2b invoice FI-SALES-INV; 002a3b return FI-SALES-CR-I03) |
| FI-SALES-011 | Duplicate/conflict | Two SQL connections posting same source or final creditable portion serialize; one wins, other replays or conflicts, never double-counts. | I | REQ_F4115.8.1, REQ_F4115.8.2 | Pass in FI service (invoice races FI-SALES-INV-009～011; credit last-portion and same-return races FI-SALES-CR-I08～I10); SD action integration in 002b |
| FI-SALES-012 | Partial result | Failure after FI source, journal, AR, SD commitment, INV movement, SYS decision or audit rolls back whole command and number; zero-change result has no success toast. | I,E | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a2b/002a2c/002a3c: GL fault and caller SD/audit failure roll back everything incl. credit allocations and open reduction, FI-SALES-INV-007/012, FI-SALES-CR-I11) |
| FI-SALES-013 | Partial result | Partial success, all skipped and all failed batch outcomes are not offered for one atomic source; duplicate replay is explicitly unchanged. | I,E | REQ_F4115.8.1, REQ_F4115.8.2 | TODO |
| FI-SALES-014 | Permission | Anonymous read 401, missing `AR.SALES_SOURCE.VIEW` 403; posting requires authorized SD ISSUE/final decision and approved internal caller. | I,E | REQ_F4115.8.1, REQ_F4115.8.2, REQ_F4115.8.3 | API I done (WU-FI-002c1); UI E pending 002c2 |
| FI-SALES-015 | Permission | Other-company and SYS out-of-scope source/customer/invoice IDs give 404 without financial leakage; forged company/actor/time/amount is rejected. | I,E | REQ_F4115.8.1, REQ_F4115.8.2, REQ_F4115.8.3 | Partial (002a2b invoice service, FI-SALES-INV) |
| FI-SALES-016 | State | Draft/Pending/Rejected/deleted SD source cannot post; issuing source in the same transaction may post before final Posted flag, but rollback leaves neither Posted nor FI rows. | I | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a2b invoice service, FI-SALES-INV) |
| FI-SALES-017 | State | Posted FI source and journal are immutable; later correction uses a new credit source and retains original trace/audit. | I,E | REQ_F4115.8.1, REQ_F4115.8.2, REQ_F4115.8.3 | TODO |
| FI-SALES-018 | Relation | Credit rejects wrong invoice line, customer, currency, company, missing original FI posting and disabled/deleted related source, with zero allocations. | U,I | REQ_F4115.8.2 | Partial (002a3a rules FI-SALES-CR-U; 002a3b service FI-SALES-CR-I; race 002a3c) |
| FI-SALES-019 | Relation | Prior receipts and credits constrain open AR; over-credit or credit after full settlement is rejected pending separate refund design, never negative AR. | I | REQ_F4115.8.2 | Partial (002a3a rules FI-SALES-CR-U; 002a3b service FI-SALES-CR-I; race 002a3c) |
| FI-SALES-020 | Error | Missing MD account, journal mapping, FI/SD contract, lock timeout, mismatched FI result and balance residual return named 422/409, no Posted claim. | U,I,E | REQ_F4115.8.1, REQ_F4115.8.2 | Partial (002a2b/002a2c invoice service incl. credit lock timeout FI-SALES-INV-013) |
| FI-SALES-021 | Error | HTTP 400/409/422/500 with traceId, timeout and network break show translated cause; key lookup distinguishes committed result from absent safe retry. | I,E | REQ_F4115.8.1, REQ_F4115.8.2, REQ_F4115.8.3 | TODO |
| FI-SALES-022 | Read/UI | Source read filters company/customer/type/date, pages deterministically, hides uncommitted and inaccessible IDs, and displays saved original/open amount and credit links. | I,E | REQ_F4115.8.3 | API I done (WU-FI-002c1); UI E pending 002c2 |
| FI-SALES-023 | UI | Three-language light/dark normal, empty/search-empty, permission, validation, success, replay and server-error states match fresh persisted SD/FI/GL reads. | E | REQ_F4115.8.1, REQ_F4115.8.2, REQ_F4115.8.3 | TODO |
| FI-SALES-024 | File | No upload/import/export is specified for this source slice; empty, malformed, oversized, wrong-encoding and column cases are inapplicable until a separate file feature exists. | — | REQ_F4115.8.3 | N/A |

### WU-FI-002c1 source read API scenarios

| Test Case ID | Category | Expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-SALES-READ-001 | Normal | Committed invoice and return read by ID and stable source key, with saved journal, invoice open amount and credit links. | I | REQ_F4115.8.3 | HTTP real SQL |
| FI-SALES-READ-002 | Boundary | Empty result, page bounds, invalid customer/type/date/sort and missing key have stable 200/400/404 responses. | I | REQ_F4115.8.3 | HTTP real SQL |
| FI-SALES-READ-003 | Conflict | Identical source replay resolves to the one permanent key; there is no read version conflict or deleted-code reuse for immutable rows. | I | REQ_F4115.8.3 | Stable key query; replay write covered by FI-SALES-010 |
| FI-SALES-READ-004 | Partial result | No batch mutation exists; partial success, all skipped, all failed and zero changed are inapplicable. | — | REQ_F4115.8.3 | N/A |
| FI-SALES-READ-005 | Permission | Anonymous 401, missing permission 403, other-company ID 404; company-wide SYS scope because source has no branch/owner. | I | REQ_F4115.8.3 | HTTP real SQL |
| FI-SALES-READ-006 | State | Only committed FI source rows are visible; uncommitted transaction visibility follows SQL isolation. No draft FI source exists. | I | REQ_F4115.8.3 | Existing FI-SALES-INT-001 plus read path |
| FI-SALES-READ-007 | Relation | Credit line points to the saved original invoice receivable and its current balance; cross-company links are forbidden by composite FK. | I | REQ_F4115.8.3 | HTTP real SQL; schema FI-SALES-017 |
| FI-SALES-READ-008 | Error | 400/403/404 are named; 500/timeout UI messages are WU-FI-002c2. Read has no 409/422 business mutation. | I,E | REQ_F4115.8.3 | API here; UI pending |
| FI-SALES-READ-009 | File | No file operation; empty, invalid, large, encoding and column cases are inapplicable. | — | REQ_F4115.8.3 | N/A |

Traceability: REQ_F4115.8.1 → BR-FI-007–010,013–014 → FI-SALES-001–003,006–017,020–021,023; REQ_F4115.8.2 → BR-FI-007–008,011–014 → FI-SALES-004–013,015–021,023; REQ_F4115.8.3 → BR-FI-008,014 → FI-SALES-009,014–015,017,021–024. No executable product test or SQL acceptance is claimed by this design unit.

## WU-FI-002b SD invoice and return FI transaction integration (2026-11-25T21:58:12+08:00)

The existing SD and FI application contracts provide the implementation. This unit reconciles their saved results on real SQL and the authorized HTTP route. `FI-SALES-INT-001` extends `SalesReturnSubmissionTests.ZeroStepSubmitPostsInboundCreditAndReleasesUnbilledCommitmentInOneCommit`: the SD invoice is issued through the real command; the mixed return is submitted through SYS; FI source rows, each credit allocation, original receivable link, and all three GL legs are read independently from SQL and matched to the saved SD amounts. The test initially failed because the SD fixture does not register FI entities in its EF model; using read-only SQL queries kept the test at the public persistence boundary. No product model or service change was needed.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-SALES-INT-001 | Normal, relation | One mixed billed/unbilled return posts one FI source; the billed SD allocations equal FI allocations to the original invoice receivable, the FI source equals billed net/tax/gross, the three GL legs balance, and only the unbilled share releases SD commitment. | I | REQ_F4115.8.1, REQ_F4115.8.2 | Pass |
| FI-SALES-INT-002 | Boundary, state | A wholly unbilled return posts without FI source or change to open AR; pending approval posts neither INV nor FI; stale draft recheck returns 409. | I | REQ_F4115.8.2 | Pass (`SalesReturnSubmissionTests`) |
| FI-SALES-INT-003 | Duplicate, conflict | Same invoice request replays stable FI IDs and different payload returns 409; Posted return cannot submit twice; FI source and allocation remain permanent. | I | REQ_F4115.8.1, REQ_F4115.8.2 | Pass (`SalesInvoiceIssueServiceTests`, `SalesReturnSubmissionTests`) |
| FI-SALES-INT-004 | Partial result, error | FI rejection, mismatched FI receipt, INV rejection and a faulty caller roll back SD, SYS, FI and AR in one transaction; no Posted claim survives. | I | REQ_F4115.8.1, REQ_F4115.8.2 | Pass (`SalesInvoiceIssueServiceTests`, `SalesReturnSubmissionTests`) |
| FI-SALES-INT-005 | Permission, relation | SD ISSUE and SUBMIT require their grants; hidden, cross-scope, deleted or unknown SD sources cannot post and expose no FI row. | I, HTTP | REQ_F4115.8.1, REQ_F4115.8.2 | Pass (`SalesInvoiceHttpTests`, `SalesReturnHttpTests`, `SalesReturnSubmissionTests`) |
| FI-SALES-INT-006 | Error, HTTP | Authorized invoice and return endpoints report named 400/409/422/500 with traceId; a committed replay returns the original result. | HTTP, E | REQ_F4115.8.1, REQ_F4115.8.2 | Covered by `SalesInvoiceHttpTests`, `SalesReturnHttpTests`, `real-api-sales-return.spec.ts`; FI source read by key remains WU-FI-002c |
| FI-SALES-INT-007 | File | Invoice and return posting accept structured API commands, with no file input or batch operation. File encoding, empty file, partial success and all-skipped cases do not apply. | — | REQ_F4115.8.1, REQ_F4115.8.2 | N/A |

The FI source read permission, filters and screen in FI-SALES-014/021–023 remain WU-FI-002c. The two-invoice credit and current account eligibility boundaries remain covered by FI service tests and mapping tests. This unit does not claim a separate FI source UI.

Verification 2026-11-26T01:06:35+08:00: targeted real SQL FI-SALES-INT-001 passed 1/1; `dotnet test --solution src/backend/MyERP.sln --max-threads 2` passed 3917/3917 (0 skipped). The integration fixture records the INV public contract; it does not itself exercise a physical `inv_stock_movement` row.

## WU-FI-003d purchase payable source scenarios (design; all product tests TODO)

The `myerp-test-scenarios` checklist covers normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file cases. U=unit, I=real SQL/authorized HTTP integration, E=Playwright. Every E test must assert both the visible result and a fresh read of persisted PUR/FI/GL data. WU-FI-003a/b/c first write failing product tests; this design unit adds scenarios only.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-PUR-001 | Normal | Matched saved invoice posts one FI source, payable and balanced purchase/input-tax/AP journal; PUR becomes Posted with identical gross. | I,E | REQ_F4115.9.1 | Pass (FI-PUR-HTTP-001 real API＋SQL, PUR-POST-001, E: PUR-INV-REAL-007; WU-FI-003b) |
| FI-PUR-002 | Normal | Several receipt lines, accepted price/tax differences and zero-tax line preserve each saved component; zero tax emits no zero GL leg. | U,I | REQ_F4115.9.1 | Partial: single line with accepted price/tax difference (FI-PUR-HTTP-001, PUR-FISRC-007); zero-tax leg in FI-PUR-POST (003a2b); multi receipt line TODO |
| FI-PUR-003 | Normal | One receipt is invoiced in portions; exact final remainder uses saved original/base values without a balancing plug or over-invoicing. | U,I | REQ_F4115.9.1 | TODO |
| FI-PUR-004 | Boundary | Empty/zero source, zero lines, negative/zero quantity, seventh quantity decimal, fifth money decimal, maximum valid decimal and overflow give field/line-specific failure and zero writes. | U,I,E | REQ_F4115.9.1 | TODO |
| FI-PUR-005 | Boundary | Month end, year end and leap day retain saved date/rate; later MD exchange or tax change cannot restate historical posting. | U,I | REQ_F4115.9.1, REQ_F4115.9.3 | TODO |
| FI-PUR-006 | Boundary | Missing active account, disabled mapping, nonrecoverable tax without cost mapping, net+tax mismatch or base journal residual gives named 422, no suspense/rounding plug. | U,I | REQ_F4115.9.1 | TODO |
| FI-PUR-007 | Duplicate/conflict | Same company/PUR/invoice key and identical fingerprint returns original payable/journal with changed=false and zero additional rows/audit. | I,E | REQ_F4115.9.2 | Pass (PUR-POST-001, PUR-POST-105, FI-PUR-HTTP-001 replay with request or Posted version; E: PUR-INV-REAL-007) |
| FI-PUR-008 | Duplicate/conflict | Same key with changed fingerprint or stale source version returns 409; soft-deleted historical key remains reserved. | I | REQ_F4115.9.2 | Partial: stale version 409 (PUR-POST-001/106, FI-PUR-HTTP-001); changed fingerprint 409 FI-PUR-POST (003a2b) |
| FI-PUR-009 | Duplicate/conflict | Two SQL connections post same key; one commits, other replays or conflicts, never two payables or a deadlock. | I | REQ_F4115.9.1, REQ_F4115.9.2 | Pass (FI-PUR-POST-009～011, 2026-11-14) |
| FI-PUR-010 | Duplicate/conflict | Two invoices race for the final receipt quantity; PUR locks permit only one, FI has no orphan payable. | I | REQ_F4115.9.1 | TODO |
| FI-PUR-011 | Partial result | Inject failure after source, journal, payable, PUR quantity/state or audit: all effects and number allocation roll back, original version remains retryable. | I,E | REQ_F4115.9.1 | Pass: FI side FI-PUR-POST-006/012; PUR quantity/state side PUR-POST-004 and FI-PUR-HTTP-001 (FI refusal leaves Matched, reservation kept, same version then posts; WU-FI-003b) |
| FI-PUR-012 | Partial result | One invalid line rejects the entire invoice; zero changed rows, no success toast. Partial success, all skipped and all failed batch outcomes are inapplicable because one source is atomic. | I,E | REQ_F4115.9.1 | TODO |
| FI-PUR-013 | Permission | Anonymous read 401, absent `AP.PURCHASE_SOURCE.VIEW` 403; posting requires authorized PUR POST and authenticated internal caller. | I,E | REQ_F4115.9.1, REQ_F4115.9.3 | Partial: posting side Pass (PUR-POST-002/007, FI-PUR-HTTP-002 403); AP read side Pass (FI-PUR-READ-002: 403 on list/ID/key, anonymous 401 in ReadRoutesRequireAuthenticationAndAppearInOpenApi; WU-FI-003c1) |
| FI-PUR-014 | Permission | Cross-company or SYS out-of-scope supplier/source is 404; forged company, supplier, actor, time, source amount or account is rejected without leakage. | I,E | REQ_F4115.9.1, REQ_F4115.9.3 | TODO |
| FI-PUR-015 | State | Draft, Disputed, Rejected, deleted and unsaved invoice cannot post; only Matched with all disputes accepted may call FI, then PUR marks Posted in one transaction. | I | REQ_F4115.9.1 | Pass (PUR-POST-002, FI-PUR-HTTP-001 Disputed 422, PUR-POST-006 CHECK) |
| FI-PUR-016 | State | Posted source, payable origin and journal cannot be edited/deleted or posted again; later correction requires a new specified compensating source. | I,E | REQ_F4115.9.1, REQ_F4115.9.2, REQ_F4115.9.3 | TODO |
| FI-PUR-017 | Relation | Wrong supplier/company/currency, non-Posted receipt, cancelled order, expired dispute decision or returned receipt quantity fails before FI posting. | I | REQ_F4115.9.1 | Partial: saved evidence revalidated before FI (PUR-POST-005, FI-PUR-HTTP-002), missing rate snapshot (PUR-POST-003); returned quantity PUR-RETLIM |
| FI-PUR-018 | Relation | Invoiced receipt cannot be returned without separately specified FI credit/debit note flow; no negative payable or silent journal rewrite. | I | REQ_F4115.9.1 | TODO |
| FI-PUR-019 | Error | FI/GL/MD/PUR contract unavailable, lock timeout and mismatched FI result yield named error and leave PUR not Posted. | U,I | REQ_F4115.9.1 | Partial: FI refusal keeps FI code, PUR not Posted (PUR-POST-004, FI-PUR-HTTP-001); lock timeout FI-PUR-POST-013 |
| FI-PUR-020 | Error | 400/409/422/500 with traceId, timeout and network break show translated reason; committed source lookup distinguishes success from safe retry. | I,E | REQ_F4115.9.1, REQ_F4115.9.2, REQ_F4115.9.3 | TODO |
| FI-PUR-021 | Read/UI | Paged source read is stable and company/SYS scoped; list/detail show saved original/open payable and journal, never uncommitted data. | I,E | REQ_F4115.9.3 | Partial: API I Pass (FI-PUR-READ-001/002, WU-FI-003c1); UI E pending 003c2 |
| FI-PUR-022 | UI | Three-language light/dark normal, empty/search-empty, denied, validation, success, unchanged replay and server-error states match fresh PUR/FI/GL reads. | E | REQ_F4115.9.1, REQ_F4115.9.2, REQ_F4115.9.3 | TODO |
| FI-PUR-023 | Audit/database | Source uniqueness survives soft deletion; FI FKs/indexes, immutable history, rollback audit and reversible migration are proved against SQL. | I | REQ_F4115.9.1, REQ_F4115.9.2, REQ_F4115.9.3 | TODO |
| FI-PUR-024 | File | No upload/import/export exists in this FI source slice; empty, malformed, oversized, wrong-encoding and missing/extra-column files are inapplicable until specified. | — | REQ_F4115.9.3 | N/A |

Traceability: REQ_F4115.9.1 → BR-FI-015,017–022 → FI-PUR-001–006,009–019,022–023; REQ_F4115.9.2 → BR-FI-016,020 → FI-PUR-007–011,020,023; REQ_F4115.9.3 → BR-FI-019,021–022 → FI-PUR-005,013–014,016,020–024. No executable FI payable test or real SQL acceptance is claimed here.

### WU-FI-003c1 purchase source read API scenarios

`myerp-test-scenarios` applied (ADR-239, REQ_F4115.9.3, BR-FI-165). Real SQL + authorized HTTP in `GlReadHttpTests.cs`; registration/permission catalog in ArchitectureTests `FinanceModuleTests`. Red first: role creation rejected undeclared `AP.PURCHASE_SOURCE.VIEW` (2/2 failed); after implementation `GlReadHttpTests` 8/8, `FinanceModuleTests` 7/7.

| Test Case ID | Category | Expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-PUR-READ-001 | Normal | List (default `-businessDate`, `businessDate`, `-id`), filters supplier / PUR invoice ID / inclusive dates / `openOnly`, page 2; detail by ID and stable key shows saved net/tax/gross in original and base currency, rate, journal, version and payable original/open; settled payable open 0; source without payable lists null payable and detail returns 500 `FI.PURCHASE_SOURCE.INCONSISTENT_STATE` with traceId. | I | REQ_F4115.9.3 | Pass (real SQL HTTP) |
| FI-PUR-READ-002 | Boundary / Error | page 0, pageSize 201, unknown or two sort fields, supplier 0, sourceId −1, reversed dates, keyword, non-boolean openOnly → 400; key with unknown type or ID 0 → 400; absent ID/key → 404 `FI.PURCHASE_SOURCE.NOT_FOUND`; date range with no rows → empty 200. Read has no 409/422. Timeout/network UI is 003c2. | I | REQ_F4115.9.3 | Pass (real SQL HTTP) |
| FI-PUR-READ-003 | Duplicate/conflict | One permanent key resolves to one committed source (unique index); immutable rows have no optimistic version, soft delete or code reuse. | I | REQ_F4115.9.2, REQ_F4115.9.3 | Pass: key lookup in READ-001; uniqueness by schema test (003a1) |
| FI-PUR-READ-004 | Partial result | No batch mutation; partial / all skipped / all failed / zero changed inapplicable. | — | REQ_F4115.9.3 | N/A |
| FI-PUR-READ-005 | Permission | Anonymous 401 on list/ID/key; missing VIEW (holding other FI VIEW) 403 on all three; other company ID/key 404 and list empty; Self data scope still reads company-wide (no branch/owner dimension). | I | REQ_F4115.9.3 | Pass (READ-002 + `ReadRoutesRequireAuthenticationAndAppearInOpenApi`) |
| FI-PUR-READ-006 | State | Only committed FI rows exist; PUR Draft/Matched invoices have no FI source and their key returns 404. | I | REQ_F4115.9.3 | Pass: absent key 404; committed path FI-PUR-HTTP-001 |
| FI-PUR-READ-007 | Relation | Payable is joined by same-company composite FK; open amount reflects later settlement without restating saved source amounts. | I | REQ_F4115.9.3 | Pass (partial and settled payables in READ-001) |
| FI-PUR-READ-008 | File | No file operation; empty, malformed, oversized, encoding, column cases inapplicable. | — | REQ_F4115.9.3 | N/A |
| FI-PUR-READ-009 | Swagger | OpenAPI lists GET only (no POST/PUT/DELETE) for the three routes. | I | REQ_F4115.9.3 | Pass |

Traceability: REQ_F4115.9.3 → BR-FI-165 / ADR-239 → `PurchaseSourcesController`, `PurchaseSourceReadService` → FI-PUR-READ-001–009, FI-PUR-013, FI-PUR-021 (API part).

## WU-FI-004d GL foundation scenarios (design; all product tests TODO)

U = unit, I = real SQL integration, E = Playwright with UI and persisted-data assertions. The later implementation units must write failing tests first. No scenario below is reported as passed by this design unit.

### WU-FI-004a1 period-date policy (2026-11-05T06:47:20+08:00)

This offline slice tests only pure date selection for REQ_F4115.10.1. The SQL period table, lock, version, status persistence, authorization and posting remain WU-FI-004a2/004a3; no product posting acceptance is claimed.

| Test Case ID | Class | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-DATE-001 | Normal | A saved business date resolves exactly one Open period in the requested company. | U | REQ_F4115.10.1 | PASS |
| FI-GL-DATE-002 | Boundary | Same-day interval is valid; reversed interval invalid; end day and leap day are inclusive. | U | REQ_F4115.10.1 | PASS |
| FI-GL-DATE-003 | Duplicate/conflict | Shared endpoints and containment overlap; next-day adjacency does not; another company does not overlap. | U | REQ_F4115.10.1 | PASS |
| FI-GL-DATE-004 | Partial result | Not applicable: a pure selection returns one outcome and performs no batch or mutation. | — | REQ_F4115.10.1 | N/A |
| FI-GL-DATE-005 | Permission | Pure policy filters by company ID; authentication, SYS scope and 403/404 belong to WU-FI-004b. | U,I | REQ_F4115.10.1 | Company filter PASS; I TODO |
| FI-GL-DATE-006 | State | A Closed period is rejected; two matching periods are ambiguous even when one is Closed. | U | REQ_F4115.10.1 | PASS |
| FI-GL-DATE-007 | Relation | Posted journal protection requires persistent journal/period FK and belongs to WU-FI-004a2/004a3. | I | REQ_F4115.10.1 | TODO |
| FI-GL-DATE-008 | Error | Missing, Closed and ambiguous periods have distinct outcomes; HTTP 400/409/422/500, timeout and translated UI belong to WU-FI-004b/c. | U,I,E | REQ_F4115.10.1 | U PASS; I/E TODO |
| FI-GL-DATE-009 | File | Not applicable: no import or export is in this policy. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2a posted-date mutation policy (2026-11-05T06:54:20+08:00)

Pure policy only. The future SQL service must load Posted business dates for the saved period inside the company-locked transaction, check version and overlap, then apply this policy. These unit results do not prove SQL locking or persistence.

| Test Case ID | Class | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-MOVE-001 | Normal | Extending a period while retaining its Posted dates is allowed; an unreferenced period may move or delete. | U | REQ_F4115.10.1 | PASS |
| FI-GL-MOVE-002 | Boundary | Posted dates on both inclusive endpoints are retained; moving either endpoint past one is rejected. | U | REQ_F4115.10.1 | PASS |
| FI-GL-MOVE-003 | Duplicate/conflict | Date-change candidate with a different saved period or company identity is rejected. Stale version, overlap and concurrent mutation need SQL tests FI-GL-007/008/010. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-MOVE-004 | Partial result | Inapplicable: this pure decision changes no data and has no batch mode. | — | REQ_F4115.10.1 | N/A |
| FI-GL-MOVE-005 | Permission | Company identity is checked; actor permission and SYS scope need authorized HTTP tests FI-GL-013/014. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-MOVE-006 | State | Closed period still protects Posted dates; closing/reopening and versioned state persistence need FI-GL-015. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-MOVE-007 | Relation | A period with any Posted journal cannot be deleted; moving it cannot exclude a Posted business date. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-MOVE-008 | Error | Reversed date range is distinct from identity mismatch and Posted-date conflict; 400/409/422/500, timeout and translated UI need FI-GL-020/022. | U,I,E | REQ_F4115.10.1 | U PASS; I/E TODO |
| FI-GL-MOVE-009 | File | Inapplicable: no file input or output exists in this policy. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2b candidate overlap policy (2026-11-05T06:59:48+08:00)

Pure policy only. The SQL service must load saved company periods inside its company lock and call this rule before insert or date change. These results do not prove database exclusion or concurrency.

| Test Case ID | Class | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-OVERLAP-001 | Normal | A new period after the previous end day has no conflict. | U | REQ_F4115.10.1 | PASS |
| FI-GL-OVERLAP-002 | Boundary | A one-day candidate on leap day conflicts with an inclusive end; a next-month start does not. | U | REQ_F4115.10.1 | PASS |
| FI-GL-OVERLAP-003 | Duplicate/conflict | Creation sharing either endpoint conflicts; edit ignores its own row but conflicts with another saved row. Concurrent insert and stale version remain FI-GL-007/008/010. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-OVERLAP-004 | Partial result | Inapplicable: pure decision makes no batch mutation. | — | REQ_F4115.10.1 | N/A |
| FI-GL-OVERLAP-005 | Permission | Other-company periods do not conflict; actor permission and SYS scope remain FI-GL-013/014. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-OVERLAP-006 | State | Closed as well as Open saved periods reserve their inclusive dates. | U | REQ_F4115.10.1 | PASS |
| FI-GL-OVERLAP-007 | Relation | Posted-date retention and delete checks remain FI-GL-MOVE-001–009 and locked SQL service. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-OVERLAP-008 | Error | Empty saved set is conflict-free; HTTP 400/409/422/500, timeout and translated UI remain FI-GL-020/022. | U,I,E | REQ_F4115.10.1 | U PASS; I/E TODO |
| FI-GL-OVERLAP-009 | File | Inapplicable: no file input or output exists in this policy. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2c composed write preflight (2026-11-05T10:54:58+08:00)

Pure decision over caller-supplied snapshots only. WU-FI-004a2 must obtain the version, all saved company periods and Posted journal business dates under one company SQL lock, then map the result to named API errors. No SQL, permission or UI acceptance is claimed here.

| Test Case ID | Class | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-WRITE-001 | Normal | A new nonoverlapping period is allowed; an edit retaining Posted dates and a deletion without Posted journals are allowed. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-002 | Boundary | Reversed dates fail; a leap-day or inclusive endpoint overlapping a Closed period fails; another company's period does not conflict. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-003 | Duplicate/conflict | Create with a persisted ID cannot bypass own-row exclusion; stale update/delete versions fail before later decisions. Two-connection exclusion and persisted version 409 remain FI-GL-007/008/010. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-004 | Partial result | Inapplicable: pure preflight has no mutation or batch result. | — | REQ_F4115.10.1 | N/A |
| FI-GL-WRITE-005 | Permission | Nonpositive company identity is rejected on create and changed company identity on edit; actor permission and SYS scope remain FI-GL-013/014. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-006 | State | Open to Closed edit may retain Posted dates; Posted-date exclusion and deleting a referenced period are rejected. SQL closure/reopen remains FI-GL-015. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-007 | Relation | Caller must provide saved Posted dates for the target period under lock; a nonempty set prevents deletion. Actual journal FK and lock remain FI-GL-018/023. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-008 | Error | Pure results distinguish invalid range, stale version, identity, overlap and Posted conflicts; HTTP 400/409/422/500, timeout and translated UI remain FI-GL-020/022. | U,I,E | REQ_F4115.10.1 | U PASS; I/E TODO |
| FI-GL-WRITE-009 | File | Inapplicable: no file input or output exists in this policy. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2d persisted identity and version preflight (2026-11-05T11:00:33+08:00)

The following cases use pure snapshots only. U=unit; real SQL identity, version, lock and rollback cases remain FI-GL-007–010,013–015,018,023. All categories from `myerp-test-scenarios` are recorded.

| Test Case ID | Class | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-WRITE-010 | Normal | Positive saved identity and matching positive versions keep an otherwise valid update/delete eligible. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-011 | Boundary | Zero/negative expected or current version cannot establish a saved update/delete. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-012 | Duplicate/conflict | Equal zero/negative versions are rejected instead of bypassing stale-version protection; unequal versions still conflict. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-013 | Partial result | Inapplicable: one pure decision has no batch or saved mutation. | — | REQ_F4115.10.1 | N/A |
| FI-GL-WRITE-014 | Permission | Zero company identity is rejected on update; actor/SYS permission remains FI-GL-013/014. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-015 | State | Open/Closed transition remains governed by the Posted-date rule; persisted state recheck remains FI-GL-015. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-016 | Relation | Zero saved ID cannot identify a period whose Posted journals are checked; SQL FK and lock remain FI-GL-018/023. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-017 | Error | Identity and stale-version outcomes are distinct; HTTP translation/timeout remain FI-GL-020/022. | U,I,E | REQ_F4115.10.1 | U PASS; I/E TODO |
| FI-GL-WRITE-018 | File | Inapplicable: period preflight accepts no file. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2e physical period schema (2026-11-05T11:10:23+08:00)

The `myerp-test-scenarios` categories are covered for this database-only slice. Each SQL check is tested against the deployed migration, not an in-memory model.

| ID | Category | Scenario | Level | REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SCHEMA-001 | Normal | Migration creates `gl_period` with required company, date, state, version and audit columns plus company/date index. | I | REQ_F4115.10.1 | PASS; missing-table red observed |
| FI-GL-SCHEMA-002 | Boundary | Reversed date interval and nonpositive company/version fail at SQL constraint. | I | REQ_F4115.10.1 | PASS |
| FI-GL-SCHEMA-003 | State | State outside Open/Closed fails at SQL constraint. | I | REQ_F4115.10.1 | PASS |
| FI-GL-SCHEMA-004 | Duplicate/conflict | Overlap, shared endpoints, concurrent insert and stale version require the company transaction service in FI-GL-007/008/010. | I | REQ_F4115.10.1 | TODO in 004a2 |
| FI-GL-SCHEMA-005 | Partial result | No batch or partial result exists in a one-row migration/schema check. | — | REQ_F4115.10.1 | N/A |
| FI-GL-SCHEMA-006 | Permission | The table has no direct public API; authenticated company and SYS scope checks belong to FI-GL-013/014. | I | REQ_F4115.10.1 | TODO in 004b |
| FI-GL-SCHEMA-007 | Relation | Posted journal FK and deletion protection require journals from 004a3 and FI-GL-018/023. | I | REQ_F4115.10.1 | TODO |
| FI-GL-SCHEMA-008 | Error | SQL constraint errors are proven; HTTP 400/409/422/500, timeout and translated UI belong to FI-GL-020/022. | I,E | REQ_F4115.10.1 | SQL PASS; HTTP/E TODO |
| FI-GL-SCHEMA-009 | File | No file input or export in the period schema. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2f unchanged period update preflight (2026-11-05T11:21:53+08:00)

This offline decision keeps an unchanged saved period distinct from a successful write. It is evaluated only after the saved version, identity, Posted-date retention and overlap checks; the eventual SQL transaction must re-read these facts under its company lock. The full WU-FI-004a2 service and SQL acceptance remain open.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-WRITE-019 | Normal | A changed Open/Closed state remains an allowed update. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-020 | Boundary | Equal saved dates and state return Unchanged, without implying a version increment. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-021 | Duplicate/conflict | A stale expected version still returns StaleVersion even when fields are identical. | U | REQ_F4115.10.1 | PASS |
| FI-GL-WRITE-022 | Partial result | Inapplicable: one pure decision makes no batch or saved change. | — | REQ_F4115.10.1 | N/A |
| FI-GL-WRITE-023 | Permission | Actor and company scope checks belong to the authorized SQL/HTTP service (FI-GL-013/014). | I,E | REQ_F4115.10.1 | TODO |
| FI-GL-WRITE-024 | State | A state-only change is not treated as unchanged; persisted Open/Closed checks remain FI-GL-015. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-025 | Relation | Posted-date protection still runs before the unchanged result; actual journal FK remains FI-GL-018/023. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-WRITE-026 | Error | SQL lock timeout and HTTP 409/422/500 translation remain FI-GL-020/022. | I,E | REQ_F4115.10.1 | TODO |
| FI-GL-WRITE-027 | File | Inapplicable: this preflight accepts no file. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a3a source replay preflight (2026-11-05T12:02:24+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SOURCE-001 | Normal | No saved key permits a new posting; identical committed key, version and fingerprint returns saved journal ID unchanged. | U | REQ_F4115.10.3 | PASS |
| FI-GL-SOURCE-002 | Boundary | Zero/negative company or source ID and version, blank or outer-whitespace module/type/fingerprint, or nonpositive saved journal ID are invalid. | U | REQ_F4115.10.3 | PASS |
| FI-GL-SOURCE-003 | Duplicate/conflict | Existing key with changed version or fingerprint conflicts; a saved row for a different company/module/type/source ID cannot replay. | U,I | REQ_F4115.10.3 | U PASS; SQL uniqueness I TODO in 004a3b |
| FI-GL-SOURCE-004 | Partial result | A replay decision carries the saved ID without a write; batch partial/all skipped is inapplicable to one source key. | U,I | REQ_F4115.10.3 | U PASS; persisted zero-change I TODO in 004a3 |
| FI-GL-SOURCE-005 | Permission | Pure identity includes company; authenticated caller and SYS scope belong to 004a3/004b. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-SOURCE-006 | State | Saved committed source is immutable, including soft-deleted history; pure rule cannot establish commit state. | U,I | REQ_F4115.10.3 | U PASS for conflict; I TODO |
| FI-GL-SOURCE-007 | Relation | Saved journal ID is returned only on exact replay; journal FK and MD account checks belong to 004a3. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-SOURCE-008 | Error | Changed version/fingerprint returns Conflict; HTTP 409, timeout recovery and translated feedback belong to 004a3/004b/c. | U,I,E | REQ_F4115.10.3 | U PASS; I/E TODO |
| FI-GL-SOURCE-009 | File | No file input exists for source replay. | — | REQ_F4115.10.3 | N/A |

### WU-FI-004a2k period update endpoint and rollback SQL checkpoint (2026-11-05T16:22:30+08:00)

`FinancePeriodWriteTests.UpdateRejectsSharedEndpointWithoutChangingSavedRowAndAcceptsAdjacentDay` uses a fresh reader after each decision. The three-sample memory gate was 1.293/1.328/1.344 GiB (DEFER) and independent `sqlcmd` login timed out, so these SQL assertions are compiled but **not executed**; no PASS is claimed.

Second checkpoint (2026-11-05T16:26:18+08:00): the gate again returned DEFER at 1.801/1.807/1.787 GiB, while independent `sqlcmd` returned 1. Static review found the assertions intact; the SQL result remains TODO.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-WRITE-028 | Normal/boundary | Extending January through February 28 is adjacent to a March 1 period and persists version 2. | I | REQ_F4115.10.1 | Compiled; SQL TODO |
| FI-GL-WRITE-029 | Duplicate/conflict | Extension through the March 1 shared endpoint, and later through March 2, returns Overlap. | I | REQ_F4115.10.1 | Compiled; SQL TODO |
| FI-GL-WRITE-030 | Partial result/error | After each rejected update, a separate connection sees the original dates, state and version; no partial write. | I | REQ_F4115.10.1 | Compiled; SQL TODO |
| FI-GL-WRITE-031 | Permission/state/relation/file | Existing FI-GL-013–018/020/023 cover authority, Posted state, references and errors; this one-row update has no file or batch input. | I,E | REQ_F4115.10.1 | Existing checks remain TODO |

2026-11-12T16:40:45+08:00 retry: SQL memory gate PASS (4.802/4.819/4.774 GiB), independent `sqlcmd` login passed. The targeted `UpdateRejectsSharedEndpointWithoutChangingSavedRowAndAcceptsAdjacentDay` passed 1/1, `FinancePeriodWriteTests` passed 8/8, and the full backend suite passed 3121/3121. FI-GL-WRITE-028–030 are PASS. The first fixture attempts exposed a stale PUR source model snapshot and a claim FK migration ordered before its two tables; both prerequisites were corrected and the full suite was rerun. The parent 004a2 posting shared-lock and HTTP acceptance remain TODO.

Traceability: REQ_F4115.10.1 → BR-FI-023 → FI-GL-WRITE-028–030 → `FinancePeriodWriteTests.UpdateRejectsSharedEndpointWithoutChangingSavedRowAndAcceptsAdjacentDay`.

### WU-FI-004a3d persisted source shape preflight (2026-11-05T16:16:11+08:00)

This is a pure BR-FI-025/028 check against the current `gl_source_key` SQL column shapes. It makes no SQL or source-authority claim. U=unit; FI-GL-009/010/016/023 still require real SQL.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|
| FI-GL-SOURCE-010 | Normal/boundary | Exact maximum module 20, type 30 and fingerprint 128 printable ASCII characters plus `int.MaxValue` version remain eligible. | U | REQ_F4115.10.3 | PASS |
| FI-GL-SOURCE-011 | Boundary/error | One character above each SQL text maximum, version above SQL `int`, non-ASCII and control characters return InvalidSource before a write. | U | REQ_F4115.10.3 | PASS |
| FI-GL-SOURCE-012 | Duplicate/conflict | Reject a lossy identity or fingerprint before comparing a saved permanent key; SQL key race and persisted replay remain FI-GL-008–010. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-SOURCE-013 | Partial result | One source preflight returns one decision with no partial or batch result. | — | REQ_F4115.10.3 | N/A |
| FI-GL-SOURCE-014 | Permission/state/relation | The pure rule gives no actor, company scope, committed source or MD authority; FI-GL-014/016/017 remain required. | I | REQ_F4115.10.2, REQ_F4115.10.3 | TODO |
| FI-GL-SOURCE-015 | File | No file input or output is accepted by this source preflight. | — | REQ_F4115.10.3 | N/A |

Traceability: REQ_F4115.10.3 → BR-FI-025/028 → FI-GL-SOURCE-010–015 → `GlSourceReplayRulesTests.SourceTextAndVersionMustFitPersistedSqlColumnsWithoutLoss`. SQL/HTTP acceptance remains pending.

### WU-FI-004a3b journal schema (2026-11-05T12:17:07+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SCHEMA-001 | Normal | Three FI tables, permanent source unique index, company FKs, line sequence uniqueness and Posted-date lookup exist. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS |
| FI-GL-SCHEMA-002 | Boundary | Positive source identity and one-sided positive line amounts are enforced by SQL checks; invalid rows are rejected. | I | REQ_F4115.10.2, REQ_F4115.10.3 | PASS |
| FI-GL-SCHEMA-003 | Duplicate/conflict | Reusing a company/module/type/source ID with different version/fingerprint fails unique index. Same source under another company remains separate. | I | REQ_F4115.10.3 | PASS for duplicate; other-company case belongs to 004a3 |
| FI-GL-SCHEMA-004 | Partial result | N/A: migration creates schema, no batch posting or partial acceptance path. | — | REQ_F4115.10.2 | N/A |
| FI-GL-SCHEMA-005 | Permission | N/A at schema layer; source authorization and company-scoped HTTP reads remain 004a3/004b. | I,E | REQ_F4115.10.2, REQ_F4115.10.3 | TODO |
| FI-GL-SCHEMA-006 | State | Posted status is the only persisted journal status; SQL immutability and reversal remain 004a3. | I | REQ_F4115.10.2 | Partial; TODO |
| FI-GL-SCHEMA-007 | Relation | Composite company FKs link header to period/source and lines to header; MD account stays scalar. | I | REQ_F4115.10.2, REQ_F4115.10.3 | PASS for FK metadata; cross-company rejection TODO 004a3 |
| FI-GL-SCHEMA-008 | Error | Missing table was observed red; malformed source/line SQL raises SqlException. HTTP 400/409/422/500/timeout feedback remains 004b/c. | I,E | REQ_F4115.10.2, REQ_F4115.10.3 | I PASS; E TODO |
| FI-GL-SCHEMA-009 | File | N/A: journal schema accepts no file. | — | REQ_F4115.10.2 | N/A |

### WU-FI-004a3l GL header preflight (2026-11-05T21:00:00+08:00)

U=unit. This pure decision uses caller-supplied saved-source and company-currency claims; real SQL must reload both and all periods under the posting transaction's company lock. It is not evidence of a Posted journal.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-GL-HEADER-001 | Normal | Canonical saved source, matching company/base currency, balanced whole draft and inclusive leap-day Open period return only that period ID. | U | REQ_F4115.10.1, REQ_F4115.10.2 | PASS |
| FI-GL-HEADER-002 | Boundary | Zero company, missing period set, invalid source text, lowercase/short/empty currency and altered draft totals return distinct failure without period ID. | U | REQ_F4115.10.1, REQ_F4115.10.2 | PASS |
| FI-GL-HEADER-003 | Duplicate/conflict | Two matching periods are ambiguous; permanent source replay and SQL period overlap remain FI-GL-008–010. | U,I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-HEADER-004 | Partial result | One invalid or missing draft leg rejects the whole header; no period ID or partial journal is returned. Batch posting is not in scope. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-HEADER-005 | Permission | Foreign source company and foreign company periods cannot authorize a period; actor and SYS scope remain FI-GL-013–014. | U,I | REQ_F4115.10.1, REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-HEADER-006 | State | Closed, missing and ambiguous periods have distinct decisions; source Draft/Pending/Rejected authority remains FI-GL-016. | U,I | REQ_F4115.10.1, REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-HEADER-007 | Relation | Source company, currency, balanced lines and period agree; authoritative MD accounts, mapping and saved source remain FI-GL-017–019. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-HEADER-008 | Error | Invalid input/currency/draft and period failures are named; HTTP 400/409/422/500, timeout and translated UI remain FI-GL-020–022. | U,I,E | REQ_F4115.10.1, REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-HEADER-009 | File | No file input or export is accepted by this pure header decision. | — | REQ_F4115.10.1, REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.1–2 → BR-FI-023/025–026/029 → FI-GL-HEADER-001–009 → `GlJournalHeaderRulesTests`. Permanent SQL posting and full FI-GL acceptance remain TODO.

### Remaining GL foundation product scenarios


| ID | Category | Scenario and expected result | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-GL-001 | Normal | Create Open period; saved business date within inclusive interval posts one balanced immutable journal and lines through FI. | I,E | REQ_F4115.10.1–2 | TODO |
| FI-GL-002 | Normal | SD invoice and PUR matched invoice each use their FI source adapter and one GL journal; totals equal saved AR/AP components. | I | REQ_F4115.10.2 | TODO |
| FI-GL-003 | Normal | Multiple accounts and tax legs retain deterministic sequence and saved MD account/mapping snapshots; zero tax omits a zero line. | U,I | REQ_F4115.10.2 | TODO |
| FI-GL-004 | Boundary | First/last inclusive day, month/year boundary and leap day resolve exactly one Open period from saved business date. | U,I | REQ_F4115.10.1–2 | TODO |
| FI-GL-005 | Boundary | Empty source/lines, one line, zero/negative amount, fifth money decimal, both debit/credit on one line and overflow return field/line error with zero writes. | U,I,E | REQ_F4115.10.2 | TODO |
| FI-GL-006 | Boundary | Maximum valid DECIMAL(19,4) total works; checked sum overflow and one-unit base imbalance fail without a rounding/suspense plug. | U,I | REQ_F4115.10.2 | TODO |
| FI-GL-007 | Duplicate/conflict | Inclusive period overlap, including shared endpoint, returns 409; adjacent nonoverlapping periods work. | I | REQ_F4115.10.1 | TODO |
| FI-GL-008 | Duplicate/conflict | Two SQL connections create overlapping periods or post the same source; only one period/journal wins, second conflicts or replays. | I | REQ_F4115.10.1,10.3 | TODO |
| FI-GL-009 | Duplicate/conflict | Same permanent source/version/fingerprint replays committed ID with changed=false, zero added lines/number/audit and no success toast. | I,E | REQ_F4115.10.3 | TODO |
| FI-GL-010 | Duplicate/conflict | Changed fingerprint/stale version returns 409; soft-deleted history cannot free source key; period stale edit returns 409. | I | REQ_F4115.10.1,10.3 | TODO |
| FI-GL-011 | Partial result | One invalid line or fault after source/header/line/AR/AP/upstream state/audit rolls back all rows and number; no partial success. | I,E | REQ_F4115.10.2 | TODO |
| FI-GL-012 | Partial result | All-skipped/all-failed batch and zero-row batch are inapplicable: one posting is atomic; unchanged replay is explicitly reported as unchanged. | I,E | REQ_F4115.10.2–3 | TODO |
| FI-GL-013 | Permission | Anonymous read is 401; missing GL.JOURNAL.VIEW or period permission is 403; arbitrary client journal POST is unavailable. | I,E | REQ_F4115.10.1–3 | TODO |
| FI-GL-014 | Permission | Cross-company or SYS out-of-scope period/journal/source/account ID returns 404; forged company/actor/date/amount cannot alter posting. | I,E | REQ_F4115.10.1–3 | TODO |
| FI-GL-015 | State | Missing, overlapping or Closed period blocks posting; close/reopen uses version, and Posted journal remains readable and immutable. | I,E | REQ_F4115.10.1–2 | TODO |
| FI-GL-016 | State | Draft/Pending/Rejected/deleted/unsaved source cannot post; an issuing source may post only in its same transaction before final Posted flag. | I | REQ_F4115.10.2 | TODO |
| FI-GL-017 | Relation | Missing, inactive, deleted, non-leaf or wrong-company MD account and missing mapping fail before GL write; `IAccountUsage` protects Posted references. | I | REQ_F4115.10.2 | TODO |
| FI-GL-018 | Relation | Posted journal prevents period deletion/date move excluding its date; later MD changes cannot rewrite saved account and amount snapshots. | I | REQ_F4115.10.1–3 | TODO |
| FI-GL-019 | Error | Wrong base currency, source version, saved totals, balance or unavailable MD/FI contract returns named 409/422 and leaves upstream not Posted. | U,I | REQ_F4115.10.2 | TODO |
| FI-GL-020 | Error | HTTP 400/409/422/500 with traceId, timeout and network break show translated reason; fresh committed source lookup distinguishes success from safe retry. | I,E | REQ_F4115.10.1–3 | TODO |
| FI-GL-021 | Read/UI | Stable paged company/SYS-scope list/detail shows saved lines/totals, empty/search-empty/no-permission; no uncommitted or foreign-company data. | I,E | REQ_F4115.10.3 | TODO |
| FI-GL-022 | UI | Three languages and light/dark normal, validation, success, unchanged replay, permission and server error states match fresh GL/source reads. | E | REQ_F4115.10.1–3 | TODO |
| FI-GL-023 | Database/audit | Real SQL proves permanent source unique key, period lock, FI FKs/indexes/checks, immutable Posted history, audit rollback and reversible migration. | I | REQ_F4115.10.1–3 | TODO |
| FI-GL-024 | File | No import/export in this GL slice: empty, malformed, oversized, wrong-encoding and missing/extra-column files are inapplicable until a separate feature exists. | — | REQ_F4115.10.3 | N/A |

### WU-FI-004a3c base amount preflight (2026-11-05T16:06:30+08:00)

This pure preflight covers BR-FI-026 before the SQL posting service. It never authorizes a source, account or period and never writes a journal. U=unit; later I/E checks remain FI-GL-001–024.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-GL-BAL-001 | Normal | Two or more one-sided base legs with equal positive totals return exact debit and credit totals. | U | REQ_F4115.10.2 | PASS |
| FI-GL-BAL-002 | Boundary | Null/empty/one line, zero/negative/both-sided leg, fifth decimal, SQL decimal(19,4) excess and sum overflow have distinct invalid outcomes with no rounded plug. | U | REQ_F4115.10.2 | PASS |
| FI-GL-BAL-003 | Duplicate/conflict | A repeated account is valid as a separate ordered leg; balance validation does not merge lines or decide source replay. | U | REQ_F4115.10.2, REQ_F4115.10.3 | PASS for separate repeated account; source replay remains FI-GL-009/010 |
| FI-GL-BAL-004 | Partial result | Invalid leg rejects the whole candidate; there is no batch partial, all-skipped or zero-row success. | U | REQ_F4115.10.2 | PASS |
| FI-GL-BAL-005 | Permission | No actor or company access in a pure amount rule; FI source and HTTP authorization remain FI-GL-013/014. | I,E | REQ_F4115.10.2 | N/A here; later TODO |
| FI-GL-BAL-006 | State | No source or journal state in a pure amount rule; Posted immutability remains FI-GL-015/016/023. | I | REQ_F4115.10.2 | N/A here; later TODO |
| FI-GL-BAL-007 | Relation | Positive account ID is required, but MD account eligibility/mapping remains FI-GL-017. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-BAL-008 | Error | Unbalanced totals report imbalance; arithmetic/SQL range excess reports overflow without throwing or returning misleading totals. HTTP errors remain FI-GL-019/020. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-BAL-009 | File | No file is accepted in the base amount preflight. | — | REQ_F4115.10.2 | N/A |

### WU-FI-004a3e account reference and snapshot preflight (2026-11-05T16:35:48+08:00)

This pure rule consumes an MD public-contract result plus FI-supplied expected/current mapping versions. U=offline unit; it does not query MD, authorize a caller, persist a line or prove a SQL rollback.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-GL-ACCOUNT-001 | Normal | Matching same-company ID/code, active leaf account and mapping version yields scalar account/name/version snapshot. | U | REQ_F4115.10.2 | PASS |
| FI-GL-ACCOUNT-002 | Boundary | Zero company/ID/version, empty, spaced, nondigit or over-30-character code and blank/over-200-character name reject without snapshot. | U | REQ_F4115.10.2 | PASS |
| FI-GL-ACCOUNT-003 | Duplicate/conflict | Changed FI mapping version wins before missing account; changed MD ID or code rejects. Concurrent mapping/account change and version conflict require SQL posting. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-ACCOUNT-004 | Partial result | One invalid account rejects its candidate without a partial snapshot; atomic multi-line rollback belongs to FI-GL-011. No batch/all-skipped operation exists. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-ACCOUNT-005 | Permission | Wrong company rejects; actor and SYS scope remain FI-GL-013/014. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-ACCOUNT-006 | State | Inactive and nonleaf accounts reject; MD `RequirePostableAsync` handles deleted/missing account as 404. Posting source state remains FI-GL-016. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-ACCOUNT-007 | Relation | MD public result must match FI account reference; posted usage protection via `IAccountUsage` and persisted immutable snapshot remain FI-GL-017/018. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-ACCOUNT-008 | Error | Pure outcomes identify invalid input, mapping, missing, company, changed, inactive, nonleaf and malformed snapshot; HTTP 400/409/422/500/timeout feedback remains FI-GL-019/020. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-ACCOUNT-009 | File | No file input is accepted by this pure account preflight. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.1 → BR-FI-023,029–030 → FI-GL-001,004,007–008,010,013–015,018,020,022–023; REQ_F4115.10.2 → BR-FI-024–027,029–030 → FI-GL-001–006,008,011–017,019–020,022–023 and FI-GL-ACCOUNT-001–009; REQ_F4115.10.3 → BR-FI-028–030 → FI-GL-008–010,012–014,018,020–024. Real SQL and UI tests remain TODO.

### WU-FI-004a3f whole-journal offline draft (2026-11-05T16:45:51+08:00)

This pure assembly uses already checked account snapshots and BR-FI-026 amounts. U=offline unit. It does not fetch authoritative accounts or mapping, hold a SQL lock, persist a line, or accept an HTTP/file request.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-GL-DRAFT-001 | Normal | Two same-company, same-mapping account snapshots and balanced legs produce ordered complete lines and equal totals. | U | REQ_F4115.10.2 | PASS |
| FI-GL-DRAFT-002 | Boundary | Zero company/mapping, no legs, malformed snapshot name or excessive amount precision rejects. | U | REQ_F4115.10.2 | PASS |
| FI-GL-DRAFT-003 | Duplicate/conflict | Repeated account legs retain separate sequence; changed mapping rejects. Concurrent mapping change remains SQL TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-DRAFT-004 | Partial result | An invalid second account or amount returns no first line and zero totals; there is no batch skip. | U,I | REQ_F4115.10.2 | U PASS; SQL rollback TODO |
| FI-GL-DRAFT-005 | Permission | Foreign company rejects; caller/SYS scope checks remain FI-GL-013/014. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-DRAFT-006 | State | Inactive/nonleaf account result rejects; saved source and period states remain FI-GL-004/016. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-DRAFT-007 | Relation | Scalar account ID/code/name/account version/mapping version remain attached to each line; durable snapshots and MD usage remain FI-GL-017/018. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-DRAFT-008 | Error | Result carries the failing one-based line or amount status; HTTP 400/409/422/500/timeout feedback remains FI-GL-019/020. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-DRAFT-009 | File | No file input or output in this pure draft. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-026/027/029 → FI-GL-DRAFT-001–009 → `GlJournalLineDraftRulesTests`. Durable SQL and UI acceptance remain FI-GL-001–024.

### WU-FI-004a3g repeated account snapshot consistency (2026-11-05T16:52:27+08:00)

U=offline unit. This slice accepts already checked scalar snapshots; it does not read MD or SQL.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-GL-CONSIST-001 | Normal | Distinct account snapshots build a balanced ordered draft. | U | REQ_F4115.10.2 | PASS via FI-GL-DRAFT-001 |
| FI-GL-CONSIST-002 | Boundary | Same account ID and code with identical name/version can appear twice as separate legs. | U | REQ_F4115.10.2 | PASS |
| FI-GL-CONSIST-003 | Duplicate/conflict | Same ID with changed code/name/version, or same code with different ID, returns `SnapshotConflict` at later line. | U | REQ_F4115.10.2 | PASS |
| FI-GL-CONSIST-004 | Partial result | Conflict on second leg returns zero lines and totals; no partial batch result is exposed. | U | REQ_F4115.10.2 | PASS |
| FI-GL-CONSIST-005 | Permission | Foreign company remains rejected before consistency comparison; actor scope remains SQL/HTTP TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-CONSIST-006 | State | Inactive or nonpostable MD account remains rejected by account preflight; fresh state check remains SQL TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-CONSIST-007 | Relation | Two lines cannot claim incompatible snapshots for one MD account; authoritative MD/usage checks remain SQL TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-CONSIST-008 | Error | Conflict reports one-based line; 400/409/422/500/timeout and translated feedback remain WU-FI-004b/c. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-CONSIST-009 | File | No file is accepted by this pure rule. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-027/029 → FI-GL-CONSIST-001–009 → `GlJournalLineDraftRulesTests`. Durable snapshots, posting and UI remain FI-GL-001–024.

### WU-FI-004a3h missing draft leg guard (offline)

The pure draft builder may receive an incomplete candidate array or account result from an upstream assembler. It must report the later line and expose no earlier line or totals. U=unit; authoritative SQL posting remains FI-GL-001–024.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-NULL-001 | Normal | Complete account results still create two ordered balanced legs. | U | REQ_F4115.10.2 | PASS via FI-GL-DRAFT-001 |
| FI-GL-NULL-002 | Boundary | Null candidate or null account result on the second leg gives `InvalidAccountSnapshot` and line 2 without an exception. | U | REQ_F4115.10.2 | PASS |
| FI-GL-NULL-003 | Duplicate/conflict | Repeated valid account legs remain separate; incomplete later leg is rejected even after a valid repeated leg. No source replay is decided here. | U,I | REQ_F4115.10.2 | U PASS via draft tests; I TODO |
| FI-GL-NULL-004 | Partial result | Invalid later leg returns zero lines and zero totals; batch skip and all-skipped are inapplicable to one journal. | U,I | REQ_F4115.10.2 | U PASS; SQL rollback TODO |
| FI-GL-NULL-005 | Permission | The pure builder has no actor; wrong-company snapshots already reject, while SYS permission/scope remain FI-GL-013/014. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-NULL-006 | State | Inactive/nonpostable account results already reject; fresh saved-source and period state remain SQL TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-NULL-007 | Relation | A missing MD account result cannot become a durable FI account reference; MD authoritative recheck and usage remain FI-GL-017/018. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-NULL-008 | Error | Missing leg reports a stable result instead of an exception; HTTP 400/409/422/500/timeout feedback remains FI-GL-019/020. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-NULL-009 | File | The draft builder accepts no file. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-026/027 → FI-GL-NULL-001–009 → `GlJournalLineDraftRulesTests`. This does not establish SQL posting acceptance.

### WU-FI-004a3i account rejection reason (offline)

U=offline unit. The result identifies the rejected MD preflight reason and line; SQL authority and user facing messages remain FI-GL-001–024.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-REASON-001 | Normal | Allowed accounts still produce a complete balanced draft with no account error. | U | REQ_F4115.10.2 | PASS via FI-GL-DRAFT-001 |
| FI-GL-REASON-002 | Boundary | Null account code in an allowed snapshot reports `InvalidSnapshot` at line 2 without throwing. | U | REQ_F4115.10.2 | PASS |
| FI-GL-REASON-003 | Duplicate/conflict | A changed account or mapping reason survives in the rejected draft; saved-source replay and concurrent mapping change require SQL. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-REASON-004 | Partial result | Any rejected second account yields no lines or totals; batch skip is inapplicable to one journal. | U,I | REQ_F4115.10.2 | U PASS; SQL rollback TODO |
| FI-GL-REASON-005 | Permission | Wrong-company MD result retains `WrongCompany`; actor scope remains SQL/HTTP TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-REASON-006 | State | Inactive and nonpostable MD statuses stay distinct; fresh account state remains SQL TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-REASON-007 | Relation | Missing MD account retains `Missing`; `IAccountUsage` and permanent snapshot remain TODO. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-REASON-008 | Error | Failed MD result reports its reason and one-based line; missing result has no reason. HTTP 400/409/422/500/timeout and translated feedback remain FI-GL-019/020. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-REASON-009 | File | Pure draft accepts no file input. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-027/029 → FI-GL-REASON-001–009 → `GlJournalLineDraftRulesTests`. SQL and UI acceptance remain open.

### WU-FI-004a3j posting-time draft recheck (offline)

At the eventual transaction boundary, compare every draft line against a fresh MD public result and the current FI mapping version. This pure rule receives those values; it does not fetch authoritative data. U=unit, I=real SQL, E=browser.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-RECHECK-001 | Normal | Every fresh account has the same company, identity, code, name and version as its ordered draft line. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RECHECK-002 | Boundary | Missing fresh result rejects at its line; mismatched count or sequence rejects as invalid input; malformed input has no successful decision. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RECHECK-003 | Duplicate/conflict | A renamed or reversioned account, changed mapping version or repeated account with inconsistent fresh state rejects the whole draft. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RECHECK-004 | Partial result | A later rejection yields no accepted line prefix; batch skip and all-skipped do not apply to one journal. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RECHECK-005 | Permission | Wrong company is rejected; actor scope is checked at SQL/HTTP layer. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RECHECK-006 | State | Inactive or nonpostable fresh account is rejected; saved source/period state remains SQL work. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RECHECK-007 | Relation | MD usage protection and permanent FI snapshot remain SQL work. | I | REQ_F4115.10.2 | TODO |
| FI-GL-RECHECK-008 | Error | Returns reason and one-based line; 400/409/422/500/timeout and translated UI remain 004b/c. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-RECHECK-009 | File | No file input exists. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-027/029 → FI-GL-RECHECK-001–009 → `GlJournalDraftRecheckRulesTests`; transactional authority remains FI-GL-001–024.

### WU-FI-004a3o cross-line consistency at posting recheck (offline)

The preflight must reject a draft mutated after construction or contradictory fresh MD results across repeated account references. U=unit; the writer's SQL authority and transaction remain FI-GL-001–024.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-RECHECK-CONSIST-001 | Normal | Repeated identical account snapshots on separate debit and credit legs remain valid. | U | REQ_F4115.10.2 | PASS |
| FI-GL-RECHECK-CONSIST-002 | Boundary | Empty or malformed account code on a later line is rejected at that line. | U | REQ_F4115.10.2 | PASS |
| FI-GL-RECHECK-CONSIST-003 | Duplicate/conflict | Same account ID with a different code, name or version, or one code with two IDs, rejects the whole draft at the later line even when each fresh result matches its line. | U | REQ_F4115.10.2 | PASS |
| FI-GL-RECHECK-CONSIST-004 | Partial result | No successful decision or accepted prefix follows a cross-line conflict. Batch partial/all skipped do not apply to one journal. | U | REQ_F4115.10.2 | PASS |
| FI-GL-RECHECK-CONSIST-005 | Permission | Each fresh result still belongs to the same company; actor scope requires SQL/HTTP. | U,I | REQ_F4115.10.2 | U existing; I TODO |
| FI-GL-RECHECK-CONSIST-006 | State | Inactive/nonpostable fresh result is rejected before cross-line consistency; Posted writes remain immutable in SQL. | U,I | REQ_F4115.10.2 | U existing; I TODO |
| FI-GL-RECHECK-CONSIST-007 | Relation | FI checks MD's public results and does not read its table or create a cross-module FK; permanent snapshot and usage protection remain SQL work. | U,I | REQ_F4115.10.2 | U existing; I TODO |
| FI-GL-RECHECK-CONSIST-008 | Error | Conflict returns named status and one-based later line; HTTP 400/409/422/500/timeout and translated UI remain 004b/c. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-RECHECK-CONSIST-009 | File | No file input exists. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-027/029 → FI-GL-RECHECK-CONSIST-001–009 → `GlJournalDraftRecheckRulesTests`. Durable acceptance remains FI-GL-001–024.

### WU-FI-004a3k posting-time draft amount recheck (offline)

U=offline unit. This rule receives the existing whole-journal draft and caller-supplied current MD results; SQL source, mapping authority, company lock and persistence remain FI-GL-001–024.

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-GL-AMOUNT-001 | Normal | Unchanged balanced lines and matching positive totals pass the full recheck. | U | REQ_F4115.10.2 | PASS |
| FI-GL-AMOUNT-002 | Boundary | A line changed to both sides or to over-four-decimal precision is rejected with line and amount reason. | U | REQ_F4115.10.2 | PASS |
| FI-GL-AMOUNT-003 | Duplicate/conflict | A balanced draft changed to an unbalanced amount or mismatched header totals is rejected; no persisted key is claimed. | U,I | REQ_F4115.10.2 | U PASS; SQL TODO |
| FI-GL-AMOUNT-004 | Partial result | Any invalid line or total rejects the complete draft; no partial journal is returned. | U,I | REQ_F4115.10.2 | U PASS; SQL TODO |
| FI-GL-AMOUNT-005 | Permission | Pure recheck cannot grant posting permission; company scope and source authorization belong to 004a3/004b. | I,E | REQ_F4115.10.2 | TODO |
| FI-GL-AMOUNT-006 | State | A changed draft cannot be treated as Posted; committed journal immutability belongs to 004a3. | U,I | REQ_F4115.10.2 | U PASS; SQL TODO |
| FI-GL-AMOUNT-007 | Relation | Current MD account identity is checked before amount balance; no MD table is read directly. | U,I | REQ_F4115.10.2 | U PASS; SQL TODO |
| FI-GL-AMOUNT-008 | Error | Invalid amount returns a named status, line and reason where available; HTTP 400/409/422/500, timeout and translated UI belong to 004b/c. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-AMOUNT-009 | File | No file input is accepted in this rule. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2 → BR-FI-026/027 → FI-GL-AMOUNT-001–009 → `GlJournalDraftRecheckRulesTests`. SQL posting acceptance remains open.

## WU-FI-005a2a sales collection account map tests (2026-11-14T15:19:02+08:00, ADR-120)

`myerp-test-scenarios` applied. Real SQL in `FinancePostingServiceTests.CollectionMapping.cs` (`myerp_test`, production FinanceModule registration). Red first: with the entity registered but no migration, all 29 `*Collection*` tests failed on the pending model change; green 29/29 after the migration (8 new + 21 schema). Each trigger case runs in its own transaction because a trigger `THROW` dooms it.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-MAP-001 | Boundary, duplicate | Unique company index; two non-null `varchar(30)` codes; guard trigger exists; second row for a company, blank code in either or both columns, equal codes (also differing only by case/space, and by update), 31-character code, company 0, version 0 (insert and update) rejected; 30-character code and a version-2 update saved | I | Pass | REQ_F4115.1.7 |
| FI-COLL-MAP-002 ×4 | State (no delete / rewind), relation | DELETE, update without version change, update keeping version 1 and company change each rejected by trigger 51030 with nothing left | I | Pass | REQ_F4115.1.7 |
| FI-COLL-MAP-003 | Configuration | FinanceModule registers exactly one `ISalesCollectionAccountMapSource`; `FI/SalesCollection` resolves to `SalesCollectionAccountMapStore`, `FI/CollectionWriteOff` to `CollectionWriteOffMappingVersionSource`; SD/Invoice and PUR/PurchaseInvoice still resolve to their own stores | I | Pass | REQ_F4115.1.7 |
| FI-COLL-MAP-004 | Normal, permission (company isolation), missing | No row → null / 0 / 0; another company's row and the same company's SD and purchase maps are invisible; create → version 1 on all three interfaces; update → version 2; another company ID or 0 from this scope → null / 0 / 0 | I | Pass | REQ_F4115.1.7 |
| FI-COLL-MAP-005 | Concurrency | Inside the caller's transaction the account read sees version 1; another connection updates to version 2; both GL version sources read 2 (no cache) and the caller transaction stays open | I | Pass | REQ_F4115.1.7 |

Not applicable here: partial result and file (single-row configuration, no batch or upload); 400/422/500 HTTP errors and permissions (no API until 005a2d); posting with the map and the MD fund-account bank ledger (005a2b/c).

## WU-FI-005a1 collection posted-source schema tests (2026-11-14)

The test file is `tests/backend.integration/MyERP.IntegrationTests/Database/FinanceCollectionSchemaTests.cs`. It runs against real SQL (`myerp_test`). `myerp-test-scenarios` was applied to the schema part of FI-AR-COLL-001–028. Every rejection must raise a constraint error: 547 (check or FK), 2601/2627 (unique) or 51029 (collection triggers). Any other error fails the test, including 208 for a missing table. Theories assert the exact number, so a check cannot hide a missing trigger. The tests were red 21/21 before the migration and green 21/21 after it.

| Test | Covers | Result |
|---|---|---|
| `CollectionTablesHavePermanentKeysForeignKeysAndLookupIndexes` | Three tables, 11 unique/lookup indexes, 8 composite FKs, 3 triggers, decimal(19,4)/nvarchar(50)/char(3)/date, no `is_deleted` (FI-AR-COLL-026) | Pass |
| `ReceiptSourceKeyJournalAndBankReferenceArePermanentlyUnique` | Duplicate source key with another version or fingerprint; one receipt per journal; the same bank reference (including a case-only difference) rejected in the same company and bank; another bank or another company is independent (FI-AR-COLL-008/010) | Pass |
| `SqlRejectsInvalidReceiptRows` ×9 | Wrong type, zero or negative amount, unapplied > amount or < 0 (547); inserted part-applied (51029, BR-FI-034); lowercase currency, blank reference, bank 0 (FI-AR-COLL-005 schema part) | Pass |
| `SqlRejectsBlankReceiptIdentityUnknownCustomerAndForeignJournal` | Blank fingerprint, version or source 0, customer without a credit key, another company's journal (FI-AR-COLL-015 schema part) | Pass |
| `ReceiptOnlyAllowsUnappliedAmountToDecrease` | Unapplied may decrease to 400 and then to 0 with a version bump. Changing amount, customer, source version/ID, fingerprint, journal, date, bank or reference, increasing unapplied, or deleting → 51029 (FI-AR-COLL-018 schema part) | Pass |
| `SettlementMatchesItsReceiptAndIsPermanent` | Permanent key; one per journal; another company's receipt; zero or negative total; several settlements per receipt allowed. A different customer or currency from the receipt, or an update or delete → 51029 (FI-AR-COLL-020 schema part) | Pass |
| `AllocationIsUniquePerSettlementAndReceivableButReceiptMayFundTheSameInvoiceAgain` | Duplicate settlement/receivable rejected; a later settlement may allocate the same receipt to the same invoice; zero or negative amount and another company's receivable rejected; committed sum per receipt read back (FI-AR-COLL-007 schema part) | Pass |
| `AllocationMismatchOrMutationIsRejectedByTrigger` ×6 | Receipt differs from the settlement's, receivable of another customer or currency, `Return` receivable, update, delete → 51029 (FI-AR-COLL-018/020 schema part) | Pass |

The following do not apply to a schema-only slice: partial-result, permission, state-workflow, error/timeout, UI and file scenarios. Aggregate caps and races are not SQL constraints either. These stay with 005a2/005a3/005b/005c, and FI-AR-COLL rows below remain TODO.

## WU-FI-005d sales collection and settlement scenarios (design; product tests TODO)

The `myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories are all covered below. U=unit, I=real SQL/authorized HTTP, E=Playwright. Every E case must compare message/style/count/reason with a fresh API or list read of receipt, allocation, GL and AR exposure. WU-FI-005a/b/c first write failing tests, then implement; no executable financial product test is delivered here.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AR-COLL-001 | Normal | Save a positive Draft receipt; no journal, clearing or AR change before final approval. | I,E | REQ_F4115.1.2 | TODO |
| FI-AR-COLL-002 | Normal | SYS final approval posts one bank debit/clearing credit; unapplied equals received and open AR is unchanged. | I,E | REQ_F4115.1.4 | TODO |
| FI-AR-COLL-003 | Normal | Apply one receipt to one invoice; clearing debit/AR credit and committed FI open AR decrease equally. | I,E | REQ_F4115.5.2, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-004 | Normal | Partial settlement of several invoices leaves exact unapplied receipt and open AR; subsequent settlement uses remainder. | I,E | REQ_F4115.5.1, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-005 | Boundary | Empty customer/bank/reference/currency/date, zero/negative ID/amount, fifth decimal, max valid DECIMAL(19,4) and overflow identify fields and save nothing. | U,I,E | REQ_F4115.1.2, REQ_F4115.5.2 | TODO |
| FI-AR-COLL-006 | Boundary | Month/year/leap-day receipt and settlement business dates resolve an inclusive Open GL period; missing/Closed period posts nothing. | U,I | REQ_F4115.1.4, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-007 | Boundary | Zero or >1000 allocation lines, duplicate invoice row, zero line and sum overflow fail all; exact final remainder succeeds. | U,I,E | REQ_F4115.5.2, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-008 | Duplicate/conflict | Same bank reference in one company/bank, including deleted Posted history, is 409; distinct bank/company references are independent. | I | REQ_F4115.1.2, REQ_F4115.1.4 | TODO |
| FI-AR-COLL-009 | Duplicate/conflict | Identical committed receipt or settlement source replay returns same IDs, changed=false, zero extra GL/audit/exposure and warning UI. | I,E | REQ_F4115.1.4, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-010 | Duplicate/conflict | Changed fingerprint or stale version is 409; deleted history cannot free source key. | I | REQ_F4115.1.3, REQ_F4115.5.3 | TODO |
| FI-AR-COLL-011 | Duplicate/conflict | Two SQL connections allocate the same receipt or invoice concurrently; locks serialize and reject the losing over-allocation. | I | REQ_F4115.5.4 | Pass (FI-COLL-RACE-001～003, 2026-11-14) |
| FI-AR-COLL-012 | Partial result | Invalid second allocation or fault after receipt, line, journal, SYS/audit save rolls back every row, number and exposure; row reason appears. | I,E | REQ_F4115.1.4, REQ_F4115.5.4 | Partial (I: FI-COLL-WO-005, FI-COLL-RACE-004～005; SYS numbering and E pending 005b) |
| FI-AR-COLL-013 | Partial result | Batch partial/all-skipped/all-failed/zero-row outcomes are inapplicable: one receipt/settlement is atomic and zero lines are rejected. | U,I | REQ_F4115.5.2, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-014 | Permission | Anonymous 401, missing distinct receipt/settlement action permission 403; VIEW alone cannot submit or approve. | I,E | REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.6, REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.6 | TODO |
| FI-AR-COLL-015 | Permission | Cross-company and SYS out-of-scope receipt/invoice/bank IDs return 404; forged company/customer/actor/amount cannot change FI. | I,E | REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.6, REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.6 | TODO |
| FI-AR-COLL-016 | State | Draft/Rejected edit/delete succeeds by version; Pending, Posted and soft-deleted edit/delete fail with named reason. | I,E | REQ_F4115.1.3, REQ_F4115.1.6, REQ_F4115.5.3, REQ_F4115.5.6 | TODO |
| FI-AR-COLL-017 | State | Pending rejection preserves reason/history and changes no GL/AR; zero-step final approval still posts in same transaction. | I,E | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.5.4, REQ_F4115.5.5 | TODO |
| FI-AR-COLL-018 | State | Unsaved, Draft, Rejected or deleted receipt cannot fund a settlement; Posted allocation cannot be changed or deleted. | I | REQ_F4115.5.2, REQ_F4115.5.4, REQ_F4115.5.6 | TODO |
| FI-AR-COLL-019 | Relation | Missing, inactive/deleted, nonpostable or wrong-company MD bank/account fails before GL; posted reference protects history. | I | REQ_F4115.1.4, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-020 | Relation | Wrong customer/company/currency, credited/fully settled invoice or amount above invoice open balance fails with specific row reason. | I,E | REQ_F4115.5.2, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-021 | Relation | Receipt approval leaves SD unbilled commitments and FI open AR unchanged; settlement changes only committed FI AR and credit snapshot. | I | REQ_F4115.1.4, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-022 | Error | HTTP 400/409/422/500 with traceId, timeout and network loss display translated reason; unknown commit uses fresh source lookup. | I,E | REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.6, REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.6 | TODO |
| FI-AR-COLL-023 | Error | FI, GL, SYS, MD or audit failure after an intermediate write leaves no Posted receipt/settlement, GL or AR change. | I | REQ_F4115.1.4, REQ_F4115.5.4 | Partial (FI/GL/caller faults: FI-COLL-POST-006, FI-COLL-WO-007, FI-COLL-RACE-004～005; SYS/MD document callers pending 005b) |
| FI-AR-COLL-024 | Read/UI | Stable paged reads show original, allocated/unapplied, open AR and journal; empty/search-empty/denied states and foreign-company hiding. | I,E | REQ_F4115.1.1, REQ_F4115.5.1 | TODO |
| FI-AR-COLL-025 | UI | Three languages and light/dark normal, validation, success, unchanged, error and timeout states; receipt toast says unapplied, settlement toast matches fresh saved balances. | E | REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.4, REQ_F4115.5.5 | TODO |
| FI-AR-COLL-026 | Database/audit | SQL unique source/reference constraints, ordered locks, FI FKs/indexes, checked balances, immutable Posted history and reversible migration. | I | REQ_F4115.1.2, REQ_F4115.1.4, REQ_F4115.5.2, REQ_F4115.5.4 | TODO |
| FI-AR-COLL-027 | File | No import/export in this slice: empty, malformed, oversized, wrong-encoding, missing/extra-column files are inapplicable. | — | REQ_F4115.1.1, REQ_F4115.5.1 | N/A |
| FI-AR-COLL-028 | Scope | Cross-currency, refund, bank reconciliation, bad-debt forgiveness and posted reversal are rejected until separate authorized contracts exist. | I,E | REQ_F4115.1.4, REQ_F4115.5.4 | TODO |

Traceability: REQ_F4115.1.1–6 → BR-FI-031–034,036,038–040 → FI-AR-COLL-001–002,005–006,008–010,012,014–017,019,021–028. REQ_F4115.5.1–6 → BR-FI-031–032,034–040 → FI-AR-COLL-003–007,009–018,020–028. All real SQL, HTTP and UI cases remain TODO.

## WU-FI-006d purchase payment and AP settlement scenarios (design; product tests TODO)

The `myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories are covered below. U=unit, I=real SQL/authorized HTTP, E=Playwright. Each E case asserts translated message, style, count and row reason against a fresh API/list read of payment, allocation, GL and open AP. WU-FI-006a/b/c first write failing tests, then implement; no executable payment product test is delivered here.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-001 | Normal | Save positive Draft payment; no journal, unapplied payment or open AP change before final approval. | I,E | REQ_F4115.3.2 | TODO |
| FI-AP-PAY-002 | Normal | SYS final approval posts one clearing debit/bank credit; unapplied equals posted amount while open AP stays unchanged. | I,E | REQ_F4115.3.4 | TODO |
| FI-AP-PAY-003 | Normal | Apply one payment to one payable; AP debit/clearing credit equals committed allocation and open AP decreases equally. | I,E | REQ_F4115.6.2,6.4 | TODO |
| FI-AP-PAY-004 | Normal | Partial settlement of several payables leaves exact unapplied payment and open AP; a later settlement may use the remainder. | I,E | REQ_F4115.6.1,6.4 | TODO |
| FI-AP-PAY-005 | Boundary | Missing supplier/bank/reference/currency/date, zero/negative ID or amount, fifth money decimal, maximum DECIMAL(19,4) and overflow return field errors without writes. | U,I,E | REQ_F4115.3.2,6.2 | TODO |
| FI-AP-PAY-006 | Boundary | Month/year/leap-day saved dates resolve exactly one inclusive Open GL period; missing/Closed period leaves payment or settlement unposted. | U,I | REQ_F4115.3.4,6.4 | TODO |
| FI-AP-PAY-007 | Boundary | Zero or >1000 allocation lines, duplicate payable row, zero line and sum overflow reject all; exact final remainder succeeds. | U,I,E | REQ_F4115.6.2,6.4 | TODO |
| FI-AP-PAY-008 | Duplicate/conflict | Same bank reference within company/bank, including deleted Posted history, returns 409; other bank or company is independent. | I | REQ_F4115.3.2,3.4 | TODO |
| FI-AP-PAY-009 | Duplicate/conflict | Identical committed payment/settlement replay returns stable IDs and changed=false with no extra journal/audit/AP effect; UI warns unchanged. | I,E | REQ_F4115.3.4,6.4 | TODO |
| FI-AP-PAY-010 | Duplicate/conflict | Changed fingerprint, stale version or reuse of a deleted historical source key returns 409. | I | REQ_F4115.3.3,6.3 | TODO |
| FI-AP-PAY-011 | Duplicate/conflict | Two SQL connections allocate same payment or payable concurrently; loser rereads and cannot over-allocate. | I | REQ_F4115.6.4 | TODO |
| FI-AP-PAY-012 | Partial result | Invalid second row or injected failure after number, allocation, GL, SYS or audit write rolls back all changes; UI names the row and shows zero change. | I,E | REQ_F4115.3.4,6.4 | TODO |
| FI-AP-PAY-013 | Partial result | Partial/all-skipped/all-failed/zero-row batch outcomes are inapplicable: one atomic settlement rejects zero lines and never silently skips. | U,I | REQ_F4115.6.2,6.4 | TODO |
| FI-AP-PAY-014 | Permission | Anonymous 401, absent payment/settlement action permission 403; VIEW does not grant create/submit/final approval. | I,E | REQ_F4115.3.1–6,6.1–6 | TODO |
| FI-AP-PAY-015 | Permission | Cross-company and SYS out-of-scope payment/payable/bank IDs return 404; forged company/supplier/actor/amount cannot change FI. | I,E | REQ_F4115.3.1–6,6.1–6 | TODO |
| FI-AP-PAY-016 | State | Draft/Rejected edit/delete by version succeeds; Pending, Posted or deleted edits/deletes fail with state reason. | I,E | REQ_F4115.3.3,3.6,6.3,6.6 | TODO |
| FI-AP-PAY-017 | State | Pending rejection preserves reason/history without GL/AP effect; zero-step SYS final approval still posts in one transaction. | I,E | REQ_F4115.3.4–5,6.4–5 | TODO |
| FI-AP-PAY-018 | State | Unsaved, Draft, Rejected or deleted payment cannot fund settlement; Posted allocation remains immutable. | I | REQ_F4115.6.2,6.4,6.6 | TODO |
| FI-AP-PAY-019 | Relation | Missing/inactive/deleted/nonpostable or wrong-company MD bank/account/supplier fails before GL; Posted reference protects history. | I | REQ_F4115.3.4,6.4 | TODO |
| FI-AP-PAY-020 | Relation | Wrong supplier/company/currency, fully settled or credited payable, or row above open payable rejects whole settlement with specific row reason. | I,E | REQ_F4115.6.2,6.4 | TODO |
| FI-AP-PAY-021 | Relation | Payment approval leaves FI open AP unchanged; only committed allocations decrease it, without editing PUR source or original payable. | I | REQ_F4115.3.4,6.4 | TODO |
| FI-AP-PAY-022 | Error | HTTP 400/409/422/500 with traceId, timeout and network loss display translated reason; unknown commit requires fresh source lookup. | I,E | REQ_F4115.3.1–6,6.1–6 | TODO |
| FI-AP-PAY-023 | Error | FI, GL, SYS, MD or audit failure after intermediate write leaves no Posted payment/settlement, journal or AP change. | I | REQ_F4115.3.4,6.4 | TODO |
| FI-AP-PAY-024 | Read/UI | Stable paged scoped reads show saved original/allocated/unapplied/open AP and journal; empty/search-empty/denied states and foreign-company hiding. | I,E | REQ_F4115.3.1,6.1 | TODO |
| FI-AP-PAY-025 | UI | Three-language light/dark normal, validation, success, unchanged, server-error and timeout states; payment toast says unapplied, settlement toast matches fresh balances. | E | REQ_F4115.3.1–5,6.1–5 | TODO |
| FI-AP-PAY-026 | Database/audit | SQL unique permanent source/reference, supplier lock order, FI FKs/indexes, checked balances, immutable Posted rows, audit rollback and reversible migration. | I | REQ_F4115.3.2,3.4,6.2,6.4 | TODO |
| FI-AP-PAY-027 | File | No import/export exists in this slice; empty, malformed, oversized, wrong-encoding and missing/extra-column files are inapplicable. | — | REQ_F4115.3.1,6.1 | N/A |
| FI-AP-PAY-028 | Scope | FX settlement, refund, bank reconciliation, prepayment reclassification, debt forgiveness and reversal fail closed pending separate authorized contracts. | I,E | REQ_F4115.3.4,6.4 | TODO |

WU-FI-006a foundation checkpoint (2026-11-27T14:33:49+08:00): the real SQL table/index/FK/precision test went red (0/3 tables), then green (1/1) after `Finance_PaymentFoundation`; the expanded trigger/check assertions and full suite are pending after available physical memory fell to 1.289 GiB during the suite. FI-AP-PAY-026 remains TODO until data mutation, rollback, concurrent balance and Down/Up tests pass. API, UI and all other cases remain TODO.

### WU-FI-006a payment source data contract (2026-12-25)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-SCH-001 | Boundary / invalid input | Payment source with zero or negative amount, unapplied below 0 or above amount, blank bank reference or fingerprint, non-positive ID or version, lower-case or non-letter currency, or another source type is refused by a CHECK (13 cases). | I | REQ_F4115.3.4 | Passed |
| FI-AP-PAY-SCH-002 | State | A new payment source that is not fully unapplied is refused by the origin trigger. | I | REQ_F4115.3.4 | Passed |
| FI-AP-PAY-SCH-003 | Duplicate / cross-company | Same source, same bank reference (case-insensitive) or same journal is refused; another bank and another company are independent. | I | REQ_F4115.3.2,REQ_F4115.3.4 | Passed |
| FI-AP-PAY-SCH-004 | State | Unapplied may fall from 100 to 60; a later increase or a change to any identity, bank, date, currency, journal or amount column is refused (12 cases). | I | REQ_F4115.3.4,REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-005 | State | Posted settlement and allocation rows cannot be updated, and allocations cannot be deleted. | I | REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-006 | State / relation | A payment or settlement without child rows still cannot be deleted. | I | REQ_F4115.3.4,REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-007 | Relation / boundary | Settlement with an invalid column, another company's payment or journal, or a supplier or currency different from its payment is refused (9 cases). | I | REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-008 | Relation / boundary | Allocation with a zero amount, another company's payable, a payment other than the settled one, or a payable of another supplier or base currency is refused (5 cases). | I | REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-009 | Duplicate | A payable appears once per settlement; settlement source and journal are unique; a later settlement of the same payment may use the payable again. | I | REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-010 | Error / rollback | A refused change after a balance update, settlement and allocation rolls back the whole transaction; a new connection reads the original balance and no settlement or allocation. | I | REQ_F4115.6.4 | Passed |
| FI-AP-PAY-SCH-011 | Migration | On a temporary database holding invoices, payables, a payment, a settlement and two allocations: Down to the migration before `Finance_PaymentFoundation` and Up again keep every GL, purchase source and payable row; the rebuilt keys, checks, foreign keys, indexes and triggers equal the originals; the payment tables are empty after Up and accept the same rows again. | I (manual run) | REQ_F4115.3.4,REQ_F4115.6.4 | Passed |
|  | Partial result / permission / file / UI | Not applicable: tables only, with no batch, API, file or screen; the posting and Draft cases cover them. | — | - | N/A |

Down removes posted payment, settlement and allocation rows because it drops their tables; do not run it on a database whose payments must be kept. FI-AP-PAY-026 stays TODO only for the audit write failure rollback; its other parts are covered here and by FI-AP-PAY-POST-001 to 008 and FI-AP-PAY-WO-001 to 011.

WU-FI-006a1 payment Draft schema checkpoint (2026-11-27T14:41:46+08:00): architecture registration test went red with CS0246, then green 1/1 after model registration and migration generation. `PaymentDraftHasCompanyScopedNumberAndLiveBankReference` covers table, number/reference indexes and amount/status/delete checks but remains unrun because the only memory gate was DEFER (0.795–0.904 GiB). FI-AP-PAY-001/005/008/016/026 still require SQL data mutation and application service tests. Permission, partial-result, relation, error, file N/A and UI cases remain tracked by FI-AP-PAY-012–025/027; this schema slice exposes no API, batch, file or UI operation. Migration Down/Up with data is deferred; no SQL success is claimed. The SQL data tests and Down/Up were completed on 2026-12-25, see the next table.

### WU-FI-006a1 payment Draft data contract (2026-12-25)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-DOC-001 | Boundary / invalid input | Zero, negative or rounded-to-zero amount, non-positive supplier or fund account, blank reference or number, currency that is not three upper-case letters, unknown status and malformed custom fields are each refused by the named CHECK (15 cases). | I | REQ_F4115.3.2 | Passed |
| FI-AP-PAY-DOC-002 | Boundary / invalid input | A 51-character reference, 501-character remark, 31-character number, 16-digit amount, or missing date or reference is refused; nothing is cut silently (6 cases). | I | REQ_F4115.3.2 | Passed |
| FI-AP-PAY-DOC-003 | Normal / boundary | The largest and smallest amounts, 50-character reference, 500-character remark, 30-character number, leap day and year end are saved exactly. | I | REQ_F4115.3.2 | Passed |
| FI-AP-PAY-DOC-004 | State | All five statuses can be stored; only Draft and Rejected rows can be soft deleted; the deleted flag and time must agree; a deleted row cannot move to Pending (5 cases). | I | REQ_F4115.3.3,REQ_F4115.3.6 | Passed |
| FI-AP-PAY-DOC-005 | Duplicate / cross-company | A document number stays unique in its company even after the Draft is deleted; another company may use it. | I | REQ_F4115.3.2,REQ_F4115.3.6 | Passed |
| FI-AP-PAY-DOC-006 | Duplicate / cross-company | A live bank reference is unique per company and fund account, ignoring case; deletion releases it, and restoring the deleted row after reuse is refused. | I | REQ_F4115.3.2,REQ_F4115.3.6 | Passed |
| FI-AP-PAY-DOC-007 | Partial result | One invalid row in a two-row insert saves no row. | I | REQ_F4115.3.2 | Passed |
| FI-AP-PAY-DOC-008 | Migration | On a temporary database holding six payment documents (all five statuses and one deleted) and a posted invoice, payment and settlement: Down to `Finance_PaymentFoundation` removes only this table and the later migrations; Up rebuilds the same columns, checks, keys and indexes; every GL, purchase source, payable and payment row is unchanged; the document table is empty after Up and accepts the same rows again. | I (manual run) | REQ_F4115.3.2 | Passed |
|  | Relation / permission / error / file / UI | Not applicable: the table has no foreign key, API, file or screen; FI-AP-PAY-DRAFT-001 to 008 cover the service. | — | - | N/A |

Down removes every payment document, including Posted ones, because it drops the table; do not run it on a database whose payments must be kept.

### WU-FI-006a2 Draft commands (2026-12-09T18:08:13+08:00)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-DRAFT-001 | Normal | POST saves company base-currency Draft with server number, supplier, active fund account, positive amount and audit version; GET returns saved data; GL, cash and open AP remain unchanged. | I | REQ_F4115.3.1, REQ_F4115.3.2 | HTTP create/read/version and company GL, cash, posted payment, payable and settlement zero-row checks passed; CREATE/UPDATE/DELETE audit rows per write verified by FI_AP_PAY_DRAFT_006 (2026-12-09); Passed |
| FI-AP-PAY-DRAFT-002 | Boundary | Missing supplier/fund/reference/date, zero or negative ID/amount, fifth decimal, over-precision amount, 50-character reference and 500-character remark yield named field errors or accepted boundary. Month end, leap day and year end dates are saved exactly. | U,I | REQ_F4115.3.2 | Passed: U 5/5; I 50-char trimmed reference, 500-char remark, max 15+4 amount, leap day, month end and year end saved exactly; blank remark saved as null; ten invalid inputs return 400 with the named field and no row |
| FI-AP-PAY-DRAFT-003 | Duplicate/conflict | Same-company fund/reference ignores case and rejects live Draft and committed Posted source with 409; another fund/company is independent; soft-deleted unposted Draft releases reference but retains number. Stale version returns 409; two concurrent creates retain only one live reference. | I | REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.6 | Passed: exact and case-insensitive duplicate, concurrent single live row, stale version, deleted Draft reuse, committed Posted source 409 on create and edit (Draft unchanged), other fund and other company 201 |
| FI-AP-PAY-DRAFT-004 | Partial result | No batch or file route exists. A failed single write or number generation rolls back document, number and audit together; there is no partial success, skipped row or zero-row success. | I | REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.6 | Passed: inactive number rule 422 and injected insert-trigger failure 500 leave zero Draft rows and zero new company DATA audit rows; the next create receives sequence 0001 |
| FI-AP-PAY-DRAFT-005 | Permission | Anonymous 401, VIEW-only write 403, CREATE-only GET 403; foreign-company or deleted ID 404; forged company or actor input cannot change scope. | I | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.6 | Passed: anonymous 401, VIEW-only write 403, CREATE-only GET 403, deleted and foreign-company GET/PUT/DELETE 404, forged X-Company-Id 403 COMMON.COMPANY.ACCESS_DENIED with saved row unchanged |
| FI-AP-PAY-DRAFT-006 | State | Matching-version Draft/Rejected may be replaced or deleted; Rejected edit returns to Draft; Pending/Approved/Posted reject with 422 and no data change. | I | REQ_F4115.3.3, REQ_F4115.3.6 | Passed: Draft replace/delete, Rejected edit resets to Draft, Pending/Approved/Posted edit/delete 422 and saved amount/version unchanged passed, Rejected delete 204 with row soft-deleted and status kept; audit CREATE/UPDATE/DELETE order and changed amount passed |
| FI-AP-PAY-DRAFT-007 | Relation | Missing, unapproved, inactive or foreign supplier and missing, inactive, foreign or non-base-currency fund reject before saving; existing saved details remain readable if MD label changes. | I | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3 | Passed: pending/inactive supplier 422 NOT_APPROVED, foreign supplier 404, inactive/USD/foreign fund 422 named codes with zero rows and zero audit; edit to inactive fund 422; saved Draft readable after supplier rename and fund rename/deactivation |
| FI-AP-PAY-DRAFT-008 | Error | HTTP 400/409/422 carry field or named reason; unexpected 500 carries traceId without internal detail. Timeout and network loss are reported by the shared frontend error handler when the UI slice is delivered. | I,E | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.6 | I passed: 400 field errors (input tests), 409/422 named codes, 500 carries traceId without trigger text or table name; E (timeout/network) moves to the UI slice |
| FI-AP-PAY-DRAFT-009 | File | No import/export endpoint: empty, malformed, oversized, wrong-encoding and missing/extra-column files do not apply. | — | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3 | N/A |

2026-12-09T18:16:41+08:00 checkpoint: input validation tests 5/5, previously deferred Draft table/index/CHECK real-SQL test 1/1, and new real HTTP/SQL Draft tests 2/2 passed. Architecture 2534/2534 passed with analyzers disabled. Normal full build is blocked by five existing analyzer errors in fixed-asset tests; 006a2 stays IN_PROGRESS until remaining real SQL/HTTP cases, full build and whole-suite regression can pass.

2026-12-09T18:29:37+08:00 checkpoint: real HTTP/SQL Draft class 4/4 passed. Added same-reference case-folding and parallel-create single-row assertions, Rejected/Approved/Posted edit/delete boundaries, and zero company rows in GL, posted payment, payable, settlement and cash-book tables after Draft writes. The first class build caught EF1002 in a test-only dynamic table query; replacing it with constant parameterised queries restored 4/4. Normal full build still reports the five existing fixed-asset test analyzer errors, so the remaining cases and full-suite gate stay open.

2026-12-09T18:55:47+08:00 checkpoint: FI-AP-PAY-DRAFT-001～008 real HTTP/SQL class 10/10 passed (new: 002 boundaries, 003 Posted source/other fund/company, 004 number and storage rollback, 005 scope, 006 Rejected delete and audit, 007 MD relations). Normal Debug build 0 warnings/errors after the fixed-asset test analyzer fix. Backend full suite 4615/4624: the eight remaining failures are the known BI SD GROUP BY seven and deferred FI_STMT_024; the ninth (number-rule seed plan) was this branch's AP.PAYMENT seed and its expectation was updated, 7/7. Merge to main stays blocked by the known whole-suite failures.

### WU-FI-006a3 payment write-off Draft (2026-12-09)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AP-SETTLE-DRAFT-001 | Normal | POST with lines in descending payable order saves Draft `PS2026110001`, supplier from the Posted payment, base currency, total = line sum, lines 1..n in ascending payable order; GET shows payment number, unapplied and payable open; PUT replaces all lines with exact remainder (total = unapplied, line = open); DELETE soft-deletes keeping number and lines; GL, journal lines, payment unapplied, payable open, settlement, allocation and cash-book unchanged; audit CREATE/UPDATE/DELETE. | I | REQ_F4115.6.1, REQ_F4115.6.2, REQ_F4115.6.3, REQ_F4115.6.6 | Passed |
| FI-AP-SETTLE-DRAFT-002 | Boundary | Empty/null lines, >1000 lines, zero ID, duplicate payable, zero/negative/fifth-decimal amount, total overflow and 501-char remark give named 400 fields with no row; 1000 lines, maximum amount and blank remark → null accepted. | U,I | REQ_F4115.6.2 | Passed: U 5/5; I six invalid bodies 400 named field, zero rows |
| FI-AP-SETTLE-DRAFT-003 | Relation (payment) | Draft (unposted) payment and other-company payment 422 PAYMENT_NOT_POSTED; payment dated after write-off or other currency 422 PAYMENT_MISMATCH; total above unapplied 422 PAYMENT_INSUFFICIENT; exact unapplied on the payment date accepted; failures consume no number. | U,I | REQ_F4115.6.2 | Passed |
| FI-AP-SETTLE-DRAFT-004 | Partial result / relation (lines) | One request with foreign-company, other-supplier, later-dated and over-open lines plus one valid line returns one 422 ALLOCATION_INVALID listing all four with line number (payable order) and reason; nothing saved, no partial or skipped success.（追溯：BR-FI-050） | U,I | REQ_F4115.6.2 | Passed |
| FI-AP-SETTLE-DRAFT-005 | Permission / state | Anonymous 401; VIEW-only and AP.PAYMENT-only writes 403; AP.PAYMENT-only GET 403; other-company GET/PUT/DELETE 404; stale version 409; Rejected edit returns to Draft; Pending/Approved/Posted edit/delete 422 INVALID_STATUS with saved total unchanged. | I | REQ_F4115.6.1, REQ_F4115.6.3, REQ_F4115.6.6 | Passed |
| FI-AP-SETTLE-DRAFT-006 | Duplicate/conflict | Two Drafts may reference the same full unapplied balance (no reservation, BR-FI-043); two concurrent PUTs with the same version give one 200 and one 409, leaving one line set and version 2. | I | REQ_F4115.6.3 | Passed |
| FI-AP-SETTLE-DRAFT-007 | Normal | Draft GET lines carry each payable's `postingDate` (Nov 10 / Nov 20) and `purchaseInvoiceId` equal to the FI purchase source ID, independent of line order (WU-FI-006c5a).（追溯：REQ_IO_A5.11.4） | I | REQ_F4115.6.2, REQ_F4115.6.3 | Red then green |
|  | Error | 400/404/409/422 carry field or named code with lineErrors; 500/timeout handling is the shared error middleware (covered by FI-AP-PAY-DRAFT-008); UI messages move to 006c. (Scenario note; this row previously reused ID FI-AP-SETTLE-DRAFT-007, which belongs to the test method `FI_AP_SETTLE_DRAFT_007_DetailLinesCarryPayablePostingDateAndPurchaseInvoice` above; the error cases are asserted inside FI-AP-SETTLE-DRAFT-002～005.) | I,E | REQ_F4115.6.2, REQ_F4115.6.3 | I passed; E in 006c |
| FI-AP-SETTLE-DRAFT-008 | File | No import/export route; file cases do not apply. | — | REQ_F4115.6.2 | N/A |

2026-12-09 WU-FI-006a3: HTTP class first red 6/6 (pending model changes, no migration), then green 6/6 after `Finance_PaymentSettlementDraft`; rules unit tests 5/5 in Architecture 2539/2539; number-rule seed 7/7; formal `myerp` migration Up, Down to the previous migration and Up again (empty tables).

### WU-FI-006a4a purchase payment account map (2026-12-09, ADR-251)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-MAP-001 | Normal / boundary / duplicate | `gl_purchase_payment_account_map` has unique `company_id`, two `varchar(30)` NOT NULL code columns and the guard trigger; second row for the same company, blank code, equal codes (incl. case/space variants, on insert and update), 31-char code, zero company or version rejected; 30-char code and version-increasing update saved.（追溯：REQ_DS43.153） | I | REQ_F4115.3.7 | Passed |
| FI-AP-PAY-MAP-002 | State / conflict | DELETE, update without version increase, version rewind and company change each raise SQL 51030 and leave no row. | I | REQ_F4115.3.7 | Passed |
| FI-AP-PAY-MAP-003 | Relation (composition) | FinanceModule registers exactly one `IPurchasePaymentAccountMapSource` and one GL version source each for `FI/PurchasePayment` and `FI/PaymentWriteOff`; existing collection and PUR invoice sources unchanged. | I,U | REQ_F4115.3.7 | Passed (Architecture registration pins 10 sources) |
| FI-AP-PAY-MAP-004 | Permission (company) / normal | No row → null / 0 / 0; other-company row, same-company PUR invoice or collection map invisible; create → version 1, update → 2, all three interfaces agree; other or non-positive company ID → null / 0. | I | REQ_F4115.3.7 | Passed |
| FI-AP-PAY-MAP-005 | Conflict (concurrency) | Inside an open caller transaction, after another connection updates the map to version 2 both GL version sources read 2 (no cache, so GL rejects `MAPPING_CHANGED`) and the transaction stays open.（追溯：BR-FI-042） | I | REQ_F4115.3.4 | Passed |
| FI-GL-USAGE-009 | Relation | Both mapped codes are reported to MD as in use for their company only; other-company codes, prefixes and parents are not. | I | REQ_F4115.3.7 | Passed |
|  | Partial result / file / UI error | Not applicable: no batch, file, API or screen in this slice; maintenance API/screen and posting outcomes follow in 006a4 later slices. | — | - | N/A |

2026-12-09 WU-FI-006a4a: new integration tests first red (pending model changes, no migration), then green 9/9 after `Finance_PurchasePaymentAccountMap`; Architecture 2539/2539 after updating the two registration inventories; formal `myerp` Up, Down to `Finance_PaymentSettlementDraft` and Up again.

### WU-FI-006a4b purchase payment posting service (2026-12-09, ADR-252)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-POST-001 | Normal | Approved payment 12,345.6789: caller rollback leaves no rows and Approved; commit → Posted, `changed=true`, journal Dr 1191 / Cr 1102 same amount with mapping version 1, GL key `FI/PurchasePayment` with version/fingerprint, `ap_payment_source` unapplied = amount; no payable, settlement, allocation or cash line.（追溯：BR-FI-166） | I | REQ_F4115.3.4 | Passed |
| FI-AP-PAY-POST-002 | Duplicate / conflict | Same claim replays Unchanged with the same receipt and no new GL; another version, fingerprint or supplier → 409 `SOURCE_CONFLICT`; counts stay 1/1/2/1.（追溯：BR-FI-167） | I | - | Passed |
| FI-AP-PAY-POST-003 | State / conflict / permission / invalid input | Draft, Pending, Rejected → 422 `SOURCE_NOT_POSTABLE`; stale fingerprint, version or supplier → 409 `SOURCE_MISMATCH`; USD document → 422 `INVALID_SOURCE`; other company or missing ID → 404; null, zero payment/supplier, non-canonical fingerprint → 400; no rows, document stays Approved.（追溯：BR-FI-166） | I | REQ_F4115.3.4 | Passed |
| FI-AP-PAY-POST-004 | Relation (master data) / boundary | No map → 422 `MAPPING_MISSING` keeping the caller transaction (one open tran); clearing = fund ledger → 422 `ACCOUNT_INVALID` line 2; cash box without ledger → 422 `FUND_ACCOUNT_INVALID`; date without period → GL 422 `PERIOD_MISSING`; no rows; after fixing the map the payment posts.（追溯：BR-FI-166） | I | REQ_F4115.3.7 | Passed |
| FI-AP-PAY-POST-005 | Error (programming) | No caller transaction → `InvalidOperationException`, no rows.（追溯：BR-FI-167） | I | - | Passed |
| FI-AP-PAY-POST-006 | Concurrency (lock order) | Key names `ap_supplier` / `ap_payment` / `ap_payment_bank` (upper-case reference); after posting, all three are held Exclusive by the caller transaction.（追溯：BR-FI-167） | I | - | Passed |
| FI-AP-PAY-POST-007 | Concurrency (timeout) | Another connection holding the supplier key or the payment key → 409 `LOCK_TIMEOUT` (300 ms), no rows, caller transaction open; after release the payment posts.（追溯：BR-FI-167） | I | - | Passed |
| FI-AP-PAY-POST-008 | Concurrency (two connections) | Two connections post the same claim at once → one Posted, one Unchanged with the same receipt; one source row, one journal.（追溯：BR-FI-167） | I | - | Passed |
|  | Partial result / file / UI / audit | Not applicable: single-document service with no batch, file, API or screen; audit and approval caller follow in 006b; cash book leg delivered by 010a2p (FI-CASH-026). | — | - | N/A |

2026-12-09 WU-FI-006a4b: tests first red against a stub service (3/3 run failed), then green 8/8 (25/25 with the other `*PurchasePayment*` methods); Architecture 2539/2539; Debug build 0 warnings.

### WU-FI-006a4c purchase payment write-off posting service (2026-12-09, ADR-253)

| ID | Category | Scenario and expected result | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-AP-PAY-WO-001 | Normal / boundary | Payment 1,000 posted by 006a4b; payables A 500, B 300; write-off A 200 + B 300 (exact remainder): caller rollback leaves no rows; commit → Posted, journal Dr 2141 / Cr 1191 500, GL key `FI/PaymentWriteOff`, settlement and allocations reference the payment source row, unapplied 500, A 300, B 0 (document-currency open too), document Posted; a second write-off 0.0001 over unapplied → 422 `PAYMENT_INSUFFICIENT`; exact 300 → Posted, unapplied 200. | I | BR-FI-043/046/168 | Passed |
| FI-AP-PAY-WO-002 | Duplicate / conflict | Same claim replays Unchanged with the same IDs, balances and allocations, no new rows; other version, fingerprint or supplier → 409 `SOURCE_CONFLICT`. | I | BR-FI-047/169 | Passed |
| FI-AP-PAY-WO-003 | State / conflict / invalid input / cross-company | Draft, Pending, Rejected, soft-deleted → 422 `SOURCE_NOT_POSTABLE`; stale fingerprint, supplier or version → 409 `SOURCE_MISMATCH`; USD document or total ≠ line sum → 422 `INVALID_SOURCE`; other-company command or unknown ID → 404; null, non-positive IDs or non-canonical fingerprint → 400; nothing written and the valid claim still posts. | I | BR-FI-048/169 | Passed |
| FI-AP-PAY-WO-004 | Relation (payment) | Approved-but-unposted payment → 422 `PAYMENT_NOT_POSTED`; payment dated after the write-off or write-off of another supplier → 422 `PAYMENT_MISMATCH`; unapplied unchanged. | I | BR-FI-043/044/169 | Passed |
| FI-AP-PAY-WO-005 | Partial result (line reasons) | Lines of another supplier, later payable and 0.0001 over open are each named (line no, payable, reason) with 422 `ALLOCATION_INVALID`; the valid line is not posted. Unknown payables cannot be saved (document-line FK); `PAYABLE_NOT_FOUND` stays covered by the Draft rule tests. | I | BR-FI-044/169 | Passed |
| FI-AP-PAY-WO-006 | Boundary (foreign currency) | USD 100 / base 3,000 payable: write-off 1,000 → open 66.6667 / 2,000; exact 2,000 → 0 / 0; ratio helper never returns 0 while base remains. | I+U | ADR-253 | Passed |
| FI-AP-PAY-WO-007 | Relation (master data) | AP account missing → 422 `ACCOUNT_INVALID` line 1 with the caller transaction still open; clearing account missing → line 2; date without period → GL 422 `PERIOD_MISSING`; nothing written, then posts. | I | BR-FI-168 | Passed |
| FI-AP-PAY-WO-008 | Error / rollback | No caller transaction → `InvalidOperationException`; GL write failure → Fault, whole caller transaction rolled back (no settlement, allocation or journal; unapplied, payable open and Approved unchanged); then posts. | I | BR-FI-046/169 | Passed |
| FI-AP-PAY-WO-009 | Concurrency (lock order) | Key names `ap_supplier` / `ap_payment` / `ap_payable` ×2 / `ap_payment_writeoff`; all held Exclusive by the caller transaction after posting. | I | BR-FI-045/169 | Passed |
| FI-AP-PAY-WO-010 | Concurrency (timeout) | Another connection holding the supplier, payment or payable key → 409 `LOCK_TIMEOUT` (300 ms), no rows, caller transaction open; then posts. | I | BR-FI-169 | Passed |
| FI-AP-PAY-WO-011 | Concurrency (two connections) | Same write-off twice → one Posted, one Unchanged; two different write-offs (500, 600) against 800 unapplied → one Posted, the other 422 `PAYMENT_INSUFFICIENT` after re-reading committed balances; payable open consistent. | I | BR-FI-045/169 | Passed |
| FI-AP-PAY-WO-012 | Unit (pure rules) | Fingerprint covers header and lines but not status/remark/line order input; usable content; payment check code mapping and other-supplier mismatch; command shape. | U | ADR-253 | Passed |
| — | File / UI / audit / permission | Not applicable: single-document service; SYS approval caller, audit, permissions, HTTP and screen follow in 006b/006c. | — | — | N/A |

2026-12-09 WU-FI-006a4c: tests first red against a stub service (11/11 failed with 501), then green: `FinancePostingServiceTests` 205/205, Architecture 2543/2543 (4 new unit), `*PurchasePayment*` + payment foundation 18/18; Debug build 0 warnings.

Traceability: REQ_F4115.3.1–6 → BR-FI-041–043,045,047–050 → FI-AP-PAY-001–002,005–006,008–010,012,014–017,019,021–028. REQ_F4115.6.1–6 → BR-FI-043–050 → FI-AP-PAY-003–007,009–018,020–028. All real SQL, HTTP and UI cases remain TODO.

### WU-FI-006a4d purchase payment account map API (2026-12-09T23:47:00+08:00, ADR-254)

| Test Case ID | Category | Scenario and expected result | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-PAY-MAP-U01–U05 | Unit (pure rules) | Trim; blank/31-char/negative version name every field; 30-char kept; equal codes case-insensitive; zero-change only when both codes ordinal-equal; payable warning only when the purchase invoice map names another code.（追溯：BR-FI-170） | U | - | Passed |
| FI-PAY-MAP-HTTP-001 | Permission / contract | Anonymous GET/PUT 401; OpenAPI has GET and PUT only. | I | REQ_F4115.3.8 | Passed |
| FI-PAY-MAP-HTTP-002 | Normal (empty) / permission | Unconfigured → configured=false, version 0, nulls, no warnings; VIEW cannot PUT, EDIT cannot GET; no row. | I | REQ_F4115.3.8 | Passed |
| FI-PAY-MAP-HTTP-003 | Normal / duplicate / conflict | Create v1 (trimmed), zero change keeps v1, update v2; versions 1/0/3 → 409; SQL row and audit CREATE,UPDATE.（追溯：BR-FI-170） | I | - | Passed |
| FI-PAY-MAP-HTTP-004 | Invalid input / relation | 400 per field; same code 422 SAME_ACCOUNT on AP; NOT_FOUND/NOT_POSTABLE/INACTIVE in one 422; invalid update keeps v1.（追溯：BR-FI-170） | I | - | Passed |
| FI-PAY-MAP-HTTP-005 | Relation (warning) | AP differs from purchase invoice map payable → saved with warning; aligned clears it; later purchase map change shows warning without version change. | I | REQ_F4115.3.8 | Passed |
| FI-PAY-MAP-HTTP-006 | Permission (company) | Other company sees unconfigured and saves its own v1; owner row unchanged. | I | REQ_F4115.3.8 | Passed |
| FI-PAY-MAP-HTTP-007 | Relation (MD usage) | Mapped accounts cannot be deleted or get children; deactivation allowed and read as not postable.（追溯：BR-FI-170） | I | - | Passed |
| FI-PAY-MAP-HTTP-008 | Concurrency | Two first saves → one 200, one 409, one row v1.（追溯：BR-FI-170） | I | - | Passed |
| FI-PAY-MAP-HTTP-009 | Relation / permission | Payment and purchase invoice maps keep independent versions and permissions. | I | REQ_F4115.3.8 | Passed |
| FI-PAY-MAP-SEED-001–002 | Normal / idempotent | Seed adds 1191 暫付款 (asset, debit, postable) and map 1191/2101 v1 per demo company; a user-changed map is kept and re-seed adds 0. | I | REQ_F4115.3.8 | Passed |
|  | Partial / file / UI | Not applicable: single-row API; screen in 006c. | — | - | N/A |

Traceability: REQ_F4115.3.8 → BR-FI-170 → FI-PAY-MAP-U01～U05, FI-PAY-MAP-HTTP-001～009, FI-PAY-MAP-SEED-001～002. Rules tests were left uncommitted by the interrupted previous round (U01 expectation corrected from 2101 to the trimmed input 1131); service, HTTP and seed tests were added with the implementation this round and pass against real SQL.

## WU-FI-007d other collection scenarios (design; product tests TODO)

The myerp-test-scenarios normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories are covered. U=unit, I=real SQL/authorized HTTP, E=Playwright. Every E case compares translated message/style/reason with a fresh document, GL and AR credit-exposure read. WU-FI-007a/b/c first write failing product tests; this design unit delivers no executable financial product test.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-AR-OTHER-001 | Normal | Save valid Draft; no cash/GL/AR mutation before final approval. | I,E | REQ_F4115.2.2 | TODO |
| FI-AR-OTHER-002 | Normal | SYS final approval posts one bank debit/income credit in an Open period and immutable source; fresh read matches amount and journal. | I,E | REQ_F4115.2.4 | TODO |
| FI-AR-OTHER-003 | Normal | Authorized paged detail shows category/account snapshot, payer, bank, state and journal with non-AR label. | I,E | REQ_F4115.2.1 | TODO |
| FI-AR-OTHER-004 | Boundary | Missing/oversize payer, category, bank, reference or date; zero/negative/fifth-decimal/max DECIMAL(19,4)/overflow amount yields field reason and zero writes. | U,I,E | REQ_F4115.2.2 | TODO |
| FI-AR-OTHER-005 | Boundary | Month/year/leap-day business date resolves exactly one inclusive Open period; missing/Closed/overlapping period rejects posting. | U,I | REQ_F4115.2.4 | TODO |
| FI-AR-OTHER-006 | Duplicate/conflict | Same company/bank/reference, including deleted Posted history, is 409; different bank/company can reuse reference. | I | REQ_F4115.2.2,2.4 | TODO |
| FI-AR-OTHER-007 | Duplicate/conflict | Identical committed source replay returns same journal/ID and changed=false with zero extra GL/audit/AR effect; UI warns unchanged. | I,E | REQ_F4115.2.4 | TODO |
| FI-AR-OTHER-008 | Duplicate/conflict | Changed fingerprint, stale edit version and two-connection final approval conflict without second journal. | I | REQ_F4115.2.3,2.4 | TODO |
| FI-AR-OTHER-009 | Partial result | Invalid category or injected GL/SYS/audit failure after intermediate write rolls back document state, number and every journal row; UI shows reason. | I,E | REQ_F4115.2.4 | TODO |
| FI-AR-OTHER-010 | Partial result | Batch partial/all-skipped/all-failed/zero-row outcomes are inapplicable: no batch endpoint exists, one document succeeds or fails atomically. | U,I | REQ_F4115.2.2,2.4 | TODO |
| FI-AR-OTHER-011 | Permission | Anonymous 401; missing separate VIEW/CREATE/EDIT/SUBMIT/APPROVE/DELETE permission 403; VIEW grants no posting. | I,E | REQ_F4115.2.1–6 | TODO |
| FI-AR-OTHER-012 | Permission | Foreign-company or SYS out-of-scope document/category/bank is hidden as 404; forged account/company/actor/amount cannot post. | I,E | REQ_F4115.2.1–6 | TODO |
| FI-AR-OTHER-013 | State | Draft/Rejected versioned edit/delete works; Pending/Posted/deleted edit/delete gives named state error. | I,E | REQ_F4115.2.3,2.6 | TODO |
| FI-AR-OTHER-014 | State | Pending rejection saves reason/history and no GL; zero-step SYS approval posts atomically; Posted cannot be rejected. | I,E | REQ_F4115.2.4,2.5 | TODO |
| FI-AR-OTHER-015 | Relation | Inactive/deleted/wrong-company category or bank, missing/ambiguous FI mapping or nonpostable MD account rejects before GL and preserves Posted snapshots. | I | REQ_F4115.2.2,2.4 | TODO |
| FI-AR-OTHER-016 | Relation | Posted other income changes neither FI open AR nor SD commitment; attempting invoice settlement/advance through this route is rejected. | I,E | REQ_F4115.2.4 | TODO |
| FI-AR-OTHER-017 | Error | HTTP 400/409/422/500 with traceId, timeout and network break show translated reason; unknown commit needs fresh source lookup. | I,E | REQ_F4115.2.1–6 | TODO |
| FI-AR-OTHER-018 | Read/UI | Stable scoped list supports empty/search-empty/denied, light/dark and three languages; success/unchanged/error messages match fresh GL/AR reads. | I,E | REQ_F4115.2.1,2.4 | TODO |
| FI-AR-OTHER-019 | Database/audit | SQL permanent source/reference uniqueness, ordered locks, FI FKs/indexes/checks, immutable Posted history, audit rollback and reversible migration. | I | REQ_F4115.2.2,2.4 | TODO |
| FI-AR-OTHER-020 | File | No import/export endpoint: empty, malformed, oversized, wrong-encoding and missing/extra-column files are inapplicable until separately designed. | — | REQ_F4115.2.1 | N/A |

Traceability: REQ_F4115.2.1–6 → BR-FI-051–058 → FI-AR-OTHER-001–020. Real SQL, HTTP and UI tests remain TODO.

WU-FI-007a1 Draft schema checkpoint (2026-11-27T18:46:51+08:00): the architecture registration test was red in the previous partial round and is now green 1/1 after model registration. `FinanceOtherCollectionFoundationTests` adds SQL checks for the table, indexes, all CHECK constraints, `decimal(19,4)` and no cross-module FK (FI-AR-OTHER-019). It also adds six rejected-column inserts (zero amount, lowercase currency, blank payer, zero category, unknown status, invalid JSON; FI-AR-OTHER-004 storage layer). The last test covers live-reference duplicates, document-number reuse, Posted soft delete and reference release after a Draft soft delete (FI-AR-OTHER-006/013 storage layer). These tests compile but have not run because the only memory gate returned DEFER (1.327–1.973 GiB). No SQL success is claimed, and the FI-AR-OTHER statuses stay TODO. The service/API/UI cases and migration Down/Up with data remain open.

WU-FI-007a2 Posted source and income-account map schema (2026-12-10T05:20:55+08:00): `myerp-test-scenarios` categories applied to the storage layer. The single memory gate PASSed (14.13 GiB); the deferred 007a1 `FinanceOtherCollectionFoundationTests` then ran against real SQL 8/8. The architecture registration test was red first (CS0246 `OtherCollectionPostingDbModel`) and `FinanceOtherCollectionSourceTests` was red against real SQL (24/34 failed, the other 10 only expected an exception) before the migration; after it, real SQL 34/34 (with 007a1 42/42):
- Normal: a source matching its saved Draft stores the category, income account 4101, mapping version 2 and `123.4567` exactly; a Draft owning the source can still move to Posted (FI-AR-OTHER-002/019 storage layer).
- Boundary: zero amount/account/mapping version/source version, blank fingerprint, lowercase currency and a non-`OtherCollection` type are rejected by CHECK (FI-AR-OTHER-004).
- Duplicate/conflict: a second source for the same Draft is rejected; after the Draft row is released, a new or edited live Draft reusing the reference (also in different case) gets SQL 51073; another bank or company can reuse it; an other payment Draft with the same bank/reference does not block the deposit source (direction scoped, FI-AR-OTHER-006).
- Partial result: not applicable — one row per statement, no batch.
- Permission: storage layer only — a source cannot reference another company's journal (composite FK); HTTP permissions belong to 007b (FI-AR-OTHER-012).
- State: every source update (amount, account, mapping version, audit column) and delete gets 51073 (FI-AR-OTHER-013/019).
- Relation: amount, reference (binary), bank, category, date or currency differing from the saved Draft gets 51073; the map is unique per company/category, cannot be deleted, change company/category or keep/reduce its version (FI-AR-OTHER-015).
- Error / File: not applicable to schema; HTTP/UI errors belong to 007b/007c.
A real `myerp` Down to `Finance_PurchasePaymentAccountMap` with a map row, then Up, dropped and recreated both tables and all three triggers (the Down discards the new tables' rows by design). FI-AR-OTHER statuses stay TODO until service/HTTP acceptance.

### WU-FI-007a3 other collection Draft service scenarios (2026-12-10T05:43:22+08:00)

`myerp-test-scenarios` applied to `OtherCollectionDocumentService` (create, versioned replace, soft delete, detail). Real SQL `FinancePostingServiceTests.OtherCollectionDocument.cs`; MD income categories, fund accounts and accounts are real seeds read through MD public contracts, SYS numbering and authorization are test doubles. Red first: CS0246 `OtherCollectionDocumentInput`/`OtherCollectionDocumentService`.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OC-DOC-001 | Normal | Draft version 1, SYS number (`AR.OTHER_COLLECTION`) in the transaction, MD base currency, trimmed payer/reference/remark (blank remark → null), MD category and fund labels; a category without ledger can still be saved; zero GL journal, `ar_posted_receivable`, `ar_collection_allocation`, `ar_collection_receipt`, `ar_credit_allocation` and `ar_other_collection_source` rows.（追溯：(FI-AR-OTHER-001/016)） | I | REQ_F4115.2.2 | Pass: 007a3 I |
| FI-OC-DOC-002 | Boundary | All seven invalid fields reported together; negative, fifth-decimal, overflow amount, 201-char/null/control-char payer, 51-char/control/null reference each one field 400; no number taken, zero rows. Max `999999999999999.9999`, 200-char payer, 50-char reference and 500-char remark stored exactly.（追溯：(FI-AR-OTHER-004)） | I | REQ_F4115.2.2 | Pass: 007a3 I |
| FI-OC-DOC-003 | Relation | Category missing / other company → 422 INCOME_CATEGORY_NOT_FOUND; Expense category → 422 INCOME_CATEGORY_NOT_INCOME; inactive → 422 INCOME_CATEGORY_INACTIVE; fund missing / other company → 422 FUND_ACCOUNT_NOT_FOUND; USD → 422 CURRENCY_MISMATCH; inactive → 422 FUND_ACCOUNT_INACTIVE; no number taken, zero rows.（追溯：(FI-AR-OTHER-015)） | I | REQ_F4115.2.2 | Pass: 007a3 I |
| FI-OC-DOC-004 | Duplicate/deleted | Same company/bank live reference (other case) 409 BANK_REFERENCE_DUPLICATE on create and on edit; another bank or company may reuse it; self edit keeps its reference; after soft delete the reference is reusable.（追溯：(FI-AR-OTHER-006)） | I | REQ_F4115.2.2, REQ_F4115.2.3 | Pass: 007a3 I |
| FI-OC-DOC-005 | Duplicate/deleted history | A Posted source keeps the reference after its Draft row is released: create and edit 409, another bank may still use it. Concurrent writes bypassing the pre-check get SQL 51073 (trigger) or 2601 (filtered index) and both translate to the same named 409; concurrency exception → plain 409; unrelated exceptions pass through unchanged.（追溯：(FI-AR-OTHER-006/019)） | I | REQ_F4115.2.2 | Pass: 007a3 I |
| FI-OC-DOC-006 | State/conflict | Stale version 409 (edit/delete); Pending/Approved/Posted edit and delete 422 INVALID_STATUS; Rejected edit (including a category change) returns to Draft with version +1; zero-change save still increments version; Rejected soft delete; deleted read/edit/delete 404 while the row keeps `deleted_at`.（追溯：(FI-AR-OTHER-013)） | I | REQ_F4115.2.3, REQ_F4115.2.6 | Pass: 007a3 I |
| FI-OC-DOC-007 | Permission | VIEW only → create/edit/delete 403; no VIEW → read 403; `AP.OTHER_PAYMENT.*` grants nothing here; another company's document is 404 for read/edit/delete.（追溯：(FI-AR-OTHER-011/012)） | I | REQ_F4115.2.1, REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 | Pass: 007a3 I (service layer; HTTP 401 in 007b) |
| FI-OC-DOC-008 | Partial / Error / File | Not applicable at service layer: one document per call, no batch or file; HTTP 400/500/timeout display belongs to 007b/007c.（追溯：(FI-AR-OTHER-010/017/020)） | — | REQ_F4115.2.2 | N/A |

Result: guard PASS 14.31 GiB; targeted real SQL `*OtherCollection*` 47/47 (7 new + 007a1/007a2 storage tests). FI-AR-OTHER-* statuses stay TODO until HTTP/UI acceptance.

### WU-FI-007a4 other collection atomic posting scenarios (2026-12-10T06:10:19+08:00)

`myerp-test-scenarios` applied to `IOtherCollectionPostingService` (ADR-258; includes the WU-FI-010a2o2 cash-book debit). Real SQL `FinancePostingServiceTests.OtherCollectionPosting.cs`; MD category, fund account and accounts are real seeds, the map row is written with EF (maintenance API is 007b+).

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OC-POST-001 | Normal | Dr 1102 / Cr 4901 same base amount, GL source key `FI/OtherCollection`; source row snapshots category, income account ID, map version and reference; one `fi_cash_book_line` debit (fund, GL account/line, source key, date, posted time); Draft → Posted; caller rollback leaves zero rows; zero `ar_posted_receivable`, allocation, receipt and credit rows; detail `journalId` set.（追溯：(FI-AR-OTHER-007/016), REQ_DS43.154） | I | REQ_F4115.2.4 | Pass: 007a4 I |
| FI-OC-POST-002 | Replay/conflict | Same version+fingerprint → Unchanged with the original receipt, no new GL/cash row, no document write; other fingerprint or version 409 SOURCE_CONFLICT; Posted edit/delete 422 INVALID_STATUS.（追溯：BR-FI-054/056 (FI-AR-OTHER-008/013)） | I | - | Pass: 007a4 I |
| FI-OC-POST-003 | State/claim/identity | Stale version or fingerprint 409 SOURCE_MISMATCH; Rejected and soft-deleted 422 SOURCE_NOT_POSTABLE; missing, other-company document or command 404; malformed command 400; zero rows; Pending posts.（追溯：BR-FI-052/056/057） | I | - | Pass: 007a4 I |
| FI-OC-POST-004 | Relation | No map 422 MAPPING_MISSING; map to AR control, unapplied clearing, parent revenue, inactive revenue or missing account 422 ACCOUNT_INVALID line 2; inactive category or saved Expense category 422 CATEGORY_INVALID; inactive fund 422 FUND_ACCOUNT_INVALID with the caller transaction still open; zero rows.（追溯：BR-FI-052/055 (FI-AR-OTHER-009/015)） | I | - | Pass: 007a4 I |
| FI-OC-POST-005 | Period/history | Date without period 422 PERIOD_MISSING; closed period 422 PERIOD_CLOSED; later map change does not rewrite source snapshot, cash line or journal; source UPDATE fails 51073.（追溯：BR-FI-053/056 (FI-AR-OTHER-014)） | I | - | Pass: 007a4 I |
| FI-OC-POST-006 | Error/rollback | No caller transaction → InvalidOperationException; caller failure after posting rolls back source, journal, key, cash line and status; same claim posts again.（追溯：BR-FI-053 (FI-AR-OTHER-019)） | I | - | Pass: 007a4 I |
| FI-OC-POST-007 | Concurrency | Two connections with the same claim wait on the case-insensitive deposit-reference key; one Posted, one Unchanged with the same receipt; one journal, source and cash line.（追溯：BR-FI-053/054 (FI-AR-OTHER-018)） | I | - | Pass: 007a4 I |
| FI-OC-POST-008 | Lock timeout | Held reference or source key → 409 LOCK_TIMEOUT, caller transaction open, zero rows; the other payment withdrawal key on the same bank/reference does not block.（追溯：BR-FI-053） | I | - | Pass: 007a4 I |
| FI-OC-POST-009 | Partial / File / Permission | Not applicable: one document per call, no batch or file; permission and HTTP 401/403 belong to 007b.（追溯：BR-FI-057/058） | — | - | N/A |

Result: guard PASS 14.78 GiB; red run 6/11 failed (service unresolved before DI registration), then green: `*OtherCollection*` 11/11 plus `*IncomeCategoryFundMapping*`／`*HeldDepositReference*`／`*OtherPayment*` 79/79.

### WU-FI-007b1 other collection submission / SYS approval scenarios (2026-12-10T09:44:06+08:00)

`myerp-test-scenarios` applied (mirrors FI-OP-WF / FI-OP-USAGE). Real SQL `FinancePostingServiceTests.OtherCollectionWorkflow.cs` / `.OtherCollectionUsage.cs`, `NumberRuleSeedTests`, architecture `FinanceModuleTests`.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OC-WF-001/002 | Normal | Submit → Pending v2, SYS gets AR.OTHER_COLLECTION, number, amount, remark ≤200; final approval → Approved then Posted with the saved source version and fingerprint; one journal/source/cash line in the same transaction.（追溯：BR-FI-053/055/056） | I | - | Pass: 007b1 I |
| FI-OC-WF-003 | Rejection | Rejected v3, zero GL/source/cash rows; edit returns to Draft; resubmission allowed.（追溯：BR-FI-056） | I | - | Pass: 007b1 I |
| FI-OC-WF-004 | Zero-step | SYS approves immediately → posted during submit, result carries the posting receipt.（追溯：BR-FI-053） | I | - | Pass: 007b1 I |
| FI-OC-WF-005 | Error/rollback | Missing income map → 422 MAPPING_MISSING from the handler; approval rolls back, document stays Pending, zero rows.（追溯：BR-FI-057） | I | - | Pass: 007b1 I |
| FI-OC-WF-006 | Withdraw/state/version | Draft withdraw 422; stale version 409 without SYS call; Pending withdraw → SYS round Cancelled, Draft.（追溯：BR-FI-056） | I | - | Pass: 007b1 I |
| FI-OC-WF-007 | Permission/company/relation | No SUBMIT 403 (submit and withdraw); other company 404; stale 409; Posted 422; inactive category/fund 422 without SYS round.（追溯：BR-FI-057） | I | - | Pass: 007b1 I |
| FI-OC-WF-008 | Handler state | Non-Pending (Draft, Posted re-approve) 409 APPROVAL_STATE_CHANGED unchanged; missing 404; no transaction InvalidOperation; Cancelled status out of range.（追溯：BR-FI-056） | I | - | Pass: 007b1 I |
| FI-OC-WF-009 | Registration/permissions | Exactly one scoped AR.OTHER_COLLECTION handler, scoped submission/posting; permission list and FINANCE/MANAGER/VIEWER grants.（追溯：BR-FI-057） | U | - | Pass: 007b1 U |
| FI-OC-USAGE-001–003 | Relation/history/company | Draft, posted source (survives soft delete) and income map row keep category/fund in use; rolled-back posting leaves none; ID-only, other company false.（追溯：BR-FI-052） | I | - | Pass: 007b1 I |
| FI-OC-NUM-001 | Seed | `AR.OTHER_COLLECTION` OC+yyyyMM+4 monthly in seed plan and generator (`NumberRuleSeedTests`). | I | REQ_F4115.2.4 | Pass: 007b1 I |
| FI-OC-WF-010 | Partial / File / HTTP | Not applicable: one document per call. HTTP 401/400/traceId belong to 007b2.（追溯：BR-FI-057） | — | - | N/A |

Result: guard PASS 12.63 GiB; `*OtherCollection*`+`*NumberRule*` 76/76, related suites (Permission/FundAccount/IncomeExpense/OtherPayment/Approval/Seed) 263/263, architecture 2558/2558. The red phase of the interrupted previous round was not recorded; a mutation (handler registration removed) turned 4 integration + 1 architecture tests red.

## WU-FI-008d other payment scenarios (design; product tests TODO)

The `myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories are covered. U=unit, I=real SQL/authorized HTTP, E=Playwright. Every E case compares translated message, style and reason with fresh document, GL and open AP reads. WU-FI-008a/b/c first write failing product tests; this design unit delivers no executable financial product test.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-AP-OTHER-001 | Normal | Save valid Draft; bank, GL and open AP remain unchanged before final approval. | I,E | REQ_F4115.4.2 | TODO |
| FI-AP-OTHER-002 | Normal | SYS final approval posts one expense debit/bank credit in an Open period and immutable source; fresh read matches amount and journal. | I,E | REQ_F4115.4.4 | TODO |
| FI-AP-OTHER-003 | Normal | Authorized paged detail shows category/account snapshot, payee, bank, state and journal with non-AP label. | I,E | REQ_F4115.4.1 | TODO |
| FI-AP-OTHER-004 | Boundary | Missing/oversize payee, category, bank, reference or date; zero/negative/fifth-decimal/max DECIMAL(19,4)/overflow amount gives field reason and zero writes. | U,I,E | REQ_F4115.4.2 | TODO |
| FI-AP-OTHER-005 | Boundary | Month/year/leap-day saved date resolves exactly one inclusive Open period; missing/Closed/overlapping period rejects posting. | U,I | REQ_F4115.4.4 | TODO |
| FI-AP-OTHER-006 | Duplicate/conflict | Same company/bank/withdrawal reference, including deleted Posted history, is 409; distinct bank/company can reuse it. | I | REQ_F4115.4.2,4.4 | TODO |
| FI-AP-OTHER-007 | Duplicate/conflict | Identical committed source replay returns same journal/ID, changed=false and zero extra GL/audit/AP effect; UI warns unchanged. | I,E | REQ_F4115.4.4 | TODO |
| FI-AP-OTHER-008 | Duplicate/conflict | Changed fingerprint, stale edit version and concurrent two-connection approval conflict without second journal. | I | REQ_F4115.4.3,4.4 | TODO |
| FI-AP-OTHER-009 | Partial result | Inactive category or injected GL/SYS/audit failure after intermediate write rolls back document state, number and journal; UI names reason. | I,E | REQ_F4115.4.4 | TODO |
| FI-AP-OTHER-010 | Partial result | Partial/all-skipped/all-failed/zero-row batch outcomes are inapplicable: no batch endpoint, one document succeeds or fails atomically. | U,I | REQ_F4115.4.2,4.4 | TODO |
| FI-AP-OTHER-011 | Permission | Anonymous 401; missing distinct VIEW/CREATE/EDIT/SUBMIT/APPROVE/DELETE permission 403; VIEW grants no posting. | I,E | REQ_F4115.4.1–6 | TODO |
| FI-AP-OTHER-012 | Permission | Foreign-company or SYS out-of-scope document/category/bank hidden as 404; forged account/company/actor/amount cannot post. | I,E | REQ_F4115.4.1–6 | TODO |
| FI-AP-OTHER-013 | State | Draft/Rejected versioned edit/delete works; Pending/Posted/deleted edit/delete yields named state error. | I,E | REQ_F4115.4.3,4.6 | TODO |
| FI-AP-OTHER-014 | State | Pending rejection saves reason/history without GL; zero-step SYS approval posts atomically; Posted cannot be rejected. | I,E | REQ_F4115.4.4,4.5 | TODO |
| FI-AP-OTHER-015 | Relation | Inactive/deleted/wrong-company category or bank, missing/ambiguous FI mapping or nonpostable MD account rejects before GL; Posted snapshot persists. | I | REQ_F4115.4.2,4.4 | TODO |
| FI-AP-OTHER-016 | Relation | Posted expense changes neither FI open AP nor PUR invoice state; attempts to settle invoice, record advance or prepayment here are rejected. | I,E | REQ_F4115.4.4 | TODO |
| FI-AP-OTHER-017 | Error | HTTP 400/409/422/500 with traceId, timeout and network break display translated reason; unknown commit needs fresh source lookup. | I,E | REQ_F4115.4.1–6 | TODO |
| FI-AP-OTHER-018 | Read/UI | Scoped list supports empty/search-empty/denied, light/dark and three languages; success/unchanged/error messages match fresh GL/AP reads. | I,E | REQ_F4115.4.1,4.4 | TODO |
| FI-AP-OTHER-019 | Database/audit | SQL permanent source/reference uniqueness, ordered locks, FI FKs/indexes/checks, immutable Posted history, audit rollback and reversible migration. | I | REQ_F4115.4.2,4.4 | TODO |
| FI-AP-OTHER-020 | File | No import/export endpoint: empty, malformed, oversized, wrong-encoding and missing/extra-column files are inapplicable until separately designed. | — | REQ_F4115.4.1 | N/A |

Traceability: REQ_F4115.4.1–6 → BR-FI-059–066 → FI-AP-OTHER-001–020. Real SQL, HTTP and UI tests remain TODO.

WU-FI-008a1 Draft schema (2026-11-27T18:59:33+08:00): the architecture registration test was red first (CS0246 `OtherPaymentDocumentDbModel`) and is green 5/5 after registration. `FinanceOtherPaymentFoundationTests` ran against real SQL 9/9 after one memory gate PASS (9.869–9.878 GiB): table, indexes, six CHECK constraints, `decimal(19,4)` and zero foreign keys (FI-AP-OTHER-019 storage layer); six rejected inserts (zero amount, lowercase currency, blank payee, zero category, unknown status, invalid JSON; FI-AP-OTHER-004 storage layer); live-reference duplicate, company document-number reuse, Posted soft-delete rejection and release after Draft soft delete (FI-AP-OTHER-006/013 storage layer); and reuse of the same withdrawal reference on another bank or company with the maximum `999999999999999.9999` amount stored exactly (FI-AP-OTHER-004/006). A real `myerp` Down to `Finance_OtherCollectionDocument` with one row and Up again passed. FI-AP-OTHER statuses stay TODO until the service/API/UI slices. Deleted Posted history reuse belongs to 008a2/008a3.

WU-FI-008a2 Posted source and expense-account map schema (2026-11-27T19:20:38+08:00): `myerp-test-scenarios` categories applied to the storage layer. The architecture registration test was red first (CS0246 `OtherPaymentPostingDbModel`). After one memory gate PASS (14.25 GiB), `FinanceOtherPaymentSourceTests` ran against real SQL 33/33 (with the 008a1 sibling 42/42):
- Normal: a source matching its saved Draft stores the category, expense account 4101, mapping version 2 and `123.4567` exactly; a Draft owning the source can still move to Posted (FI-AP-OTHER-002/019 storage layer).
- Boundary: zero amount/account/mapping version/source version, blank fingerprint, lowercase currency and a non-`OtherPayment` type are rejected by CHECK (FI-AP-OTHER-004).
- Duplicate/conflict: a second source for the same Draft is rejected; after the Draft row is released, a new or edited live Draft reusing the reference (also in different case) gets SQL 51039; another bank or company can reuse it (FI-AP-OTHER-006).
- Partial result: not applicable — one row per statement, no batch.
- Permission: storage layer only — a source cannot reference another company's journal (composite FK); HTTP permissions belong to 008b (FI-AP-OTHER-012).
- State: every source update (amount, account, mapping version, audit column) and delete gets 51039 (FI-AP-OTHER-013/019).
- Relation: amount, reference (binary), bank, category, date or currency differing from the saved Draft gets 51039; the map is unique per company/category, cannot be deleted, change company/category or keep/reduce its version (FI-AP-OTHER-015).
- Error / File: not applicable to schema; HTTP/UI errors belong to 008b/008c.
A real `myerp` Down to `Finance_OtherPaymentDocument` with a Draft row and a map row, then Up, preserved the Draft amount `12.3456` and dropped/recreated all three triggers. Helper note: EF raw `decimal` parameters default to `decimal(18,2)`; tests cast literal strings to `decimal(19,4)`.

### WU-FI-008a3 other payment Draft service scenarios (2026-11-27T19:41:01+08:00)

`myerp-test-scenarios` applied to `OtherPaymentDocumentService` (create, versioned replace, soft delete, detail). Real SQL `FinancePostingServiceTests.OtherPaymentDocument.cs`; MD category, fund account and accounts are real seeds read through MD public contracts, SYS numbering and authorization are test doubles. Red first: CS0246 `OtherPaymentDocumentInput`/`OtherPaymentDocumentService`.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OP-DOC-001 | Normal | Draft version 1, SYS number in the transaction, MD base currency, trimmed payee/reference/remark (blank remark → null), MD category and fund labels; a category without ledger can still be saved; zero GL key/journal/line and zero `ap_other_payment_source` rows.（追溯：(FI-AP-OTHER-001)） | I | REQ_F4115.4.2 | Pass: 008a3 I |
| FI-OP-DOC-002 | Boundary | All seven invalid fields reported together; negative, fifth-decimal, overflow amount, 201-char/null payee, 51-char/control/null reference each one field 400; no number taken, zero rows. Max `999999999999999.9999`, 200-char payee and 50-char reference stored exactly.（追溯：(FI-AP-OTHER-004)） | I | REQ_F4115.4.2 | Pass: 008a3 I |
| FI-OP-DOC-003 | Relation | Category missing / other company → 422 EXPENSE_CATEGORY_NOT_FOUND; Income category → 422 EXPENSE_CATEGORY_NOT_EXPENSE; inactive → 422 EXPENSE_CATEGORY_INACTIVE; fund missing / other company → 422 FUND_ACCOUNT_NOT_FOUND; USD → 422 CURRENCY_MISMATCH; inactive → 422 FUND_ACCOUNT_INACTIVE; zero rows.（追溯：(FI-AP-OTHER-015)） | I | REQ_F4115.4.2 | Pass: 008a3 I |
| FI-OP-DOC-004 | Duplicate/deleted | Same company/bank live reference (other case) 409 BANK_REFERENCE_DUPLICATE on create and on edit; another bank or company may reuse it; self edit keeps its reference; after soft delete the reference is reusable.（追溯：(FI-AP-OTHER-006)） | I | REQ_F4115.4.2, REQ_F4115.4.3 | Pass: 008a3 I |
| FI-OP-DOC-005 | Duplicate/deleted history | A Posted source keeps the reference after its Draft row is released: create and edit 409. Concurrent writes bypassing the pre-check get SQL 51039 (trigger) or 2601 (filtered index) and both translate to the same named 409; concurrency exception → plain 409.（追溯：(FI-AP-OTHER-006/019)） | I | REQ_F4115.4.2 | Pass: 008a3 I |
| FI-OP-DOC-006 | State/conflict | Stale version 409 (edit/delete); Pending/Approved/Posted edit and delete 422 INVALID_STATUS; Rejected edit returns to Draft with version +1; zero-change save still increments version; Rejected soft delete; deleted read/edit 404 while the row keeps `deleted_at`.（追溯：(FI-AP-OTHER-008/013)） | I | REQ_F4115.4.3, REQ_F4115.4.6 | Pass: 008a3 I |
| FI-OP-DOC-007 | Permission | VIEW only → create/edit/delete 403; no VIEW → read 403; another company's document is 404 for read/edit/delete.（追溯：(FI-AP-OTHER-011/012)） | I | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6 | Pass: 008a3 I (service layer; HTTP 401 in 008b) |
| FI-OP-DOC-008 | Partial / Error / File | Not applicable at service layer: one document per call, no batch or file; HTTP 400/500/timeout display belongs to 008b/008c.（追溯：(FI-AP-OTHER-010/017/020)） | — | REQ_F4115.4.2 | N/A |

Result: guard PASS 15.58 GiB; targeted real SQL 16/16 (7 new + same-pattern siblings). FI-AP-OTHER-* statuses stay TODO until HTTP/UI acceptance.

### WU-FI-008a4 other payment atomic GL posting scenarios (2026-11-27T20:03:14+08:00)

`myerp-test-scenarios` categories applied to `IOtherPaymentPostingService` (ADR-211). Real SQL `FinancePostingServiceTests.OtherPaymentPosting.cs`; MD category, fund, accounts and GL period are real seeds, the map row is written through EF. The implementation was written before the first run, so red-first is replaced by a recorded mutation check: forcing "no replay row" and dropping the Expense/Cost account-type rule made FI-OP-POST-002/004/007 fail (3/3 red), restored → green.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OP-POST-001 | Normal | Caller rollback leaves zero rows and Draft v1; commit writes Dr 6101 / Cr 1102 `12,345.6789`, GL key `FI/OtherPayment` with version+fingerprint, source snapshot (category, expense account ID, map version 1, bank, reference, TWD), Draft → Posted v2, detail shows journal; zero `ap_posted_payable`.（追溯：(FI-AP-OTHER-002/016)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-002 | Duplicate/conflict | Same claim replays Unchanged with the original IDs, document version unchanged, no extra GL; other fingerprint or version 409 SOURCE_CONFLICT; Posted document edit 422 INVALID_STATUS.（追溯：(FI-AP-OTHER-007/008/013)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-003 | State/permission/boundary | Stale version or fingerprint 409 SOURCE_MISMATCH; Rejected and soft-deleted 422 SOURCE_NOT_POSTABLE; missing, other-company document and other-company command 404; malformed fingerprint, version 0, null 400; Pending posts.（追溯：(FI-AP-OTHER-008/012/014)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-004 | Relation | Missing map 422 MAPPING_MISSING; map to AP control 2101, unapplied 2191 (liabilities), prepaid 1141 (asset), parent 6, inactive 6102, unknown ID → 422 ACCOUNT_INVALID line 1; inactive category 422 CATEGORY_INVALID; inactive fund 422 FUND_ACCOUNT_INVALID with the caller transaction still open; zero rows; after fixes posts with map version 7.（追溯：(FI-AP-OTHER-015/016)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-005 | Boundary/relation | Date outside any period 422 PERIOD_MISSING; Closed period 422 PERIOD_CLOSED, zero rows; after posting a map change (version 2) leaves source snapshot and journal unchanged; updating the source gets SQL 51039.（追溯：(FI-AP-OTHER-005/019)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-006 | Partial/error | No caller transaction → programming error; caller failure after posting rolls back source, journal, GL key and Posted state; the same claim then posts once.（追溯：(FI-AP-OTHER-009)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-007 | Concurrency | Two connections with the same claim wait on the bank-reference key (case-folded); after release one Posted, one Unchanged with the same receipt; one journal and one source row.（追溯：(FI-AP-OTHER-008)） | I | REQ_F4115.4.4 | Pass: 008a4 I |
| FI-OP-POST-008 | Error/lock | Held bank-reference or source key → 409 LOCK_TIMEOUT with the caller transaction open, zero rows; after release posts.（追溯：(FI-AP-OTHER-017)） | I | REQ_F4115.4.4 | Pass: 008a4 I |

Not applicable here: batch/partial-success and file (one document per call, FI-AP-OTHER-010/020); HTTP 401/403/500 display and UI messages belong to 008b/008c. Result: guard PASS 16.67 GiB; targeted real SQL 8/8 new, other-payment siblings 52/52.

### WU-FI-008b1 other payment permissions, number rule and MD usage scenarios (2026-11-27T20:32:19+08:00, ADR-212)

`myerp-test-scenarios` categories applied to the catalog, seed and usage changes. Real SQL `FinancePostingServiceTests.OtherPaymentUsage.cs` and `NumberRuleSeedTests`; catalog/role/DI checks in `FinanceModuleTests`. The architecture test was red first (CS0246 `FinanceIncomeExpenseCategoryUsage`); a mutation check (usage always false) turned FI-OP-USAGE-001～004 red 4/4, restored → green.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OP-USAGE-001 | Normal/relation/deleted | Before a Draft, RENT and CASHBOX are unused; a Draft referencing them makes MD delete 409 `MD.INCOME_EXPENSE_CATEGORY.IN_USE` / `MD.FUND_ACCOUNT.IN_USE` with rows kept; deactivating the category is still allowed; unreferenced SALEINC deletes; after the Draft is soft deleted both are released and delete.（追溯：(BR-FI-064)） | I | REQ_F4115.4.6 | Pass: 008b1 I |
| FI-OP-USAGE-002 | State/history | A category map row alone marks the category in use (map rows are undeletable); a caller-rolled-back posting leaves no source; committed posting keeps category and bank in use; delete 409.（追溯：(BR-FI-064)） | I | REQ_F4115.4.4, REQ_F4115.4.6 | Pass: 008b1 I |
| FI-OP-USAGE-003 | Permission/boundary | Usage matches the ID only (renamed code still true; another category with the code false); 0 and negative IDs false; another company asking with the same IDs false. | I | REQ_F4115.4.6 | Pass: 008b1 I |
| FI-OP-USAGE-004 | State | A Rejected document (still editable) keeps category and fund account in use.（追溯：(BR-FI-064)） | I | REQ_F4115.4.6 | Pass: 008b1 I |
| FI-OP-USAGE-005 | Registration | FI registers exactly one scoped `IIncomeExpenseCategoryUsage`; catalog holds `AP.OTHER_PAYMENT.VIEW/CREATE/EDIT/DELETE/SUBMIT` under FI; FINANCE gets all, MANAGER/VIEWER VIEW only, SALES none.（追溯：(FI-AP-OTHER-012)） | U | REQ_F4115.4.2 | Pass: 008b1 U |
| FI-OP-NRSEED-001 | Normal/duplicate | SYS seed creates `AP.OTHER_PAYMENT` 其他付款 `OP` year-month 4-digit monthly per seed company, idempotent; generator issues `OP202611nnnn`; plan sorted with AR rules. | I | REQ_F4115.4.2 | Pass: 008b1 I |

Not applicable: batch/partial/file (no new input surface); HTTP 401/403 belong to 008b3. Result: guard PASS 16.54 GiB; targeted real SQL 4/4 new + FI posting/number-rule/fund-setup siblings; backend full 4146/4146.

### WU-FI-008b2 other payment submission and SYS final approval scenarios (2026-11-27T20:52:08+08:00)

`myerp-test-scenarios` categories applied to submit/withdraw and the SYS result handler. Real SQL `FinancePostingServiceTests.OtherPaymentWorkflow.cs` with the shared SYS engine double (submission saved on the caller DbContext, one pending round per document; decisions delivered inside a transaction before SaveChanges); registration in `FinanceModuleTests`. Red first: `OtherPaymentSubmissionService` not registered (2/2 red); a mutation (Rejected not resubmittable, rejection → Draft) turned FI-OP-WF-003 red, restored → green.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-OP-WF-001 | Normal | Submit Draft v1 → Pending v2; SYS receives `AP.OTHER_PAYMENT`, number, amount and remark cut to 200; no source, journal or key.（追溯：(BR-FI-064)） | I | REQ_F4115.4.3 | Pass: 008b2 I |
| FI-OP-WF-002 | Normal/relation | Final approval posts in the SYS transaction: Approved saved (v3 = source version), Dr 6101 / Cr 1102, source fingerprint `FI-OTHER-PAYMENT-v1:`, document Posted v4, detail shows journal.（追溯：(BR-FI-060/061)） | I | REQ_F4115.4.4 | Pass: 008b2 I |
| FI-OP-WF-003 | State/rejection | Rejection → Rejected v3, no ledger rows; Rejected can be resubmitted directly (new round) or edited back to Draft then resubmitted with the new amount.（追溯：(BR-FI-064)） | I | REQ_F4115.4.3, REQ_F4115.4.6 | Pass: 008b2 I |
| FI-OP-WF-004 | Boundary (zero-step) | SYS approves at submit → posted in the submit transaction; result Posted v4 with receipt (source version 3, category). | I | REQ_F4115.4.4 | Pass: 008b2 I |
| FI-OP-WF-005 | Error/rollback | Missing category map → handler throws 422 `FI.OTHER_PAYMENT_POSTING.MAPPING_MISSING`; document stays Pending v2, no rows; zero-step failure leaves Draft v1; after adding the map the same round approves and posts.（追溯：(BR-FI-065)） | I | REQ_F4115.4.4 | Pass: 008b2 I |
| FI-OP-WF-006 | State/version | Withdraw Draft 422; stale version 409 without SYS call; Pending withdraw cancels the round → Draft v3; edit and resubmit allowed. | I | REQ_F4115.4.3 | Pass: 008b2 I |
| FI-OP-WF-007 | Permission/relation/deleted | Missing SUBMIT 403 (submit and withdraw); other company 404; stale 409; foreign SYS state 409 with rollback; inactive category 422 before SYS; Pending resubmit 422; soft-deleted 404; Posted submit/withdraw 422.（追溯：(BR-FI-065)） | I | REQ_F4115.4.3 | Pass: 008b2 I |
| FI-OP-WF-008 | State | Handler acts only on Pending: Draft or already Posted → 409 `APPROVAL_STATE_CHANGED` unchanged; missing 404; no transaction InvalidOperation; non-final status ArgumentOutOfRange. | I | REQ_F4115.4.4 | Pass: 008b2 I |
| FI-OP-WF-009 | Registration | Exactly one scoped `IApprovalResultHandler` for `AP.OTHER_PAYMENT`; submission and approval posting scoped. | U | REQ_F4115.4.3 | Pass: 008b2 U |

Not applicable: batch/partial/file (single-document actions); duplicate reference at approval is covered by FI-OP-POST (posting service). HTTP 401/Swagger belong to 008b3.

## WU-FI-007b2a other collection HTTP scenarios

`myerp-test-scenarios` categories applied to the `/api/v1/ar/other-collections` routes (mirrors FI-OP-HTTP). Real SQL + real SYS authorization, number rule and approval engine (`OtherCollectionHttpTests`, WebApplicationFactory); the MISCINC→4101 income map is written with SQL because the map API is WU-FI-007b2b. Red first: 9/9 failed (routes missing), green 9/9 after the controller; mutation results are in the FI optimization log.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-OC-HTTP-001 | Permission/Swagger | Anonymous list, create, submit and withdraw are 401; OpenAPI lists GET/POST collection, GET/PUT/DELETE item, submit and withdraw. | I | REQ_F4115.2.1 | Pass: 007b2a I |
| FI-OC-HTTP-002 | Boundary | Exact decimal text `999999999999999.9999` saved on create and `…998.1234` on PUT without binary rounding. | I | REQ_F4115.2.2 | Pass: 007b2a I |
| FI-OC-HTTP-003 | Permission | VIEW reads only; CREATE cannot read; no SUBMIT → withdraw 403; no DELETE → delete 403; AP.OTHER_PAYMENT / AR.COLLECTION permissions cannot list or create; refusals change nothing. | I | REQ_F4115.2.1 | Pass: 007b2a I |
| FI-OC-HTTP-004 | Normal/boundary/conflict | 201 + Location, `OC202611` number, trimmed payer/reference/remark, MD category/fund labels, no journal; PUT v2; stale PUT/DELETE 409; 400 (with traceId) names payer (201 chars), category, bank, reference, amount (5 decimals), remark (501); USD fund 422 CURRENCY_MISMATCH; expense category 422 NOT_INCOME; reference duplicate (case-insensitive) 409; DELETE 204 → GET/DELETE 404, reference released; audit rows; zero GL/cash/source rows. | I | REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.6 | Pass: 007b2a I |
| FI-OC-HTTP-005 | Query/company | Default businessDate desc with ID tie-break; sort amount asc/desc, documentNo, businessDate; status, category, bank, date range and keyword (number, reference or payer) filters; page 2 total; Posted row shows labels and journal, Draft null; 400 names the field for unknown/multiple sort, `Deleted`, reversed dates, non-positive IDs, pageSize 201, 51-char keyword; other company sees 0 rows and gets 404 for GET/PUT/DELETE/submit, row unchanged. | I | REQ_F4115.2.1 | Pass: 007b2a I |
| FI-OC-HTTP-006 | State/normal | One-step flow: submit → Pending v2; PUT/DELETE/submit 422 INVALID_STATUS; stale withdraw 409; withdraw → Draft + SYS Cancelled; Draft withdraw 422; resubmit; SYS approve → Posted, journal Dr 1102 750.25 / Cr 4101, one cash-book line, no AR receivable/receipt; Posted withdraw/PUT/delete 422. | I | REQ_F4115.2.3, REQ_F4115.2.4 | Pass: 007b2a I |
| FI-OC-HTTP-007 | Rejection | SYS reject → Rejected, no source/journal/cash line; PUT returns Draft; resubmit Pending. | I | REQ_F4115.2.5 | Pass: 007b2a I |
| FI-OC-HTTP-008 | Zero-step/error | No flow → submit returns Posted + Approved with posting (amount, income account, reference) and detail journal matches; RENTINC without map → 422 `FI.OTHER_COLLECTION_POSTING.MAPPING_MISSING`, Draft v1, no SYS round, no source; inactive fund → 422 FUND_ACCOUNT_INACTIVE, Draft v1.（追溯：(BR-FI-057)） | I | REQ_F4115.2.4 | Pass: 007b2a I |
| FI-OC-HTTP-009 | Configuration | No `AR.OTHER_COLLECTION` number rule → 422 `SYS.NUMBER_RULE.NOT_CONFIGURED`, nothing saved. | I | REQ_F4115.2.2 | Pass: 007b2a I |

Every ProblemDetails assertion also checks a non-empty `traceId`. Not applicable: batch/partial/file (single-document routes). 500 with traceId is the shared ProblemDetails path (`ProblemDetailsTests`). Income map maintenance API (`GL.OTHER_COLLECTION_MAP.*`, FI-OC-MAP-HTTP) is WU-FI-007b2b; UI and Playwright are WU-FI-007c.

## WU-FI-008b3a other payment HTTP scenarios

`myerp-test-scenarios` categories applied to the `/api/v1/ap/other-payments` routes. Real SQL + real SYS authorization, number rule and approval engine (`OtherPaymentHttpTests`, WebApplicationFactory); the COURIER→6101 category map is written with SQL because the map API is WU-FI-008b3b. Red first: 8/8 failed (routes missing); a mutation (keyword no longer matches payee) turned FI-OP-HTTP-004 red, restored → green.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-OP-HTTP-001 | Permission/Swagger | Anonymous list, create and submit are 401; OpenAPI lists GET/POST collection, GET/PUT/DELETE item, submit and withdraw. | I | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6 | Pass: 008b3a I |
| FI-OP-HTTP-002 | Permission | VIEW reads only; CREATE cannot read; no SUBMIT → submit/withdraw 403; no DELETE → delete 403; AR.COLLECTION permissions cannot list or create; refusals change nothing. | I | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6 | Pass: 008b3a I |
| FI-OP-HTTP-003 | Normal/boundary/conflict | 201 + Location, `OP202611` number, trimmed payee/reference/remark, MD category/fund labels, no journal; PUT v2; stale PUT/DELETE 409; 400 names payee (201 chars), category, bank, reference, amount (5 decimals), remark (501); USD fund 422 CURRENCY_MISMATCH; income category 422 NOT_EXPENSE; reference duplicate (case-insensitive) 409; DELETE 204 → GET/DELETE 404, reference released; audit rows. | I | REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.6 | Pass: 008b3a I |
| FI-OP-HTTP-004 | Query/company | Default businessDate desc with ID tie-break; sort amount/documentNo; status, category, bank, date range and keyword (number, reference or payee) filters; page 2 total; Posted row shows journal, Draft null; 400 for unknown/multiple sort, `Deleted`, reversed dates, non-positive IDs, pageSize 201, 51-char keyword; other company sees 0 rows and gets 404 for GET/PUT/submit, row unchanged. | I | REQ_F4115.4.1 | Pass: 008b3a I |
| FI-OP-HTTP-005 | State/normal | One-step flow: submit → Pending v2; PUT/DELETE/submit 422 INVALID_STATUS; stale withdraw 409; withdraw → Draft + SYS Cancelled; resubmit; SYS approve → Posted, journal Dr 6101 750.25 / Cr 1102; Posted withdraw/delete 422. | I | REQ_F4115.4.3, REQ_F4115.4.4 | Pass: 008b3a I |
| FI-OP-HTTP-006 | Rejection | SYS reject → Rejected, no source/journal; PUT returns Draft; resubmit Pending. | I | REQ_F4115.4.3, REQ_F4115.4.5 | Pass: 008b3a I |
| FI-OP-HTTP-007 | Zero-step/error | No flow → submit returns Posted + Approved with posting (amount, expense account, reference) and detail journal matches; RENT without map → 422 `FI.OTHER_PAYMENT_POSTING.MAPPING_MISSING`, Draft v1, no SYS round, no source; inactive fund → 422 FUND_ACCOUNT_INACTIVE, Draft v1.（追溯：(BR-FI-065)） | I | REQ_F4115.4.4 | Pass: 008b3a I |
| FI-OP-HTTP-008 | Configuration | No `AP.OTHER_PAYMENT` number rule → 422 `SYS.NUMBER_RULE.NOT_CONFIGURED`, nothing saved. | I | REQ_F4115.4.2 | Pass: 008b3a I |

Every ProblemDetails assertion also checks a non-empty `traceId`. Not applicable: batch/partial/file (single-document routes). 500 with traceId is the shared ProblemDetails path (`ProblemDetailsTests`), not repeated per route. Category map maintenance API (`GL.OTHER_PAYMENT_MAP.*`) is WU-FI-008b3b; UI and Playwright are WU-FI-008c.

## WU-FI-009d statement source scenarios (design; product tests TODO)

The `myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories follow. U=unit, I=real SQL/authorized HTTP, E=Playwright. Each E case compares the translated screen and export with a fresh FI source read using the same cutoff. WU-FI-009a/b first write failing tests; this design unit has no executable financial product test.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-STMT-001 | Normal | Posted invoice then partial allocation: customer opening, positive charge, negative allocation and closing reconcile to saved FI movements. | U,I,E | REQ_F4115.11.1 | U arithmetic and manifest round-trip PASS; Posted invoice SQL reader I PASS; allocation and owner manifest I,E TODO |
| FI-STMT-002 | Normal | Posted purchase payable then partial payment allocation reconciles supplier opening, movements and closing. | I,E | REQ_F4115.11.2 | Owner real SQL I PASS (opening payable 100, period payable 50, partial write-off 30, closing 120; other supplier, after-range payable and unapplied payment excluded; 1-line page reread); real HTTP `/api/v1/ap/supplier-statement-sources` capture/reread I PASS; E TODO (WU-FI-009b) |
| FI-STMT-003 | Normal | Posted credit source lowers customer balance once and retains immutable source and GL references. | I,E | REQ_F4115.11.1 | FI reader real SQL I PASS (30.0000 credit, source/GL identity); owner manifest and E TODO |
| FI-STMT-004 | Boundary | Empty period has zero lines and opening = closing; zero opening is explicit, not missing data. | U,I,E | REQ_F4115.11.3 | U and owner real SQL empty capture/read I PASS; E TODO |
| FI-STMT-005 | Boundary | Inclusive same-day, month end, year end and leap-day ranges classify opening and period lines exactly. | U,I | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | U leap-day, deterministic tie order and Dec 31 opening / Jan 1 start / Jan 31 through / Feb 1 exclusion PASS; independent real SQL Feb 28/29/Mar 1 reader I PASS; year-end I TODO |
| FI-STMT-006 | Boundary | Missing IDs/dates, reversed or >366-day range, unsupported currency and amount overflow fail by field with no guessed total. | U,I,E | REQ_F4115.11.3 | U range/currency/precision/overflow and manifest refusal PASS; malformed scope digest, expiry overflow and missing capture inputs U PASS (2026-12-25); owner capture/read field paths `customerId`, `from`, `through`, `manifestId`, `page`, `pageSize` U PASS. Saved-page GET additionally rejects default start/end, reversed dates and >366-day range before customer/manifest lookup (four new U cases; owner class 17/17 PASS). Real HTTP invalid `customerId` and `pageSize` 400 with named field I PASS. Missing and malformed `from` and `through` on both POST JSON and GET query, real HTTP 400 with the named field and no new manifest: eight cases I PASS (2026-12-25). Client E TODO. |
| FI-STMT-007 | Duplicate/conflict | Replayed source/allocation and soft-deleted historical key produce no duplicate line or extra balance. | U,I | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | U duplicate evidence rejects whole read; I historical key TODO |
| FI-STMT-008 | Duplicate/conflict | Two SQL connections post, including backdated posting, during paging; old cutoff pages/export stay identical; fresh cutoff includes new line. | I,E | REQ_F4115.11.3 | Owner two-connection Posted invoice capture, in-flight uncommitted backdated source, later commit and saved-page isolation I PASS; real HTTP Posted capture, unchanged reread, changed role 409, narrowed scope 403 and exactly two manifests I PASS (2026-12-25); export and client E TODO |
| FI-STMT-009 | Duplicate/conflict | Tampered/mismatched/expired token gives named error; no fallback to a mixed cutoff. | U,I,E | REQ_F4115.11.3 | U JSON hash and truncated-count refusal PASS; null movement, missing or malformed saved scope digest U and store real SQL I PASS (2026-12-25); absent manifest ID through the owner U and real SQL I PASS (2026-12-25); internal SQL store rejects corrupt hash, wrong company/partner/actor/scope and expiry I PASS; product token and E TODO |
| FI-STMT-010 | Partial result | A failed source transaction contributes zero lines; a read failure returns no partial statement or success count. | I,E | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | Real SQL rolled-back posting contributes zero; incomplete committed Posted evidence rejects capture without new manifest I PASS; E TODO |
| FI-STMT-011 | Partial result | Partial-success, all-skipped, all-failed and zero-row batch outcomes are inapplicable: each request is one atomic read, no batch write route. | U | REQ_F4115.11.3 | N/A |
| FI-STMT-012 | Permission | Anonymous 401; missing distinct AR/AP statement permission 403; a BI role alone cannot bypass FI authorization. | U,I,E | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | BI-only actor denied by FI owner U PASS; saved-page GET permission matrix U PASS (2026-12-25); current-grant revocation, changed role digest 409 and narrowed scope 403 owner I PASS; scoped FI Contracts DI registration PASS; real HTTP anonymous 401, cross-company and revoked-grant 403 I PASS; Posted role/scope HTTP regression SKIP for low memory, client E TODO |
| FI-STMT-013 | Permission | Foreign-company or SYS out-of-scope partner is 404; cross-company token cannot expose a line. | I,E | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | Independent foreign-company incomplete Posted GL does not poison own-company SQL reader; owner absent-MD-customer 404 I PASS; real HTTP absent customer 404 and cross-company manifest 403 I PASS; partner scope visibility and client E TODO |
| FI-STMT-014 | State | Draft, Pending, Rejected, deleted unposted and in-flight sources contribute no balance; committed Posted source does. | I | REQ_F4115.11.1, REQ_F4115.11.2 | Posted invoice and Draft/Pending/Rejected/deleted FI collection receipt and settlement documents real SQL I PASS; in-flight source I PASS in FI-STMT-008; supplier rolled-back write-off contributes nothing real SQL I PASS (009a3) |
| FI-STMT-015 | Relation | Unapplied receipt/payment and other collection/payment do not alter AR/AP; only committed allocations do. | I,E | REQ_F4115.11.1, REQ_F4115.11.2 | Posted unapplied collection receipt excluded, committed partial allocation 10.0000 included, and independent missing FI source / missing Posted AR each reject in real SQL I PASS; supplier unapplied Posted payment excluded and Posted PUR GL without FI purchase source rejects without manifest real SQL I PASS (009a3); other source and E TODO |
| FI-STMT-021 | Boundary | Another posted base currency in the same company/customer does not invalidate or enter the requested currency statement; missing evidence in the requested currency still rejects the read. | I | REQ_F4115.11.1 | Real SQL I red then green; owner capture TODO |
| FI-STMT-016 | Relation | Inactive partner/account after posting does not recalculate historical saved labels or amounts; inaccessible partner remains hidden. | I | REQ_F4115.11.1, REQ_F4115.11.2 | TODO |
| FI-STMT-017 | Error | 400/409/422/500 with traceId, timeout and network break show translated specific reason and no invented balance. | U,I,E | REQ_F4115.11.3 | U invalid query Validation, revoked grant Forbidden, unexpected dependency failure propagation 2/2 PASS; saved-page GET refusal order and authorization failure propagation U PASS (2026-12-25); FI source HTTP route/permission/OpenAPI status metadata architecture 1/1 PASS; real authorized HTTP 401/403/400 with traceId, named `customerId` error and zero manifest I 1/1 PASS; saved empty manifest followed by changed-range GET 409, injected customer lookup failure 500, incomplete Posted GL evidence 422 all assert errorCode/traceId and unchanged manifest count I 1/1 PASS; customer UI timeout/network E belongs WU-FI-009b and remains TODO |
| FI-STMT-018 | Read/UI | Deterministic order and running balance across page boundaries; light/dark, three languages, empty/search-empty/denied states and export match same cutoff. | U,I,E | REQ_F4115.11.3 | U manifest ordering; owner real SQL 1,205 Posted rows for two customers, including target 205 across 200+5 with conserved balance, I PASS; measured peak memory, UI/export/E TODO |
| FI-STMT-022 | Boundary/error | After multiple source-key pages, incomplete Posted GL evidence for another customer rejects the whole capture and persists no new manifest. | I | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | Real SQL I PASS with 1,205 complete invoices then an incomplete key/journal; large allocation-list parameter boundary TODO |
| FI-STMT-023 | Boundary | One source page may contain more than 2,100 distinct allocation receivable IDs; FI divides the lookup into at most 100 IDs per SQL query, de-duplicates repeated IDs and preserves order. | U,I | REQ_F4115.11.1, REQ_F4115.11.3 | U batch boundary 2,205 IDs PASS; 100-row allocation keyset reads and full total check pass existing real SQL 11/11; 2,205-line settlement, peak memory and elapsed-time measurement TODO |
| FI-STMT-024 | Boundary/partial result | One Posted settlement allocates to 2,205 distinct Posted receivables; capture retains exact zero closing, each SQL command stays below 2,100 parameters, and peak managed growth stays under 128 MiB. A later incomplete company source rejects without a new manifest; the earlier saved set remains readable. | I | REQ_F4115.11.1, REQ_F4115.11.3 | 2026-12-18 PASS 1/1 (real SQL). Earlier runs failed while setting up test data: the fixture inserted the receipt with unapplied 0, which the BR-FI-033 trigger `tr_ar_collection_receipt_origin` rejects. The fixture now inserts it fully unapplied and reduces it to 0 after the 2,205 allocations, the same order as real posting. No assertion changed. Capture duration is recorded for review, not a fixed pass threshold. |
| FI-STMT-019 | Database/audit | Read, page, print and export cause no FI/GL/workflow mutation; indexed source reads and concurrent committed snapshot prove total conservation. | I | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3 | REQ_DS43.148 manifest schema/immutable trigger SQL PASS; owner 205-line paging and total conservation I PASS; saved-page read far past the last page U PASS (2026-12-25); real HTTP failed reads leave manifest count unchanged I PASS. FI/GL/workflow/audit comparison over fifteen tables, before and after successful and rejected saved reads, real HTTP I PASS (2026-12-25). The same comparison for print and export TODO. |
| FI-STMT-020 | File | Import, malformed upload, oversize upload and wrong encoding are inapplicable; export is tested for exact row/order/total/cutoff agreement. | I,E | REQ_F4115.11.3 | TODO |

Traceability: REQ_F4115.11.1 → BR-FI-067–074 → FI-STMT-001,003–019; REQ_F4115.11.2 → BR-FI-067–074 → FI-STMT-002,004–019; REQ_F4115.11.3 → BR-FI-069–074 → FI-STMT-004–020. BI REQ_F4116.4.4–5 and interface 6.15–16 consume this FI contract; all product tests remain TODO.

FI-STMT-019 follow-up scope (2026-12-04T17:26:36+08:00): compare company-scoped row counts and stable content digests before and after a successful saved-page GET, then repeat after a rejected GET. Include `ar_statement_manifest`, Posted AR source/settlement/allocation, `gl_journal` and lines, approval workflow/task/history, and `sys_audit_log`; exclude authentication or request telemetry that is independently allowed to change. The GET must return the same saved line IDs, balances and totals. Print/export are WU-FI-009b routes and require their own before/after assertions after implementation. No such full comparison was executed in this checkpoint.

FI-STMT-019 execution design (2026-12-04): create a real Posted invoice and capture its manifest first, then take a company-scoped baseline. For each table compare row count and a stable digest of all columns ordered by primary key, not just the manifest count: `ar_statement_manifest`, `ar_sales_source`, `ar_posted_receivable`, `ar_credit_allocation`, `ar_collection_receipt`, `ar_collection_settlement`, `ar_collection_allocation`, `gl_source_key`, `gl_journal`, `gl_journal_line`, `sys_approval_flow`, `sys_approval_flow_step`, `sys_approval_instance`, `sys_approval_instance_step`, `sys_audit_log`. Successful GET must reproduce saved line identity and balances and preserve every digest. A rejected GET (invalid page size; add revoked-grant case separately) must return the documented status and preserve every digest. This covers normal, boundary/error, permission, state and relation classes; duplicate code, batch partial result and files do not apply to a read-only single manifest GET. The test draft was withdrawn before commit because its project did not finish compiling under local resource pressure; this paragraph is a design; the result of the rebuilt test (2026-12-25) is below.

FI-STMT-012/017 saved-page GET offline permission matrix (2026-12-04): before request-field validation or MD customer lookup, reject missing/zero current company, authorization for another company, zero actor ID, absent `AR.STATEMENT.VIEW`, and Branch/Department/Self effective scope with `COMMON.PERMISSION.DENIED` (403). Use deliberately invalid query fields and null MD/store dependencies to prove rejection order. An authorization dependency exception must remain an exception for the API-wide 500/traceId mapping, including GET as well as POST. These cases are single-read permission/error tests (U); duplicate code, partial batch, document state and files do not apply. The first test draft was withdrawn after its targeted build produced no result; the rebuilt cases pass (result of 2026-12-25 below).

FI-STMT-019 static read-path review (2026-12-04T17:40:54+08:00): the authorized GET checks current SYS grant and MD customer, then reads the saved FI manifest without `SaveChanges` or posting/workflow/audit commands. The manifest store now returns its validated record with the decoded result, so the owner no longer issues a second query for date comparison. FI module and ArchitectureTests projects build with 0 warnings/errors using single-process compilation; owner boundary tests pass 13/13. This review does not prove database-wide non-mutation: the existing deferred fifteen-table real HTTP/SQL comparison is still required. Print/export routes belong to WU-FI-009b. Normal saved-page and rejected-read cases, invalid field/page and revoked grant are applicable; duplicate codes, partial batch, draft actions and file input are inapplicable to a single read-only saved-page GET.

FI-STMT-006 offline boundary continuation (2026-12-04T17:52:13+08:00): saved-page owner tests now reject `int.MinValue` page, `int.MinValue` and `int.MaxValue` page sizes, and five combinations of simultaneous invalid inputs. The first reported field follows `customerId` → `from` → `through` → `manifestId` → `page` → `pageSize`, after current grant validation and before MD/manifest lookup. Targeted owner class 25/25 PASS. Positive extreme page pagination still needs saved-manifest evidence; the real HTTP date-binding and FI-STMT-019 fifteen-table assertions were deferred then and pass since 2026-12-25 (results below). Normal, boundary, permission and error classes apply; duplicate codes, batch partial outcomes, document state transitions, relation deletion and file upload do not apply to this single read endpoint.

FI-STMT-019 extreme-page design (2026-12-04T17:56:57+08:00): build a verified two-line saved manifest with a nonzero opening balance; compare page 1, last valid page and `page=int.MaxValue&pageSize=200`. The extreme page must contain no lines but retain manifest identity, period, opening, charge, credit, allocation, closing and `totalLines=2`; a second codec read must still show both original lines. This is a boundary read, so duplicate codes, partial batch outcomes and file input do not apply. The first test draft was withdrawn before compilation because free physical memory fell to about 1.10 GiB; the rebuilt cases pass (result of 2026-12-25 below). The fifteen-table real SQL read-only comparison passes as well (second result of 2026-12-25 below).

FI-STMT-009 saved-read classification design (2026-12-04): normal saved manifest GET returns the saved balances (U/I already covered); missing ID, changed actor/scope and expiry return 409 `FI.STATEMENT.MANIFEST_INVALID` (existing real SQL I covers actor/scope/expiry, missing ID still needs an assertion). A matching SHA-256 over syntactically valid JSON containing a null movement must return 422 `FI.STATEMENT.SOURCE_INCOMPLETE`, with no balance and no mutation. A null or malformed persisted scope digest must also fail with a named business error instead of an unhandled null reference. This last pair is a corruption/error boundary, distinct from a bad request field; it needs a red codec/store test before a product fix. Duplicate code, batch partial outcome, document state transition and file upload do not apply to this single saved read. A null-movement test draft was withdrawn after its targeted build produced no output for over one minute; no PASS or product fix is claimed.

FI-STMT-009 missing-manifest offline owner test design (2026-12-04): with a valid company-wide `AR.STATEMENT.VIEW` grant and a visible MD customer, request a positive absent manifest ID. Assert the owner checks the current grant and customer, returns 409 `FI.STATEMENT.MANIFEST_INVALID`, performs no save, and never substitutes a new capture. The proposed seam is an internal manifest reader interface used by the existing store and an injectable owner constructor for tests; production DI keeps the public constructor. A draft was withdrawn after the targeted test command produced no build or test output for about one minute. No red/green result or product fix is claimed; this test is deferred to the FI module closeout or explicit human instruction. Normal, boundary, conflict, permission, error and no-mutation classes apply; duplicate codes, partial batches, state transitions, relation deletion and files do not apply to a single saved read.

FI-STMT-006 capture-input boundary design (2026-12-04T18:12:15+08:00): `FiStatementManifestCodec.Create` is the final pure guard before a saved FI manifest. Add two independent U red cases with otherwise valid one-line evidence: `actorScopeDigest = null` and `verifiedMovements = null`; each must reject with `InvalidOperationException` before any record is returned, then use the same assertions after the guard is fixed. Existing normal round-trip and duplicate/out-of-range source tests protect valid behavior. The current implementation dereferences both arguments before validation, so the intended named failure is unproven. This is a boundary/error case. Permission and company scope are checked by the owner, Posted state and relation integrity by the FI source reader, while duplicate source evidence is already tested; batch partial results and files do not apply to one atomic capture. The test draft was withdrawn after the only targeted build produced no output; no red result, product fix or PASS is claimed.

FI-STMT-006 capture-metadata follow-up (2026-12-04T22:03:19+08:00): use two independent U cases with otherwise valid one-line Posted evidence. A 64-character scope digest containing `g` must fail before creating a manifest because the digest contract is lowercase SHA-256 hex; `capturedAt = DateTimeOffset.MaxValue` must fail with a named `InvalidOperationException` before TTL calculation overflows. The normal round-trip guards valid capture. The current length-only digest guard and unchecked `AddMinutes(10)` do not establish these outcomes. The targeted test command ran once for about a minute without build or test output and was interrupted; both unverified test methods were withdrawn. No red/green result or product fix is claimed. This is an input boundary/error case; actor/company permission, Posted relation checks, duplicate evidence, batch partial outcomes and files are covered elsewhere or inapplicable to one atomic capture. Rebuild these cases only at FI closeout or human direction when compilation is stable.

FI-STMT-006 capture-metadata result (2026-12-25T20:04:46+08:00): PASS, U. The cases were rebuilt and extended, and the codec was corrected.

- Error: eight malformed scope digests are refused (`g` in the first or last place, uppercase hex, a trailing space, a full-width digit, 63 and 65 characters, empty). Five failed before the fix because only the length was checked.
- Error: five capture times whose ten-minute expiry cannot be represented are refused: `DateTimeOffset.MaxValue`, one tick after the limit in UTC, the same two cases at +08:00 where only the local time overflows, and the UTC limit at -08:00. All five failed before the fix with `ArgumentOutOfRangeException`.
- Boundary: a digest with all sixteen lowercase hex digits is accepted. The last capture time that still allows ten minutes is accepted in UTC and at +08:00, and the saved expiry is exact.
- Every refusal is `InvalidOperationException` with the capture metadata message. Null inputs are covered by the next result.
- Duplicate, partial result, permission, state, relation and file cases do not apply to this pure check, as listed in the design above.

FI-STMT-006 capture-input result (2026-12-25T20:27:12+08:00): PASS, U. The two designed cases were rebuilt, three more were added, and the codec was corrected.

- Error: a null scope digest and a null movement set are refused. Before the fix they failed with `NullReferenceException` and `ArgumentNullException`.
- Error: a null row inside the movement set is refused, whether it comes before or after a valid row. Both failed before the fix with `NullReferenceException`.
- Boundary: an empty movement set is still valid and saves a zero statement with no lines, so missing evidence and an empty period stay distinct.
- Every refusal is `InvalidOperationException` with the capture metadata message, and no record is returned.
- A null movement or null scope digest in an already saved manifest is covered by the next result (FI-STMT-009).
- Duplicate, partial result, permission, state, relation and file cases do not apply to this pure check, as listed in the design above.

FI-STMT-009 saved-read classification result (2026-12-25T20:50:08+08:00): PASS, U and I. The designed cases were rebuilt and extended, and the codec and store were corrected.

- Error (U): seven row sets with a matching hash are read as incomplete with no balance and no lines: only a null row (line count 0 and 1), a null row before or after a valid row, an empty object, and a JSON null set. The five sets with a null row failed before the fix with `NullReferenceException`.
- Conflict (U): a null saved digest, a null current digest, or both, never match. This failed before the fix with `NullReferenceException`.
- Conflict (U): the eight malformed digests of FI-STMT-006 never match, even when both sides hold the same text. All eight matched before the fix. An identical valid digest still matches; a different or shorter one does not.
- Error and conflict (I, real SQL): damaged captures are inserted past the store guard. A null row returns `FI.STATEMENT.SOURCE_INCOMPLETE`; a malformed or empty saved digest returns `FI.STATEMENT.MANIFEST_INVALID`. A valid capture in the same company still returns its balance, and every saved row is unchanged after the reads.
- The database column does not allow a null digest, so the null case is proven by unit test only. The HTTP status was not asserted again; the API-wide mapping of these two errors to 422 and 409 is unchanged.
- A missing manifest ID through the owner is covered by the next result. Duplicate code, partial result, permission, document state, relation and file cases do not apply, as listed in the design above.

FI-STMT-009 missing-manifest owner result (2026-12-25T21:14:43+08:00): PASS, U and I. The withdrawn design above was rebuilt. No product defect was found; the lookup of a saved capture is now replaceable in tests, and dependency injection still sees one public constructor.

- Conflict (U): with a company-wide grant and a visible customer, the absent IDs 1, 987654321 and the largest 64-bit value return `FI.STATEMENT.MANIFEST_INVALID` with the conflict error kind. The grant, customer and capture are checked in that order, the lookup receives the full key, and the currency lookup of a new capture is never called. The test owner has no database, so a save would fail.
- Normal (U): a valid saved capture is returned through the same lookup, so the refusal is caused by the missing record.
- Permission (U): a missing grant is refused with 403 before the customer lookup, and an invisible customer with 404 before the capture lookup.
- Error (U): a failure of the capture store is passed on and is not reported as a missing capture.
- Conflict and no mutation (I, real SQL): a customer with a posted invoice and no capture gets the same conflict and no capture is saved. After one real capture, an absent ID is still refused, the saved capture is still the only one, and it still returns 11.
- Reverse check: when the absent record is classified as incomplete evidence, the three absent-ID unit cases fail; they pass again after the code is restored.
- The HTTP status was not asserted again. Duplicate code, partial result, document state, relation deletion and file cases do not apply to one saved read.

FI-STMT-012/017 saved-page GET permission matrix result (2026-12-25T21:36:50+08:00): PASS, U. The withdrawn design above was rebuilt and extended. No product defect was found and no product code changed.

- Permission (U): seventeen actors are refused with `COMMON.PERMISSION.DENIED` and the forbidden error kind. They cover a missing, zero or negative current company; an authorization for another company, also with full access; no authorization; a zero or negative actor ID, also with full access; no grant; only other statement or dashboard grants; Branch and Department scope with and without the matching organization unit; Self scope; and an undefined scope value.
- Order (U): each actor is refused twice, once with every query field invalid and once with a valid query. The customer and the saved capture are never looked up.
- Normal (U): a company-wide grant and a full-access role pass the same check and reach the customer lookup and then the capture lookup, so the refusals are caused by the authorization.
- Error (U): an authorization store failure or timeout is passed on as the same exception, with a valid and an invalid query, and nothing is looked up.
- Reverse check: when the page fields are checked before the grant, all seventeen refusal cases fail. When the scope and actor ID checks are removed, the nine cases that depend on them fail. All cases pass again after the code is restored.
- The HTTP status was not asserted again. Duplicate code, partial result, document state, relation and file cases do not apply to one saved read.

## WU-FI-010 cash-book source scenarios

The `myerp-test-scenarios` categories all apply below. U=unit, I=real SQL/authorized HTTP, E=Playwright. Every E test compares translated screen/export totals with committed FI data at the same cutoff. WU-FI-010a/b write failing tests before each implementation slice; 010a2r delivers the first real-SQL posting case.

| Test Case ID | Class | Scenario and assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-CASH-001 | Normal | Posted sales receipt makes one positive bank movement with saved fund/source/journal identity. | I,E | REQ_F4115.12.1 | PARTIAL: 010a2r real SQL posting 1/1; BI/UI remains 010b |
| FI-CASH-002 | Normal | Posted purchase payment makes one negative bank movement; later AP allocation adds no second cash leg. | I,E | REQ_F4115.12.1 | TODO |
| FI-CASH-003 | Normal | Other collection/payment post signed cash legs; AR/AP balances remain governed by their own sources. | I,E | REQ_F4115.12.1 | PARTIAL: 010a2o1 other payment real SQL; other collection awaits 007a4 |
| FI-CASH-004 | Normal | Opening plus period debits minus credits equals closing and last running balance, including a posted opening source. | U,I,E | REQ_F4115.12.2 | PARTIAL: offline decimal arithmetic 6/6 with verified-opening flag; actual posted opening source and SQL/E2E pending 010a3b |
| FI-CASH-005 | Boundary | Empty period has zero lines and opening equals closing; zero balance is explicit, not omitted. | U,I,E | REQ_F4115.12.2 | PARTIAL: offline explicit zero and empty period; SQL/E2E pending |
| FI-CASH-006 | Boundary | Inclusive same-day, month/year end and leap-day boundaries place lines in opening or period exactly once. | U,I | REQ_F4115.12.2 | PARTIAL: offline leap day, next-day exclusion and same-day tuple; SQL pending |
| FI-CASH-007 | Boundary | Missing account/dates, reversed or >366-day range, invalid ID, unsupported currency, capture expiry overflow and decimal overflow give named error, no guessed total. | U,I,E | REQ_F4115.12.1, REQ_F4115.12.2 | PARTIAL: offline invalid range, unknown opening, malformed leg, precision, capture expiry and arithmetic overflow; SQL/E2E pending |
| FI-CASH-008 | Duplicate/conflict | Identical source replay or soft-deleted Posted history yields one movement; changed fingerprint is 409. | I | REQ_F4115.12.1 | PARTIAL: receipt and other payment replay/conflict; purchase payment and other collection remain |
| FI-CASH-009 | Duplicate/conflict | Two SQL connections post during paging, including a backdated post; old pages/export remain identical, fresh cutoff includes it. | U,I,E | REQ_F4115.12.2 | PARTIAL: offline saved-set page recomputation and empty extreme page; real committed cutoff/two-connection SQL and export pending 010a3b |
| FI-CASH-010 | Duplicate/conflict | Tampered, filter-mismatched or expired page token fails; no mixed-cutoff fallback. | U,I,E | REQ_F4115.12.2 | PARTIAL: offline digest, filter, expiry and malformed page rejection; authenticated product token and SQL/E2E pending 010a3b |
| FI-CASH-011 | Partial result | A failed source transaction or one invalid cash leg rolls back journal, projection, workflow and audit together; failed read returns no partial balance. | I,E | REQ_F4115.12.1, REQ_F4115.12.2 | PARTIAL: receipt and other payment caller rollback/GL rejection leave no cash line; other sources/read remain |
| FI-CASH-012 | Partial result | Partial-success/all-skipped/all-failed/zero-row batch outcomes are inapplicable: this contract reads one account and has no batch write. | — | REQ_F4115.12.2 | N/A |
| FI-CASH-013 | Permission | Anonymous 401, absent `CM.CASH_BOOK.VIEW` 403; BI role alone cannot bypass FI authority. | I,E | REQ_F4115.12.1 | TODO |
| FI-CASH-014 | Permission | Foreign-company or SYS out-of-scope account/source is 404; cross-company token cannot reveal movements. | I,E | REQ_F4115.12.1, REQ_F4115.12.2 | PARTIAL: receipt and other payment foreign command 404 with no cash line; read remains |
| FI-CASH-015 | State | Draft/Pending/Rejected/deleted unposted/in-flight source is absent; committed Posted source appears once. | I | REQ_F4115.12.1 | TODO |
| FI-CASH-016 | Relation | MD account rename/deactivation cannot rewrite saved fund or GL mapping; missing/ambiguous mapping fails posting rather than entering an arbitrary book. | I | REQ_F4115.12.1 | PARTIAL: other payment saved fund and GL identity under mapping change; other sources remain |
| FI-CASH-017 | Relation | Two-leg fund transfer has opposite per-account changes and zero company net; no transfer is inferred from coincident references. | I | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.6 | DEFERRED: transfer source needs separate requirements; 010a must reject unsupported source |
| FI-CASH-018 | Reconciliation boundary | Unmatched bank row or balance difference leaves FI/GL unchanged; only later approved adjustment source can create a new movement. | I,E | REQ_F4115.12.6 | DEFERRED: external rows/adjustments belong to 011d; 010a has no write route |
| FI-CASH-019 | Error | 400/409/422/500 with traceId, timeout and network break show translated reason and no invented book/bank balance. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.6 | TODO |
| FI-CASH-020 | Read/UI | Deterministic running balance across pages; three languages, light/dark, empty/search-empty/denied and export match fresh FI data at one cutoff. | I,E | REQ_F4115.12.2, REQ_F4115.12.6 | TODO |
| FI-CASH-021 | Database/audit | Read/page/print/export make no FI/GL/workflow changes; indexed cash-line read and two-connection cutoff proof conserve totals. | I | REQ_F4115.12.1, REQ_F4115.12.2 | TODO |
| FI-CASH-022 | File | Import, empty/malformed/oversize/wrong-encoding upload is inapplicable to this read source; report export agrees on row order, totals and cutoff. | I,E | REQ_F4115.12.2, REQ_F4115.12.6 | TODO |
| FI-CASH-023 | Database | FI cash leg persists saved fund/source/journal/line identity, single debit or credit, composite source/line FKs and permanent line uniqueness; no mutable balance column.（追溯：REQ_DS43.149） | I | REQ_F4115.12.1, REQ_F4115.12.2 | PASS: 010a1 real SQL red then green 1/1; posting behavior remains 010a2 |
| FI-CASH-024 | Posting | Receipt posting saves its original debit cash leg and fund ID in the same caller transaction; rollback/fault leaves zero, identical replay leaves one, changed claim is 409, foreign company 404.（追溯：BR-FI-075–077） | I | REQ_F4115.12.1 | PASS: 010a2r real SQL red then green; targeted receipt posting, replay and foreign-company tests |
| FI-CASH-025 | Posting | Other payment saves its original GL credit line, fund ID and permanent source key in the caller transaction; rollback/rejection leaves zero, identical replay one, changed claim 409, foreign company 404. AP payable and allocation remain untouched.（追溯：BR-FI-075–077） | I | REQ_F4115.12.1 | PASS: 010a2o1 real SQL red then green; payment-related integration 77/77, AP zero-write and cash-line replay/rollback assertions |
| FI-CASH-026 | Posting | Purchase payment posting saves one cash-side credit with the document fund ID, original GL line 2, journal, permanent source key, business date, posted time and base currency in the caller transaction; caller rollback and every rejection (state, mismatch, foreign currency, foreign company, mapping, fund ledger, period) leave zero; identical replay and two-connection race leave one; write-off posting adds no cash leg.（追溯：BR-FI-075–077 / BR-FI-166） | I | REQ_F4115.12.1, REQ_F4115.3.4 | PASS: 010a2p real SQL red (FI-AP-PAY-POST-001/002 failed 2/29) then green; FinancePostingServiceTests 205/205 |

ADR-282 / WU-FI-010a3b0 scenario inventory for 010a3b1–b2 (design only; no new tests in first-phase sprint mode):

WU-FI-010a3b1a (2026-12-19T14:22:00+08:00): FI-CASH-027～034 remain TODO because this slice adds an empty schema only. The existing scenario inventory covers normal, boundary, duplicate/conflict, partial-result (single-account inapplicability), permission, state, relation, error and file (inapplicability). First-phase §14 suspends new tests; migration Up/Down/Up on development `myerp` and Debug build are the verification for this schema slice. b1b/b1c must turn the scenarios into executable tests after the sprint rule expires.

| Test Case ID | Category | Scenario / expected evidence | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-CASH-027 | Normal | Final SYS approval of a positive or negative base-currency opening creates exactly one balanced GL source and matching cash-side leg; read includes it once. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.4, REQ_F4115.12.5 | PARTIAL: one journal and one cash line for a positive (approved) and a negative (zero-step) opening PASS (CashOpeningHttpTests, 2026-12-30); the cash book read after it and E2E TODO |
| FI-CASH-028 | Boundary | Explicitly approved zero opening has certification but no zero-amount GL/cash leg; empty period returns numeric zero. | I,E | REQ_F4115.12.2, REQ_F4115.12.5 | PARTIAL: zero opening Posted without journal or cash line PASS (CashOpeningHttpTests, 2026-12-30); the empty-period read and E2E TODO |
| FI-CASH-029 | Boundary | Date before baseline, leap day, year boundary, maximum amount/precision and overflow cannot fabricate a complete balance; exact baseline date is inclusive. | U,I | REQ_F4115.12.2 | TODO: 010a3b1–b2 |
| FI-CASH-030 | Duplicate/conflict | Same approved source replay is one opening; changed fingerprint or a second active baseline returns 409. Soft-deleted or deactivated account does not free the permanent identity. Two clients approving simultaneously cannot double-post. | I | REQ_F4115.12.1, REQ_F4115.12.2 | TODO: 010a3b1 |
| FI-CASH-031 | Partial result | GL, SYS, audit or projection failure rolls back the entire final decision; zero committed source and no success response. No batch partial/all-skipped/all-failed result applies to this single-account command. | I,E | REQ_F4115.12.1 | TODO: 010a3b1 |
| FI-CASH-032 | Permission | Anonymous 401, missing FI authority 403, foreign-company or out-of-scope MD account 404; BI role alone cannot bypass FI read authority. | I,E | REQ_F4115.12.1, REQ_F4115.12.2 | TODO: 010a3b1–b2 |
| FI-CASH-033 | State | Draft/Pending/Rejected/withdrawn opening never certifies history; Posted source is immutable; a stale SYS approval round or version returns 409. | I,E | REQ_F4115.12.2 | TODO: 010a3b1–b2 |
| FI-CASH-034 | Relation | Missing/inactive MD account, changed ledger mapping, foreign currency, existing overlapping transactions or mismatched GL projection prevents new certification or read; no direct MD table access. | I | REQ_F4115.12.1, REQ_F4115.12.2 | TODO: 010a3b1–b2 |
| FI-CASH-035 | Error | Malformed body/date/token 400, duplicate/stale 409, incomplete or unsupported 422, unexpected 500 with traceId, timeout and network break all show translated reason and never a guessed balance. | I,E | REQ_F4115.12.2 | TODO: 010a3b1–b2 and 010b UI |
| FI-CASH-036 | File | No import or attachment belongs to this source: empty, malformed, oversized and wrong-encoding upload are inapplicable. CSV export belongs to BI-010b and must agree with saved FI pages. | I,E | REQ_F4115.12.2 | TODO: 010b |
| FI-CASH-037 | Committed cutoff | Two SQL connections cover identity reserved before commit, later/backdated commit, rollback and replay; saved old pages and export stay fixed while a fresh capture sees the new committed set. | I,E | REQ_F4115.12.2 | TODO: 010a3b2 and 010b export |

WU-FI-010a3b2a (2026-12-19T15:07:02+08:00, ADR-284): `FiCashBookSource` implements the read side of FI-CASH-028/029 (zero opening and baseline boundary), FI-CASH-032 (403 company scope, 404 via MD contract), FI-CASH-033/034 (non-Posted opening, mismatched GL/cash projection, foreign currency → named 422) and FI-CASH-035 (400/422 codes). They stay TODO: first-phase §14 suspends new tests, and FI-CASH-037 two-connection cutoff belongs to WU-FI-010a3b2b with the manifest. Verification this round: Debug build 0 warnings/errors; existing ArchitectureTests 2678/2678 (permission inventory now includes CM.CASH_BOOK.VIEW).

WU-FI-010a3b1b1 draft API scenario inventory (2026-12-19T14:31:26+08:00; first-phase §14 suspends new executable tests). The backend Debug build verifies compilation only; the following assertions remain TODO for second-phase SQL/HTTP and UI acceptance:

| Test Case ID | Category | Scenario / expected evidence | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-CASH-038 | Normal | Create a signed or explicit zero Draft and GET it by fund account; MD account labels, company base currency, version and no GL identity agree with saved row. Replace a matching-version Draft; Rejected edit returns to Draft and clears old approval identity. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.3 | PARTIAL: create, read, replace by version and Rejected edit back to Draft PASS (CashOpeningHttpTests, 2026-12-30); negative or zero Draft read and E2E TODO |
| FI-CASH-039 | Boundary | Reject zero/missing account ID, default/invalid date, fifth decimal and decimal(19,4) overflow with field-level 400; accept leap-day, year boundary, maximum signed amount and zero. No partial row is saved. | U,I,E | REQ_F4115.12.2, REQ_F4115.12.3 | PARTIAL: fifth decimal 400 and the 15-integer, 4-decimal maximum PASS (CashOpeningHttpTests, 2026-12-30); missing account, date cases and field names, and E2E TODO |
| FI-CASH-040 | Duplicate/conflict | Second claim for the same company/account returns named 409 even after rejection; two concurrent creates yield one row. Stale/zero version on PUT returns 409 without changing row. No soft-delete path frees the key. | I,E | REQ_F4115.12.2, REQ_F4115.12.3 | PARTIAL: second claim 409 and stale version 409 PASS (CashOpeningHttpTests, 2026-12-30); concurrent creates and the claim after rejection TODO |
| FI-CASH-041 | Partial result | Single-account create/update has no batch partial, all-skipped or all-failed outcome. SQL/audit failure rolls back the whole write; no success message appears and a fresh GET agrees with saved data. | I,E | REQ_F4115.12.2 | TODO: second phase |
| FI-CASH-042 | Permission | Anonymous 401; missing VIEW/CREATE/EDIT 403 per action; foreign-company or deleted MD account 404, including when an FI claim ID exists; scope cannot reveal another company. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.3 | PARTIAL: anonymous 401, CREATE/EDIT 403, another company 404 PASS (CashOpeningHttpTests, 2026-12-30); missing VIEW, deleted account and E2E TODO |
| FI-CASH-043 | State | Pending/Posted edit returns 422; Draft and Rejected are not certified balances. A submit/withdraw control must remain absent until final approval posting is atomic. | I,E | REQ_F4115.12.2 | TODO: second phase |
| FI-CASH-044 | Relation | Missing/inactive/unmapped account, non-base currency and missing company base currency return named 404/422; any existing Posted cash-book line rejects create/update with HISTORY_EXISTS, and FI never reads MD tables. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.3 | PARTIAL: a non-base-currency account 422 PASS (CashOpeningHttpTests, 2026-12-30); the other relation cases and HISTORY_EXISTS TODO |
| FI-CASH-045 | Error | 400/404/409/422/500 with traceId, timeout and network break have translated visible reasons; uncertain save prompts a fresh read, never a guessed success or balance. Screen message and persisted FI row must agree. | I,E | REQ_F4115.12.2 | TODO: UI continuation |
| FI-CASH-046 | File | No upload, attachment or CSV exists on this draft endpoint; empty, malformed, oversized and wrong-encoding file scenarios are inapplicable. Export belongs to BI-010b. | — | REQ_F4115.12.2 | N/A |

For E2E cases, assert both the visible message/count/balance and persisted FI/GL/SYS evidence or the absence of changes. This inventory does not change the existing FI-CASH-001–026 results.

WU-FI-010a3b1c submit/withdraw and atomic posting scenario inventory (2026-12-19T14:47:05+08:00, ADR-283; first-phase §14 suspends new executable tests). Verified this round: backend Debug build 0 warnings/errors, migration Up/Down/Up on `myerp`, existing ArchitectureTests 2678/2678 (registration inventories extended with the cash-opening permissions, DbModel and mapping source), frontend production build. The assertions below remain TODO:

| Test Case ID | Category | Scenario / expected evidence | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-CASH-047 | Normal | Positive opening with a multi-step workflow: submit → Pending (SYS instance/version saved); final approve → Posted, one GL journal Dr fund ledger / Cr equity offset, one `fi_cash_book_line` debit, opening holds the GL source/journal IDs. Negative opening posts the reverse and a cash credit. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.4, REQ_F4115.12.5 | PARTIAL: Pending, final approval, journal and cash line of a positive opening, one step PASS (CashOpeningHttpTests, 2026-12-30); several steps, negative opening through approval and E2E TODO |
| FI-CASH-048 | Normal | Zero-step workflow: submit answers Posted in one transaction for nonzero (GL + cash line) and zero (no GL/cash line, still Posted evidence). | I | REQ_F4115.12.2, REQ_F4115.12.5 | PARTIAL: zero-step posting of a nonzero and a zero opening PASS (CashOpeningHttpTests, 2026-12-30); same-transaction proof TODO |
| FI-CASH-049 | Boundary | Nonzero without offset 400; offset non-Equity, inactive, parent (not postable), other company or equal to the fund ledger 422 OFFSET_ACCOUNT_INVALID; zero ignores/clears the offset. Maximum signed amount posts exactly. | U,I | REQ_F4115.12.2, REQ_F4115.12.3 | PARTIAL: nonzero without offset 400 and a non-Equity offset 422 PASS (CashOpeningHttpTests, 2026-12-30); inactive, parent and other-company offset, and posting the maximum amount TODO |
| FI-CASH-050 | Duplicate/conflict | Stale version 409 on submit/withdraw; second submit while Pending 422; replayed or concurrent approval of the same opening cannot create a second GL source or cash line; an old SYS round (instance ≠ saved) is 409 and changes nothing. | I | REQ_F4115.12.2, REQ_F4115.12.4 | PARTIAL: stale withdraw version 409 and submit after posting 422 PASS (CashOpeningHttpTests, 2026-12-30); submit while Pending, replayed or concurrent approval and an old approval round TODO |
| FI-CASH-051 | Partial result | GL rejection (closed/missing period, inactive account) or cash-line write failure rolls back the SYS decision, the opening status and all GL rows; a fresh read shows Pending (or Draft for submit) unchanged. | I | REQ_F4115.12.2, REQ_F4115.12.5 | PARTIAL: a period that is not open refuses a zero-step submit and leaves Draft without journal, cash line or approval round PASS (CashOpeningHttpTests, 2026-12-30); rollback of an approval decision and cash-line write failure TODO |
| FI-CASH-052 | Permission | Missing CM.CASH_OPENING.SUBMIT 403 for submit/withdraw; foreign-company account 404; FINANCE has SUBMIT, MANAGER/VIEWER only VIEW; approvers act through SYS.APPROVAL.PROCESS. | I,E | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.4 | PARTIAL: SUBMIT missing 403 for submit and withdraw, another company 404 PASS (CashOpeningHttpTests, 2026-12-30); role seeds and E2E TODO |
| FI-CASH-053 | State | Withdraw returns Pending → Draft and clears approval identity; reject → Rejected (editable, resubmittable with a new round); Posted cannot be edited, submitted or withdrawn (422). | I,E | REQ_F4115.12.2, REQ_F4115.12.4 | PARTIAL: withdraw, reject, edit, resubmit, and a Posted opening refusing edit, submit and withdraw PASS (CashOpeningHttpTests, 2026-12-30); E2E TODO |
| FI-CASH-054 | Relation | A cash posting committed between draft and approval makes submit/approval fail with HISTORY_EXISTS; while the opening holds its key-range lock a concurrent cash posting on the same account waits; base-currency change after save gives BASE_CURRENCY_CHANGED. | I | REQ_F4115.12.2 | TODO: second phase (two SQL connections) |
| FI-CASH-055 | Error | GL Unchanged without FI Posted evidence and journal/cash-leg mismatch return 500 with full rollback; lock timeout 409 retryable; UI shows translated reasons and never claims Posted without a fresh read. | I,E | REQ_F4115.12.2 | TODO: second phase / UI continuation |

Traceability: REQ_F4115.12.1–3 → BR-FI-075–082 → FI-CASH-001–026. BI REQ_F4116.4.1/interface 6.12 consume this FI contract. WU-FI-011d must design and test external statement import separately. Receipt, other payment and purchase payment posting persistence are delivered (010a2r, 010a2o1, 010a2p); other collection (010a2o2) and read/UI cases are outstanding.

## WU-FI-011d external bank reconciliation scenarios (design; product tests TODO)

The `myerp-test-scenarios` normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file categories all apply. U=unit, I=real SQL/authorized HTTP, E=Playwright. Each E case compares translated text/style/counts and bank/book totals with fresh saved rows and FI cash-book data at the same cutoff. WU-FI-011a/b/c first write failing product tests. This design unit has no executable financial product test.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-RECON-001 | Normal | Import valid base-currency statement: all rows/evidence/digest saved, bank arithmetic valid, GL/book unchanged. | I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-002 | Normal | Unique same-sign/amount/date candidate auto-matches one bank row to one Posted FI cash leg. | I,E | REQ_F4115.14.3 | TODO |
| FI-RECON-003 | Normal | Separate reviewer approves fully disposed, arithmetically valid frozen revision; GL stays unchanged. | I,E | REQ_F4115.14.4 | TODO |
| FI-RECON-004 | Normal | Approved export/page shows bank/book opening, closing, difference, source links, digest and identical cutoff. | I,E | REQ_F4115.14.2,14.6 | TODO |
| FI-RECON-005 | Boundary | Empty file/header only fails; zero rows cannot masquerade as a successful import. | U,I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-006 | Boundary | 10 MiB/10,000-row limits, exact maximum description/ID lengths, 366-day span, leap/month/year edge, fifth decimal and decimal overflow have field/row reasons. | U,I | REQ_F4115.14.1 | TODO |
| FI-RECON-007 | Boundary | Bank opening and every running balance reconcile to signed movements; zero and negative balances are valid, missing opening is incomplete. | U,I,E | REQ_F4115.14.1,14.2 | TODO |
| FI-RECON-008 | Boundary | Date tolerance is inclusive at 3 days; manual exception at 30 days needs reason/reviewer; day 31 fails. | U,I | REQ_F4115.14.3 | TODO |
| FI-RECON-009 | Duplicate/conflict | Exact file/row replay returns imported 0, skipped N, changed=false and warning; GL/audit unchanged. | I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-010 | Duplicate/conflict | Same bank transaction ID with changed payload, including old/superseded history, is rejected with row reason and no duplicate. | I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-011 | Duplicate/conflict | Two SQL connections import same ID or match same bank row/cash leg: one wins, other reports 409; no double match. | I | REQ_F4115.14.1,14.3 | TODO |
| FI-RECON-012 | Duplicate/conflict | Stale revision, tampered idempotency token or later/backdated FI post cannot silently change frozen cutoff. | U,I,E | REQ_F4115.14.3,14.4 | TODO |
| FI-RECON-013 | Partial result | Mixed valid, exact duplicate and conflicting rows report imported/skipped/rejected counts and per-row reasons; saved count equals response. | I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-014 | Partial result | All skipped and all rejected use warning with reasons; injected storage/audit failure rolls back all newly imported rows. | I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-015 | Partial result | Auto-match one unique, one ambiguous, one absent candidate reports matched/skipped/ambiguous and saves only unique match. | I,E | REQ_F4115.14.3 | TODO |
| FI-RECON-016 | Permission | Anonymous 401 and each missing VIEW/IMPORT/MATCH/SUBMIT/APPROVE/EXPORT permission 403; VIEW cannot match or approve. | I,E | REQ_F4115.14.1–6 | TODO |
| FI-RECON-017 | Permission | Foreign-company/out-of-scope statement or MD bank account is hidden as 404; forged actor/company/book leg cannot cross scope. | I,E | REQ_F4115.14.1–6 | TODO |
| FI-RECON-018 | State | Draft can match/unmatch; Pending/Approved cannot edit evidence or decisions; Rejected creates versioned draft, preserving history. | I,E | REQ_F4115.14.3,14.4 | TODO |
| FI-RECON-019 | State | Importer/matcher cannot approve own revision, including zero-step SYS workflow; rejection records reason and leaves GL untouched. | I,E | REQ_F4115.14.4 | TODO |
| FI-RECON-020 | Relation | Deleted/inactive/wrong-company/cash-till/foreign-currency MD fund account is rejected; earlier approved evidence remains reproducible. | I | REQ_F4115.14.1,14.2 | TODO |
| FI-RECON-021 | Relation | Draft/Pending/rolled-back FI leg is ineligible; Posted saved identity/sign/amount wins over current MD mapping. | I | REQ_F4115.14.2,14.3 | TODO |
| FI-RECON-022 | Relation | Bank-only fee/interest or book-only item has explicit disposition/reason; no automatic GL posting or Posted mutation. | I,E | REQ_F4115.14.4,14.5 | TODO |
| FI-RECON-023 | Relation | Later separately approved adjustment creates new FI source/book cutoff; old approved revision remains unchanged. | I,E | REQ_F4115.14.5 | DEFERRED: adjustment source needs separate requirement |
| FI-RECON-024 | Error | 400/409/422/500 with traceId, timeout and network break display translated cause; unknown commit triggers fresh manifest lookup, no false success. | I,E | REQ_F4115.14.1–6 | TODO |
| FI-RECON-025 | Error | Incomplete FI opening/cutoff expiry or bank arithmetic mismatch blocks approval with named reason, no guessed difference. | I,E | REQ_F4115.14.2,14.4 | TODO |
| FI-RECON-026 | File | Missing/extra/duplicate/reordered header, malformed quote, invalid UTF-8/replacement character, binary/empty file reject before storage. | U,I,E | REQ_F4115.14.1 | TODO |
| FI-RECON-027 | File | UTF-8 BOM optional, quoted comma/newline and CRLF/LF parse consistently; formula-leading text is rejected, not executed or exported unsafely. | U,I,E | REQ_F4115.14.1,14.6 | TODO |
| FI-RECON-028 | Read/UI | Normal, empty/search-empty/denied, partial/all-skipped/all-rejected and error screens in three languages/light/dark show exact saved data and disabled reasons. | I,E | REQ_F4115.14.1–6 | TODO |
| FI-RECON-029 | Database/audit | Unique row/match keys, indexed FKs, immutable evidence, reviewer audit and reversible migration; read/export changes no FI/GL/workflow rows. | I | REQ_F4115.14.1–6 | TODO |
| FI-RECON-030 | Boundary | Split/combined deposits, netted fees and FX matching are rejected with an unsupported-policy reason; no approximate auto-match. | U,I,E | REQ_F4115.14.3,14.5 | TODO |

Traceability: REQ_F4115.14.1–6 → BR-FI-083–092 → FI-RECON-001–030. Real SQL, HTTP and UI acceptance remains TODO pending WU-FI-011a/b/c; this design does not satisfy the product Definition of Done.
## WU-FI-012d fixed asset scenarios (design; product tests TODO)

`myerp-test-scenarios` normal, boundary, duplicate/conflict, partial result, permission, state, relation, error and file categories were reviewed. U=unit, I=real SQL/authorized HTTP, E=Playwright. Every E case must compare translated screen text, severity, amounts and counts with fresh saved FI source/journal data. WU-FI-012a/b/c/e write failing product tests first. This design unit has no executable financial product test.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-FA-001 | Normal | Draft acquisition saves valid card with no GL change; approval creates one balanced asset/clearing journal and Posted card. | I,E | REQ_F4115.15.1–2 | TODO |
| FI-FA-002 | Normal | Authorized card read shows committed depreciation, calculated book value and exact journal links. | I,E | REQ_F4115.15.3 | TODO |
| FI-FA-003 | Normal | Preview then post first/middle/last depreciation month; cumulative amount equals cost less residual exactly. | U,I,E | REQ_F4115.16.1–3 | TODO |
| FI-FA-004 | Normal | Approved disposal removes cost/accumulated depreciation and posts exact proceeds/gain or loss; no later depreciation. | I,E | REQ_F4115.17.1–3 | TODO |
| FI-FA-005 | Boundary | Missing fields, maximal lengths, cost zero, residual equal/above cost, life 0/601 and five-decimal/overflow amounts fail by field. | U,I,E | REQ_F4115.15.1 | TODO |
| FI-FA-006 | Boundary | Acquisition/in-service on month end, year end and leap day follows full-month policy without a phantom month. | U,I | REQ_F4115.15.1,16.1 | TODO |
| FI-FA-007 | Boundary | Last depreciation absorbs rounding remainder; zero-residual and nonzero-residual cards never depreciate below residual. | U,I | REQ_F4115.16.1–2 | TODO |
| FI-FA-008 | Boundary | Disposal before service date, after prior disposal, or with negative/overflow proceeds fails without posting. | U,I | REQ_F4115.17.1–2 | TODO |
| FI-FA-009 | Duplicate/conflict | Active or soft-deleted asset code reuse is rejected; soft deletion never frees the acquisition source. | I,E | REQ_F4115.15.1–2 | TODO |
| FI-FA-010 | Duplicate/conflict | Two SQL connections capitalize same card: one wins; stale version and changed fingerprint return 409. | I | REQ_F4115.15.2 | TODO |
| FI-FA-011 | Duplicate/conflict | Two workers post same asset/period: one Posted entry/journal; replay changed=false and no duplicate audit. | I | REQ_F4115.16.2–3 | TODO |
| FI-FA-012 | Duplicate/conflict | Two disposals or disposal racing depreciation obey asset lock; only one valid committed outcome. | I | REQ_F4115.16.2,17.2 | TODO |
| FI-FA-013 | Partial result | Mixed eligible, already-posted, closed-period and invalid cards return exact posted/skipped/failed counts and per-asset causes; saved entries match. | I,E | REQ_F4115.16.2–3 | TODO |
| FI-FA-014 | Partial result | All skipped, all failed and zero eligible cards produce warning, no success claim, no GL change; retry is idempotent. | I,E | REQ_F4115.16.2–3 | TODO |
| FI-FA-015 | Partial result | Injected GL/audit failure rolls back one asset's entry, journal, state and audit; other committed assets are counted correctly. | I,E | REQ_F4115.16.2 | TODO |
| FI-FA-016 | Permission | Anonymous 401; missing each distinct asset/depreciation/disposal authority 403, including preview versus post. | I,E | REQ_F4115.15.1–3,16.1–3,17.1–3 | TODO |
| FI-FA-017 | Permission | Foreign company, forged company header or SYS out-of-scope asset/source gives 404 and leaks no values. | I,E | REQ_F4115.15.3,17.3 | TODO |
| FI-FA-018 | State | Draft/Pending/Rejected acquisition or disposal posts no GL; only approved final callback changes state. | I,E | REQ_F4115.15.2,17.2 | TODO |
| FI-FA-019 | State | Posted/Disposed card cannot edit cost/life, delete history, reopen or post further depreciation. | I,E | REQ_F4115.15.3,16.2,17.3 | TODO |
| FI-FA-020 | Relation | Inactive/deleted/wrong-company MD class or non-postable mapped account blocks new posting; historic snapshot remains readable. | I | REQ_F4115.15.2,16.2 | TODO |
| FI-FA-021 | Relation | AP-linked acquisition uses public FI/AP source once; no duplicate payable or cross-module table access. | I | REQ_F4115.15.2 | DEFERRED: linked source requires 012a and FI-003a |
| FI-FA-022 | Relation | Missing/closed earlier depreciation period blocks disposal rather than understating book value; proceeds source cannot double-post. | I | REQ_F4115.17.2 | TODO |
| FI-FA-023 | Error | 400/409/422/500 with traceId, timeout and network loss show translated specific cause and no invented Posted success. | I,E | REQ_F4115.15.1–3,16.1–3,17.1–3 | TODO |
| FI-FA-024 | Error | Unknown timeout resolves committed acquisition/depreciation/disposal by permanent source key before retry. | I,E | REQ_F4115.15.2,16.2,17.2 | TODO |
| FI-FA-025 | Database/audit | Source and FK indexes, unique constraints, reversible migrations, UTC+8 audit and GL/subledger totals verified with real SQL. | I | REQ_F4115.15.2,16.2,17.2 | TODO |
| FI-FA-026 | Read/UI | Three languages, light/dark, normal/empty/search-empty/denied/disabled states and journal totals match saved data. | I,E | REQ_F4115.15.3,16.3,17.3 | TODO |
| FI-FA-027 | File | Empty, malformed, oversize and wrong-encoding import are inapplicable: this slice has no file upload; export must reproduce saved source totals. | I,E | REQ_F4115.15.3,16.3,17.3 | N/A import; export TODO |
| FI-FA-028 | Boundary | Period closing or backdated posting cannot silently change an already Posted asset period; reconciliation names any difference. | I | REQ_F4115.16.2–3 | TODO |
| FI-FA-029 | State | Preview, read, page, print and export do not mutate card, source, GL, workflow or audit. | I,E | REQ_F4115.15.3,16.1,16.3,17.3 | TODO |

Traceability: REQ_F4115.15.1–3 → BR-FI-093–095,097–098,101–102 → FI-FA-001–2,005–6,009–10,016–21,023–27,029; REQ_F4115.16.1–3 → BR-FI-095–098,101–102 → FI-FA-003,006–7,011–15,016–20,023–29; REQ_F4115.17.1–3 → BR-FI-099–102 → FI-FA-004,008,012,016–19,022–27,029. All product tests remain TODO.

### WU-FI-012a1 Draft storage verification

| Test Case ID | Class | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-SCHEMA-001 | Normal | Save a company Draft; no net book value column or GL source is created. | I | REQ_F4115.15.1 | PASS (schema / row); GL source remains 012a2 |
| FI-FA-SCHEMA-002 | Boundary | Zero cost, residual equal to cost and life 0/601 are rejected by SQL. | I | REQ_F4115.15.1 | PASS |
| FI-FA-SCHEMA-003 | Duplicate/conflict | Code remains reserved after Draft soft deletion; a different company may use it. Concurrent insertion is covered by the unfiltered unique index; two-connection proof remains 012a2. | I | REQ_F4115.15.1 | PASS (sequential); two-connection TODO |
| FI-FA-SCHEMA-004 | Permission | SQL schema has company ID and later EF company filter; actor permissions and scope are 012a2/e. | I,E | REQ_F4115.15.1 | Schema PASS; API TODO |
| FI-FA-SCHEMA-005 | State | Soft-deleted Posted card is rejected. Pending/Approved/Posted transition and source consistency require 012a2. | I | REQ_F4115.15.1, REQ_F4115.15.2 | PASS (delete check); transitions TODO |
| FI-FA-SCHEMA-006 | Relation | MD class stays a positive scalar with no cross-module FK; active/scope lookup is 012a2. | I | REQ_F4115.15.1 | PASS (schema); lookup TODO |
| FI-FA-SCHEMA-007 | Partial result | Not applicable to one Draft row; batch depreciation result is FI-FA-013–015. | — | REQ_F4115.15.1 | N/A |
| FI-FA-SCHEMA-008 | Error | SQL constraint failures reject bad Draft rows; HTTP 400/409/422/500 and timeout mapping are 012a2/e. | I,E | REQ_F4115.15.1 | SQL PASS; HTTP TODO |
| FI-FA-SCHEMA-009 | File | No file input exists for an acquisition Draft. | — | REQ_F4115.15.1 | N/A |

Traceability: REQ_F4115.15.1–3 → BR-FI-093–095 → REQ_DS43.159 → FI-FA-SCHEMA-001–009 → `FinanceFixedAssetDraftFoundationTests`. This storage slice has no authorized product entry point or accounting effect.

### WU-FI-012a2 acquisition source storage checkpoint

#### FI asset-class account mapping checkpoint (2026-12-08)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-MAP-001 | Normal | A same-company active asset account and acquisition clearing liability account are postable. | U,I | REQ_F4115.15.2 | Pure rule and MD contract resolver U PASS; FI mapping storage schema and authorized GET/PUT HTTP 1/1 PASS; posting pending |
| FI-FA-MAP-002 | Boundary | Missing class mapping or either missing account blocks capitalization before any GL write. | U,I | REQ_F4115.15.2 | Missing-account resolver U PASS; mapping absence SQL pending |
| FI-FA-MAP-003 | Conflict | Stale mapping version and concurrent edit return 409; the saved source retains its original mapping version. | I | REQ_F4115.15.2 | SQL unique company/class and increasing-version guard PASS; stale and two-client HTTP 409 with traceId, winner-only version/audit change and GL unchanged PASS; source snapshot TODO |
| FI-FA-MAP-004 | Permission | Missing grant returns 403; foreign class/account is hidden or rejected and never written to FI/GL. | U,I | REQ_F4115.15.2 | Foreign-account resolver U PASS; authenticated HTTP/real SQL 1/1 PASS for anonymous 401, split VIEW/EDIT 403, unauthorized company 403, foreign class 404, foreign or missing account 422, and unchanged FI map/GL; further posting boundary pending |
| FI-FA-MAP-005 | State/relation | Inactive, non-postable or wrong-type accounts reject approval; a Posted source never re-reads a changed mapping. | U,I | REQ_F4115.15.2 | MD contract resolver U and mapping HTTP/SQL three named 422 reasons PASS; final approval and Posted source SQL pending |
| FI-FA-MAP-006 | Error | Malformed version/account IDs are 400; inactive class or unusable account is 422; unexpected failure is 500 with traceId, timeout remains unknown until source lookup. | U,I,E | REQ_F4115.15.2 | Input U 5/5 PASS; HTTP 400 field errors, 422 class/account reasons and injected map-read 500 with traceId/no internal text/no writes PASS; timeout E2E pending |
| FI-FA-MAP-007 | Partial result | Not applicable: one asset and one mapping are approved atomically; depreciation batch has its own cases. | — | REQ_F4115.15.2 | N/A |
| FI-FA-MAP-008 | File | Not applicable: mapping and approval have no file input. | — | REQ_F4115.15.2 | N/A |

Traceability: REQ_F4115.15.2 → BR-FI-094/094a → FI-FA-MAP-001–008 → `FixedAssetAccountMappingRulesTests` (pure boundary), `FixedAssetAccountResolverTests` (MD contract reads and rejection), `FixedAssetAccountMapInputTests` (request boundary); SQL/HTTP posting cases remain open.

2026-12-09T02:24:42+08:00 checkpoint: `FixedAssetDraftApiTests` added three real SQL/authorized HTTP cases for inactive, non-postable and wrong-type MD accounts (named 422); two-client same-version edit (one 200, one 409 with traceId, one audit increment); and injected map-read failure (500 with traceId, no exception text). Each targeted case passed 1/1; company asset, GL and audit counts stayed unchanged on rejection. Final approval, source snapshot and timeout UI remain open.

2026-12-09T02:04:37+08:00 checkpoint: `FixedAssetDraftApiTests.FI_FA_MAP_HTTP_CreateNoopAndStaleVersionKeepGlUnchanged` uses authorized real HTTP and SQL to verify unconfigured GET, version-zero creation, same-value no-op, stale-version 409 with traceId, reread, and GL count unchanged. Targeted test 1/1 PASS. The remaining FI-FA-MAP permission, inactive/foreign account, simultaneous edit, malformed input, and injected 500 cases remain open.

`FixedAssetAccountMapSchemaTests` covers the SQL storage checkpoint: one permanent company/class mapping, same class in another company, duplicate rejection, version rollback rejection, legal version increment and delete rejection. MD eligibility and approval transaction tests remain open.

2026-12-09 mapping input checkpoint: `FixedAssetDraftApiTests.FI_FA_MAP_HTTP_InvalidFieldsReturn400WithoutWritingMapGlOrAudit` uses authenticated real HTTP and SQL to verify zero class ID, negative version, zero asset/clearing account and identical account IDs. Each rejected PUT identifies its field and leaves asset, GL and audit counts unchanged; the mapping remains unconfigured. Targeted 1/1 PASS. This is a single-record API: batch partial success and file scenarios are inapplicable. Simultaneous edits, account states, injected 500, and posting remain open.

#### MD asset class read boundary

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-CLASS-001 | Normal | MD returns a live same-company class snapshot and preserves the inactive flag for a specific FI validation error. | I | REQ_F4115.15.1 | PASS 2/2 class lookup tests; FI Draft use TODO |
| FI-FA-CLASS-002 | Boundary/conflict | Zero ID returns null; deleted class is hidden but its code remains reserved by an unfiltered unique index. | I | REQ_F4115.15.1 | PASS |
| FI-FA-CLASS-003 | Permission/relation | Foreign-company class returns null; missing company context fails closed. | I | REQ_F4115.15.1 | PASS |
| FI-FA-CLASS-004 | State/error | FI must reject inactive/deleted class before Draft save and recheck on approval; 400/409/422/500, unknown timeout and audit belong to authorized API/posting. | I,E | REQ_F4115.15.1, REQ_F4115.15.2 | TODO |
| FI-FA-CLASS-005 | Partial result/file | Read-only single-class lookup has no batch or upload; zero result is null, never a success claim. | — | REQ_F4115.15.1 | N/A |
| FI-FA-CLASS-006 | Normal/boundary | Authorized MD API can list, create and edit a same-company class; code is normalized, immutable and searchable, and inactive classes remain listed. Blank/invalid code or name and invalid paging/sort are field errors. | I,E | REQ_F4115.15.1, REQ_F4117.43.1, REQ_F4117.43.2, REQ_F4117.43.3 | Real HTTP/SQL normal, search, inactive list and code/name/page/pageSize/sort field errors PASS 2/2; UI TODO |
| FI-FA-CLASS-007 | Duplicate/conflict | A same-company existing or deleted code cannot be reused; a stale update version is 409. Concurrent creation must leave one class. | I | REQ_F4115.15.1, REQ_F4117.43.2, REQ_F4117.43.3 | Real HTTP duplicate, stale-version and concurrent creation PASS 2/2; deleted-code index PASS |
| FI-FA-CLASS-008 | Permission/relation | Missing company or class authority is 403; foreign-company class is hidden. Delete remains unavailable until FI card usage and concurrent reference protection are implemented. | I,E | REQ_F4115.15.1, REQ_F4117.43.1, REQ_F4117.43.2, REQ_F4117.43.3 | Real HTTP anonymous 401, distinct VIEW/CREATE/EDIT 403, cross-company 403 and DELETE 405 PASS 1/1; UI TODO |
| FI-FA-CLASS-009 | State/error | API 400/409/500/timeout gives a named outcome with traceId for 500; update affects no FI Draft/Posted card or GL. | I,E | REQ_F4115.15.1, REQ_F4115.15.2, REQ_F4117.43.2, REQ_F4117.43.3 | MD 400 field errors, 409 duplicate/version and forced class SQL read 500 with traceId PASS; the 500 response hides the internal exception and saved class remains unchanged. Timeout, UI and FI Draft/GL invariant TODO |
| FI-FA-CLASS-010 | Partial result/file | Class maintenance is single-row; batch partial/skip and upload cases do not apply. | — | REQ_F4115.15.1 | N/A |

Traceability: REQ_F4115.15.1–2 → BR-FI-093–095 → REQ_DS43.150 → FI-FA-CLASS-001–010. An authorized maintenance API exists; the three-language page and FI Draft/posting are not yet delivered.

### WU-FI-012a2 Draft create/edit checkpoint (2026-12-08T04:55:05+08:00)

`myerp-test-scenarios` categories: FI-FA-DRAFT-001 normal create/edit, no GL source; 002 boundary missing/default date, amount precision and all field errors; 003 duplicate live/deleted code and stale version; 004 anonymous/missing grant/other company; 005 Draft/Rejected editable, Pending/Posted not; 006 inactive/deleted/foreign MD class and missing base currency; 007 400/409/422/500/timeout with traceId; 008 batch partial/skip N/A because this route writes one card; 009 file N/A because there is no upload. Levels: U for pure field rules, I for real SQL and authenticated HTTP, E for future card UI. Current integration service tests cover 001, inactive class from 006, duplicate/stale from 003 and GL invariant; default date U is red-then-green. Remaining HTTP/role/state/errors and E2E are TODO. REQ_F4115.15.1 → BR-FI-093–095/101 → REQ_DS43.159 → FI-FA-DRAFT-001–009.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-SOURCE-001 | Normal | A committed acquisition source links one company asset and one same-company GL journal, with a permanent source identity and fingerprint. | I | REQ_F4115.15.2 | PASS (storage only) |
| FI-FA-SOURCE-002 | Boundary | Empty, malformed and lowercase fingerprint, zero IDs, and wrong source type are rejected. | I | REQ_F4115.15.2 | PASS: four fingerprint/type and six zero-ID/version SQL rejections |
| FI-FA-SOURCE-003 | Duplicate/conflict | Reusing the asset or journal, including after a card is soft deleted, is rejected; concurrent insert is covered by unfiltered unique keys. | I | REQ_F4115.15.2 | PASS: same asset after soft deletion, distinct asset/same journal, and two committed-session contenders for one source key (one waits, one commits, loser gets SQL 2601/2627, final count one); product replay/409 TODO |
| FI-FA-SOURCE-004 | Permission/relation | Cross-company asset or GL journal reference is rejected by composite foreign keys; actor permission and MD class checks belong to the service/API slice. | I | REQ_F4115.15.2 | PASS: composite FK schema and foreign-company insert rejection; actor and MD checks TODO |
| FI-FA-SOURCE-005 | State/error | Committed source UPDATE/DELETE is rejected, while a failed transaction leaves no source; final SYS approval and GL rollback need the posting service slice. | I | REQ_F4115.15.2 | UPDATE/DELETE PASS; GL rollback and approval TODO |
| FI-FA-SOURCE-006 | Partial result/file | No batch or file input exists in this single-source storage slice; batch depreciation and HTTP error handling are FI-FA-013–015/023. | — | REQ_F4115.15.2 | N/A |

Traceability: REQ_F4115.15.2 → BR-FI-093–094/098 → REQ_DS43.160 → FI-FA-SOURCE-001–006. This checkpoint does not expose a posting entry point or claim capitalization is complete.

### WU-FI-012f straight-line monthly depreciation schedule (offline)

Pure `FixedAssetDepreciationRules.CalculateMonth` from saved cost, residual, life, in-service date and base-currency decimals (ADR-078). U=unit only; the unit-level parts of FI-FA-003/005/006/007 pass here, while card persistence, period state, source keys, GL posting and HTTP/UI remain 012a/b/e.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-DEPR-001 | Normal | Even 1,200/12 card yields 100 per month, period numbers 1–12, accumulated and remaining after each month. | U | REQ_F4115.16.1 | PASS |
| FI-FA-DEPR-002 | Boundary | Non-even base rounds away from zero to currency decimals; last month absorbs the remainder; sum equals cost less residual exactly; nonzero residual is never crossed. | U | REQ_F4115.16.1, REQ_F4115.16.2 | PASS |
| FI-FA-DEPR-003 | Boundary | Rounded-up base is capped: later months become `FullyDepreciated` with 0; base below one currency unit gives `ZeroAmount` months and the last month catches up. | U | REQ_F4115.16.1, REQ_F4115.16.2 | PASS |
| FI-FA-DEPR-004 | Boundary | In-service on leap day, month end, year end or first day starts in that calendar month; next calendar month is period 2 without a phantom month. | U | REQ_F4115.15.1, REQ_F4115.16.1 | PASS |
| FI-FA-DEPR-005 | Boundary | Life 1 and 600, SQL maximum cost at 4 decimals compute exactly without overflow; month before service and after life give `BeforeInService`/`LifeExhausted`. | U | REQ_F4115.16.1 | PASS |
| FI-FA-DEPR-006 | Error | Null card, decimals outside 0–4, cost ≤0/over SQL maximum/excess scale, residual negative/≥cost/excess scale, life 0/601 and invalid year/month return a named status with no amount. | U | REQ_F4115.15.1, REQ_F4115.16.1 | PASS |
| FI-FA-DEPR-007 | Duplicate/conflict | Not applicable to a pure calculation; one Posted source per asset/period is FI-FA-011 (SQL). | — | REQ_F4115.16.2 | N/A |
| FI-FA-DEPR-008 | Partial result | Not applicable to a single month; batch posted/skipped/failed counts are FI-FA-013/014. Skip reasons (`BeforeInService`, `LifeExhausted`, `FullyDepreciated`, `ZeroAmount`) are supplied for that batch. | U | REQ_F4115.16.2, REQ_F4115.16.3 | U PASS; batch rule U PASS (FI-FA-BATCH, 012g); SQL TODO |
| FI-FA-DEPR-009 | Permission | Not applicable: no actor or company input; authority is FI-FA-016/017. | — | REQ_F4115.16.1, REQ_F4115.16.2 | N/A |
| FI-FA-DEPR-010 | State | Draft/Disposed card and closed periods are not inputs; preview and post must check them (FI-FA-018/019). Rule is side-effect free (FI-FA-029 unit part). | U,I | REQ_F4115.16.1 | U PASS; I TODO |
| FI-FA-DEPR-011 | Relation | Currency decimals come from MD public currency contract; the rule never reads MD tables. | I | REQ_F4115.16.1 | TODO |
| FI-FA-DEPR-012 | File | No file input exists. | — | REQ_F4115.16.1 | N/A |

Traceability: REQ_F4115.16.1–2 → BR-FI-095/096, ADR-078 → FI-FA-DEPR-001–012 → `FixedAssetDepreciationRulesTests`.

### WU-FI-012g depreciation batch per-asset outcome rule (offline)

Pure `FixedAssetDepreciationBatchRules.Plan` (post/skip/fail per asset, asset ID ascending) and `Summarize` (combine per-asset transaction attempts into requested/posted/skipped/failed counts and an outcome). U=unit only; the unit-level parts of FI-FA-013/014 pass here. Committed-source lookup, period state, per-asset SQL transactions, GL posting and HTTP/UI remain 012b/e. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-BATCH-001 | Normal | All eligible assets committed → `Success`, changed=true, posted total equals the sum of planned amounts. | U | REQ_F4115.16.2 | PASS |
| FI-FA-BATCH-002 | Partial result | Mixed Draft, Disposed, already-Posted, before-service, life-exhausted, invalid-residual and eligible assets give one specific reason each, ordered by asset ID; committed plus rolled-back attempts give `Partial` with exact 4/1/1/2 counts and the rolled-back errorCode. | U | REQ_F4115.16.2, REQ_F4115.16.3 | PASS |
| FI-FA-BATCH-003 | Partial result | Empty request `NoEligibleAssets`; all skipped or skipped+failed `NoChange`; all failed `AllFailed`; none is success and changed=false. | U | REQ_F4115.16.2, REQ_F4115.16.3 | PASS |
| FI-FA-BATCH-004 | Boundary | Closed period skips every asset with `PeriodNotOpen` without calculating (even an invalid card) and accepts no posting attempt. | U | REQ_F4115.16.1, REQ_F4115.16.2 | PASS |
| FI-FA-BATCH-005 | Boundary | Schedule `ZeroAmount`/`FullyDepreciated` become skips; invalid decimals/cost/useful life become failures with the same-named reason. | U | REQ_F4115.16.2 | PASS |
| FI-FA-BATCH-006 | Duplicate/conflict | Duplicate asset in a request rejects the whole plan with the second index; duplicate, unexpected (skip/unknown asset) or missing attempt rejects the summary with the asset ID and no counts. Real double-worker posting stays FI-FA-011. | U | REQ_F4115.16.2, REQ_F4115.16.3 | PASS |
| FI-FA-BATCH-007 | Error | Null list/item, undefined card state, asset ID ≤0, invalid year/month, null card on an Active asset (item fail only), committed attempt with errorCode, rolled-back attempt without errorCode. | U | REQ_F4115.16.2 | PASS |
| FI-FA-BATCH-008 | Permission | Not applicable: no actor input; FI-FA-016/017. | — | REQ_F4115.16.2 | N/A |
| FI-FA-BATCH-009 | State/Relation | Saved card state and committed-source flag are caller inputs; real reads, locks and rollback are FI-FA-011/013/015 (SQL). | I | REQ_F4115.16.2, REQ_F4115.16.3 | TODO |
| FI-FA-BATCH-010 | File | No file input exists. | — | REQ_F4115.16.2 | N/A |

Traceability: REQ_F4115.16.2–3 → BR-FI-096/098/102 → FI-FA-BATCH-001–010 → `FixedAssetDepreciationBatchRulesTests`.

### WU-FI-012h disposal cutoff and gain/loss rule (offline)

Pure `FixedAssetDisposalRules.Evaluate` from saved card state/values, disposal date, proceeds, the disposal-period Open flag and the asset's committed depreciation sources (ADR-079). U=unit only; the unit-level parts of FI-FA-004/008/022 pass here. Asset lock, source keys, cash-receipt proceeds relation, GL posting and HTTP/UI remain 012c/e. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-DISP-001 | Normal | Disposal month not yet committed is caught up once; cost, accumulated depreciation, book value and gain are exact and the journal balances; proceeds equal to book value give neither gain nor loss; zero proceeds give a loss. | U | REQ_F4115.17.2 | PASS |
| FI-FA-DISP-002 | Boundary | Disposal in the in-service month catches up period 1; after life end no catch-up and residual remains as book value; sub-unit (`ZeroAmount`) months are not required and the last month uses the remainder; disposal in 9999-12 still finds a gap inside the life. | U | REQ_F4115.17.1, REQ_F4115.17.2 | PASS |
| FI-FA-DISP-003 | Boundary | Disposal date before in-service date (same month or earlier year) rejected; proceeds negative, beyond currency scale or above the SQL maximum rejected; maximum proceeds accepted. | U | REQ_F4115.17.1 | PASS |
| FI-FA-DISP-004 | Relation | Earliest missing earlier month blocks with `MissingDepreciation` and its period (FI-FA-022 unit part). | U | REQ_F4115.17.2 | PASS |
| FI-FA-DISP-005 | Duplicate/conflict | Duplicate committed period, committed period after the disposal month, amount different from schedule, before in-service or in a `ZeroAmount` month are rejected with index/period; input order does not matter. Real concurrent disposal/depreciation stays FI-FA-012. | U | REQ_F4115.17.2 | PASS |
| FI-FA-DISP-006 | State | Draft → `CardNotActive`; Disposed → `AlreadyDisposed`; undefined state invalid; closed disposal period → `PeriodNotOpen`. | U | REQ_F4115.17.1, REQ_F4115.17.2 | PASS |
| FI-FA-DISP-007 | Error | Null input/card/committed list, null or malformed committed entry (index), invalid cost/residual/life/decimals fail by field; every rejection returns zero amounts. | U | REQ_F4115.17.1 | PASS |
| FI-FA-DISP-008 | Permission | Not applicable: no actor input; FI-FA-016/017. | — | REQ_F4115.17.1, REQ_F4115.17.2 | N/A |
| FI-FA-DISP-009 | Partial result | Not applicable: one asset, all-or-nothing result. | — | REQ_F4115.17.2 | N/A |
| FI-FA-DISP-010 | File | No file input exists. | — | REQ_F4115.17.1 | N/A |

Traceability: REQ_F4115.17.1–2 → BR-FI-097/099/100, ADR-079 → FI-FA-DISP-001–010 → `FixedAssetDisposalRulesTests`.

### WU-FI-012i acquisition Draft field validation (offline)

Pure `FixedAssetAcquisitionDraftRules.Validate` from raw Draft request fields plus caller MD class/base-currency snapshots (ADR-080). U=unit only; the unit-level parts of FI-FA-005/006 pass here. Code uniqueness (FI-FA-009), company scope, version, HTTP 400 mapping and form messages remain 012a/e. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FA-DRAFT-001 | Normal | Valid Draft is trimmed/upper-cased and converts to a depreciation card whose first month is the in-service month; blank source reference is stored as null. | U | REQ_F4115.15.1 | PASS |
| FI-FA-DRAFT-002 | Boundary | Code exactly 30 with `-`/`_` accepted, 31 rejected; description 200 (CJK, trimmed) accepted, 201 rejected; source reference 100/101; life 1/600 accepted, 0/601 rejected; residual just below cost accepted; maximum cost at scale 4 and whole cost at scale 0 accepted. | U | REQ_F4115.15.1 | PASS |
| FI-FA-DRAFT-003 | Boundary | In-service same day (leap day) and next day over year end accepted; earlier in-service date rejected (FI-FA-006 unit part). | U | REQ_F4115.15.1 | PASS |
| FI-FA-DRAFT-004 | Error | Missing code/description/class ID/dates/life/currency → `Required`; space, dot, CJK or full-width code and description with line break → `InvalidFormat`; cost 0/negative/above SQL maximum → `OutOfRange`; extra decimals → `InvalidScale`; residual negative/equal/above cost → `OutOfRange`/`NotLessThanCost`; null request rejected. | U | REQ_F4115.15.1 | PASS |
| FI-FA-DRAFT-005 | Relation | MD class snapshot missing → `NotFound`, different ID → `Mismatch`, inactive → `Inactive`; currency code lower-case/length/digit or decimals outside 0–4 rejected without blaming amount scale. | U | REQ_F4115.15.1 | PASS |
| FI-FA-DRAFT-006 | Error | Several wrong fields report each field once in form order; residual is not compared with an invalid cost, but residual above the SQL maximum is still reported. | U | REQ_F4115.15.1 | PASS |
| FI-FA-DRAFT-007 | Duplicate/conflict | Not applicable offline: code reuse and stale version need SQL (FI-FA-009/010). | — | REQ_F4115.15.1 | N/A |
| FI-FA-DRAFT-008 | Permission / State / Partial | Not applicable: no actor, saved state or batch input; FI-FA-016–019. | — | REQ_F4115.15.1 | N/A |
| FI-FA-DRAFT-009 | File | No file input exists. | — | REQ_F4115.15.1 | N/A |

Traceability: REQ_F4115.15.1 → BR-FI-093/095, ADR-080 → FI-FA-DRAFT-001–009 → `FixedAssetAcquisitionDraftRulesTests`.

### WU-FI-013e tax detail line components (offline)

Pure `TaxDetailLineRules.Validate` from one saved SD/PUR line's tax components plus the caller's FI mapping and credit-remaining snapshots (ADR-081). U=unit only; the unit-level parts of FI-TAX-003/006/020/028 pass here. MD tax-code eligibility, permanent identity, fingerprints, SQL locking and GL posting remain 013a. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-TAX-LINE-001 | Normal | Output line is positive with upper-cased tax code and output-tax account; billed credit is signed negative; recoverable input is fully claimable on the input-tax account; nonrecoverable input posts to the cost account with zero claimable. | U | REQ_F4115.18.1, REQ_F4115.18.2 | PASS |
| FI-TAX-LINE-002 | Boundary | Credit exactly equal to remaining accepted; one step above remaining on net/tax/base net/base tax rejected on that field; SQL maximum accepted, above rejected; fifth decimal and base-currency decimal rejected; decimals −1/5 rejected without blaming amounts. | U | REQ_F4115.18.1, REQ_F4115.18.2 | PASS |
| FI-TAX-LINE-003 | Boundary | Zero tax on both sides has no GL leg or account for output, recoverable and nonrecoverable input; zero on one side only is `ZeroMismatch` (no implicit plug). | U | REQ_F4115.18.1, REQ_F4115.18.2, REQ_F4115.18.4 | PASS |
| FI-TAX-LINE-004 | Error | Unbalanced original or base `net + tax = gross`; negative net/tax; zero gross; missing line ID/tax code; undefined role or treatment; null request. | U | REQ_F4115.18.1, REQ_F4115.18.2 | PASS |
| FI-TAX-LINE-005 | Relation | Input without treatment, output with treatment, missing input-tax/output-tax/cost account, cost account on a non-nonrecoverable line, credit without or with negative remaining, remaining on other roles. | U | REQ_F4115.18.1, REQ_F4115.18.2 | PASS |
| FI-TAX-LINE-006 | Error | Several wrong fields report each field once in contract order; balance and over-credit compare only valid components, and over-credit on a valid component is still reported. | U | REQ_F4115.18.1, REQ_F4115.18.2 | PASS |
| FI-TAX-LINE-007 | Duplicate/conflict | Not applicable offline: replay/fingerprint and SQL races need 013a (FI-TAX-009/010). | — | REQ_F4115.18.1, REQ_F4115.18.2 | N/A |
| FI-TAX-LINE-008 | Permission / State / Partial | Not applicable: no actor, source state or batch input; FI-TAX-013–017. | — | REQ_F4115.18.1, REQ_F4115.18.2 | N/A |
| FI-TAX-LINE-009 | File | No file input exists. | — | REQ_F4115.18.1, REQ_F4115.18.2 | N/A |

Traceability: REQ_F4115.18.1–2 → BR-FI-104/105/106, ADR-081 → FI-TAX-LINE-001–009 → `TaxDetailLineRulesTests`.

### WU-FI-013f tax return periods and period net (offline)

Pure `TaxReturnPeriodRules` (ADR-082): policy calendar validation, explicit tax point assignment and period payable/credit from a frozen committed source set. U=unit only; the unit-level parts of FI-TAX-004/007 pass here. Durable cutoff, revisions, reconciliation, SQL and screens remain 013a/b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-TAX-PERIOD-001 | Normal | Contiguous bimonthly calendar valid; output 1600 − credit 200 − claimable input 500 (nonrecoverable 300 contributes 0) + approved 50 = Payable 950; unapproved adjustment listed as pending, not added. | U | REQ_F4115.18.3 | PASS |
| FI-TAX-PERIOD-002 | Boundary | Start/end/leap day 29 Feb inclusive in both assignment and calculation; one-day period and calendar gap allowed; shared boundary day is an overlap; net below zero is Credit with positive amount; nil and exactly offsetting returns are Zero; SQL maximum accepted, one step above rejected for an item, a total and the derived net. | U | REQ_F4115.18.3 | PASS |
| FI-TAX-PERIOD-003 | Relation | Missing tax point never defaulted; date before/after/in gap has no period; two covering periods (also duplicated rows of one ID) are Ambiguous and name candidates; covering period without policy blocks; source outside the period rejected, not dropped; totals agree with `TaxDetailLineRules` credit and nonrecoverable output. | U | REQ_F4115.18.3 | PASS |
| FI-TAX-PERIOD-004 | Error | Null calendar/entry/period/source/adjustment lists; reversed range; blank policy; zero/duplicate IDs; undefined role; sign contrary to role; claimable negative, above tax or on output; base decimals −1/5 without blaming amounts; wrong scale; zero adjustment. | U | REQ_F4115.18.3 | PASS |
| FI-TAX-PERIOD-005 | Error | Several invalid fields are each reported once in index and field order; an invalid period still reports item errors but skips membership. | U | REQ_F4115.18.3 | PASS |
| FI-TAX-PERIOD-006 | Duplicate/conflict / Partial | Duplicate source/adjustment IDs rejected; concurrent cutoff and revision conflicts need SQL (FI-TAX-005/008/012). | U / — | REQ_F4115.18.3 | PASS / N/A |
| FI-TAX-PERIOD-007 | Permission / State / File | Not applicable offline: no actor, workflow state or file input (FI-TAX-013–017, 023). | — | REQ_F4115.18.3 | N/A |

Traceability: REQ_F4115.18.3 → BR-FI-107/108, ADR-082 → FI-TAX-PERIOD-001–007 → `TaxReturnPeriodRulesTests`.

### WU-FI-013g tax detail to GL reconciliation (offline)

Pure `TaxGlReconciliationRules` (ADR-083): per-detail comparison of signed base tax with tagged Posted GL legs at one cutoff. U=unit only; the unit part of FI-TAX-021 passes here. Cutoff, SQL reads, explanations, approval and screens remain 013a/b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-TAX-REC-001 | Normal | Output, credit (debit leg), recoverable input and nonrecoverable input at cost account all match; report lists matched IDs, equal totals, approval not blocked; nonrecoverable line from `TaxDetailLineRules` reconciles. | U | REQ_F4115.18.4 | PASS |
| FI-TAX-REC-002 | Normal / Partial | No-tax sources are excluded, not missing; empty period reconciles to zero; offsetting differences with equal totals still block approval. | U | REQ_F4115.18.4 | PASS |
| FI-TAX-REC-003 | Relation | Missing leg names source; two legs are Duplicate naming every GL line and journal; wrong account; posting 31 Dec / 1 Mar is WrongPeriod while 1 Jan / 29 Feb match; 0.01 rounding and wrong-side credit are AmountDifference; one leg with three faults reports each in fixed order; untagged and unknown-detail lines are Unmatched; leg on a no-tax detail is UnexpectedLeg; differences follow detail then leg order. | U | REQ_F4115.18.4 | PASS |
| FI-TAX-REC-004 | Boundary | `decimal(19,4)` maximum accepted, one step above rejected for a detail, a GL side and both totals; amounts beyond base scale rejected. | U | REQ_F4115.18.4 | PASS |
| FI-TAX-REC-005 | Error | Null scope/lists/entries; zero company, reversed range, decimals −1/5; detail and GL field errors each once in field order; sign contrary to role; tax without account or account without tax; duplicate detail/GL IDs; zero or two-sided GL line; invalid scope skips period membership but still reports item errors. | U | REQ_F4115.18.4 | PASS |
| FI-TAX-REC-006 | Permission / Duplicate | Detail or GL line of another company is a CrossCompany input error; concurrent cutoff and SQL races need 013b (FI-TAX-011/012). | U / — | REQ_F4115.18.4 | PASS / N/A |
| FI-TAX-REC-007 | State / File | Not applicable offline: no workflow state, actor or file input (FI-TAX-005, 023). | — | REQ_F4115.18.4 | N/A |

Traceability: REQ_F4115.18.4 → BR-FI-109, ADR-083 → FI-TAX-REC-001–007 → `TaxGlReconciliationRulesTests`.

### WU-FI-014j FX difference read／export reconciliation (offline)

Pure `FxDifferenceReconciliationRules` (ADR-090): scope with committed cutoff, saved settlement／valuation sources and Posted GL legs. U=unit only; the unit parts of FI-FX-019／023 (read/export reconciliation and labelling) pass here. SQL reads, cutoff token, permissions, API and screens remain 014b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FX-REC-001 | Normal | AR／AP settlements (loss −100 with overlay 30, gain 200 with AP overlay 50) and AR／AP valuations (750, −120) composed by the real `FxJournalCompositionRules` reconcile with no difference; rows in (exposure, source) order with category, both currencies, rate, journal and 5 GL lines; realized net 100, unrealized 630, overlay reversal 20 on both sides. | U | REQ_F4115.19.6 | PASS |
| FI-FX-REC-002 | Boundary | Empty set valid; zero valuation without journal reconciles, with a leg is UnexpectedLeg; commit sequence equal to cutoff accepted, one beyond rejected for source and leg; `decimal(19,4)` maximum accepted, one step beyond, beyond base scale and rate with 9 decimals rejected; totals beyond `decimal(19,4)` rejected; exact-multiple last page has no next page and `int.MaxValue` page is empty without overflow. | U | REQ_F4115.19.6 | PASS |
| FI-FX-REC-003 | Duplicate / conflict | Duplicate source／GL line IDs are input errors; a duplicated gain leg is Unbalanced + AmountDifference (1,500 vs 750) and blocks sign-off, GL total informational; a leg in another journal is JournalMismatch naming both journals. | U | REQ_F4115.19.6 | PASS |
| FI-FX-REC-004 | State / partial | Draft, rejected, rolled-back and deleted sources are listed and labelled with exact per-state counts but `CountsAsPosted=false` and excluded from Posted totals; a GL leg on a rolled-back or deleted source is LegOnNonPostedSource; a non-Posted source with journal ID is rejected. | U | REQ_F4115.19.6 | PASS |
| FI-FX-REC-005 | Relation | Posted source without legs is Missing; untagged and unknown-source legs are Unmatched; a realized leg on a valuation is UnexpectedRole + AmountDifference; overlay reversal not matching the saved release is OverlayDifference (−20 vs −30). | U | REQ_F4115.19.6 | PASS |
| FI-FX-REC-006 | Error / permission | Null scope／lists／items; invalid scope fields; source and leg fields in field order; same currency, overlay on valuation, journal required／not applicable, reference > 64; other company rows are CrossCompany (company scope and `FX.DIFFERENCE.VIEW/EXPORT` 401/403/404 stay with 014b/c, FI-FX-020/021). | U / — | REQ_F4115.19.6 | PASS / N/A |
| FI-FX-REC-007 | File (export) | Pages partition the same rows with identical cutoff／total; export writes company, cutoff, translated headers and every row in report order; formula-leading text (`= + - @`, leading blanks, tab, CR) is prefixed and quoted while negative numbers stay numeric; wrong header count, null header, null inputs and more than 10,000 rows reject the export (no truncated file); reading and exporting do not mutate inputs. No file import is in scope. | U | REQ_F4115.19.6 | PASS |

Traceability: REQ_F4115.19.6 → BR-FI-123, ADR-090 → FI-FX-REC-001–007 → `FxDifferenceReconciliationRulesTests`.

### WU-FI-014i FX valuation run summary (offline)

Pure `FxValuationBatchRules` (ADR-088): eligibility result, per-exposure valuation + journal composition and per-source posting attempts. U=unit only; the unit parts of FI-FX-005/007/019 (run counts and row reasons) pass here. Manifest persistence, SQL, locks, permissions and screens remain 014b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FX-BAT-001 | Normal | All committed sources are Posted in exposure ID order with delta, signed difference, journal amount (= abs(delta)) and posted net 629.5; Success; results of the real `FxUnrealisedOverlayRules.Value` and `FxJournalCompositionRules.ComposeValuation` feed the summary directly (750). | U | REQ_F4115.19.4 | PASS |
| FI-FX-BAT-002 | Boundary | Empty request is NoEligible; all-zero deltas are Zero with no attempts and NoChange; 0.0001 delta posts; 500 sources in reverse input order count exactly (posted／zero／failed) in ascending order. | U | REQ_F4115.19.4, REQ_F4115.19.6 | PASS |
| FI-FX-BAT-003 | Duplicate / conflict | Duplicate exposure, computation or attempt rejects the whole summary; a rolled-back attempt (e.g. `COMMON.CONCURRENCY.CONFLICT`) is Failed with that errorCode and zero amounts while others stay Posted. | U | REQ_F4115.19.4, REQ_F4115.19.6 | PASS |
| FI-FX-BAT-004 | Partial result | Mixed posted／zero／excluded（reasons kept in order）／valuation-invalid／journal-invalid is Partial with 1/1/1/2; all excluded is NoEligible; all failed is AllFailed; zero＋excluded and excluded＋failed are NoChange; posted＋zero is Partial, never Success. | U | REQ_F4115.19.4, REQ_F4115.19.6 | PASS |
| FI-FX-BAT-005 | State | Preview gives Previewed／Zero only, preview net, NoChange and Changed=false, never Posted; an attempt in Preview is UnexpectedAttempt; Preview all failed is AllFailed and all excluded NoEligible; a Preview claiming posting or Post denying posting is InvalidEligibility. | U | REQ_F4115.19.4 | PASS |
| FI-FX-BAT-006 | Relation / error | Null inputs InvalidInput; undefined mode, null list／item, non-positive ID, excluded without reason, eligible without rate or with reasons, miscounted eligibility InvalidEligibility; computation for excluded／unknown exposure Unexpected, missing Missing, null／missing valuation or journal Invalid, journal for rejected valuation or entry／amount not matching delta Inconsistent; attempt null／inconsistent shape Invalid, for zero／excluded／unknown／failed source Unexpected, absent Missing. | U | REQ_F4115.19.4, REQ_F4115.19.6 | PASS |
| FI-FX-BAT-007 | Permission / file | Not applicable offline: no actor, company scope or file (FI-FX-020/021/032 in 014b/014c). | — | REQ_F4115.19.6 | N/A |

Traceability: REQ_F4115.19.4／19.6 → BR-FI-117／122, ADR-088 → FI-FX-BAT-001–007 → `FxValuationBatchRulesTests`.

### WU-FI-014h FX valuation and settlement journal composition (offline)

Pure `FxJournalCompositionRules` (ADR-087): side, policy-resolved accounts and an `FxValuationResult` or `FxOverlayReleaseResult`. U=unit only; the unit parts of FI-FX-003/004/006/012 (journal shape) pass here. `IGlPostingService`, MD postability, period, keys, locks, SQL and screens remain 014a/b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FX-JNL-001 | Normal | AR valuation gain/loss and AP increase (loss)/decrease (gain) give control plus unrealized account on the correct sides; settlement for AR/AP gain and loss with positive/negative overlay gives clearing, control, realized and separate overlay reversal lines in fixed order; results of the real `FxUnrealisedOverlayRules.Value`／`Release` compose directly (net P&L −100 = cash 12,400 − carrying 12,500). | U | REQ_F4115.19.2, REQ_F4115.19.3, REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-JNL-002 | Boundary | Zero valuation delta posts no lines with zero totals; zero difference/overlay leaves only clearing and control; zero historical base omits the control line; 0.0001 amounts and `decimal(19,4)` maximum accepted; 128-case settlement grid and ±max valuation grid always balance and move control by historical + overlay (or delta) and P&L by the signed difference. | U | REQ_F4115.19.2, REQ_F4115.19.3, REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-JNL-003 | Duplicate / conflict | Control reused as clearing or as a gain/loss account and clearing reused as a gain/loss account are `Duplicate` (no plug); shared gain/loss account and identical realized/unrealized accounts are allowed; a difference contrary to the side formula or a result composed with the wrong side is `Inconsistent`. | U | REQ_F4115.19.2, REQ_F4115.19.3, REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-JNL-004 | Partial result | Each composition is per exposure/allocation: an invalid one returns no lines and does not affect another valid composition; run counts stay with 014b. | U | REQ_F4115.19.4 | PASS |
| FI-FX-JNL-005 | Error | Null accounts/result/realized operands required in order; undefined side; non-positive account IDs listed in field order; delta beyond `decimal(19,4)` or with five decimals; negative historical, non-positive settlement and five-decimal overlay each reported once; journal debit total beyond `decimal(19,4)` is `Overflow`. | U | REQ_F4115.19.2, REQ_F4115.19.3, REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-JNL-006 | State / relation | Not applicable offline: Posted/period state, MD postable or inactive accounts and control GL reconciliation are checked by 014a/014b in the posting transaction (FI-FX-011, 017). | — | REQ_F4115.19.4 | N/A |
| FI-FX-JNL-007 | Permission / file | Not applicable offline: no actor, company scope or file input (FI-FX-020/021/032). | — | REQ_F4115.19.6 | N/A |

Traceability: REQ_F4115.19.2–19.5 → BR-FI-116/118, ADR-087 → FI-FX-JNL-001–007 → `FxJournalCompositionRulesTests`.

### WU-FI-014g valuation policy and closing-rate eligibility (offline)

Pure `FxValuationEligibilityRules` (ADR-086): run request, policy versions, MD currency and rate snapshots, candidates. U=unit only; the unit parts of FI-FX-008/011/017/018/024/025 pass here. SQL reads, GL period, control GL reconciliation, cutoff, manifest and screens remain 014b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FX-POL-001 | Normal | Single approved policy and exact-date approved rate make the exposure eligible with closing rate and rate ID, feeding `FxUnrealisedOverlayRules.Value` (target 31,250, gain 750); payable mapping and per-pair rates; other company, draft, retired and out-of-range versions ignored; other source/type/pair/future rates ignored; SPOT supported. | U | REQ_F4115.19.4 | PASS |
| FI-FX-POL-002 | Boundary | Inclusive effective range on both ends; leap-day period end needs the leap-day rate; rate decimals 0 and 8 valid; rate at policy precision accepted, one more decimal excluded; zero, negative and above `decimal(19,8)` rate is InvalidRate; 400 candidates × 240 rates resolve per pair. | U | REQ_F4115.19.4 | PASS |
| FI-FX-POL-003 | Duplicate / conflict | Two applicable versions (same or different policy ID) are PolicyAmbiguous; two approved exact-date rates are AmbiguousRate even with the same value; approved rate wins over an unapproved one on the same date; duplicate policy ID+version, currency, rate and exposure IDs are input errors. | U | REQ_F4115.19.4 | PASS |
| FI-FX-POL-004 | Partial result | Mixed eligible / base-currency / stale candidates keep order with exact 2/2 counts and posting allowed for the eligible ones; no policy excludes all with PolicyMissing; empty candidate set gives zero counts and no posting. | U | REQ_F4115.19.4, REQ_F4115.19.6 | PASS |
| FI-FX-POL-005 | State | Preview reports eligibility but never allows posting and does not accept a draft policy; stale (earlier) rate is never carried forward; unapproved exact-date rate is RateNotApproved. | U | REQ_F4115.19.4 | PASS |
| FI-FX-POL-006 | Relation / error | Base-currency source, inactive or unknown document or base currency, unmapped or other-side account, other company and other base currency are excluded with all reasons in fixed order and no rate lookup; invalid policy content lists every field (invalid wins over unsupported rate type); AVERAGE/BUDGET rate type is UnsupportedRateType; null and malformed request/list/item fields and reversed effective range reject the call in collection order. | U | REQ_F4115.19.4 | PASS |
| FI-FX-POL-007 | Permission / file | Not applicable offline: no actor, company scope or file; these need 014b/014c (FI-FX-020/021/032). | — | REQ_F4115.19.4 | N/A |

Traceability: REQ_F4115.19.4 → BR-FI-119, ADR-086 → FI-FX-POL-001–007 → `FxValuationEligibilityRulesTests`.

### WU-FI-014f period-end valuation and unrealized overlay (offline)

Pure `FxUnrealisedOverlayRules` (ADR-085): one exposure, committed discharge, committed overlay anchor, plus a closing rate (valuation) or ordered allocations (release). U=unit only; the unit parts of FI-FX-005/006/008/011/012 pass here. Policy/rate freshness, cutoff, manifest, keys, locks, GL, SQL and screens remain 014a/b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FX-VAL-001 | Normal | AR first valuation at a higher rate gains 500 and anchors (1,000, 500); AP sign reversed (loss, gain, none); zero delta is None and keeps the anchor; revaluation posts only the delta from the prior overlay; valuation after partial settlement values only the open 600 with the 300 still attached. | U | REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-VAL-002 | Normal / release | Settlement releases 200 then 300 of a 500 overlay while realized difference stays 200/400 against historical base; realized results equal `FxRealisedDifferenceRules` exactly (no double count); no overlay releases zero; release after revaluation uses the new anchor; empty list keeps state; value → same-rate revalue (zero) → full settlement round trip ends at zero overlay with carrying = target. | U | REQ_F4115.19.5 | PASS |
| FI-FX-VAL-003 | Boundary / rounding | Target rounds once away from zero; thirds of 100 release 33/34/33; midpoint ±1 releases 0 then ±1 (never changes sign); 1,000 partials total 777 exactly; split across transactions equals one batch; product beyond decimal range still exact; `decimal(19,4)` overlay and `decimal(19,8)` closing rate maxima accepted, one step above rejected; scale errors per field; target or delta beyond `decimal(19,4)` is Overflow. | U | REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-VAL-004 | State / partial | Fully settled exposure has nothing to value and anchor (0,0,0); residual overlay on a settled exposure, committed release not matching the formula, anchor below current open, overlay without anchor and release without anchor are Inconsistent; anchor beyond gross or negative is OutOfRange. | U | REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-VAL-005 | Relation / error | Closing rate for another currency pair is CurrencyMismatch on both fields; malformed codes Required/InvalidFormat; base-currency exposure SameCurrency; null inputs Required in collection order; invalid exposure still reports overlay/rate field errors but skips dependent checks; release reports overlay before allocation errors (mismatch, over-allocation) and rejects the batch. | U | REQ_F4115.19.4, REQ_F4115.19.5 | PASS |
| FI-FX-VAL-006 | Permission / duplicate / file | Not applicable offline: no actor, company scope, replay/revision key, cutoff race or file; these need 014a/014b (FI-FX-013/014/020/021). | — | REQ_F4115.19.4, REQ_F4115.19.5 | N/A |

Traceability: REQ_F4115.19.4–5 → BR-FI-117–118, ADR-085 → FI-FX-VAL-001–006 → `FxUnrealisedOverlayRulesTests`.

### WU-FI-014e realized exchange difference (offline)

Pure `FxRealisedDifferenceRules` (ADR-084): one exposure, committed discharge plus ordered allocations. U=unit only; the unit parts of FI-FX-003/004/007/009/010/026 pass here. Overlay release, permanent keys, locks, GL, SQL and screens remain 014a/b/c. myerp-test-scenarios classes were reviewed.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-FX-REAL-001 | Normal | AR collection above/below historical base is gain/loss; AP payment is historical − paid (loss, gain, none); equal amounts give None with zero gain/loss; empty allocation list keeps the committed balance. | U | REQ_F4115.19.2, REQ_F4115.19.3 | PASS |
| FI-FX-REAL-002 | Boundary / rounding | 33.33/33.33/33.34 of 3,333 release 1,111 each and settle exactly; midpoint 0.005 releases 0.01/0/0.01/0 (never negative, total 0.02); 1,000 partials total exactly 30,123; split across transactions equals one batch; product beyond decimal range still exact. | U | REQ_F4115.19.2, REQ_F4115.19.3, REQ_F4115.19.5 | PASS |
| FI-FX-REAL-003 | Partial / state | Prior committed discharge continues and the final allocation takes the remainder; prior base not equal to the cumulative formula is Inconsistent; prior original/base beyond exposure is OutOfRange. | U | REQ_F4115.19.2, REQ_F4115.19.3 | PASS |
| FI-FX-REAL-004 | Relation / conflict | Exactly-to-gross accepted; one cent over rejects the whole batch; every allocation beyond the gross is OverAllocated; fully settled exposure rejects any allocation; other currency is CurrencyMismatch; base-currency exposure is SameCurrency; historical base ≠ round(original × rate) is BaseMismatch. | U | REQ_F4115.19.1, REQ_F4115.19.2, REQ_F4115.19.3 | PASS |
| FI-FX-REAL-005 | Boundary | `decimal(19,4)` maximum original/settlement accepted and one step above rejected; `decimal(19,8)` maximum rate accepted, one step above rejected; scale beyond document/base/rate precision rejected; zero or negative amounts OutOfRange. | U | REQ_F4115.19.1, REQ_F4115.19.2, REQ_F4115.19.3 | PASS |
| FI-FX-REAL-006 | Error | Null exposure/discharge/list/entry; exposure and allocation field errors each once in field order; duplicate allocation ID; lowercase/short/blank currency; invalid exposure still reports item errors but skips dependent checks. | U | REQ_F4115.19.1, REQ_F4115.19.2, REQ_F4115.19.3 | PASS |
| FI-FX-REAL-007 | Permission / duplicate / file | Not applicable offline: no actor, company scope, replay key or file; two-connection races need 014a (FI-FX-013/014/020/021). | — | REQ_F4115.19.2, REQ_F4115.19.3 | N/A |

Traceability: REQ_F4115.19.2–3 → BR-FI-114–116, ADR-084 → FI-FX-REAL-001–007 → `FxRealisedDifferenceRulesTests`.

## WU-FI-013d tax source and return scenarios (design; product tests TODO)

The myerp-test-scenarios normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file classes were reviewed. U=unit, I=real SQL/authorized HTTP, E=Playwright. E checks translated text, severity and counts against fresh saved tax sources and Posted GL at the same cutoff. WU-FI-013a/b/c write failing product tests first; this design unit has no executable financial product test.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-TAX-001 | Normal | Posted SD invoice creates output detail and matching Posted tax GL leg in same transaction. | I,E | REQ_F4115.18.1,18.4 | TODO |
| FI-TAX-002 | Normal | Billed SD return creates signed credit linked to original invoice line; unbilled part creates none. | I | REQ_F4115.18.1 | TODO |
| FI-TAX-003 | Normal | Matched PUR invoice creates recoverable input detail; nonrecoverable component enters configured cost and claimable total excludes it. | I,E | REQ_F4115.18.2 | TODO |
| FI-TAX-004 | Normal | Period draft freezes sources and calculates output minus eligible input plus approved adjustments; net credit is labelled credit. | U,I,E | REQ_F4115.18.3 | TODO |
| FI-TAX-005 | Normal | Separate reviewer approves zero-difference return; filing evidence then records external reference separately from approval. | I,E | REQ_F4115.18.4–5 | TODO |
| FI-TAX-006 | Boundary | Missing source/line/tax code, zero tax, maximum DECIMAL(19,4), fifth decimal and overflow have field/source reason and no partial post. | U,I | REQ_F4115.18.1–2 | TODO |
| FI-TAX-007 | Boundary | Inclusive month/year/leap-day period and policy tax point assign each source once; absent/ambiguous policy blocks approval. | U,I | REQ_F4115.18.3 | TODO |
| FI-TAX-008 | Boundary | No eligible sources yields explicit zero totals and Not Filed; no success claim or journal. | I,E | REQ_F4115.18.3 | TODO |
| FI-TAX-009 | Duplicate/conflict | Same source/version/fingerprint replay returns changed=false; changed payload or soft-deleted source identity returns 409. | I | REQ_F4115.18.1–2 | TODO |
| FI-TAX-010 | Duplicate/conflict | Two SQL connections post same source: one tax detail and one GL leg; second sees committed result or conflict. | I | REQ_F4115.18.1–2 | TODO |
| FI-TAX-011 | Duplicate/conflict | Two preparers or reviewers race on same period/revision; stale version and changed cutoff fail 409. | I | REQ_F4115.18.3–5 | TODO |
| FI-TAX-012 | Duplicate/conflict | Backdated source commits during paging/export; frozen revision remains identical, fresh revision includes source. | I,E | REQ_F4115.18.3,18.6 | TODO |
| FI-TAX-013 | Partial result | Mixed eligible, nonrecoverable and invalid source candidates report included/excluded/blocked counts and per-source reasons; saved manifest matches. | I,E | REQ_F4115.18.2–3 | TODO |
| FI-TAX-014 | Partial result | All excluded, all blocked and zero candidates use warning and cannot imply filing; failed source transaction leaves no detail/GL. | I,E | REQ_F4115.18.1–3 | TODO |
| FI-TAX-015 | Permission | Anonymous 401; each VIEW/PREPARE/SUBMIT/APPROVE/FILE/EXPORT authority is separate and missing one returns 403. | I,E | REQ_F4115.18.3–6 | TODO |
| FI-TAX-016 | Permission | Foreign company, forged header or SYS out-of-scope tax source/return is hidden as 404. | I,E | REQ_F4115.18.1–6 | TODO |
| FI-TAX-017 | State | Draft/Pending/Rejected/rolled-back SD or PUR source has no tax detail; only committed Posted source contributes. | I | REQ_F4115.18.1–2 | TODO |
| FI-TAX-018 | State | Draft/Pending/Approved/Filed revision controls edits and evidence; reviewer differs from preparer, including zero-step SYS workflow. | I,E | REQ_F4115.18.3–5 | TODO |
| FI-TAX-019 | Relation | Inactive/deleted MD tax code or nonpostable mapped account blocks new post; historic saved treatment remains readable. | I | REQ_F4115.18.1–2 | TODO |
| FI-TAX-020 | Relation | Over-credit of original invoice tax/base, unmatched purchase treatment or stock-cost policy fails atomically. | I | REQ_F4115.18.1–2 | TODO |
| FI-TAX-021 | Reconciliation | Missing/duplicate/wrong-account/wrong-period/mismatched GL leg names source and GL IDs and blocks approval; no balancing plug. | I,E | REQ_F4115.18.4 | TODO |
| FI-TAX-022 | Error | 400/409/422/500 with traceId, timeout and network break show translated cause; unknown commit needs fresh committed lookup. | I,E | REQ_F4115.18.1–6 | TODO |
| FI-TAX-023 | File | Return export uses frozen source order/totals, escapes formula-leading values and is read-only; no upload exists, so empty/malformed/oversize/wrong-encoding import is inapplicable. | I,E | REQ_F4115.18.6 | N/A import; export TODO |
| FI-TAX-024 | Database/audit | Unique source/revision keys, indexed FI FKs, reversible migration, reviewer audit and source-to-GL equality verified on real SQL. | I | REQ_F4115.18.1–6 | TODO |
| FI-TAX-025 | Read/UI | Three languages, light/dark, empty/search-empty/denied/disabled/partial/timeout screens match saved status, counts and cutoff. | I,E | REQ_F4115.18.3–6 | TODO |
| FI-TAX-026 | State | Read, preview, page, print and export change no tax detail, GL, workflow or audit rows. | I,E | REQ_F4115.18.3,18.6 | TODO |
| FI-TAX-027 | Relation | Filing evidence without external acknowledgement cannot mark Filed; later adjustment uses a linked revision and separate approved GL source. | I,E | REQ_F4115.18.5 | TODO |
| FI-TAX-028 | Boundary | Original/base net + tax = gross per source; zero-tax line omits zero GL leg; rounding remainder cannot become an implicit tax plug. | U,I | REQ_F4115.18.1–2,18.4 | TODO |
| FI-TAX-029 | Partial result | Injected audit, GL or manifest failure rolls back source/return mutation together; no partial Approved or Filed response. | I | REQ_F4115.18.1–5 | TODO |
| FI-TAX-030 | Error | Tampered, expired or filter-mismatched cutoff token fails explicitly; refresh creates a new revision rather than mixing sources. | U,I,E | REQ_F4115.18.3,18.6 | TODO |

Traceability: REQ_F4115.18.1–2 → BR-FI-103–106 → FI-TAX-001–3,006,009–10,013–14,017,019–20,024,028–29; REQ_F4115.18.3–6 → BR-FI-107–112 → FI-TAX-004–5,007–8,011–16,018,021–27,029–30. All product tests remain TODO.

## WU-FI-014d exchange-difference scenarios (design; product tests TODO)

The myerp-test-scenarios normal, boundary, duplicate/conflict, partial, permission, state, relation, error and file classes were reviewed. U=unit, I=real SQL/authorized HTTP, E=Playwright. Each E case asserts translated screen text, severity, count and reason plus a fresh API/FI/Posted GL read at the same cutoff. WU-FI-014a/b/c write failing product tests first; this unit has no executable financial product test.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-FX-001 | Normal | Posted SD foreign invoice preserves saved currency/rate/original/base and one AR GL source. | I | REQ_F4115.19.1 | TODO |
| FI-FX-002 | Normal | Posted PUR foreign invoice preserves saved rate and AP GL source; MD rate edit does not restate either. | I | REQ_F4115.19.1 | TODO |
| FI-FX-003 | Normal | Foreign collection allocation computes AR gain/loss sign and balanced control/clearing/FX GL. | U,I,E | REQ_F4115.19.2 | TODO |
| FI-FX-004 | Normal | Foreign payment allocation computes AP gain/loss sign and balanced control/clearing/FX GL. | U,I,E | REQ_F4115.19.3 | TODO |
| FI-FX-005 | Normal | Period valuation saves rate/cutoff/manifest and posts exact open AR/AP deltas. | U,I,E | REQ_F4115.19.4 | TODO |
| FI-FX-006 | Normal | Partial settlement releases proportional prior overlay; next valuation adjusts remaining exposure only. | U,I | REQ_F4115.19.5 | TODO |
| FI-FX-007 | Normal | Full settlement assigns rounding remainder to final leg and leaves zero original/base/overlay. | U,I | REQ_F4115.19.5 | TODO |
| FI-FX-008 | Boundary | Zero gain/loss omits zero GL leg; base-currency sources are excluded with named reason. | U,I,E | REQ_F4115.19.2–4 | TODO |
| FI-FX-009 | Boundary | Missing/zero/negative/fifth-decimal amount or invalid currency/date/rate precision returns field error; no write. | U,I | REQ_F4115.19.1–4 | TODO |
| FI-FX-010 | Boundary | `decimal(19,4)` amount and `decimal(19,8)` rate maximum/overflow and rounding across many partial settlements never drift. | U,I | REQ_F4115.19.1–5 | TODO |
| FI-FX-011 | Boundary | Month/year/leap-day closing rate and period selection use saved inclusive date policy, not today's rate. | U,I | REQ_F4115.19.4 | TODO |
| FI-FX-012 | Boundary | Empty exposure set or no delta gives zero counts, changed=false, warning and no GL/audit mutation. | I,E | REQ_F4115.19.4,19.6 | TODO |
| FI-FX-013 | Duplicate/conflict | Identical source/version/fingerprint replay returns same IDs and changed=false; changed payload or soft-deleted key is 409. | I,E | REQ_F4115.19.2–5 | TODO |
| FI-FX-014 | Duplicate/conflict | Two SQL connections settle same exposure or post same valuation: one committed result, no duplicate journal/gain. | I | REQ_F4115.19.2–5 | TODO |
| FI-FX-015 | Duplicate/conflict | Settlement races valuation; locks or cutoff conflict prevent stale open exposure and double gain. | I | REQ_F4115.19.4–5 | TODO |
| FI-FX-016 | Duplicate/conflict | Backdated source commits while paging/exporting; frozen manifest stays fixed and fresh cutoff includes it. | I,E | REQ_F4115.19.4,19.6 | TODO |
| FI-FX-017 | Partial result | Mixed eligible, base-currency, missing-rate and closed-period candidates have exact included/skipped/failed counts and per-row reasons. | I,E | REQ_F4115.19.4,19.6 | TODO |
| FI-FX-018 | Partial result | All skipped, all failed and zero candidates warn without a Posted success claim or residual journal. | I,E | REQ_F4115.19.4,19.6 | TODO |
| FI-FX-019 | Partial result | Injected allocation/valuation GL or audit failure rolls back that atomic source; committed others alone count as posted. | I | REQ_F4115.19.2–5 | TODO |
| FI-FX-020 | Permission | Anonymous 401; missing VIEW/PREVIEW/POST/EXPORT or AR/AP settlement authority gives 403 for each route/action. | I,E | REQ_F4115.19.2–6 | TODO |
| FI-FX-021 | Permission | Foreign company, forged header and SYS out-of-scope exposure/valuation are hidden as 404. | I,E | REQ_F4115.19.1–6 | TODO |
| FI-FX-022 | State | Draft/Pending/Rejected/rolled-back invoice or allocation has no realized FX or Posted valuation input. | I | REQ_F4115.19.1–4 | TODO |
| FI-FX-023 | State | Posted source/valuation cannot edit, delete or reopen; closed period blocks new posting and correction uses compensating source. | I,E | REQ_F4115.19.4–6 | TODO |
| FI-FX-024 | Relation | Inactive/deleted MD currency/rate/account blocks new post but saved historic snapshot remains readable. | I | REQ_F4115.19.1–6 | TODO |
| FI-FX-025 | Relation | Missing/unpostable FX account mapping, wrong company/currency or cross-currency netting rejects atomically. | I | REQ_F4115.19.2–5 | TODO |
| FI-FX-026 | Relation | Over-allocation of original amount or missing FI receivable/payable prevents FX and AR/AP balance change. | I | REQ_F4115.19.2–3 | TODO |
| FI-FX-027 | Reconciliation | Missing/duplicate/wrong-account/wrong-period GL leg names source and blocks valuation approval; no balancing plug. | I,E | REQ_F4115.19.4,19.6 | TODO |
| FI-FX-028 | Error | 400/409/422/500 with traceId and network timeout show translated reason; unknown commit resolves by fresh source lookup. | I,E | REQ_F4115.19.1–6 | TODO |
| FI-FX-029 | Error | Expired, tampered or filter-mismatched cutoff token fails explicitly; retry cannot mix two manifests. | U,I,E | REQ_F4115.19.4,19.6 | TODO |
| FI-FX-030 | Database/audit | Permanent unique keys, indexed FI FKs, reversible migration, audit and source-to-GL totals verified on real SQL. | I | REQ_F4115.19.1–6 | TODO |
| FI-FX-031 | Read/UI | Three languages, light/dark, empty/search-empty/denied/partial/timeout views agree with saved source/rate/GL. | I,E | REQ_F4115.19.6 | TODO |
| FI-FX-032 | File/state | No import exists: empty/malformed/oversize/wrong-encoding upload is inapplicable. Export escapes formula text, shares frozen totals; read/preview/export writes nothing. | I,E | REQ_F4115.19.4,19.6 | N/A import; export TODO |

Traceability: REQ_F4115.19.1 → BR-FI-113–114 → FI-FX-001–2,009–11,021–25,030; REQ_F4115.19.2–3 → BR-FI-115–116,118,120–122 → FI-FX-003–4,006–10,013–15,019–26,028,030; REQ_F4115.19.4–6 → BR-FI-117–123 → FI-FX-005–8,011–32. All product tests remain TODO.
## WU-BI-001d FI report source scenarios (design; product tests TODO)

U=unit, I=real SQL/authorized HTTP contract, E=BI Playwright. WU-BI-001a must first write failing tests against each implemented FI source; no executable test is claimed here. Each E case compares displayed text/severity/count/totals and cutoff with an authorized FI-backed API read of the same manifest. Each class from `myerp-test-scenarios` is represented.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-RPT-001 | Normal | Posted AR principal plus dated credit/collection allocations yields exact as-of original, credit, settled and open base totals. | U,I,E | REQ_F4115.13.1 | TODO |
| FI-RPT-002 | Normal | Posted AP principal plus dated credit/payment allocations yields exact as-of totals; unapplied payment stays separate. | U,I,E | REQ_F4115.13.2 | TODO |
| FI-RPT-003 | Normal | Posted OtherCollection and OtherPayment produce saved category/account/source links, positive income/expense totals and signed net. | U,I,E | REQ_F4115.13.3 | TODO |
| FI-RPT-004 | Boundary | Empty partner/day and zero-open history return valid cutoff and zero/unchanged totals; 29 February, year end, 366 versus 367 days, max page and decimal overflow are checked. | U,I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-005 | Duplicate/conflict | Same source replay yields one row; two SQL connections with out-of-order and backdated commits preserve old pages while fresh cutoff sees the new source. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-006 | Duplicate/conflict | Token tamper, filter/page-size/actor mismatch is 400; expired manifest is 409; no duplicate or missing row across page boundaries. | U,I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-007 | Partial result | One missing source/journal/category snapshot, negative principal or inconsistent full-set total fails whole read with IDs and 422; no invented balancing row or partial file. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-008 | Partial result | All sources excluded by Posted/date/kind or zero eligible returns exact zero counts and a clear empty message, never an unqualified success. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-009 | Permission | Anonymous 401; BI permission without FI DETAIL/OTHER_REPORT permission 403; revoked role between pages denies continuation. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-010 | Permission | Forged company, foreign or SYS out-of-scope partner/source is 404; unfiltered list contains only visible partner rows. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-011 | State | Draft, Pending, Rejected, rolled-back, soft-deleted unposted and unapplied funds are absent; Posted historical rows remain immutable. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-012 | Relation | Inactivated/soft-deleted MD partner/category retains saved historical label but gives no new authority; missing immutable FI-to-GL linkage is incomplete. | I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-013 | Error | Malformed filter 400, changed/expired cutoff 409, currency/provenance/overflow 422, unexpected 500 with traceId and timeout/network unknown state have distinct translated messages. | U,I,E | REQ_F4115.13.1–3 | TODO |
| FI-RPT-014 | File | Export at same cutoff has identical row order/totals, escapes formula-leading text, includes empty header/zero totals and never returns a partial file on failure. Upload is N/A: these reads accept no file. | I,E | REQ_F4115.13.3 | TODO |
| FI-RPT-015 | Read/audit | Repeated view, paging, print and export change no FI/GL/workflow/business audit rows or source version. | I,E | REQ_F4115.13.1–3 | TODO |

Offline unit part (WU-BI-001a0, ADR-091): `ArApDetailAsOfRulesTests` (35 tests) covers the U level of FI-RPT-001 (AR as-of credit／collection amounts and totals), 002 (AP formula), 004 (empty set, inclusive `asOf`, leap day, max page, `int.MaxValue` page, `decimal(19,4)` overflow), 005 (same FI source on two principals rejected), 006 (page arguments; no missing／duplicate row across pages), 007 (negative open, missing journal／principal, allocation on a non-Posted or later principal, currency mismatch, total overflow — whole read 422 with IDs), 008 (all excluded returns exact zero and exclusion counts) and 011 (Draft／Pending／Rejected／RolledBack／Deleted principals and allocations excluded). Rows after the cutoff are input errors. myerp-test-scenarios classes were reviewed; I／E levels, permission, token and export stay TODO for WU-BI-001a.

Offline unit part (WU-BI-001a1, ADR-092): `OtherIncomeExpenseRulesTests` (44 tests) covers the U level of FI-RPT-003 (collection positive／payment negative, income／expense／net totals, kind filter and order), 004 (empty set, inclusive from／through, single and leap day, year end, 366 versus 367 days, scale and `decimal(19,4)` gross／total overflow), 005 (identical replay adds no line; same ID with different content rejected; after-cutoff rows rejected), 006 (paging without missing／duplicate rows, huge page number), 007 (missing category／account snapshot or journal, currency mismatch, unspecified reversal／compensation and overflow — whole read 422 with ordered source IDs), 008／011 (non-Posted and out-of-range exclusion counts, all excluded returns zero), 013 (scope／source field errors, input errors before incompleteness) and 014 (export order, formula escaping, empty file with zero totals, header／row-limit／inconsistent-totals rejection with no partial file). myerp-test-scenarios classes were reviewed; permission and relation are N/A offline. I／E levels, permission, token and HTTP stay TODO for WU-BI-001a.

Offline unit part (WU-BI-001a2, ADR-093): `FiReportCursorTokenRulesTests` (89 test cases) covers the U level of FI-RPT-006 token checks: AR／AP／other round trip of cutoff, manifest and next page; URL-safe deterministic key-dependent token; payload with binding and position only (no authority); extreme IDs and page sizes 1／200. Tamper cases: any changed character, a payload swapped onto another MAC, a different key, a truncated MAC, non-canonical base64. Malformed cases: blank, wrong part count, invalid characters, padding, over length, and correctly signed non-canonical payloads (version, field count, leading zero／sign, numeric or case-variant enum, impossible date, invalid page size or page 1, kind-inconsistent filter, uppercase digest). Mismatch cases: every bound field (company, actor scope digest, kind, partner, asOf, from, through, kind filter, currency, page size) is 400, with all fields listed. A changed actor scope rejects the old token. Expiry: exactly at `expiresAt`, after it, or a missing manifest is 409; instants compare across offsets; a tampered or mismatched expired token stays 400. Also covered: default "now" required, binding／position validation on issue and validate, and a missing or short key reported as `Misconfigured` (500). myerp-test-scenarios classes were reviewed. Permission, relation and file are N/A offline. The row-boundary half of FI-RPT-006 and its I／E levels stay TODO for WU-BI-001a.

Offline unit part (WU-BI-001a3, ADR-094): `FiReportManifestRulesTests` (64 test cases) covers the U level of FI-RPT-005 and the row-boundary half of FI-RPT-006.
- Manifest creation: AR, AP and other manifests bind the cutoff, ordered member IDs, a SHA-256 digest, full-set totals and `expiresAt = createdAt + TTL`.
- Digest: deterministic and changed by any row, label or allocation change. It does not depend on decimal scale or the instant's offset, has unambiguous text boundaries, and the AR and other report domains are separate.
- Paging: re-reads across pages 1–3 cover every member once, in order, with full-set totals. A page past the end (including page 1,000,000) is empty with no next page. An empty report pages to an empty first page. The page size comes from the manifest.
- Conflict, which is `Inconsistent` (500) with no page: a backdated source appearing in the re-read, a missing member, changed content (digest and totals), a reordered re-read, re-read totals not matching its rows, a wrong row open amount, and every scope field (company, cutoff, asOf, partner, direction, currency, from, through, kind filter). An AR manifest is also rejected for an other report and the reverse.
- Corrupt stored manifest: uppercase or short digest, member count or totals row count mismatch, duplicate or non-positive members, missing or wrong-kind totals, cutoff 0, TTL span 0 or 61 minutes, default `createdAt`, invalid binding.
- Request (400): page 0, page −1 and page 1,000,001; missing manifest or re-read; TTL of 1 and 60 minutes accepted, while 0, 59.999 s, 60 min + 1 ms and negative are rejected; default or maximum `createdAt`; missing report or binding; invalid binding fields; binding kind from the other report family.
- Boundaries: 10,000 members are allowed and 10,001 are `TooLarge` (422); a request error takes precedence over `TooLarge`.
- Create `Inconsistent`: report scope different from the binding, duplicate members, wrong totals, a wrong signed row, and overflowing hand-built amounts (no exception).

myerp-test-scenarios classes were reviewed; permission, state, relation and file are N/A offline. The I／E levels (two SQL connections, late commits, real manifest table) stay TODO for WU-BI-001a.

Offline unit part (WU-BI-001a4, ADR-095): `ArApDetailExportRulesTests` (35 test cases) covers the U level of FI-RPT-014 for AR／AP and the export half of FI-RPT-005／006.
- Normal: scope lines (company, direction, blank or set partner filter, asOf, cutoff, base currency), translated header row, rows in report order with counted allocation number, original／credit／settled／open trailer; AP and partner-filtered export; deterministic output; CRLF and no BOM.
- File: formula-leading partner label and header escaped, comma／quote reference quoted; empty report gives scope, header and zero totals; stored decimal scale kept.
- Boundary: 10,000 rows export; 10,001 rows rejected whole (`report.rows` OutOfRange).
- Error (no partial file): missing report and headers both reported; header count 0／16／18 and a null header cell with its index; row open, outstanding flag, allocation count, direction, company, currency, duplicate principal and overflowing amounts → `rows` Inconsistent; wrong open／row count／outstanding count totals and dropped rows → `totals` Inconsistent; consistent rows whose sum overflows → `totals` Inconsistent, no exception.
- Manifest-verified export: matching re-read equals the direct export and ignores the bound page size; a backdated member, changed label (digest), different cutoff／asOf, tampered totals, corrupt digest and other-report manifest → `Inconsistent` (500) with no content; missing manifest／re-read／headers and wrong headers → `Rejected` before any consistency check; no clock input (expiry stays with ADR-093).

myerp-test-scenarios classes were reviewed; permission, state and relation are N/A offline (no SQL, authority or source mutation). I／E levels, EXPORT permission, HTTP file response and BI Excel stay TODO for WU-BI-001a／001b.

Offline unit part (WU-BI-001a5, ADR-095): `OtherIncomeExpenseManifestExportRulesTests` (14 test cases) covers the manifest half of FI-RPT-014 for other income／expense.
- Normal: a matching re-read is byte-identical to `OtherIncomeExpenseRules.Export` (formula label escaped); bound page size 1 still exports every member; a kind-filtered manifest exports only its members.
- Boundary: an empty manifest and empty re-read export the scope, header and zero totals; there is no clock input, so a near-expiry manifest still exports (expiry stays with ADR-093).
- Error (400, checked first): missing manifest／re-read／headers in fixed order; 12 or 14 headers → OutOfRange; a null header cell → Required, even when the re-read is also inconsistent.
- Error (500, no partial file): a backdated member, a changed category label (digest only), a different cutoff／through／kind filter, a tampered net total, a wrong-sign row, a corrupt digest and an AR manifest all return `Inconsistent`; page and export report identical errors for the same re-read.

Offline unit part (WU-BI-001a6, ADR-096): `FiReportProblemRulesTests` (71 test cases) covers the error-mapping U level of FI-RPT-006 and FI-RPT-014.
- Normal: valid token, issued token and empty manifest errors map to no problem. A real issue→validate round trip also maps to no problem.
- Error 400 token: malformed, tampered or bad-payload token, and any binding mismatch (filter, page size, company, actor, kind) → `FI.REPORT.TOKEN_INVALID` with only `token: ["Invalid"]`. Several mismatches still give one entry. A missing token → `token: ["Required"]`. Real tampered and other-actor tokens are covered.
- Error 400 field: each of the 7 client filters → `COMMON.REQUEST.VALIDATION_FAILED` per field. Errors on one field are de-duplicated in input order. A client error wins over a token error and over too-large.
- Error 409: an expired or gone manifest (real `Validate` with null expiry) → `FI.REPORT.MANIFEST_EXPIRED`, no fields. Error 422: too large → `FI.REPORT.TOO_LARGE`, no fields.
- Error 500 (no field detail, internal list kept): key, clock, company, actor digest, kind, position, misplaced Expired／KeyInvalid／Mismatch, manifest／re-read／report／headers／TTL／pageNumber inputs, `Inconsistent` (which wins over client and too-large errors), and null result, list or entries. A real export without a manifest → 500, not a client error.

Offline unit part (WU-BI-001a7, ADR-097): `FiReportActorScopeRulesTests` (39 test cases) covers the actor scope digest U level of FI-RPT-006.
- Normal: 64 lowercase hex accepted by `FiReportCursorTokenRules.Issue`; deterministic; equals SHA-256 of the hash domain plus the pinned canonical text; `All` uses `*`; each kind is written by name; role and partner order or duplicates do not change the digest; extreme IDs and maximum counts (after de-duplication) are accepted.
- Change: adding／removing a partner, all↔partial, revoking or adding a role, and another actor／company／kind all change the digest; number boundaries (`{1,23}` vs `{12,3}`, role vs partner IDs) do not collide.
- Error (no digest): actor／company ≤ 0, undefined kind, missing／empty／non-positive／too many roles or partners, missing scope, `All` with a list; all errors in fixed order; `Canonical` throws on invalid input.
- Chain: an old token still validates when the same scope is recomputed in another order. It is rejected as `binding.actorScopeDigest: Mismatch` → 400 `FI.REPORT.TOKEN_INVALID` after a partner removal, a switch to all, or a role revocation.

Offline unit part (WU-BI-001a8, ADR-098): `FiReportContinuationRulesTests` (37 test cases) covers the continuation coordinator U level of FI-RPT-005／006.
- Normal: AR page 2 returns manifest rows with full-set totals and a valid token for page 3. Walking every token covers the remaining members once and stops with no token. An exactly-full last page has no token. AP detail (payable) and other income／expense pages work (with and without a next token). The same scope given in another order still continues. The token's manifest ID is loaded and carried into the next token.
- Boundary: one tick before expiry continues. At expiry → 409, with no re-read. A gone manifest → 409, with no re-read. A page beyond the last → empty page, full totals, no token.
- Token／request errors (nothing loaded): a missing or blank token → 400 `token: Required`. A tampered token or another key → 400 `token: Invalid`. A changed filter → 400 `FI.REPORT.TOKEN_INVALID`. An invalid client filter → 400 `COMMON.REQUEST.VALIDATION_FAILED` per field.
- Permission: partner removed, switch to all partners, role revoked, or another actor → 400 token invalid, with nothing loaded.
- Server faults (500, no field detail): short key, default clock, invalid actor scope (internal details only), company ≤ 0, wrong report family for either entry, undefined kind, null inputs.
- Inconsistency (500, no page or token): a loaded manifest for another binding, or a token cutoff that differs from the manifest (no re-read). A re-read with a late row, a missing re-read, or another-income re-read with a changed amount. Repeated calls are deterministic and leave the manifest unchanged.

Offline unit part (WU-BI-001a9, ADR-099): `FiReportContinuationRulesTests.First.cs` (28 test cases; class total 65) covers the first-page coordinator U level of FI-RPT-005／006.
- Normal: AR page 1 saves a manifest (rebuilt binding, all members, `CreatedAt`／`ExpiresAt` from the injected clock and TTL) and returns a valid page-2 token holding the saved ID. The first token walks every `ContinueArAp` page, covering all members once. AP (payable) and other income／expense first pages work, and the other-income first token continues to its last row. TTL 1 and 60 minutes are accepted. Repeated first pages are deterministic.
- Boundary／partial: a single page still saves the manifest and has no token; an empty report gives an empty page with zero totals and no token; more than 10,000 rows → 422 `FI.REPORT.TOO_LARGE` with nothing saved.
- Client errors (400, nothing read or saved): page size, currency and partner per field; an other-income filter on AR → `from: NotAllowed`; `through` before `from` → `through: OutOfRange`.
- Server faults (500, nothing read): a token on a first-page request, a short key, a default clock, TTL 0／59 s／3601 s, invalid actor scope, company ≤ 0, wrong family or undefined kind, null inputs (all missing callbacks listed).
- Read／save faults (500, no page or token): a missing read, a read for another scope or with wrong totals (nothing saved); a save returning null, 0 or a negative ID.
- Permission: not applicable here (authorization stays with the endpoint; scope changes on continuation are covered above).

Offline unit part (WU-BI-001a10, ADR-100): `FiReportContinuationRulesTests.Read.cs` (21 test cases; class total 86) covers the single-entry dispatch U level of FI-RPT-005／006.
- Normal: no token → the same page and token as `FirstArAp`, one read and one save, no load or re-read. A token → the same page and token as `ContinueArAp`, one load and one re-read, no read or save. AR (3 pages) and other income／expense (2 pages) are walked through the single entry with one read and one save in total, covering every member once. A single page has no token and is never continued.
- Boundary: an empty or blank token goes to the continuation → 400 `token: Required` with no I/O (never a new first page).
- Errors keep their mapping: a first-page filter error → 400 with no I/O; a continuation at manifest expiry → 409 with no re-read; a first-page save returning null → 500 with no page and no continuation I/O.
- Server faults (500, no I/O): each of the four callbacks missing, on both the first and the continuation path (8 cases); null request, actor and all callbacks listed together; wrong report family on both paths.
- Permission: not applicable here (authorization stays with the endpoint).

Offline unit part (WU-BI-001a11, ADR-101): `FiReportContinuationRulesTests.Export.cs` (27 test cases; class total 113) covers the frozen-export coordinator U level of FI-RPT-014.
- Normal: a page-2 token exports all 5 AR members (same content as ADR-095 `ExportArAp`, ignoring page size 2), with one load and one re-read. A last-page token (page size 1, page 5) still exports all 5. Other income／expense exports all 3. A token from the single-entry first page exports through the saved manifest, with no new read or save.
- Boundary: one tick before expiry succeeds; at expiry → 409 with no re-read; a gone manifest → 409 with no re-read.
- Token／client errors (400 `FI.REPORT.TOKEN_INVALID`, nothing loaded): null, empty, blank or malformed token; a changed filter; a changed actor scope; a different key.
- Server faults (500, no I/O): null request, actor and callbacks listed together; headers null, one short, one extra, or with a null entry; AR headers on the other-income export; wrong report family; invalid actor scope.
- Stored／re-read disagreement (500, no content): manifest with another cutoff or binding (no re-read); changed re-read; missing re-read. A re-read exception propagates.
- Permission: not applicable here (EXPORT permission stays with the endpoint).

Offline unit part (WU-BI-001a12, ADR-102): `FiReportContinuationRulesTests.ExportToken.cs` (13 test cases; class total 126) and `FiReportCursorTokenRulesTests.Purpose.cs` (`FiReportCursorTokenPurposeTests`, 10 cases) cover the export-only first-page token. `AssertProblem` now also requires `ExportToken` to be null for every problem result.
- Normal: a single-page AR first page (page size 5) has an export token at `(cutoff, 88, 1)` and no next token. That token exports all 5 rows from the saved manifest, with no new read or save. A multi-page first page has both tokens; they differ, and the export token exports all 5 rows. Other income／expense (page size 3) exports all 3. The single-entry first page returns the same export token as `First*`; a continuation through the entry returns none. A repeated first page gives the same export token.
- Boundary: an empty report still gets an export token, and the export has 0 rows. Export token purpose: only page 1 can be issued (pages 0, 2 and 3 → `position.pageNumber:OutOfRange`). Continuation tokens still reject page 1, and the default purpose issues byte-identical ADR-093 tokens.
- Token／client errors (400 `FI.REPORT.TOKEN_INVALID`, nothing loaded): an export token given to `Continue*` or to `Read*` with a token; an export token with a changed filter or actor scope. An export token is reported as `token.signature:Tampered` under the continuation purpose, and the reverse also holds. A forged page-2 payload with a valid export MAC is `token.payload:Malformed`.
- Expiry／stored disagreement: an export token at manifest expiry → 409 with no re-read; a stored manifest with another cutoff → 500 with no re-read.
- Server faults: an undefined purpose → `key.purpose:KeyInvalid` (Misconfigured, 500) on issue and validate; a failed first page (save returns no ID) has no export token.
- Permission: not applicable here.

Traceability: REQ_F4115.13.1–3 → BR-FI-130–131, ADR-102 → FI-RPT-014 (`FiReportContinuationRulesTests.ExportToken.cs` and `FiReportCursorTokenRulesTests.Purpose.cs` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-101 → FI-RPT-014 (`FiReportContinuationRulesTests.Export.cs` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-100 → FI-RPT-005／006 (`FiReportContinuationRulesTests.Read.cs` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-099 → FI-RPT-005／006 (`FiReportContinuationRulesTests.First.cs` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-098 → FI-RPT-005／006 (`FiReportContinuationRulesTests` for U). REQ_F4115.13.1–3 → BR-FI-131, ADR-097 → FI-RPT-006 (`FiReportActorScopeRulesTests` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-096 → FI-RPT-006／014 (`FiReportProblemRulesTests` for U). REQ_F4115.13.1–3 → BR-FI-130, ADR-095 → FI-RPT-005／006／014 (`ArApDetailExportRulesTests` and `OtherIncomeExpenseManifestExportRulesTests` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-094 → FI-RPT-005／006 (`FiReportManifestRulesTests` for U). REQ_F4115.13.1–3 → BR-FI-130–131, ADR-093 → FI-RPT-006 (`FiReportCursorTokenRulesTests` for U). REQ_F4115.13.1–2 → BR-FI-124–128,131–132, ADR-091 → FI-RPT-001–2,004–13,015 (`ArApDetailAsOfRulesTests` for U); REQ_F4115.13.3 → BR-FI-124,129–132, ADR-092 → FI-RPT-003–15 (`OtherIncomeExpenseRulesTests` for U). Implementation remains dependent on FI Posted source migrations and real SQL.

## WU-FI-015d month/year close scenarios (design; product tests TODO)

U=unit, I=real SQL plus authorized HTTP, E=Playwright. Implementation begins with failing U/I tests after FI sources and SQL are available; no executable product test is claimed here. Every E case asserts translated screen message/severity/counts and a fresh FI status/source/journal read with matching revision and cutoff. All scenario classes in `myerp-test-scenarios` are covered.

| ID | Class | Scenario and assertion | Level | Requirement | Status |
|---|---|---|---|---|---|
| FI-CLOSE-001 | Normal | Complete, balanced source manifest closes an empty or active month exactly once with state, reviewer, cutoff and audit. | U,I,E | REQ_F4115.20.1–2 | TODO |
| FI-CLOSE-002 | Normal | Approved adjustment posts one balanced immutable GL source before close; Draft/Rejected have zero effect. | U,I,E | REQ_F4115.20.3 | TODO |
| FI-CLOSE-003 | Normal | Gapless Closed months and reconciled annual sources produce exact retained-earnings and next-year carry-forward journals atomically. | U,I,E | REQ_F4115.20.4 | TODO |
| FI-CLOSE-004 | Normal | Reviewed reopen links reason, compensation, prior revision and new Open state; reclose creates another revision. | I,E | REQ_F4115.20.5 | TODO |
| FI-CLOSE-005 | Boundary | Inclusive first/last day, December/January, leap day and policy-defined fiscal year assign every date exactly once. | U,I | REQ_F4115.20.1–4 | TODO |
| FI-CLOSE-006 | Boundary | Zero-source complete period may close with zero counts; missing provider remains blocked even when GL has zero rows. | I,E | REQ_F4115.20.1–2 | TODO |
| FI-CLOSE-007 | Boundary | Empty reason/evidence, maximum field length, invalid date, zero/negative amount, fifth decimal and checked total overflow fail by field/source. | U,I,E | REQ_F4115.20.3,20.5 | TODO |
| FI-CLOSE-008 | Boundary | First/last required fiscal period, non-12-month policy, gap/overlap and absent next Open year have explicit eligibility results. | U,I | REQ_F4115.20.4 | TODO |
| FI-CLOSE-009 | Duplicate/conflict | Two SQL connections close same month/year: one committed revision and set of journals, other unchanged or 409. | I | REQ_F4115.20.2,20.4 | TODO |
| FI-CLOSE-010 | Duplicate/conflict | Identical permanent source replay is changed=false with no new audit/journal; changed payload or soft-deleted key is 409. | I,E | REQ_F4115.20.3–5 | TODO |
| FI-CLOSE-011 | Duplicate/conflict | Backdated/out-of-order source commits after preview: stale manifest is 409, refreshed preview names new source. | I,E | REQ_F4115.20.1–2 | TODO |
| FI-CLOSE-012 | Duplicate/conflict | Concurrent post and close under documented lock order cannot commit a source into Closed period or deadlock indefinitely. | I | REQ_F4115.20.2–3 | TODO |
| FI-CLOSE-013 | Partial result | One pending SD/PUR/FI source, missing journal, cash/AR/AP/asset/FX/tax difference or unknown in-flight posting blocks whole close with each reason. | I,E | REQ_F4115.20.1–2 | TODO |
| FI-CLOSE-014 | Partial result | All blocked, some waived and zero candidates show exact complete/blocked/waived counts; no false close success. | I,E | REQ_F4115.20.1–2,20.6 | TODO |
| FI-CLOSE-015 | Partial result | Injected source, journal, carry-forward, state or audit failure rolls back entire month/year decision and exposes no partial Posted source. | I,E | REQ_F4115.20.2–4 | TODO |
| FI-CLOSE-016 | Permission | Anonymous 401; missing each VIEW/CLOSE/REOPEN/ADJUSTMENT/EXPORT permission 403; actor cannot approve own close. | I,E | REQ_F4115.20.1–6 | TODO |
| FI-CLOSE-017 | Permission | Forged company and SYS out-of-scope period, source or reviewer identity are hidden as 404; page token never conveys authority. | I,E | REQ_F4115.20.1–6 | TODO |
| FI-CLOSE-018 | State | Closed/Closing/Reopening periods reject all new or backdated posting; Posted journal remains immutable and readable. | I,E | REQ_F4115.20.2–5 | TODO |
| FI-CLOSE-019 | State | Cannot close month before earlier month or year before final month; reopen proceeds year then latest month backwards. | I,E | REQ_F4115.20.2,20.4–5 | TODO |
| FI-CLOSE-020 | State | Preview/read/export leaves period, journal, workflow and audit unchanged; timeout does not claim Closed until committed lookup. | I,E | REQ_F4115.20.1,20.6 | TODO |
| FI-CLOSE-021 | Relation | Filed tax return, approved bank reconciliation or BI export neither closes GL nor permits reopening without linked supersession/dependency decision. | I,E | REQ_F4115.20.1,20.5 | TODO |
| FI-CLOSE-022 | Relation | Inactive/deleted MD account or stale mapping blocks new adjustment, while historical account snapshot and Posted journal remain readable. | I | REQ_F4115.20.3,20.6 | TODO |
| FI-CLOSE-023 | Reconciliation | AR/AP, cash, asset, FX and tax-to-GL totals each match Posted sources; duplicate/missing/wrong-period legs name IDs and block close. | U,I,E | REQ_F4115.20.1–2 | TODO |
| FI-CLOSE-024 | Error | 400/409/422/500 with traceId, timeout/network interruption have distinct three-language messages and fresh committed lookup. | I,E | REQ_F4115.20.1–6 | TODO |
| FI-CLOSE-025 | Error | Expired/tampered/mismatched readiness or pagination token and revoked authority fail without silently refreshing the cutoff. | U,I,E | REQ_F4115.20.1–2,20.6 | TODO |
| FI-CLOSE-026 | Database/audit | Real SQL proves unique source/revision, nonoverlapping dates, indexed FI FKs, immutable history, lock order, reversible migration and audit. | I | REQ_F4115.20.1–6 | TODO |
| FI-CLOSE-027 | UI | Three languages/light/dark normal, empty, search-empty, validation, blocked, success, unchanged and unknown states match fresh saved data. | E | REQ_F4115.20.1–6 | TODO |
| FI-CLOSE-028 | File | Export exact frozen revision/totals with formula-safe text and no partial file; empty export includes header/zero counts. | I,E | REQ_F4115.20.6 | TODO |
| FI-CLOSE-029 | File | Upload is not applicable: this slice accepts no file import, so empty/malformed/oversize/wrong-encoding input cannot reach a close endpoint. | I | REQ_F4115.20.1–6 | N/A import |
| FI-CLOSE-030 | History | Pagination/export keep same order, revision and source links after later postings; superseded revision remains visible to authorized actor. | I,E | REQ_F4115.20.6 | TODO |

Traceability: REQ_F4115.20.1–2 → BR-FI-133–136,141–144 → FI-CLOSE-001,005–6,008–9,011–20,023–27; 20.3 → BR-FI-137,139,142,144 → 002,007,010,012,015–18,022,024,026; 20.4 → BR-FI-138–139 → 003,008–10,015,019,026; 20.5 → BR-FI-140–143 → 004,007,010,016–21,024; 20.6 → BR-FI-141–144 → 014,016–17,020,024–30. All product tests remain TODO.

### WU-FI-004a2g SQL period creation (2026-11-05T11:31:16+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-CREATE-001 | Normal | Create Open period, then adjacent Closed period; saved status, version and row count match. | I | REQ_F4115.10.1 | PASS |
| FI-GL-CREATE-002 | Boundary | Two periods sharing an endpoint conflict; next day is allowed. Reversed range writes nothing. | I | REQ_F4115.10.1 | PASS |
| FI-GL-CREATE-003 | Duplicate/conflict | Every creation reads company periods while holding transaction-owned company applock; two connections released by one barrier yield exactly one Allowed and one Overlap with one saved row; while another company's applock is held open, a different company still creates within 5 s (WU-FI-004a2h). | I | REQ_F4115.10.1 | PASS |
| FI-GL-CREATE-004 | Partial result | One create is atomic; rejected create writes zero rows. Batch partial/all skipped is inapplicable. | I | REQ_F4115.10.1 | PASS |
| FI-GL-CREATE-005 | Permission | Company context mismatch is rejected before SQL. Actor permissions and SYS scope require 004b HTTP. | I,E | REQ_F4115.10.1 | I PASS; E TODO |
| FI-GL-CREATE-006 | State | Both Open and Closed save; update/close/reopen remain 004a2/004b. | I | REQ_F4115.10.1 | PASS |
| FI-GL-CREATE-007 | Relation | Creation has no Posted journal dependency; later update/delete read real saved Posted dates under the company lock (FI-GL-MUTATE-007). | I | REQ_F4115.10.1 | PASS in mutation tests |
| FI-GL-CREATE-008 | Error | Invalid range and overlap have distinct service decisions. HTTP 400/409/422/500, timeout and translated UI remain 004b/004c. | I,E | REQ_F4115.10.1 | I PASS; E TODO |
| FI-GL-CREATE-009 | File | Period creation has no file input. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2i SQL period update and delete (2026-11-05T12:27:53+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-MUTATE-001 | Normal | A state/date update retains a Posted endpoint, increments version and saves Closed; empty period deletes. | I | REQ_F4115.10.1 | PASS |
| FI-GL-MUTATE-002 | Boundary | Shortening a period by one day to exclude a saved Posted endpoint is rejected; unchanged request retains version. Leap-day and year boundary are covered by pure FI-GL-MOVE tests; broader SQL date matrix remains TODO. | U,I | REQ_F4115.10.1 | PASS for Posted endpoint and no-op; broader SQL TODO |
| FI-GL-MUTATE-003 | Duplicate/conflict | A stale update or delete returns StaleVersion; simultaneous update/delete and overlap race remain TODO. | I | REQ_F4115.10.1 | PASS for stale version; races TODO |
| FI-GL-MUTATE-004 | Partial result | Each write is atomic; rejected changes leave the saved row unchanged. Batch partial/all-skipped/all-failed and zero-row results are inapplicable. | I | REQ_F4115.10.1 | PASS |
| FI-GL-MUTATE-005 | Permission | Wrong company context is rejected; authorized HTTP and SYS data scope remain WU-FI-004b. | I,E | REQ_F4115.10.1 | I PASS; E TODO |
| FI-GL-MUTATE-006 | State | Open-to-Closed state-only change saves; Posted history remains immutable. Close/reopen HTTP semantics remain WU-FI-004b. | I,E | REQ_F4115.10.1 | I PASS; E TODO |
| FI-GL-MUTATE-007 | Relation | Real saved Posted journal business date blocks exclusion and deletion; an empty adjacent period deletes. | I | REQ_F4115.10.1 | PASS |
| FI-GL-MUTATE-008 | Error | Service distinguishes excluded Posted date, contained journal, stale version and identity mismatch. HTTP 400/409/422/500, timeout and translated UI remain WU-FI-004b/c. | I,E | REQ_F4115.10.1 | I PASS; E TODO |
| FI-GL-MUTATE-009 | File | Period update and delete accept no file. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a2j concurrent period mutations (2026-11-05T15:59:23+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-RACE-001 | Normal | Two connections start updates against one saved version; one change commits, the other reports stale version, and the saved row has version 2. | I | REQ_F4115.10.1 | PASS 2/2 targeted suite |
| FI-GL-RACE-002 | Boundary | The saved update may extend the start date across a year boundary; endpoint adjacency and rollback after rejected overlap still require SQL tests in 004a2. | I | REQ_F4115.10.1 | Year boundary PASS; adjacency/rollback TODO |
| FI-GL-RACE-003 | Duplicate/conflict | A simultaneous update and delete cannot both commit: a surviving row has version 2 and the competing writer is stale, or the deleted row makes the updater fail identity. | I | REQ_F4115.10.1 | PASS 2/2 targeted suite |
| FI-GL-RACE-004 | Partial result | Exactly one of the two writes commits; no partial batch result exists for a single period write. | I | REQ_F4115.10.1 | PASS |
| FI-GL-RACE-005 | Permission | Company identity remains checked by the service; actor permission and SYS data scope belong to 004b. | I,E | REQ_F4115.10.1 | Service PASS; HTTP TODO |
| FI-GL-RACE-006 | State | The update/delete race uses an empty Closed period; Posted concurrency with posting needs the shared lock in 004a3. | I | REQ_F4115.10.1 | Closed PASS; posting TODO |
| FI-GL-RACE-007 | Relation | A deleted period has no Posted references; concurrent posting against that period cannot be accepted until 004a3 shares its lock. | I | REQ_F4115.10.1 | Posting TODO |
| FI-GL-RACE-008 | Error | Loser gets StaleVersion or IdentityMismatch; an unrelated 15-second SQL applock timeout was observed in the wider class run. HTTP mapping belongs to 004b. | I,E | REQ_F4115.10.1 | Decision PASS; full class/HTTP TODO |
| FI-GL-RACE-009 | File | No file is accepted by period mutation. | — | REQ_F4115.10.1 | N/A |

### WU-FI-004a3m whole posting preflight composition (2026-11-05T21:07:20+08:00)

U=offline unit; this gate receives caller-supplied snapshots. It cannot replace the SQL transaction's authoritative reads or constitute a Posted journal.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-GATE-001 | Normal | Valid saved source, base currency, complete balanced draft, one Open period and fresh MD accounts/mapping return its period ID. | U | REQ_F4115.10.1, REQ_F4115.10.2 | PASS |
| FI-GL-GATE-002 | Boundary | Leap-day endpoint is inclusive; missing or Closed period and malformed source expose no period ID. SQL boundary cases remain FI-GL-004/016. | U,I | REQ_F4115.10.1, REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-GATE-003 | Duplicate/conflict | A changed mapping or account version/name rejects the whole draft. Permanent source replay and two-connection conflicts remain FI-GL-006/010. | U,I | REQ_F4115.10.2, REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-GATE-004 | Partial result | Header or draft rejection never returns an accepted period; no partial line, skipped line or batch result exists. | U | REQ_F4115.10.2 | PASS |
| FI-GL-GATE-005 | Permission | Foreign company rejects; actor permission and SYS scope remain FI-GL-013/014. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-GATE-006 | State | Closed period rejects, even when accounts are current. Posted immutability and period state races remain FI-GL-015/016. | U,I | REQ_F4115.10.1, REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-GATE-007 | Relation | Missing fresh account results reject; MD account usage and durable snapshots remain FI-GL-017/018. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-GATE-008 | Error | Header and draft rejection report distinct reasons, with one-based changed account line; HTTP 400/409/422/500/timeout and translated UI remain FI-GL-019/020. | U,I,E | REQ_F4115.10.2 | U PASS; I/E TODO |
| FI-GL-GATE-009 | File | Posting preflight takes no file. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.1–2 → BR-FI-023/025–027/029 → FI-GL-GATE-001–009 → `GlPostingPreflightRulesTests`. SQL posting acceptance remains FI-GL-001–024.

### WU-FI-004a3n source replay and posting decision (2026-11-05T21:14:40+08:00)

U=offline unit. `Ready` is permission to attempt the SQL writer only after its own authority and lock checks; it is not a Posted result.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-DECIDE-001 | Normal | New canonical source with complete current preflight returns `Ready` and one period ID. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-DECIDE-002 | Boundary | Missing period or changed mapping rejects a new source without period ID; leap day is covered by the existing gate. | U,I | REQ_F4115.10.1, REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-DECIDE-003 | Duplicate/conflict | Exact committed receipt returns `Unchanged` with its journal ID despite later period/mapping change; changed version/fingerprint or saved identity rejects without leaking the ID. Two-connection lock remains SQL work. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-DECIDE-004 | Partial result | Decision returns either one existing journal ID, one new period ID, or neither; no partial lines or batch/skipped result exists. | U,I | REQ_F4115.10.2, REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-DECIDE-005 | Permission | Foreign company cannot obtain the replay journal ID; actor and SYS scope remain authorized HTTP work. | U,I,E | REQ_F4115.10.2, REQ_F4115.10.3 | U PASS; I/E TODO |
| FI-GL-DECIDE-006 | State | A committed replay remains unchanged even if its period later closes; Posted immutability and fresh transaction reads remain SQL work. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-DECIDE-007 | Relation | Invalid saved receipt and stale mapping reject; MD usage protection and durable account snapshots remain FI-GL-017/018. | U,I | REQ_F4115.10.2, REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-DECIDE-008 | Error | Invalid source, malformed receipt and fingerprint/version conflict return distinct statuses; HTTP 400/409/422/500/timeout and translated UI remain 004b/c. | U,I,E | REQ_F4115.10.2, REQ_F4115.10.3 | U PASS; I/E TODO |
| FI-GL-DECIDE-009 | File | This decision accepts no file. | — | REQ_F4115.10.2, REQ_F4115.10.3 | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-025–029 → FI-GL-DECIDE-001–009 → `GlPostingDecisionRulesTests`; durable SQL acceptance remains FI-GL-001–024.

### WU-FI-004a3p persisted line account snapshot (2026-11-06T02:53:12+08:00)

I=real SQL (`myerp_test`, recreated by fixture). Schema-only slice; no writer, HTTP or UI.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SNAP-001 | Normal | A valid line saves account name, account version and mapping version; reading it back returns the saved values. | I | REQ_F4115.10.2, REQ_F4115.10.3 | I PASS |
| FI-GL-SNAP-002 | Boundary | 200-character Unicode name saves; 201 characters is rejected by SQL, never truncated. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-SNAP-003 | Boundary | Empty or whitespace name, zero/negative account version and zero mapping version are rejected by `ck_gl_journal_line_account_snapshot`. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-SNAP-004 | Duplicate/conflict | Not applicable to columns; repeated-account consistency is FI-GL-DECIDE/recheck offline and line `(journal_id, sequence)` uniqueness is FI-GL-SCHEMA. | — | REQ_F4115.10.2 | N/A |
| FI-GL-SNAP-005 | Partial result | Not applicable: a schema rejection fails the single insert; whole-journal atomicity remains FI-GL-011. | — | REQ_F4115.10.2 | N/A |
| FI-GL-SNAP-006 | Permission | Not applicable: no endpoint; FI-GL-013/014 remain. | — | REQ_F4115.10.3 | N/A |
| FI-GL-SNAP-007 | State | Migration Up/Down/Up applied on `myerp`; no legacy rows are backfilled (defaults violate the check). | I | REQ_F4115.10.2 | PASS (EF database update) |
| FI-GL-SNAP-008 | Relation | Columns, nvarchar(200)/int NOT NULL types and check constraint exist; MD remains scalar with no FK. Later MD rename not rewriting saved lines remains FI-GL-018 with the writer. | I | REQ_F4115.10.2, REQ_F4115.10.3 | I PASS |
| FI-GL-SNAP-009 | Error / File | No API or file in this slice. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-027 → ADR-089 → REQ_DS43.98 v1.1 → `FinanceJournalSchemaTests.LineKeepsPermanentAccountNameAndVersionSnapshot` / `PermanentKeyIsUniqueAndPostedDateCanBeReadWithinPeriod`.

### WU-FI-004a3r posting write plan (2026-11-06T08:33:24+08:00)

U=offline unit. The plan only lists the rows to insert; SQL insert, locks, rollback and audit remain FI-GL-001–024.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-PLAN-001 | Normal | `Ready` decision with an allowed draft yields one source key, one journal (period, date, currency, totals) and ordered lines that keep the account name/version and mapping-version snapshots. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-PLAN-002 | Boundary | Source version `int.MaxValue` is kept; `int.MaxValue + 1` and 0 are rejected; currency must be three upper-case letters; one-line draft is rejected. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-PLAN-003 | Duplicate/conflict | Repeated account legs stay separate rows with their own sequence; replay `Unchanged`/conflict decisions produce no rows. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-PLAN-004 | Partial result | Any rejection returns no source key, journal or line (no valid prefix); mutated draft totals, null/out-of-order/gapped sequence reject whole. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-PLAN-005 | Permission | A foreign or non-positive company is rejected before rows exist; actor and SYS scope remain 004b HTTP work. | U,E | REQ_F4115.10.3 | U PASS; E TODO |
| FI-GL-PLAN-006 | State | Only `Ready` with a positive period ID and no journal ID is writable; the plan leaves IDs, audit and version unset for the interceptor. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-PLAN-007 | Relation | `SourceKeyId`/`JournalId` stay 0 until the writer inserts parents; returned rows are fresh instances per call. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-PLAN-008 | Error | `NotReady`, `InvalidInput` and `InvalidDraft` are distinct; HTTP mapping remains 004b. | U,E | REQ_F4115.10.2 | U PASS; E TODO |
| FI-GL-PLAN-009 | File | No file input. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-026/027/029 → FI-GL-PLAN-001–009 → `GlPostingWritePlanRulesTests`; durable SQL acceptance remains FI-GL-001–024.

### WU-FI-004a3s posting outcome mapping (2026-11-06T08:40:41+08:00)

U=offline unit. HTTP ProblemDetails, translated UI messages and SQL commit remain 004b / FI-GL-001–024.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-OUT-001 | Normal | `Committed(55)` is `Posted`, `changed=true`, 200, writes audit; `Ready` + plan `Ready` is `ProceedToWrite` with no changed flag, status or audit. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-OUT-002 | Boundary | `Committed(0/-1)`, `Unchanged` with missing/0 journal ID and `Ready` with missing/0 period or a journal ID are 500 faults even with a `Ready` plan. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-OUT-003 | Duplicate/conflict | Exact replay is `Unchanged`, `changed=false`, 200, saved journal, no audit; version/fingerprint conflict 409 `SOURCE_CONFLICT`; mapping/account drift 409 with line. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-OUT-004 | Partial result | Every rejection or fault has `changed=false`, no audit and no journal ID (no partial posting claim). | U | REQ_F4115.10.2 | U PASS |
| FI-GL-OUT-005 | Permission | Foreign-company source maps to 404 `SOURCE_NOT_FOUND` (hidden); actor permission/SYS scope are 004b. | U,E | REQ_F4115.10.3 | U PASS; E TODO |
| FI-GL-OUT-006 | State | Missing/Closed/ambiguous period and invalid account/currency/balance are 422 with the line where known. | U,I | REQ_F4115.10.1 | U PASS; I TODO |
| FI-GL-OUT-007 | Relation | Committed lookup identity mismatch and malformed saved receipt are 500 faults, never replays. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-OUT-008 | Error | Every non-Allowed header/draft status maps to a 4xx/5xx code; malformed decisions/plans are 500; all codes match `{PREFIX}.{RESOURCE}.{REASON}` and are distinct. 500 traceId and translated UI text remain 004b. | U,E | REQ_F4115.10.2 | U PASS; E TODO |
| FI-GL-OUT-009 | File | No file input. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.1–3 → BR-FI-028/029/030 → FI-GL-OUT-001–009 → `GlPostingOutcomeRulesTests`.

### WU-FI-004a3t posting timeout resolution (2026-11-06T08:46:57+08:00)

U=offline unit. Real SQL timeout/retry with an in-flight writer remains WU-FI-004a3 / FI-GL-008–010.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-TMO-001 | Normal | Completed lookup with no committed key → `RetryPosting` with no outcome; caller reruns the full locked posting path. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-TMO-002 | Duplicate | Same version/fingerprint committed → `Unchanged` 200, `changed=false`, saved journal ID, no audit. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-TMO-003 | Conflict | Different version or fingerprint → 409 `SOURCE_CONFLICT`. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-TMO-004 | Error | Lookup not completed → 503 `RESULT_UNKNOWN` even if a row was supplied; malformed receipt or identity mismatch → 500. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-TMO-005 | Boundary/permission | Company ≤ 0 → 400; foreign company → 404; non-canonical module, version 0 or > int.MaxValue → 400; null candidate → 500; all checked before the lookup flag. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-TMO-006 | Partial result | Only an empty completed lookup permits retry; no resolution ever reports `Posted`, `changed=true` or audit. | U | REQ_F4115.10.2 | U PASS |

Traceability: REQ_F4115.10.3 → BR-FI-028 → FI-GL-TMO-001–006 → `GlPostingTimeoutRulesTests`.

### WU-FI-004a3u posting SQL failure classification and retry budget (2026-11-06T08:53:21+08:00)

U=offline unit. Real SQL deadlock / lock-timeout / unique-violation retries remain WU-FI-004a3 / FI-GL-008–010.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-FAIL-001 | Normal | Deadlock 1205 or lock timeout 1222 before commit with attempts remaining → `RetryPosting` (whole transaction rerun). | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-FAIL-002 | Boundary | Attempts = max (3 default, 1, 5, 10) → 503 `RETRY_EXHAUSTED`; max−1 → retry; budget shared with `RetryOrExhausted` after a timeout resolution. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-FAIL-003 | Partial result | Any failure during commit, lost connection, command timeout −2 or transport error → `ResolveFromCommitted`, even when the budget is spent. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-FAIL-004 | Duplicate | Unique violation 2601/2627 before commit → `ResolveFromCommitted` (replay or 409 via 004a3t), never a raw error. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-FAIL-005 | Error | Null (non-SQL), 0, 547, 8115, 50000 before commit → 500 `WRITE_FAILED`, no retry. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-FAIL-006 | Error | Missing failure, undefined phase, attempts ≤ 0, max ≤ 0 or > 10 → 500 `INVALID_DECISION`, checked before classification. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-FAIL-007 | Partial result | Exhaustive matrix (phases × numbers × connection flag × attempts 1–4): no result is success, `changed=true` or carries a journal ID. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-FAIL-008 | Permission | No user input; classification runs after the authorized posting path. | — | REQ_F4115.10.3 | N/A |

Traceability: REQ_F4115.10.3 → BR-FI-028 → FI-GL-FAIL-001–008 → `GlPostingFailureRulesTests`.

### WU-FI-004a3v GL posting error translations (2026-11-06T09:02:10+08:00)

A=ArchitectureTests (file/reflection), F=frontend Vitest. No posting screen exists yet; screenshot UX review of these messages belongs to WU-FI-004c.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-I18N-001 | Normal | Every `GlPostingErrors` constant has a non-empty message under `errors.FI.GL_POSTING` in en, zh-Hans and zh-Hant; no extra keys; no raw code in text. | A,F | REQ_F4115.10.3 | A PASS; F PASS |
| FI-GL-I18N-002 | Normal | Chinese messages are not English copies. | A | REQ_F4115.10.3 | A PASS |
| FI-GL-I18N-003 | Duplicate | Frontend whitelist `gl-posting-errors.ts` equals the backend constants (22), no duplicates. | A,F | REQ_F4115.10.3 | A PASS; F PASS |
| FI-GL-I18N-004 | Error | 409/422/500/503 known codes → `errors.<code>`; unknown code, missing body → `errors.http.unknown`; status 0 → network; 429 → rate limited; plain 400 → validation. | F | REQ_F4115.10.3 | F PASS |
| FI-GL-I18N-005 | Partial result | Uncertain-commit codes (RESULT_UNKNOWN, INVALID_SAVED_RECEIPT, SOURCE_IDENTITY_MISMATCH, INVALID_COMMIT) never say "no journal was posted" in any language; `glPostingResultUncertain` true only for them. | F | REQ_F4115.10.2 | F PASS |
| FI-GL-I18N-006 | Error | Rolled-back or rejected codes (RETRY_EXHAUSTED, WRITE_FAILED, UNBALANCED, MAPPING_CHANGED, ACCOUNT_CHANGED, PERIOD_CLOSED) state no journal was posted in every language. | F | REQ_F4115.10.3 | F PASS |
| FI-GL-I18N-007 | Boundary | RESULT_UNKNOWN tells the user a repeat posting never creates a duplicate journal (004a3n replay). | F | REQ_F4115.10.2 | F PASS |

Traceability: REQ_F4115.10.2–3 → BR-FI-028–030 → FI-GL-I18N-001–007 → `GlPostingErrorTranslationTests`, `gl-posting-errors.spec.ts`.

### WU-FI-004a3w GL posting writer on real SQL (2026-11-06T13:12:42+08:00)

I=real SQL (`myerp_test`, `FinancePostingWriterTests`), U=offline unit (`GlPostingFailureRulesTests`). No endpoint or UI; authority reads and outcome mapping are WU-FI-004a3x.

| ID | Category | Scenario | Level | REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-WRITE-001 | Normal | Locked transaction writes a Ready plan: source key, journal (`SourceKeyId`, period, business date, TWD, totals 120.5), lines 1–2 (`JournalId`, account snapshot, debit/credit), `CreatedBy`=7, `CreatedAt`=clock, version 1; receipt IDs match saved rows. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-WRITE-002 | Permission / Error | No transaction → `InvalidOperationException` for lock and write; transaction without locks, or with only another source's lock → refused; NotReady, null, other-company and already-written (ID set) plans → argument errors; lock for other company, invalid source ID or timeout 0 → argument errors. Nothing tracked, zero rows. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-WRITE-003 | Partial result | Line 2 violates `ck_gl_journal_line_account_snapshot` at the third insert → `DbUpdateException` 547, transaction rolled back, source key and journal not saved, nothing tracked; the same context then posts a fresh plan (1/1/2 rows). | I | REQ_F4115.10.3 | I PASS |
| FI-GL-WRITE-004 | Duplicate | Same permanent source already committed; second writer with a changed fingerprint → unique violation 2601/2627 → classified `ResolveFromCommitted`; still exactly 1 key/1 journal/2 lines with the first fingerprint. | I,U | REQ_F4115.10.2 | I PASS |
| FI-GL-WRITE-005 | Concurrency | In-flight writer holds source 505; second writer of 505 times out (300 ms) with 51021 → `RetryPosting`, transaction rolled back; same company source 506 and other company source 505 lock immediately. | I,U | REQ_F4115.10.3 | I PASS |
| FI-GL-WRITE-006 | Concurrency | Period writer's Exclusive `gl_period:{company}` lock blocks posting (51021); a posting's Shared lock blocks a period writer (applock −1). | I | REQ_F4115.10.3 | I PASS |
| FI-GL-WRITE-007 | Boundary | `SqlErrorNumber` returns null for null/non-SQL chains; source lock resource format; 51021 retry and 51022 `WRITE_FAILED` in the failure matrix (budget exhaustion → 503). | I,U | REQ_F4115.10.3 | I PASS; U PASS |

Traceability: REQ_F4115.10.2–3 → BR-FI-027/028 → FI-GL-WRITE-001–007 → `FinancePostingWriterTests`, `GlPostingFailureRulesTests`. FI-GL-FAIL-001/004 integration part is partly covered here (lock timeout, unique violation); deadlock 1205 and commit-phase timeouts remain for 004a3x.

### WU-FI-004a3q FI account usage for MD (2026-11-06T12:46:20+08:00)

I=real SQL (`myerp_test`), A=ArchitectureTests. FI implements MD.Contracts `IAccountUsage`; MD `AccountService` already asks every registered implementation. No endpoint or UI.

| ID | Category | Scenario | Level | REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-USAGE-001 | Normal | After a Posted journal references 1001/4001, both report in use; MD delete → 409 `MD.ACCOUNT.IN_USE`, balance-direction change → 409 `MD.ACCOUNT.IN_USE`, new child → 422 `MD.ACCOUNT.PARENT_IN_USE`. Rename/deactivate still allowed and the saved line name stays unchanged. | I | REQ_F4115.10.2–3 | I PASS |
| FI-GL-USAGE-002 | Boundary | Exact code match only: parent `1`, prefix `100`, longer `10011` and unused sibling `1002` are not in use; unused sibling deletes. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-USAGE-003 | Permission | Another company's Posted lines with the same code do not mark the current company's account in use (company query filter). | I | REQ_F4115.10.3 | I PASS |
| FI-GL-USAGE-004 | Error | Blank, whitespace, null or unknown code returns false without throwing. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-USAGE-005 | Relation | `ix_gl_journal_line_company_id_account_code` exists (reversible migration `Finance_GlJournalLineAccountUsageIndex`). | I | REQ_F4115.10.2 | I PASS (Up/Down/Up on `myerp`) |
| FI-GL-USAGE-006 | Relation | `FinanceModule` registers exactly one scoped `IAccountUsage` → `FinanceAccountUsage`. | A | REQ_F4115.10.3 | A PASS |
| FI-GL-USAGE-007 | Duplicate/Partial/File | Not applicable: read-only query; no batch, import or file. The query filters Status = Posted so any future non-Posted status is excluded. | — | REQ_F4115.10.2 | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-027 → ADR-039 → `FinanceAccountUsageTests`, `FinanceModuleTests.ModuleReportsPostedAccountUsageToMasterData`.

### WU-FI-004a3x2 GL posting retry loop (2026-11-06T13:23:39+08:00)

U=offline unit (`GlPostingRetryLoopTests`, scripted attempt/lookup delegates). Real SQL deadlock, unknown-commit and same-key race retries through `IGlPostingService` remain WU-FI-004a3x1 / FI-GL-008–010.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-RETRY-001 | Normal | First attempt Posted → returned as-is, one attempt, no lookup. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-RETRY-002 | Normal | 1205 / 1222 / 51021 then Posted → attempts 1,2, no lookup. | U,I | REQ_F4115.10.3 | U PASS; I TODO (004a3x1) |
| FI-GL-RETRY-003 | Boundary | Only retryable failures with max 1 / 3 / 10 → exactly max attempts, then 503 `RETRY_EXHAUSTED`. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-004 | Partial result | Commit-phase lost connection, lookup finds the same source → Unchanged 200 with the saved journal, `changed=false`, no audit, no rerun. | U,I | REQ_F4115.10.2 | U PASS; I TODO |
| FI-GL-RETRY-005 | Partial result | Timeout −2, lookup completes empty → rerun within the shared budget (Posted); on the last attempt → 503 `RETRY_EXHAUSTED`. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-006 | Duplicate | 2601 / 2627 before commit and the committed key has another fingerprint → 409 `SOURCE_CONFLICT`. | U,I | REQ_F4115.10.3 | U PASS; I TODO |
| FI-GL-RETRY-007 | Error | Lookup incomplete, returns null or throws → 503 `RESULT_UNKNOWN`, never success or a blind retry. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-008 | Error | Non-SQL (null), 547, 50000 before commit → 500 `WRITE_FAILED` after one attempt. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-009 | Error | Attempt result null, both/neither set, or `ProceedToWrite` → 500 `INVALID_DECISION`, no retry. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-010 | Boundary | Budget 0, −1, 11 → 500 `INVALID_DECISION` before any attempt. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-011 | State | Token cancelled before the first attempt or during the lookup → `OperationCanceledException` propagates; no attempt starts. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-012 | Error | Attempt delegate throws → exception propagates after exactly one call (no silent retry of unmapped errors). | U | REQ_F4115.10.3 | U PASS |
| FI-GL-RETRY-013 | State | Rejected 422, Unchanged 200 or Fault 500 from an attempt → returned unchanged, no retry. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-RETRY-014 | Partial result | Matrix of 5 failures × 4 lookups × budget 1–4: no result is Posted, ProceedToWrite, `changed=true` or audited; attempts never exceed the budget. | U | REQ_F4115.10.2 | U PASS |
|  | Permission / Relation / File | Not applicable: no user input or reference data; the loop runs after the authorized posting path and only delegates I/O. | — | - | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-028 → FI-GL-RETRY-001–014 → `GlPostingRetryLoopTests`.

### WU-FI-004a3x1a GL posting attempt orchestration (2026-11-06T13:32:11+08:00)

U=offline unit (`GlPostingAttemptRunnerTests`, scripted `IGlPostingTransactionPort` / `IGlPostingAttemptSession`). Real SQL authority reads, locks, commit and races through the SQL port remain WU-FI-004a3x1b.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-ATTEMPT-001 | Normal | New source → begin, lock, read, write, commit, dispose in order; Posted 200 `changed=true` with the written journal; plan has period 7, base currency, source identity and lines 1..2; commit gets a non-cancellable token. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-ATTEMPT-002 | Duplicate | Committed key equals the source (even with periods/mapping changed) → Unchanged 200 saved journal, no write or commit. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-ATTEMPT-003 | Duplicate | Committed key with another fingerprint or version → 409 `SOURCE_CONFLICT`, no write. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-004 | State | Authority read in the transaction: period missing / closed / ambiguous → 422; mapping version or account version changed → 409; zero writes. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-005 | Permission / Boundary | Null request or source, company 0 → 400 `INVALID_INPUT`; source of another company → 404 `SOURCE_NOT_FOUND`; non-canonical source → 400 `INVALID_SOURCE`; no transaction opened. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-006 | Partial result | 1205 on lock, 1222 on read, then success → whole attempt rerun, one plan written only on the successful attempt. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-007 | Boundary | 51021 on every attempt → 503 `RETRY_EXHAUSTED` after 3 begins, 3 disposes, no write. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-008 | Duplicate | 2627 on write → no commit; lookup of the request source finds the same key → Unchanged 200. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-ATTEMPT-009 | Partial result | Commit throws (non-SQL or lost connection) → Commit phase, lookup: empty → rerun and Posted; same key → Unchanged, no rerun. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-010 | Error | 547 on begin, 51022 on lock, non-SQL on read, 50000 on write → 500 `WRITE_FAILED`, one attempt, no commit or lookup. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-011 | Error | Port returns null session / null authority / journal ID 0 → 500 `INVALID_DECISION` / `INVALID_COMMIT`, never committed. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-012 | State | Cancellation during lock → `OperationCanceledException`, session disposed, no commit; pre-cancelled → no begin. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-ATTEMPT-013 | Error | Dispose (rollback/close) throws → the decided Posted / 422 result is kept. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-ATTEMPT-014 | Partial result | 5 failures × 5 steps with budget 1 → never Posted, ProceedToWrite, `changed=true` or audited; every opened session disposed once. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-ATTEMPT-015 | Boundary | Missing, unbalanced or empty draft → 422/500 without a plan or write. | U | REQ_F4115.10.3 | U PASS |
|  | Relation / File | Not applicable offline: MD account and FI mapping reads are port authorities verified in 004a3x1b; no file or batch. | — | - | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-027/028 → FI-GL-ATTEMPT-001–015 → `GlPostingAttemptRunnerTests`.

### WU-FI-004a3x1b1 GL posting authority assembly and connection-loss rules (2026-11-06T13:39:21+08:00)

U=offline unit (`GlPostingAuthorityRulesTests`). The SQL port that reads these rows, and SqlException severity ≥ 20 against a real server, remain WU-FI-004a3x1b2.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-AUTH-001 | Normal | Draft lines 2001/1002/2001 → MD read list `1002, 2001` (distinct, ordinal-sorted); authority accounts in draft order with the repeated code repeated; decision Ready. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-AUTH-002 | Duplicate | Committed row maps to the canonical `GlCommittedSource` (journal 501): same source → Unchanged 501; other fingerprint → ReplayRejected Conflict. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-AUTH-003 | Error | Committed source key with journal null / 0 / negative → null (runner 500 `INVALID_DECISION`, no write). | U | REQ_F4115.10.3 | U PASS |
| FI-GL-AUTH-004 | Permission | Source key, period or account of another company, or company ≤ 0 → null (query-filter breach, no write). | U | REQ_F4115.10.3 | U PASS |
| FI-GL-AUTH-005 | Relation | Account read as missing (null value) → null entry at each of its lines; decision PostingRejected, no plan. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-AUTH-006 | Error | Account map null, a draft code not read, a code differing only by case under an ignore-case map, an account whose code differs, or null periods → null. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-AUTH-007 | Boundary | Null or empty draft → no MD read, empty account list (account map may be null); decision is not Ready. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-AUTH-008 | State | Closed period, other base currency, newer mapping version and empty period list pass through unchanged; the decision rejects them (not the assembler). | U | REQ_F4115.10.3 | U PASS |
| FI-GL-CONN-001 | Error | `IOException` / `SocketException` directly or nested in the inner-exception chain on an Open connection → connection lost. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-CONN-002 | Error | Connection Broken or Closed after the failure → lost, for any exception or none. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-CONN-003 | Error | `InvalidOperationException` / `ArgumentException` / none on Open, `TimeoutException` on Executing → not lost (SQL number decides). | U | REQ_F4115.10.3 | U PASS |
|  | Partial result / File | Not applicable: one authority per attempt, no batch or file. | — | - | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-027/028 → FI-GL-AUTH-001–008, FI-GL-CONN-001–003 → `GlPostingAuthorityRulesTests`.

### WU-FI-004a3x1b2a GL posting service composition (2026-11-06T13:45:54+08:00)

U=offline unit (`GlPostingServiceTests`, scripted port). Real SQL acceptance of the same paths (first post, replay, conflict, closed period, cross-company, concurrent same key, deadlock) remains WU-FI-004a3x1b2b.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SVC-001 | Normal | Current company 3, request company 3 → begin → lock → read → write → commit → dispose; Posted 200 `changed=true`, journal 501, audit. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-SVC-002 | Permission | Request (and/or source) of company 4 while current company is 3 → 404 `SOURCE_NOT_FOUND`, port never called. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-SVC-003 | Permission | No company context (null) or invalid context 0 / −3 → 404 fail closed, port never called. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-SVC-004 | Boundary | Null request, null source, company 0, blank fingerprint → 400 whatever the company context; no transaction. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-SVC-005 | Error | 1205 on first write then success → Posted after 2 attempts, 1 commit; 1205 three times → 503 `RETRY_EXHAUSTED`, 3 attempts, no commit. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-SVC-006 | Error | Caller token already cancelled → OperationCanceledException, port never called. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-SVC-007 | Relation | Null port or company context → ArgumentNullException; `GlPostingService` implements `IGlPostingService` in FI Application. | U | REQ_F4115.10.2 | U PASS |
|  | Duplicate / State / Partial result / File | Replay, conflict and period state are decided by the runner (FI-GL-ATTEMPT-002/003 …) and re-verified in SQL in 004a3x1b2b; single posting, no batch or file. | — | - | N/A |

Traceability: REQ_F4115.10.2–3 → BR-FI-027/028 → FI-GL-SVC-001–007 → `GlPostingServiceTests`.

### WU-FI-004a3x1b2b1 GL posting SQL port, offline (2026-11-06T13:55:58+08:00)

U = offline unit test (`GlPostingTransactionPortTests`): FinanceModule DI plus a DbContext pointed at an unreachable server, so any SQL access fails the test. Real SQL acceptance is WU-FI-004a3x1b2b2 (ADR-103).

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-PORT-001 | Relation | FinanceModule registers scoped `IGlPostingTransactionPort`→`GlPostingTransactionPort` and `IGlPostingService`→`GlPostingService`. No mapping source is registered yet. Both resolve in a validated scope. | U | REQ_F4115.10.2 | U PASS |
| FI-GL-PORT-002 | Permission | Begin when the request company ≠ scope company, source company ≠ request company, there is no company context, or company is 0 → null, no SQL, attempt DbContext disposed (4 cases). | U | REQ_F4115.10.3 | U PASS |
| FI-GL-PORT-003 | Boundary / Error | Null request／source → ArgumentNullException. Token already cancelled → OperationCanceledException. No scope is created in either case. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-PORT-004 | Permission | Committed lookup for another company or with no company context → null (the retry loop reports 500), no SQL, scope disposed (2 cases). | U | REQ_F4115.10.3 | U PASS |
| FI-GL-PORT-005 | Error | No SQL exception → error number null. IOException／SocketException in the chain → connection lost. A plain failure with no session → not lost. Null exception → ArgumentNullException. | U | REQ_F4115.10.3 | U PASS |
| FI-GL-PORT-006 | Duplicate / Boundary | The mapping source must be the single ordinal module+type match. No match, a case-different match, duplicate registrations, or a null list／source → null (500, no write). | U | REQ_F4115.10.2 | U PASS |
| FI-GL-PORT-007 | Permission | DI-composed `IGlPostingService` gets a company-4 request while in company 3 → 404 `SOURCE_NOT_FOUND`, no DbContext created. | U | REQ_F4115.10.3 | U PASS |
|  | Normal / State / Partial result / Concurrency | First post, replay, conflict, closed period, account／mapping change, concurrent same key, deadlock, KILL connection, dispose rollback | I | REQ_F4115.10.2, REQ_F4115.10.3 | See WU-FI-004a3x1b2b2 (FI-GL-SQL-001–010) |

Traceability: REQ_F4115.10.2–3 → BR-FI-027/028 → ADR-103 → FI-GL-PORT-001–007 → `GlPostingTransactionPortTests`.

### WU-FI-004a3x1b2b2 GL posting SQL port, real SQL acceptance (2026-11-06)

I = real SQL in `myerp_test` (`FinancePostingServiceTests`). The service is composed through DI: `MasterDataModule` + `FinanceModule` + a real `MyErpDbContext` + a test `IGlPostingMappingVersionSource` (SD/Invoice). The mapping source runs inside the attempt's own scope after both locks are held, so it can inject a delay, a deadlock or a KILL into the posting transaction. Seed data is created through MD services (TWD base currency, accounts 1101／4101) and `GlPeriodWriteService` (an open 2026-11 period). Drafts are built the way an adapter builds them: `IChartOfAccounts` → `GlAccountSnapshotRules` → `GlJournalLineDraftRules`.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SQL-001 | Normal | First post → Posted, changed=true, 200, journal ID > 0. One source key, one journal, two lines. Period, date, currency, totals, account snapshots, mapping version and created_by match. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-SQL-002 | Duplicate | Same source with the same fingerprint again → Unchanged, changed=false, 200, same journal ID; no new rows. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-SQL-003 | Conflict | Same permanent key with another fingerprint → 409 `SOURCE_CONFLICT`; rows unchanged. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-SQL-004 | State / Relation | Mapping version changed → 409 `MAPPING_CHANGED`. Period closed → 422 `PERIOD_CLOSED`. MD account renamed after the draft was built → 409 `ACCOUNT_CHANGED`. Account deactivated → 422 `ACCOUNT_INVALID`, line 2. Zero rows throughout. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-SQL-005 | Permission | Service of another company gets the request → 404 `SOURCE_NOT_FOUND`; zero rows in both companies. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-SQL-006 | Error | No mapping source registered → 500 `INVALID_DECISION`; zero rows. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-SQL-007 | Concurrency | Two scopes post the same source in parallel (400 ms delay held inside the locks) → exactly one Posted and one Unchanged with the same journal ID; one journal. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-SQL-008 | Error / Retry | Attempt 1 becomes a real deadlock victim (1205): a global temp table, opposite row order, DEADLOCK_PRIORITY LOW against HIGH. → rolled back, rerun once → Posted; the mapping source was called twice; one journal. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-SQL-009 | Error / Unknown result | After the locks are held, another connection KILLs the posting connection (severity ≥ 20). → connection lost → committed lookup finds nothing → rerun → Posted; two calls; one journal. | I | REQ_F4115.10.3 | I PASS |
| FI-GL-SQL-010 | State | Port session: Lock → ReadAuthority (no committed source) → Ready → Write (journal ID > 0) → Dispose without commit. → Committed lookup is (true, null); zero rows. The locks are released, so an immediate post of the same source succeeds. | I | REQ_F4115.10.2 | I PASS |
| FI-GL-SQL-011 | Concurrency / relation | A posting holds the shared company period lock while a second connection tries to move its period beyond the business date. The move waits, then rereads the committed Posted date and rejects with `ExcludesPostedDate`; the journal exists and period/version remain unchanged. | I | REQ_F4115.10.1, REQ_F4115.10.2 | I PASS |
| FI-GL-SQL-012 | Concurrency / state | An exclusive company period transaction closes the period before releasing its lock. A concurrent posting waits, then rereads Closed and rejects with `PeriodClosed`; no GL rows are written. | I | REQ_F4115.10.1, REQ_F4115.10.2 | I PASS |
|  | Boundary / Partial result / File | A single posting: no batch, file or text input. Input boundaries are covered offline (FI-GL-ATTEMPT／PORT). Retry exhaustion needs 3 × 15 s lock timeouts and is covered offline in FI-GL-RETRY. | — | - | N/A |

Traceability: REQ_F4115.10.1–3 → BR-FI-023/027/028 → ADR-103 → FI-GL-SQL-001–012 → `FinancePostingServiceTests`.

## WU-FI-004a3 committed GL immutability — 2026-11-12T17:18:45+08:00

| Test Case ID | Category | Scenario / expected result | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SQL-013 | Normal, state, relation | A committed source key, Posted journal and each line reject direct UPDATE and DELETE; the original 1/1/2 rows persist and identical replay is unchanged. Referenced parent DELETE may fail at FK 547 before trigger 51023. | I | REQ_F4115.10.2, REQ_F4115.10.3 | PASS |
| FI-GL-SQL-014 | Boundary | A no-op UPDATE is still rejected for each permanent table; an UPDATE or DELETE matching zero rows changes nothing. | I | REQ_F4115.10.2, REQ_F4115.10.3 | PASS |
| FI-GL-SQL-015 | Duplicate/conflict, permission | Source-key uniqueness, concurrent same-key posting and cross-company 404 remain FI-GL-SQL-002/003/005/007; triggers grant no new mutation permission. | I | REQ_F4115.10.2, REQ_F4115.10.3 | Existing PASS |
| FI-GL-SQL-016 | Partial result, error | No batch or file input exists; a rejected statement leaves no partial GL mutation. SQL 51023 or parent FK 547 is an internal integrity failure, with no direct UI command. HTTP 400/409/422/500/timeout paths remain under 004b. | I,E | REQ_F4115.10.2, REQ_F4115.10.3 | I PASS; HTTP/E pending 004b/004c |
| FI-GL-SQL-017 | File | No file input or export in the posting writer. | — | REQ_F4115.10.2, REQ_F4115.10.3 | N/A |
## WU-FI-004b1 authorized GL read HTTP (2026-11-12T17:37:23+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-HTTP-001 | Normal | Authenticated GL.PERIOD.VIEW lists Open and Closed periods; GL.JOURNAL.VIEW lists Posted journals and reads saved lines, source and account labels. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS: saved Closed period, Posted source and two lines; Open period already exercised by FI period SQL tests. |
| FI-GL-HTTP-002 | Boundary | Empty lists, page 1/200, invalid page/size, inverted date range, invalid ids and stable tie ordering. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS: empty page, size 200, invalid page/size/date/id/sort; tie ordering follows id by implementation. |
| FI-GL-HTTP-003 | Duplicate/conflict | Identical source replay remains one journal; reads return the committed snapshot. Concurrent edits are not performed by this read unit. | I | REQ_F4115.10.3 | PASS: committed snapshot read; replay/uniqueness covered by FI-GL-SQL-002/003/005/007. |
| FI-GL-HTTP-004 | Partial result | N/A: each endpoint reads one immutable snapshot/page and has no batch mutation. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | N/A |
| FI-GL-HTTP-005 | Permission | Anonymous 401, missing action 403, other company id 404, company filter cannot be supplied by client; any SYS granted scope sees company-wide GL records because they have no branch/department/owner. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS: 401/403/404 and current-company filter; narrower-scope actor test deferred with 004c. |
| FI-GL-HTTP-006 | State/relation | Closed period appears with its state; only committed Posted journals and their saved account/source snapshots appear. No public journal mutation route. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS: Closed state, saved source/account labels, OpenAPI GET-only routes; SQL immutability covered by FI-GL-SQL-013/014. |
| FI-GL-HTTP-007 | Error | Invalid query 400, absent/hidden id 404, unexpected SQL error 500 with traceId; timeout and translated UI feedback are WU-FI-004c. 409/422 are N/A for read-only operations. | I,E | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS: 400/404; 500 injection and UI timeout remain WU-FI-004c. |
| FI-GL-HTTP-008 | File | N/A: no upload/download in these read endpoints. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | N/A |

## WU-FI-004b2 authorized GL period writes (2026-11-12T21:28:12+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-HTTP-009 | Normal | Create Open period (201, Location, changed=true); edit dates; close and reopen with separate actions; delete unreferenced period. | I | REQ_F4115.10.1 | PASS: create, close, reopen, delete; date-edit persistence covered by FI-GL-MUTATE-001–009. |
| FI-GL-HTTP-010 | Boundary | Same dates/state returns changed=false; invalid range/id/version and client-supplied status are 400. Month, year and leap-day domain boundaries remain FI-GL-DATE-002. | I,U | REQ_F4115.10.1 | PASS: unchanged edit, rejected status; invalid range/id/version follow command validation; U PASS. |
| FI-GL-HTTP-011 | Duplicate/conflict | Inclusive overlap 409; stale close/reopen version 409; concurrent same-version writes serialize under company lock (FI-GL-RACE). | I | REQ_F4115.10.1 | PASS: overlap/stale HTTP, SQL race tests existing. |
| FI-GL-HTTP-012 | Partial result | N/A: each command changes one period atomically. A no-op is explicit changed=false; a rejected command leaves row/version unchanged. | I | REQ_F4115.10.1 | PASS. |
| FI-GL-HTTP-013 | Permission | Anonymous 401; each create/edit/close/reopen/delete permission is separate; editor cannot close through PUT status. Foreign ID is 404. | I | REQ_F4115.10.1 | PASS: 403 close, 400 status, foreign delete 404; anonymous covered by global auth tests. |
| FI-GL-HTTP-014 | State/relation | Close/reopen preserve Posted journals; moving a period to exclude a Posted date and deleting a referenced period return 422 and preserve the period. | I | REQ_F4115.10.1 | PASS: HTTP 422 and saved row, SQL lock/posting race FI-GL-SQL-011/012. |
| FI-GL-HTTP-015 | Error | 400 validation, 404 hidden ID, 409 overlap/stale, 422 Posted protection; unexpected 500 has shared traceId. Frontend 500/timeout messages belong to 004c. | I,E | REQ_F4115.10.1 | I PASS for 400/404/409/422; 500 injection and E pending 004c. |
| FI-GL-HTTP-016 | File | N/A: period commands do not upload or download files. | — | REQ_F4115.10.1 | N/A |

Traceability: REQ_F4115.10.1 → BR-FI-023 → `GlPeriodWriteService` / `GlPeriodCommandService` / `GlPeriodsController` → FI-GL-HTTP-009–016 and FI-GL-MUTATE/RACE/SQL-011–012.

## WU-FI-004c1 Accounting Period View Interface 5.15 (2026-11-13T18:56:07+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-UI-001 | Normal | `/gl/periods` lists saved periods newest first: inclusive start/end, translated Open/Closed tag, version and last change time; three languages, light/dark.（追溯：REQ_IO_A5.15.4） | U,E | REQ_F4115.10.1 | PASS: U 1/1, E three languages × light/dark with saved-row assertions. |
| FI-GL-UI-002 | Boundary | Filter window From/To: invalid or reversed dates are rejected on screen without a request; one-day window and month/year-end dates are sent as-is; page size options 10–200 and page beyond total reset to page 1 from the URL.（追溯：REQ_IO_A5.15.2–3） | U,E | REQ_F4115.10.1 | PASS: U invalid/reversed/leap-day window and stale response; E one-day window and URL. |
| FI-GL-UI-003 | Duplicate/conflict | N/A for a read-only list: no write is sent. Overlap/stale write messages belong to 004c2.（追溯：REQ_IO_A5.15.4） | — | REQ_F4115.10.1 | N/A |
| FI-GL-UI-004 | Partial result | N/A: a read returns one page atomically; an empty page and search-empty have distinct messages.（追溯：REQ_IO_A5.15.4） | U,E | REQ_F4115.10.1 | PASS: U and E empty vs search-empty. |
| FI-GL-UI-005 | Permission | Menu item and route need `GL.PERIOD.VIEW`; without it the menu is hidden and the route goes to 403. Company switch re-reads the list and clears filters.（追溯：REQ_IO_A5.15.4） | U,E | REQ_F4115.10.1 | PASS: E menu hidden and 403 without read; view-only role reads; company switch re-reads and clears filters. |
| FI-GL-UI-006 | State | Open and Closed rows use different translated tags; Closed explains that posting to its dates is rejected. No write action is offered in this slice.（追溯：REQ_IO_A5.15.4） | U,E | REQ_F4115.10.1 | PASS: U/E Closed hint, no row write controls. |
| FI-GL-UI-007 | Error | 400 shows the validation message; 403 permission message; 500 shows trace ID; network loss/timeout shows a retry that re-reads.（追溯：REQ_IO_A5.15.4） | U,E | REQ_F4115.10.1 | PASS: U 400/403/500/network; E 500 trace ID and network retry. |
| FI-GL-UI-008 | URL | Status, From, To, page, pageSize and sort are restored from and written to the URL; unknown values fall back to defaults.（追溯：REQ_IO_A5.15.1–3） | U | REQ_F4115.10.1 | PASS: U restore, fallback, page past end. |
| FI-GL-UI-009 | File | N/A: the list has no import; export is planned with 004c4 QA. | — | - | N/A |
| FI-GL-UI-010 | Normal | New period: dates only are sent; success names saved dates and version 1; the re-read list shows the new Open row.（追溯：REQ_IO_A5.16.1–2） | U,E | REQ_F4115.10.1 | PASS: U create; E screen + store row and list match. |
| FI-GL-UI-011 | Normal | Date edit sends held version and dates without status; Close/Reopen/Delete confirm first, send the held version and re-read; declining sends nothing.（追溯：REQ_IO_A5.16.2–4） | U,E | REQ_F4115.10.1 | PASS: U request bodies/routes, decline; E full sequence with request log and saved store state. |
| FI-GL-UI-012 | Boundary | Empty, impossible (2025-02-29) and reversed dates rejected beside the field, focus on first error, no request; one-day leap-day period (2028-02-29) is sent.（追溯：REQ_IO_A5.16.1） | U,E | REQ_F4115.10.1 | PASS: U boundaries; E validation without write. |
| FI-GL-UI-013 | Duplicate/conflict | Inclusive overlap (409) keeps dialog and dates; stale version (409) closes, names the period, explains and re-reads the newer version; double Save sends one request.（追溯：REQ_IO_A5.16.2） | U,E | REQ_F4115.10.1 | PASS: U overlap/stale/double save; E overlap leaves store unchanged, stale shows version 5 from re-read. |
| FI-GL-UI-014 | Partial result | `changed=false` from date edit, close or reopen is a warning "No change was saved", never success; version unchanged.（追溯：REQ_IO_A5.16.2–3） | U,E | REQ_F4115.10.1 | PASS: U edit/reopen unchanged; E unchanged edit warning and version 2 kept. |
| FI-GL-UI-015 | Permission | Create/edit/close/reopen/delete each follow their own permission; view-only shows no write control; close-only sees Close on Open rows only. 403 shows the permission message.（追溯：REQ_IO_A5.16.1–4） | U,E | REQ_F4115.10.1 | PASS: U view-only and close-only; E close-only role. |
| FI-GL-UI-016 | State | Close only on Open rows, Reopen only on Closed rows; date edit keeps the state and says so.（追溯：REQ_IO_A5.16.1,16.3） | U,E | REQ_F4115.10.1 | PASS: U/E row buttons switch after close; E edit hint "stays Closed". |
| FI-GL-UI-017 | Relation | Moving dates to exclude a Posted journal (422) stays in the dialog; deleting a period with Posted journals (422) is refused with the period named; row and version unchanged.（追溯：REQ_IO_A5.16.2,16.4） | U,E | REQ_F4115.10.1 | PASS: U both codes; E store unchanged and row still listed. |
| FI-GL-UI-018 | Error | 500 keeps dialog with trace ID; 404 closes, explains and re-reads; network loss shows the network message.（追溯：REQ_IO_A5.16.2–4） | U,E | REQ_F4115.10.1 | PASS: U 500/404/network; E 404 removes the row after re-read. |
| FI-GL-UI-019 | Unsaved | Cancel on changed dialog asks before discard; unchanged closes at once; route leave uses unsaved-changes guard.（追溯：REQ_IO_A5.16.1） | U,E | REQ_F4115.10.1 | PASS: U confirm/decline; E discard confirmation after Posted refusal. |

Data assertion: the E2E mock store keeps saved rows; every displayed date, status and version is compared with the rows the API returned. Real SQL dual assertion is WU-FI-004c4.

## WU-FI-004c3 Posted Journal View Interface 5.17 (2026-11-13T19:46:53+08:00)

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-JNL-UI-001 | Normal | `/gl/journals` lists Posted journals newest business date first: journal number, business date, period dates, saved source module/type/id/version, grouped total debit/credit with base currency, posted time; three languages, light/dark.（追溯：REQ_IO_A5.17.6） | U,E | REQ_F4115.10.3 | PASS: U list cells; E saved-row assertions in zh-Hant/en/zh-Hans × light/dark. |
| FI-GL-JNL-UI-002 | Boundary | Amounts keep all 19 digits (`999,999,999,999,999.9999`) without a JavaScript double; trailing zeros dropped. Dates: invalid/reversed rejected on screen without a request; one-day inclusive range sent. Source ID must be a positive whole number (0, 1.5, -3 rejected). Text filters trimmed and limited to 20/30/50 characters.（追溯：REQ_IO_A5.17.1–3） | U,E | REQ_F4115.10.3 | PASS: U decimal-text/service/page; E one-day range, max amount, invalid source ID. |
| FI-GL-JNL-UI-003 | Duplicate/conflict | N/A: read-only; no write is sent and there is no version to conflict.（追溯：REQ_IO_A5.17.6） | — | REQ_F4115.10.3 | N/A |
| FI-GL-JNL-UI-004 | Partial result | N/A for a single-page read; empty company and search-empty have distinct messages.（追溯：REQ_IO_A5.17.6） | U,E | REQ_F4115.10.3 | PASS: U and E empty vs search-empty. |
| FI-GL-JNL-UI-005 | Permission | Menu and route need `GL.JOURNAL.VIEW` (none → menu hidden, 403, no read). The period filter and period labels need `GL.PERIOD.VIEW`; journal-only shows `#id` and sends no period read; a URL periodId is ignored. A failed period read keeps the journal list with an explanation. Company switch drops filters and the open journal and re-reads.（追溯：REQ_IO_A5.17.1,17.6） | U,E | REQ_F4115.10.3 | PASS: U journal-only/period failure; E no permission, journal-only, company switch. |
| FI-GL-JNL-UI-006 | State | Only Posted journals are shown; detail has a Posted tag, an immutable hint and no write control; account name/version are the saved snapshot even after a later rename; each line shows only its nonzero side; totals are the saved header totals; posted by user 0 shows System, any other user keeps the ID.（追溯：REQ_IO_A5.17.7） | U,E | REQ_F4115.10.3 | PASS: U/E no button in detail, saved old name, blank zero side; U/E/real-API System for user 0 (WU-FI-004c4c). |
| FI-GL-JNL-UI-007 | Error | List 400/403/500 (trace ID)/network show distinct messages with retry; detail 404 (other company or missing) explains without retry; detail 500 shows trace ID and retry re-reads.（追溯：REQ_IO_A5.17.6–7） | U,E | REQ_F4115.10.3 | PASS: U all codes; E list 500/network retry, detail 404 deep link. |
| FI-GL-JNL-UI-008 | URL | Period, dates, source, account, page, pageSize, sort and the open journal are restored from and written to the URL; invalid values fall back; a page past the end re-reads page 1.（追溯：REQ_IO_A5.17.4–5） | U,E | REQ_F4115.10.3 | PASS: U restore/fallback/page past end; E reload keeps filters and the open journal. |
| FI-GL-JNL-UI-009 | File | N/A: no import; journal export is not part of interface 5.17. | — | - | N/A |
| FI-GL-JNL-UI-010 | Navigation | The journal number is an `<a>` whose href is this page with the applied query plus `journal=<id>`; a plain click opens the detail in place, Ctrl/Cmd/Shift/Alt or middle click is left to the browser. A new tab must load its own authorization and the saved journal, keep the query, and leave the original list unchanged. The source module placeholder ends with an ellipsis in all three languages.（追溯：REQ_IO_A5.17.4–5） | U,E | REQ_F4115.10.3 | PASS: U href, modified/plain clicks, placeholder in 3 languages; E Ctrl+click opens a new tab, makes a second authorization request, shows saved source ID 9 (rather than Forbidden), keeps the same query; plain click opens in place. WU-P0-E2E-FLAKE-NEWTAB: original new-tab assertion was red and passed after context-wide fixtures. |

Data assertion: the E2E mock store keeps saved journals with lines; every row and detail value on screen is compared with what the API returned, including the exact decimal text. Real SQL dual assertion is WU-FI-004c4.

Traceability: REQ_F4115.10.3 → BR-FI-024/026/027 → `GlJournalsController` (existing) → `GlJournalService` / `GlJournalPage` → FI-GL-JNL-UI-001–010.

## WU-FI-004c4a GL demo seed (2026-11-13)

The seed has no UI or HTTP route of its own. Its data is checked on screen in WU-FI-004c4b.

| Test Case ID | Category | Scenario | Type | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-SEED-001 | Normal | SYS → MD → FI seed with a fixed clock (2026-11-13) creates, per company, 5 currencies and 17 accounts, with TWD (0 dp) or HKD (2 dp) as base. It creates 12 monthly periods (Jan–Sep Closed version 2, Oct–Dec Open; Feb ends on the 28th) and posts 22 (TW01) or 23 (HK01) balanced Posted journals. TW01 `2026111` reads back from SQL as 235,795 on 2026-11-13, in the November period, with saved account code/name, mapping version 1 and source `FI/DemoSeed` with its fingerprint. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS (`DemoSeedTests`) |
| FI-GL-SEED-002 | Boundary | The HK01 precision journal saves and reads back exactly 123,456,789,012,345.67 in the header and both lines. HK01 January sales are 26,234.75. The current-month business date is today when today is before the 15th. | I | REQ_F4115.10.3 | PASS |
| FI-GL-SEED-003 | Duplicate/conflict | A second run adds 0 currencies, accounts, periods, journals and closures. Existing codes, including soft-deleted ones, and overlapping periods are skipped, and user periods are never updated. Rerunning `--seed` on the Development database `myerp` also left 24 periods, 45 journals and 10 currencies. | I | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 | PASS |
| FI-GL-SEED-004 | Permission / environment | The `FI/DemoSeed` mapping is version 1 only in Development and 0 in Production/Staging, so posting fails closed. `HttpCurrentCompany` uses `SeedCompanyContext` only with no HTTP context: during a request it ignores the seed context (with or without a header), nested scopes restore the outer value, and a non-positive company is rejected. | U,I | - | PASS (`HttpContextAccessorsTests`, `DemoSeedTests`) |
| FI-GL-SEED-005 | State | Journals are posted only into open periods, and periods created in this run that end before the previous month are closed after posting. Posting goes through `IGlPostingService` (locks, MD snapshots, balance, source key); there are no direct `gl_` writes. | I | REQ_F4115.10.1, REQ_F4115.10.2 | PASS |
| FI-GL-SEED-006 | Partial / error / file | Partial result: not applicable, because a rejected or faulted posting fails the whole seed with its code. File: not applicable, because the seed reads no files. | — | - | N/A |

Traceability: MASTER_PROMPT §12 → ADR-105 → `MasterDataDemoSeeder` / `GlDemoSeeder` → FI-GL-SEED-001–006.

## WU-FI-004c4b GL periods and journals on the real API (2026-11-13T23:28:55+08:00)

`tests/e2e/specs/real-api-finance-gl.spec.ts` runs against the running API, SQL Server `myerp` and the Development demo seed (ADR-105) through `Invoke-RealApiE2E.ps1`. Every screen value is compared with the row SQL Server saved, read back by `sqlcmd` (Windows authentication, read-only `SELECT … FOR JSON`; names are read as UTF-16 hex so the console code page cannot change them), not only with the API response.

| Test Case ID | Category | Scenario | Type | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-GL-REAL-001 | Normal | finance opens Accounting Periods from the menu; the list shows the saved TW01 periods newest first, each with the saved start/end date, version and state (開啟／已關閉), and Close/Reopen follow the saved state. The Closed filter is applied by the server and matches the saved Closed rows. | E | REQ_F4115.10.1 | PASS |
| FI-GL-REAL-002 | Normal / duplicate / state | finance creates a period in a random far-future year (success notice, SQL Open v1), saves unchanged dates (warning, SQL still v1), changes the end date (SQL v2), tries a one-day overlap (409 message, dialog keeps input, SQL still one row), closes (Closed v3), reopens (Open v4) and deletes it (row gone, SQL 0 rows). A `finally` deletes leftovers of an aborted run through the API. | E | REQ_F4115.10.1, REQ_F4115.10.2 | PASS |
| FI-GL-REAL-003 | State | The period that holds Posted journal `FI/DemoSeed 2026111`: delete shows 「此期間含有已過帳傳票，不可刪除」 for that period, and moving the start past the business date shows the Posted-date error. SQL Server keeps the period row and the journal exactly as before. | E | REQ_F4115.10.2 | PASS |
| FI-GL-REAL-004 | Normal / boundary / permission | Posted journals filtered by the saved source key: TW01 `2026111` (235,795 TWD) and, after switching to HK01, the precision journal `2026119` (123,456,789,012,345.67 HKD). The row and detail show the saved business date, period dates, source module/type/id/version, header totals and each line's code, saved name, account/mapping versions and single-side amounts, all equal to SQL Server. The TW01 journal is not listed in HK01. | E | REQ_F4115.10.3 | PASS |
| FI-GL-REAL-005 | Permission | viewer reads the same saved periods and the journal detail; there is no create button, no row button and no button in the journal detail. | E | REQ_F4115.10.1, REQ_F4115.10.3 | PASS |
| FI-GL-REAL-006 | Error / partial / file | 5xx, network loss, empty and filtered-empty states are covered with mocked responses (FI-GL-UI-004/007, FI-GL-JNL-UI-004/007), because the real API cannot be made to fail on demand. Batch/partial results and files: not applicable, the screens have no batch or file operation. Every real test fails on any console error, any 5xx response or an untranslated i18n key on screen. | — | - | N/A (covered by mocked E2E) |

Run: full real-API suite 10/10 (GL 5, login 3, partner approval 2) with one worker. Logins go through `tests/e2e/support/real-api.ts`, which waits for the server's `Retry-After` when the login limit (5 per IP per minute) is reached, so the limit stays enabled.

Traceability: REQ_F4115.10.1–3 → BR-FI-145 / ADR-105 → `GlPeriodsController`, `GlJournalsController` → `GlPeriodPage`, `GlJournalPage` → FI-GL-REAL-001–006.

## WU-FI-002a4b SD invoice account map maintenance HTTP tests (2026-11-14T01:26:35+08:00)

`myerp-test-scenarios` applied. Real API + real SQL in `SalesInvoiceAccountMapHttpTests.cs` (accounts created through the MD API); pure rules in `SalesInvoiceAccountMapRulesTests.cs`. Tests were written before the service (build red), first run green; two mutations (map not reported as in use; zero-change detection disabled) each turned the matching test red, then were reverted.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-MAP-U01 | Normal, boundary | Codes are trimmed | U | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-U02 | Boundary | Null, blank, 31 characters and negative version report all four fields; 30 characters accepted | U | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-U03 | Relation | MD account missing / inactive / has children → `MD.ACCOUNT.NOT_FOUND` / `INACTIVE` / `NOT_POSTABLE`; postable → none | U | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-U04 | Conflict | Version must equal saved version, 0 when no row (6 cases) | U | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-001 | Permission, documentation | GET/PUT anonymous 401; OpenAPI has GET and PUT, no POST/DELETE | I | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-002 | Missing, permission | Unconfigured → 200 `configured=false`, version 0, null accounts; VIEW-only PUT 403; EDIT-only GET 403; 0 rows | I | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-003 | Normal, zero change, conflict, audit | Create (version 0, padded code) → v1 with MD names; same codes → `changed=false` v1; change → v2; versions 1, 0, 3 → 409 `VERSION_CONFLICT`; SQL row v2; audit CREATE,UPDATE | I | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-004 | Boundary, relation, error | Blank/31-char/null → 400 naming three fields; version −1 → 400; missing/parent/inactive → one 422 `ACCOUNT_INVALID` with all three `accountErrors`; 0 rows; invalid change of existing map → 422, row unchanged | I | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-005 | Permission (company isolation) | Other company sees `configured=false` and creates its own v1; owner row unchanged | I | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-006 | Relation (in use) | Mapped account delete → 409 `MD.ACCOUNT.IN_USE`; child under mapped account → 422 `MD.ACCOUNT.PARENT_IN_USE`; unmapped account deletable; MD deactivation allowed and GET shows `isActive=false`, `isPostable=false`, version unchanged | I | Pass | REQ_F4115.8.5 |
| FI-SALES-MAP-HTTP-007 | Concurrency | Two simultaneous version-0 saves → one 200, one 409 `VERSION_CONFLICT`; exactly one row at v1 | I | Pass | REQ_F4115.8.5 |

Not applicable: partial/batch results and files (single resource, no import); document state (the map has no status; deletion is impossible by design, FI-SALES-MAP-001). Screen states and translations: 002a4c.

## WU-FI-002a4c1 Sales Invoice Account Map Interface 5.18 (2026-11-14T04:37:28+08:00)

Requirement REQ_F4115.8.6 (ADR-111). U = Vitest component/unit (`sales-map-page.spec.ts`), A = ArchitectureTests, E = Playwright with mocked API (`finance-gl-sales-map.spec.ts`; the mock enforces version, zero change and MD validity like ADR-110, and every E2E checks the saved mock data against the screen).

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-MAP-UI-001 | Normal | Saved accounts with MD names, version, last change; form prefilled; Undo disabled with reason; three languages, both themes, menu navigation | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-002 | Missing | Unconfigured company: "cannot be posted" alert, no saved block, empty "Set up accounts" form | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-003 | Permission | No permission: menu hidden, route 403, no read; VIEW only: map shown, no input/form; unconfigured view-only text asks finance | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-004 | Relation (MD state) | Saved account missing / inactive / has children: per-field tag and "posting will fail" warning | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-005 | Normal | Create sends version 0 and trimmed codes; green notice with version 1; saved data = screen | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-006 | Zero change | Update sends saved version; same accounts → yellow "nothing changed", version kept; real change → green v+1 and new MD name | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-007 | Boundary | Blank, spaces only, 31 characters refused on screen; no request; focus moves to the first invalid field | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-008 | Error 422 | One 422 shows each field's reason (not found / has children / inactive), focus first; saved map unchanged; editing a field clears only its reason | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-009 | Conflict 409 | Stale version: latest map re-read, input replaced, conflict message kept; next save uses the new version; saved data is the other user's | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-010 | Error 400/403/500 | 400 lists field details; 500 trace ID; 403 translated; saved block unchanged and input kept | U | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-011 | Error read | 500 with trace ID, network loss, Retry recovers; no form while the read failed | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-012 | Permission (company) | Company switch reads the other company's map, drops input/feedback; late save result ignored | U, E | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-013 | Normal | Undo restores saved codes and clears errors; unsaved-change flag cleared | U | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-014 | Error mapping | `accountErrors` keeps only the three fields, unknown reason → generic; non-422 ignored; unusable detection | U | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-015 | Error mapping | Every `FI.SALES_POSTING.*` code → translated key; unknown → generic | U | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-I01 | Translation | `FI.SALES_POSTING` (11) and `FI.SALES_MAP` (2) in three errors.json equal backend constants, non-empty, no raw codes | A | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-I02 | Translation | zh-Hant / zh-Hans differ from English | A | Pass | REQ_F4115.8.6 |
| FI-SALES-MAP-UI-I03 | Translation | Frontend whitelists equal backend constants | A | Pass | REQ_F4115.8.6 |

Not applicable: partial/batch results and files (single resource, no import); document state (the map has no status and cannot be deleted); timeout is the network-loss path (no client timeout on this read). Real API and demo data: 002a4c2.

## WU-FI-002a4c2 SD invoice account map demo seed and real API (2026-11-14T05:00:09+08:00)

ADR-112. Requirements REQ_F4115.8.5–8.6 (map maintenance and screen) with MASTER_PROMPT §12 demo data. I = real SQL integration (`DemoSeedTests`, fresh `myerp_test`, fixed clock); E = Playwright against the running API and SQL Server `myerp` (`real-api-finance-sales-map.spec.ts`, `Invoke-RealApiE2E.ps1`), each screen value compared with the row read back by `sqlcmd`.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-SALES-MAP-SEED-001 | Normal | SYS → MD → FI seed adds 18 accounts per company (2141 銷項稅額: Liability, Credit, active, leaf) and one map row per company (1131／4101／2141, version 1) for TW01 and HK01; a second run adds 0 accounts and 0 maps | I | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-SEED-002 | Duplicate / user data | A map the user changed (output tax 2171, version 2) is not overwritten by a re-seed: codes and version kept, 0 maps added | I | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-SEED-003 | Error | A seed code missing in MD aborts the seed with the account, company and MD reason instead of saving an unusable map (mutation: 2141 removed from the MD seed → `InvalidOperationException … 2141 of HK01 … MD.ACCOUNT.NOT_FOUND`; verified once, not kept as a test because the MD list is a constant) | I (mutation) | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-REAL-001 | Normal | finance opens the screen from the menu; TW01 saved codes, MD names (from `md_account`) and version equal the SQL row; inputs prefilled; after switching to HK01 the HK01 row is shown | E | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-REAL-002 | Normal / zero change | Output tax changed (entered with spaces) → green 「已修改科目（版本 n+1）」, SQL row has the trimmed code and version n+1; saving again → yellow 「沒有變更…（仍為版本 n+1）」 and SQL unchanged; restored through the API in `finally` | E | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-REAL-003 | Error 422 | Receivable 9999 (not in MD) and output tax 2 (has children): one refusal, each field shows its reason, focus on the first, revenue has no error, input kept, SQL row and saved block unchanged | E | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-REAL-004 | Permission | viewer reads the same saved row with names and version; no form, no input, no save button | E | Pass | REQ_F4115.8.5, REQ_F4115.8.6 |
| FI-SALES-MAP-REAL-005 | Conflict / 5xx / partial / file | 409 two-user conflict, 5xx and network loss are covered by mocked E2E (FI-SALES-MAP-UI-009/011) and real SQL HTTP tests (FI-SALES-MAP-HTTP-*); the real API cannot fail on demand. Batch/partial and file: not applicable (single resource, no import) | — | N/A | REQ_F4115.8.5, REQ_F4115.8.6 |

Run: real-API finance specs 9/9 (GL 5, sales map 4) with one worker after `--seed` on `myerp`.

Traceability: REQ_F4115.8.5–8.6 → BR-FI-147 / ADR-110–112 → `MasterDataDemoSeeder`, `GlDemoSeeder.EnsureSalesInvoiceMapAsync`, `SalesInvoiceAccountMapController` → `SalesMapPage` → FI-SALES-MAP-SEED-001–003, FI-SALES-MAP-REAL-001–005.

## WU-FI-002a3c sales credit two-connection tests (2026-11-14T05:32:23+08:00)

`myerp-test-scenarios` applied. Real SQL in `FinancePostingServiceTests.SalesCreditRace.cs` (FI-SALES-CR-I08～I11). The SD return fake gained an `OnRead` hook so the first transaction is held after taking the credit key. The service from 002a3b already serialised on the credit key, so the four scenarios passed on first run (4/4); they are kept as regression guards for the lock order (credit key → replay → SD read → cumulative reads). Not applicable: permission and file (internal contract, no HTTP route yet — 002b/002c).

## WU-UI-ERRCOLOR field error contrast (2026-11-14T05:47:34+08:00)

`myerp-ux-review` (validation states only, light and dark) and `web-design-guidelines` applied. Helper `tests/e2e/support/contrast.ts`.

| ID | Category | Scenario | Level | Result |
|---|---|---|---|---|
| FI-ERRCOLOR-001 | Contrast | 6.17 credit form validation (dark and light): every `.field-error` ≥ 4.5:1; to-date and amount have `ant-input-status-error`, valid from-date does not | E2E | Pass (was 2.45:1 / 1.71:1) |
| FI-ERRCOLOR-002 | Contrast | 6.17/6.20/6.22 filter window or source ID messages in dark mode ≥ 4.5:1 | E2E | Pass (was 2.74:1) |
| FI-ERRCOLOR-003 | Contrast | 6.21 period form end-date error ≥ 4.5:1; only the invalid end date gets the red border | E2E | Pass (was 1.71:1) |
| FI-ERRCOLOR-004 | Contrast | 6.23 three per-field account refusals readable in light and dark; all three inputs red-bordered | E2E | Pass (was 1.71:1) |
| MD-ACCOUNT-ERRCOLOR-001 | Contrast/A11y | MD account child-code prefix error readable, code input red and focused, name not red | E2E | Pass |
| MD-ACCOUNT-ERRCOLOR-002 | Contrast/A11y | Dark mode empty submit: code/name/type errors readable, inputs red, code focused, type `aria-invalid`, no write request | E2E | Pass |
| UI-PALETTE-ERR-001 | Token | `errorText` ≥ 4.5:1 on body and container in both themes; `status.error` < 4.5:1 so it must not be text | Unit | Pass |

## WU-FI-001f legacy currency checks use a binary collation (2026-11-14T09:26:16+08:00)

Real SQL tests in `tests/backend.integration/MyERP.IntegrationTests/Database/FinanceCurrencyCheckTests.cs`. Each write runs in a transaction that is rolled back. A rejection only counts if it is SQL error 547 naming the expected constraint, not a foreign key, unique key or missing table error. Red first: before the migration, 4/4 failed because lowercase codes were saved and the definitions had no binary collation. After the migration, 4/4 pass.

| ID | Category | Scenario | Level | Result |
|---|---|---|---|---|
| FI-CUR-001 | Normal + Error | `ar_credit_limit`: `TWD` is saved. `twd`, `Twd`, `TWd`, `T1D`, `TW ` and `T-D` are each rejected by `ck_ar_credit_limit_currency`. Exactly 1 row remains. | I | Pass |
| FI-CUR-002 | Normal + Error | `ar_posted_receivable`: `HKD` is saved. The same six invalid codes, each with its own source ID so the unique key cannot be the reason, are rejected by `ck_ar_posted_receivable_currency`. 1 row remains. | I | Pass |
| FI-CUR-003 | Normal + Error | `gl_journal`: `USD` is saved. The six invalid codes, each with its own source key so the one-journal-per-key rule cannot be the reason, are rejected by `ck_gl_journal_currency`. Only the `USD` journal remains. | I | Pass |
| FI-CUR-004 | Structure | The three constraints exist, are trusted (`is_not_trusted = 0`) and their definitions contain `Latin1_General_BIN`. | I | Pass |
| FI-CUR-005 | Migration | `myerp` was checked before the migration and had 0 non-conforming rows. `database update` to the previous migration (Down) and back (Up) both succeeded. `has-pending-model-changes` reports no changes. | Manual (SQL) | Pass |

Not applicable:
- Boundary: the column is `char(3)`, so length is enforced by the type. A shorter code is space-padded and covered by `TW `. Non-ASCII letters are converted to code page 950 by best-fit (`Ä` → `A`) before the check runs, so SQL cannot test them (ADR-114).
- Duplicates and conflicts, partial results, permissions, state, relations, files: this unit only changes a column check. It has no API, batch, permission or state surface.
- Front end: no UI change.

Traceability: ADR-106 / ADR-114 → BR-FI-148 → `CustomerCreditDbModel`, `GlJournalDbModel`, migration `20261114012308_Finance_CurrencyCheckBinaryCollation` → FI-CUR-001–005.

## WU-FI-005a2b collection receipt posting service (2026-11-14)

Real SQL tests in `tests/backend.integration/MyERP.IntegrationTests/Database/FinancePostingServiceTests.CollectionReceipt.cs`; offline rules in `tests/backend.unit/MyERP.ArchitectureTests/CollectionReceiptPostingRulesTests.cs`; MD lookup by ID in `FundSetupTests.FundAccountsFixTheirCurrencyAndKeepBankFieldsOnlyForBanks`. `myerp-test-scenarios` applied. The receipt document is a test fake of `IFinanceCollectionReceiptSource` (real one in 005b); the account map is the production `gl_sales_collection_account_map`; the fund account is read through MD `IFundAccountLookup.FindByIdAsync`. The eight integration tests were red 8/8 (service not registered) before registration and green 8/8 after.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-POST-U01 | Error 400 | Non-positive company/receipt/customer/version, blank, untrimmed, embedded-space or non-ASCII fingerprint, null command, 129-character fingerprint are not well formed; 128 is | U | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-U02 | Normal, state, conflict | Leap-day receipt with 4 decimals passes; missing/foreign/other-ID 404 → Draft/Pending/Rejected/Deleted/Posted 422 → customer/version/fingerprint (case-sensitive) 409 → content 422, in that order | U | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-U03 ×14 | Boundary | No date, zero, negative, fifth decimal, overflow, foreign currency, lowercase or blank currency, fund ID 0, blank/untrimmed/51-character/control-character/null bank reference → 422 `INVALID_SOURCE` | U | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-U04 | Boundary | DECIMAL(19,4) maximum, 0.0001, 50-character and Chinese bank reference accepted; lock key is case-insensitive | U | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-001 | Normal | Caller rollback leaves no receipt, journal or credit key; commit posts Dr 1102 (fund ledger) / Cr 2191 (unapplied cash) with the map version, GL key `FI/SalesCollection`, `ar_collection_receipt` unapplied = amount = 12,345.6789; no `ar_posted_receivable` row (BR-FI-034/038) | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-002 | Duplicate/conflict | Identical replay after the document turns Posted → Unchanged, same receipt, document not re-read, no rows; other fingerprint, version or customer → 409 `SOURCE_CONFLICT` (FI-AR-COLL-009) | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-003 | State, conflict, boundary, permission | Five non-Approved states 422; stale claim ×3 409; zero, fifth decimal, foreign currency, untrimmed reference, fund 0 → 422; other company's document or command and unknown ID 404; malformed or null command 400; 0 rows | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-004 | Duplicate | Bank reference `TT-9` posted; `tt-9` for another customer on the same fund account → 409 `BANK_REFERENCE_DUPLICATE`; `TT-9` on another fund account posts (FI-AR-COLL-008) | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-005 | Relation, error | No map 422; no document port 500; fund account missing / without ledger / USD → 422; ledger = unapplied cash → 422 line 2; missing unapplied account 422 line 2; inactive bank ledger 422 line 1; inactive fund account 422; no GL period 422 `PERIOD_MISSING` with the caller transaction still open; afterwards posts (FI-AR-COLL-006) | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-006 | Error 500 | No caller transaction → `InvalidOperationException`; GL write fault rolls back the whole caller transaction including the credit key; then re-posts | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-007 | Concurrency (lock order) | At document read the credit key and receipt source key are Exclusive in the caller transaction and the bank-reference key is not yet taken (BR-FI-036) | I | Pass | REQ_F4115.1.4 |
| FI-COLL-POST-008 | Relation | Map change after posting keeps the old journal's account and version; the next receipt uses the new account and version (BR-FI-165) | I | Pass | REQ_F4115.1.4 |
| MD-FUND-ID-001 | Normal, permission | `FindByIdAsync` equals `FindAsync` for the same account (inactive included); other company, 0, −1, unknown and soft-deleted → null; no company → 403 | I | Pass | REQ_F4115.1.4 |

Not applicable / deferred:
- Two connections on the same receipt or bank reference, lock timeout and caller failure after posting: WU-FI-005a3.
- Partial results: one receipt per call, no batch.
- Permission (403): internal service without endpoint; SYS/HTTP authority is 005b.
- Files and front end: none.

Traceability: REQ_F4115.1.4 → BR-FI-033/034/036/038/152, ADR-121 → `CollectionReceiptPostingService`, `CollectionReceiptPostingRules`, `IFundAccountLookup.FindByIdAsync` → FI-COLL-POST-U01–U04, FI-COLL-POST-001–008, MD-FUND-ID-001.

## WU-FI-005a2c collection write-off posting service (2026-11-14)

Real SQL tests in `tests/backend.integration/MyERP.IntegrationTests/Database/FinancePostingServiceTests.CollectionWriteOff.cs`; offline rules in `tests/backend.unit/MyERP.ArchitectureTests/CollectionWriteOffPostingRulesTests.cs`. `myerp-test-scenarios` applied. The settlement document is a test fake of `IFinanceCollectionWriteOffSource` (real one in 005b); receipts are posted through the production `ICollectionReceiptPostingService`; invoice receivables are FI-owned `ar_posted_receivable` rows written directly by the test (invoice posting has its own tests). Red first: the integration tests failed with "no service registered" before `FinanceModule` registered the service, then passed 9/9.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-WO-U01 | Error 400 | Non-positive company/settlement/customer/version, blank, untrimmed or embedded-space fingerprint, null command are not well formed | U | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-U02 | Normal, boundary, state, conflict | Leap-day settlement and 1000 lines of 0.0001 pass; missing/foreign/other-ID 404 → five non-Approved states 422 → customer/version/fingerprint (case-sensitive) 409 → content 422, in that order | U | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-U03 ×17 | Boundary | No date, lowercase or foreign currency, receipt 0, total 0 or fifth decimal, no/null lines, receivable 0, duplicate receivable, zero/negative/fifth-decimal line, sum below or above total, overflowing line, 1001 lines → 422 `INVALID_SOURCE` | U | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-U04 | Relation, boundary | Receipt missing 422 `RECEIPT_NOT_POSTED`; other customer, currency or later date 422 `RECEIPT_MISMATCH`; total = unapplied passes, 0.0001 more or unapplied 0 → 422 `RECEIPT_INSUFFICIENT` | U | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-U05 | Partial result, relation | Eight lines: every bad line reported in document order (not found, other customer, Return, USD, posted after settlement, 0.0001 above open, settled other customer); exact open amount and same-day invoice pass | U | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-001 | Normal, boundary | Caller rollback leaves nothing; commit posts Dr 2191 / Cr 1131 450.1234 (`FI/CollectionWriteOff`, map version), settlement + 2 allocations in receivable ID order, receipt unapplied 1,000 → 549.8766, open AR 600/400 → 300/249.8766; a second settlement uses the exact remainder (all 0); a further 0.0001 → 422 `RECEIPT_INSUFFICIENT` (FI-AR-COLL-021) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-002 | Duplicate/conflict | Identical replay after the document turns Posted → Unchanged with the same IDs and balances, document not re-read, no rows; other fingerprint, version or customer → 409 `SOURCE_CONFLICT` (FI-AR-COLL-009/010) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-003 | State, conflict, boundary, permission | Five non-Approved states 422; stale claim ×3 409; no lines, duplicate receivable, sum ≠ total, zero, fifth decimal, foreign currency, receipt 0 → 422; other company's document or command and unknown ID 404; malformed or null command 400; 0 rows (FI-AR-COLL-018) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-004 | State, relation | Draft (unposted) receipt 422 `RECEIPT_NOT_POSTED`; another customer's receipt and a receipt dated after the settlement 422 `RECEIPT_MISMATCH`; 1,000.0001 against 1,000 unapplied 422 `RECEIPT_INSUFFICIENT`; no rows (FI-AR-COLL-018/020) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-005 | Partial result, relation | One settlement with a good line and seven bad lines (unknown, other customer, Return, later invoice, credited 20 asked 20.0001, fully settled, other company) → 422 `ALLOCATION_INVALID` naming lines 2–8, nothing written (no partial success); then good lines with exact open amount post (FI-AR-COLL-020, BR-FI-040) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-006 | Relation, error | No document port 500; inactive AR control 422 line 2; missing unapplied account 422 line 1; no GL period 422 `PERIOD_MISSING` with the caller transaction still open; afterwards posts (FI-AR-COLL-019) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-006b | Relation | No map source → 422 `MAPPING_MISSING`, no rows | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-007 | Error 500 | No caller transaction → `InvalidOperationException`; GL write fault rolls back the whole caller transaction (receipt unapplied and open AR unchanged); then re-posts (FI-AR-COLL-023 partial) | I | Pass | REQ_F4115.5.4 |
| FI-COLL-WO-008 | Concurrency (lock order) | At document read only the credit key is held; after posting the receipt, both receivable and settlement keys are Exclusive in the caller transaction (BR-FI-036) | I | Pass | REQ_F4115.5.4 |

Not applicable / deferred:
- Two connections on the same receipt or invoice, lock timeout, caller failure after posting: WU-FI-005a3 (FI-COLL-RACE-001～007 below).
- Batch partial results: one settlement per call; within a settlement no partial success (FI-COLL-WO-005).
- Permission (403): internal service without endpoint; `AR.SETTLEMENT.*` authority and HTTP are 005b.
- Files and front end: none.

Traceability: REQ_F4115.5.2/5.4 → BR-FI-035/036/037/038/040/153, ADR-122 → `CollectionWriteOffPostingService`, `CollectionWriteOffPostingRules`, `PostingServiceSupport` → FI-COLL-WO-U01–U05, FI-COLL-WO-001–008.

## WU-FI-005a2d sales collection account map API (2026-11-14, ADR-123)

`myerp-test-scenarios` applied to REQ_F4115.1.8 / BR-FI-154. Real SQL + real API in `SalesCollectionAccountMapHttpTests.cs`; usage in `FinanceAccountUsageTests.cs`; seed in `DemoSeedTests.cs`; pure rules in `SalesCollectionAccountMapRulesTests.cs`. Red first: the test projects did not compile (`SalesCollectionAccountMapRules`, `SalesCollectionAccountMapInput`, `SalesCollectionAccountMapService` missing); after implementation ArchitectureTests 2145/2145 and targeted integration 28/28 (with the PUR map HTTP tests as regression).

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-MAP-U01 | Normal, boundary | Codes are trimmed (spaces, tab) | U | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-U02 | Boundary | Blank, null, 31 characters and negative version report every field; 30 characters accepted | U | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-U03 ×4 | Conflict (same account) | Equal codes collide case-insensitively (`ab12`/`AB12`); prefix (`2181`/`21811`) does not | U | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-U04 ×4 | Zero change | Same two codes → same; either code different (including trailing space) → changed | U | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-U05 ×4 | Relation (SD map) | Warning only when the SD map exists and names another AR code (case-insensitive); no SD map → no warning | U | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-001 | Permission, documentation | GET/PUT anonymous 401; OpenAPI has GET and PUT, no POST/DELETE | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-002 | Missing, permission | Unconfigured → 200 `configured=false`, version 0, null accounts, null SD code, no warnings; VIEW-only PUT 403; EDIT-only GET 403; 0 rows | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-003 | Normal, zero change, conflict, audit | Create (padded code) → v1 with MD names; same codes → `changed=false` v1; change → v2; versions 1, 0, 3 → 409 `FI.COLLECTION_MAP.VERSION_CONFLICT`; SQL row v2; audit CREATE,UPDATE | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-004 | Boundary, conflict, relation, error | Blank/31-char → 400 naming both fields; version −1 → 400; same code (after trim) → 422 `ACCOUNT_INVALID` with `accountErrors.receivableAccountCode = FI.COLLECTION_MAP.SAME_ACCOUNT` only; missing/parent → one 422 with both MD reasons; inactive → `MD.ACCOUNT.INACTIVE`; 0 rows; invalid or same-code change of an existing map → 422, row unchanged | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-005 | Relation (warning) | SD map 1131: unconfigured read shows SD code, no warning; save AR 1132 → 200 with `RECEIVABLE_DIFFERS_FROM_SALES_MAP`; align to 1131 → no warning; SD map later changed to 1132 → read shows the warning, collection version unchanged | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-006 | Permission (company isolation) | Other company sees `configured=false` and creates its own v1; owner row unchanged | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-007 | Relation (in use) | Mapped unapplied account delete → 409 `MD.ACCOUNT.IN_USE`; child under mapped AR → 422 `MD.ACCOUNT.PARENT_IN_USE`; unmapped account deletes; deactivation allowed and GET shows `isActive/isPostable=false`, version unchanged | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-008 | Concurrency | Two simultaneous version-0 saves → one 200, one 409; exactly one row at v1 | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-HTTP-009 | Relation, permission | Collection map create + update leave the SD map at v1; collection VIEW cannot read the SD map and SD map permissions cannot read the collection map (403) | I | Pass | REQ_F4115.1.8 |
| FI-GL-USAGE-008 | Relation, permission (company) | Both collection map codes are in use; other company's codes, prefixes, children and unmapped codes are not | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-SEED-001 | Normal | MD demo 2181 暫收款 (Liability, Credit) active without children; TW01/HK01 map 2181/1131 v1; MD seed 42 accounts, FI 2 collection maps, rerun 0 | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-SEED-002 | Duplicate (user data kept) | User-changed TW01 map (v2, 2171) is not overwritten by a reseed, 0 rows added | I | Pass | REQ_F4115.1.8 |
| FI-COLL-MAP-ARCH | Configuration | FinanceModule registers `SalesCollectionAccountMapService` scoped and permissions `GL.COLLECTION_MAP.VIEW/EDIT`; FINANCE gets both, MANAGER/VIEWER VIEW only | U | Pass | REQ_F4115.1.8 |

Not applicable: partial/batch results and files (single resource, no import); document state (no status; deletion impossible by design, SQL 51030 covered by FI-COLL-MAP-001～005); soft-deleted MD account codes behave as missing (`FindAsync` excludes them). Front end: none in this unit (screen and `FI.COLLECTION_MAP.*` translations in the screen unit).

Traceability: REQ_F4115.1.8 → BR-FI-154, ADR-123 → `SalesCollectionAccountMapService`, `SalesCollectionAccountMapController`, `FinanceAccountUsage`, `GlDemoSeeder` → FI-COLL-MAP-U01～U05, FI-COLL-MAP-HTTP-001～009, FI-GL-USAGE-008, FI-COLL-MAP-SEED-001～002.

## WU-FI-005a2e fund accounts used by posted collection receipts (2026-11-14, ADR-124)

`myerp-test-scenarios` applied to REQ_F4115.1.9 / BR-FI-155. Real SQL in `FinancePostingServiceTests.FundAccountUsage.cs` (posts through the real `ICollectionReceiptPostingService`, deletes through the real MD `FundAccountService` with every registered `IFundAccountUsage`). Red first: the three integration tests failed (no FI `IFundAccountUsage` registered) and ArchitectureTests did not compile (`FinanceFundAccountUsage` missing); then 6/6 targeted integration (with `FundSetupTests`) and 1/1 architecture.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-FUND-USAGE-001 | Normal, relation | BANK1 not in use before posting; after a committed receipt in use, MD delete → 409 `MD.FUND_ACCOUNT.IN_USE`, row kept; deactivation allowed and still in use; unreferenced CASHBOX deletes (lookup by ID → null) | I | Pass | REQ_F4115.1.9 |
| FI-FUND-USAGE-002 | State | Caller-rolled-back posting and a rejected posting (USD account, 422 `FUND_ACCOUNT_INVALID`) leave no receipt; both accounts not in use and deletable | I | Pass | REQ_F4115.1.9 |
| FI-FUND-USAGE-003 | Permission (company), boundary | Matching is by ID (other code → still true; other ID with BANK1 code → false); ID 0 and negative → false; another company asking with the same ID → false | I | Pass | REQ_F4115.1.9 |
| FI-FUND-USAGE-004 | Configuration | FinanceModule registers exactly one scoped `IFundAccountUsage` = `FinanceFundAccountUsage` | U | Pass | REQ_F4115.1.9 |
| MD-FUND (regression) | Relation | `FundSetupTests` MD-level IN_USE with the two-argument contract (test double matches code) | I | Pass | REQ_F4115.1.9 |

Not applicable: partial/batch and files (single check, no import); 400/422 (MD delete only returns 409 here); concurrency between delete and a new posting — a posting validates the fund account through MD in its own transaction and a deleted account is refused (ADR-121), two-connection races are 005a3. Front end: none (MD fund account page already shows `MD.FUND_ACCOUNT.IN_USE`).

Traceability: REQ_F4115.1.9 → BR-FI-155, ADR-124 → `FinanceFundAccountUsage`, MD `IFundAccountUsage` (two arguments), `FundAccountService.EnsureNotInUseAsync` → FI-FUND-USAGE-001～004.

## WU-FI-005a3 collection receipt and write-off races, rollback and lock timeout (2026-11-14, ADR-125)

`myerp-test-scenarios` applied to REQ_F4115.1.4 / 5.4, BR-FI-036/037/038. Real SQL with two connections in `FinancePostingServiceTests.CollectionRace.cs` (real receipt and write-off posting services; document ports are test fakes; 300 ms lock timeout for the timeout cases). Verification slice: no product change, so the tests passed on first run (ADR-125).

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-RACE-001 | Duplicate/conflict (concurrency) | Receipt 1,000; write-offs 2101 (invoice A 600) and 2102 (invoice B 600) on two connections; the second waits on the credit key without reading its document; first Posted (unapplied 400), second 422 `RECEIPT_INSUFFICIENT`; one settlement, one write-off GL key, B still 600 (FI-AR-COLL-011 same receipt) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |
| FI-COLL-RACE-002 | Duplicate/conflict (concurrency), boundary | Invoice A open 500; two write-offs of 300 each; first Posted (A 200), second 422 `ALLOCATION_INVALID` line 1; a third write-off of exactly 200 posts and A reaches 0 (FI-AR-COLL-011 same invoice) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |
| FI-COLL-RACE-003 | Duplicate (concurrency) | Same write-off claim on two connections → one settlement; the waiter returns `Unchanged` with the same settlement and allocations; document read once (FI-AR-COLL-009/011) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |
| FI-COLL-RACE-004 | Partial result, error (rollback) | After the write-off posts in the caller transaction, (a) a SQL `THROW` (SD status update) or (b) a duplicate-key `SaveChanges` (audit/SYS write) fails and the caller rolls back → 0 settlements, 0 allocations, no write-off journal or GL key, receipt unapplied 1,000 and both open AR restored; then the same write-off posts (FI-AR-COLL-012/023) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |
| FI-COLL-RACE-005 | Error (rollback) | After the receipt posts, a SQL `THROW` fails and the caller rolls back → 0 receipts, journals, `SalesCollection` GL keys and credit keys; then the same receipt posts (FI-AR-COLL-023) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |
| FI-COLL-RACE-006 | Error (timeout 409) | Another transaction holds the receipt key, then a receivable key → write-off 409 `FI.COLLECTION_WRITEOFF.LOCK_TIMEOUT`, caller transaction still open (`@@TRANCOUNT`=1), 0 rows, balances unchanged; after the holder ends it posts (BR-FI-036) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |
| FI-COLL-RACE-007 | Error (timeout 409) | Another transaction holds `ar_collection:{company}:{receipt}` → receipt posting 409 `FI.COLLECTION_POSTING.LOCK_TIMEOUT` before reading the document, caller transaction open, 0 rows; then posts (BR-FI-036) | I | Pass | REQ_F4115.1.4, REQ_F4115.5.4 |

Not applicable / deferred: 400/403/404 (covered by FI-COLL-POST-003 / FI-COLL-WO-003; no endpoint yet); batch partial results (one receipt or settlement per call); files and front end (none); SYS approval numbering and UI error display for FI-AR-COLL-012/023 (WU-FI-005b).

Traceability: REQ_F4115.1.4/5.4 → BR-FI-036/037/038, ADR-121/122/125 → `CollectionReceiptPostingService`, `CollectionWriteOffPostingService` → FI-COLL-RACE-001～007.

## WU-FI-005a2f Sales Collection Account Map Interface 5.20 (2026-11-14T19:55:50+08:00, ADR-123)

Requirement REQ_F4115.1.10. U = Vitest (`collection-map-page.spec.ts`), A = ArchitectureTests (`SalesPostingErrorTranslationTests`, COLLECTION_MAP rows), E = Playwright with mocked API (`finance-gl-collection-map.spec.ts`; the mock enforces version, zero change, MD validity, same-account and the sales-map warning like ADR-123 and every test compares saved mock data with the screen), R = Playwright against the running API and SQL Server (`real-api-finance-collection-map.spec.ts`, values read back with `sqlcmd`).

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-MAP-UI-001 | Normal | Saved accounts with MD names, version, last change; form prefilled; three languages, both themes, menu navigation and full-label `title` | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-002 | Missing | Unconfigured company: "collection receipts cannot be posted" alert, empty "Set up accounts" form | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-003 | Permission | No permission: menu hidden, route 403, no read; VIEW only: map shown, no input/form; unconfigured view-only text asks finance | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-004 | Relation (MD state) | Saved account missing / inactive / has children: per-field tag and "posting will fail" warning | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-005 | Normal | Create sends version 0 with trimmed codes; green notice version 1; saved data = screen | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-006 | Zero change | Same accounts → yellow "nothing changed", version kept; real change → green v+1 with new MD name | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-007 | Boundary / conflict of fields | Blank, spaces only, 31 characters, same code in both fields (trimmed, case-insensitive) refused on screen without a request; focus on the first invalid field | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-008 | Error 422 | One 422 shows each field's reason (MD reasons and `SAME_ACCOUNT`), focus first; saved map unchanged; editing a field clears only its reason; readable in both themes | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-009 | Conflict 409 | Stale version re-reads the other user's map, replaces input, keeps the conflict message | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-010 | Error 400/403/500 | 400 field details, 500 trace ID, 403 translated; saved block and input kept | U | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-011 | Error read | 500 with trace ID, network loss, Retry recovers; no form while the read failed | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-012 | Permission (company) | Company switch reads the other company's map, drops input/feedback; late save result ignored | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-013 | Normal | Undo restores saved codes and clears field errors | U | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-014 | Error mapping | `accountErrors` keeps only the two collection fields and known reasons (incl. SAME_ACCOUNT); unknown → generic; unusable and differs detection (never when unconfigured) | U | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-015 | Wording | Title, labels and intro name collection receipts and the fund account, never purchases / payables / input tax | U | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-016 | Warning | AR control account different from the sales invoice map: saved (green) plus yellow warning naming both codes in zh-Hant and en, both themes | U, E | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-I01 | Translation | `FI.COLLECTION_MAP` (4) in three errors.json equal backend constants, non-empty | A | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-I02 | Translation | zh-Hant / zh-Hans differ from English | A | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-UI-I03 | Translation | `collection-map.service.ts` whitelist equals backend constants | A | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-REAL-001 | Normal | finance opens the screen from the menu; TW01 seeded row (2181／1131) codes, MD names and version equal SQL; sales-map warning shown exactly when SQL codes differ; HK01 after company switch | R | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-REAL-002 | Normal / zero change | Unapplied cash changed (with spaces) → green v+1, SQL trimmed code and v+1; saving again → yellow, SQL unchanged; restored in `finally` | R | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-REAL-003 | Error 422 / boundary | Same code refused on screen with no PUT; 9999 (not in MD) and 2 (liability root): each field's reason, focus first, one PUT, SQL unchanged | R | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-REAL-004 | Warning | AR 1102 ≠ SD map 1131 saved v+1 in SQL with the yellow warning naming both; restored | R | Pass | REQ_F4115.1.10 |
| FI-COLL-MAP-REAL-005 | Permission | viewer reads the saved row; no form, input or save button | R | Pass | REQ_F4115.1.10 |

Not applicable: partial/batch results and files (single resource, no import); document state (no status, cannot be deleted); timeout is the network-loss path. 409 and 5xx against the real API cannot be produced on demand (covered by E and FI-COLL-MAP-HTTP-*). The server-side `SAME_ACCOUNT` reason is unreachable from the screen (the client refuses first); it is covered by U-008 and FI-COLL-MAP-HTTP-*.

Traceability: REQ_F4115.1.8／1.10 → BR-FI-154 / ADR-120／123 → `SalesCollectionAccountMapController` → `CollectionMapPage`, `CollectionMapService` → FI-COLL-MAP-UI-001–016, I01–I03, FI-COLL-MAP-REAL-001–005.

## WU-FI-005b1 collection receipt document draft (2026-11-14T20:21:12+08:00, ADR-126)

I applied `myerp-test-scenarios` to REQ_F4115.1.1–3 and BR-FI-031–034/156. Real SQL is in `FinancePostingServiceTests.ReceiptDocument.cs`. It uses real MD currencies, accounts and fund accounts and the real 005a2b posting service for the posted-reference case. The MD customer lookup, SYS numbering and the current authorization are test doubles; MD and SYS have their own tests for those. Before the migration existed, the run was red: 9/9 failed on pending model changes, meaning the table was missing. After the migration, 9/9 passed.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-DOC-001 | Normal | Draft, version 1, number taken inside the transaction, currency from the MD base currency, reference and remark trimmed (a blank remark is null), detail shows fund account code and name, audit by actor 7; a cash fund account without a ledger account can be saved | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-002 | Boundary, error 400 | All invalid fields reported together (customer, date, amount, fund account, reference, remark longer than 500); amount ≤ 0, more than 4 decimals or overflow; reference longer than 50, with a control character, or null; no number taken, no row; maximum amount 999,999,999,999,999.9999 and a 50-character reference accepted | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-003 | Relation, error 422 | Fund account unknown or in another company → `FUND_ACCOUNT_NOT_FOUND`; USD account → `FUND_ACCOUNT_CURRENCY_MISMATCH`; inactive → `FUND_ACCOUNT_INACTIVE`; unapproved customer → MD `MD.CUSTOMER.NOT_APPROVED`; nothing saved | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-004 | Duplicate, soft-deleted | Same company, fund account and reference (case-insensitive) against a live document → 409 `BANK_REFERENCE_DUPLICATE`; another fund account may reuse it; editing yourself with the same reference is allowed; after delete the reference can be reused; a reference held by a posted `ar_collection_receipt` → 409 | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-005 | Concurrency guard, schema | Filtered unique index rejects a direct-SQL live duplicate (2601/2627) but allows one when the original is deleted; check constraints reject `is_deleted=1` without `deleted_at`, and invalid JSON in `custom_fields` (547) | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-006 | State, conflict 409 | Replace bumps the version and keeps the number; a stale version → 409 `COMMON.CONCURRENCY.CONFLICT` and the row is unchanged; Rejected → edit → Draft; Pending, Approved or Posted → 422 `RECEIPT_INVALID_STATUS`, unchanged | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-007 | State, deleted record | Draft and Rejected soft-delete by version (stale → 409); Pending → 422; after delete, get, replace and delete all return 404; deleted rows are kept (number history) | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-008 | Permission | A missing CREATE, EDIT, DELETE or VIEW permission → 403 with no number taken; authorization for another company → 403; another company's ID → 404 for get, replace and delete; the original stays unchanged | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |
| FI-COLL-DOC-009 | Error, rollback | SYS number rule missing (422) → no row; company without a base currency → 422 `BASE_CURRENCY_MISSING` | I | Pass | REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.6 |

Not applicable:
- Partial or batch results and files: these are single-document commands with no import.
- 500 and timeout: no HTTP yet (005b4 covers the problem details and traceId).
- Submit, approval and posting effects: 005b3.
- Concurrent editors: the same row is serialized by UPDLOCK and the version (009 shows the stale write).
- Being referenced by other data: a Draft has no references; a Posted document cannot be deleted (status 422).

Traceability: REQ_F4115.1.1–3 → BR-FI-156 / ADR-126 → `CollectionReceiptDocumentService`, `ar_collection_receipt_doc` (REQ_DS43.115) → FI-COLL-DOC-001–009.

## WU-FI-005b2 collection settlement document draft (2026-11-14T20:52:12+08:00, ADR-127)

I applied `myerp-test-scenarios` to REQ_F4115.5.1–3 and 5.6 and to BR-FI-035/040/157. Real SQL tests are in `FinancePostingServiceTests.SettlementDocument.cs`. Receipt 1000 is posted by the real 005a2b posting service from a fake document source. Invoice receivables are written directly to `ar_posted_receivable`. SYS numbering and authorization are test doubles. Before the migration, the run was red: 13/13 matching tests failed because the fixture reported pending model changes (the tables were missing). After the migration, 13/13 passed, including the 9 new tests.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-SDOC-001 | Normal | Draft, version 1, number `AR.SETTLEMENT` taken inside the transaction, customer from the posted receipt, base currency, total = sum of lines, lines renumbered in receivable ID order, remark trimmed; detail shows the receipt's unapplied amount and each receivable's open amount; no settlement, allocation, journal, unapplied or open change; a second draft may use the whole receipt (no reservation) | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-002 | Boundary, error 400 | Missing receipt, date, empty or null lines, remark longer than 500 reported together; per-line non-positive or duplicate receivable ID and amount 0, negative or with 5 decimals, keyed by request index; more than 1000 lines; total overflow; no number taken and no row saved | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-003 | Relation, error 422 | Unposted, unknown or another company's receipt → `RECEIPT_NOT_POSTED`; settlement dated before the receipt → `RECEIPT_MISMATCH`; total 0.0001 over unapplied → `RECEIPT_INSUFFICIENT`; exactly unapplied is saved; nothing saved on failure | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-004 | Per-line reasons, no partial success | Over open, Return receivable, other customer, posted after the settlement date and missing receivable → one 422 `ALLOCATION_INVALID` whose `lineErrors` list all five in saved line order with their reasons; nothing saved; exactly open is saved | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-005 | Schema guard | Direct SQL: duplicate receivable in one document 2601/2627; a line pointing to another company's receivable, line amount 0, line number 0, header total 0, or deleted without `deleted_at` → 547 | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-006 | State, conflict 409 | Replace swaps all lines, bumps the version and keeps the number; a stale version → 409 and an invalid line → 422, both leaving the row unchanged; Rejected → edit → Draft; Pending, Approved or Posted → 422 `SETTLEMENT_INVALID_STATUS` with lines unchanged | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-007 | State, deleted record | Draft and Rejected soft-delete by version (stale → 409), keeping the number and lines; Pending → 422; after delete, get, replace and delete all return 404 | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-008 | Permission | Missing `AR.SETTLEMENT.CREATE`, `EDIT`, `DELETE` or `VIEW` → 403 with no number taken (receipt permissions do not count); authorization for another company → 403; another company's ID → 404 for get, replace and delete; the original stays unchanged | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |
| FI-COLL-SDOC-009 | Error, rollback | SYS number rule missing (422) → no header and no lines; company without a base currency → 422 `BASE_CURRENCY_MISSING` | I | Pass | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6 |

Not applicable:
- Import, batch or file results: these are single-document commands.
- 500 and timeout: no HTTP yet (005b4).
- Submit, approval and posting effects, and the source port: 005b3.
- Concurrent editors of the same document: they are serialized by UPDLOCK and the version (006 shows a stale write).
- Concurrent drafts against the same receipt are allowed by design. Posting serializes them (FI-COLL-RACE-001/002).

Traceability: REQ_F4115.5.1–3, 5.6 → BR-FI-157 / ADR-127 → `CollectionSettlementDocumentService`, `ar_collection_settlement_doc` (REQ_DS43.116), `ar_collection_settlement_doc_line` (REQ_DS43.117) → FI-COLL-SDOC-001–009.

## WU-FI-005b3a collection receipt submit, withdraw and final-approval posting (2026-11-14T21:08:36+08:00, ADR-128)

Scope: `CollectionReceiptSubmissionService` (submit / withdraw), `CollectionReceiptApprovalResultHandler` (SYS `AR.COLLECTION`), `CollectionReceiptApprovalPosting` (approve and post in the caller's transaction, also used for a zero-step workflow) and the production `IFinanceCollectionReceiptSource` (`CollectionReceiptDocumentSource`). Real SQL. The SYS engine is a test double that behaves like SYS: it saves on the caller's DbContext and allows one pending round per document. The handler is called the way SYS calls it, inside the transaction and before SaveChanges. The real SYS engine and HTTP come in 005b4. Test file: `FinancePostingServiceTests.ReceiptWorkflow.cs`. Red evidence: without the new DI registrations, 6 of 8 failed. The other two cover submit guards and withdraw, which do not use the handler or the source.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-WF-001 | Normal | Submitting a Draft makes it Pending (version 2). SYS receives `AR.COLLECTION`, the ID, number, base amount and remark. No receipt row and no journal | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-002 | Normal | Final approval posts in the same transaction: Approved is saved (version 3, which becomes the posting source version), then the receipt is posted (Dr bank, Cr unapplied cash, unapplied = amount) and the document becomes Posted (version 4). The posted fingerprint has the `FI-COLLECTION-RECEIPT-v1:` prefix. One journal | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-003 | State | Rejection makes the document Rejected with no ledger effect. Submitting a Rejected document directly → 422 `RECEIPT_INVALID_STATUS`. After an edit it is Draft and can be submitted again as a new round | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-004 | Normal (zero-step) | SYS approves immediately → the submit transaction posts. The result is Posted and includes the posting receipt (source version 3) | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-005 | Error, rollback | The fund account has no ledger account, so the final approval gets 422 `FI.COLLECTION_POSTING.FUND_ACCOUNT_INVALID` and the whole decision rolls back: the document stays Pending at version 2, with no rows. Zero-step: the submit rolls back and the document stays Draft at version 1 | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-006 | State, conflict | Withdrawing a Draft → 422. Withdrawing with a stale version → 409 and SYS is not called. Withdrawing a Pending document cancels the SYS round and returns it to Draft (version 3). It can then be edited and submitted again | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-007 | Permission, relation, conflict | Without `AR.COLLECTION.SUBMIT` → 403 (submit and withdraw). Another company → 404. Stale version → 409. SYS returns a state for another document → 409 `RECEIPT_APPROVAL_RESULT_INVALID` and everything rolls back. A fund account deactivated after saving → 422 `FUND_ACCOUNT_INACTIVE`, and SYS is not called. Pending → 422. Soft-deleted → 404 | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-008 | State | The handler type is `AR.COLLECTION`. A non-Pending document (Draft, or approving an already Posted one again) → 409 `RECEIPT_APPROVAL_STATE_CHANGED` and nothing changes. Unknown ID → 404. No transaction → InvalidOperation. A non-final status (Cancelled) → ArgumentOutOfRange | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |
| FI-COLL-WF-009 | Source port | Reads through the caller's transaction. Draft and Deleted map correctly. Another company or an unknown ID → null. The fingerprint is stable across reads and status changes but changes when the amount changes. The version is the row version. The base currency is the current MD one. A transaction that is not the caller's → InvalidOperation | I | Pass | REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.11 |

Not applicable / deferred:
- Boundary: field limits are enforced when the document is saved (FI-COLL-DOC-002). Submit copies only the saved values.
- Partial results, files: single-document commands, so not applicable.
- Two approvers or submitters at once: the row UPDLOCK plus the version serialize the submit. Posting races are FI-COLL-RACE-001–007.
- 500, timeout and UI: these need HTTP (005b4) and the screen (005c).
- Settlement submit and approval: done in 005b3b (below).

## WU-FI-005b3b collection settlement submit, withdraw and final-approval posting (2026-11-15T00:26:20+08:00, ADR-128)

Scope: `CollectionSettlementSubmissionService` (submit / withdraw), `CollectionSettlementApprovalResultHandler` (SYS `AR.SETTLEMENT`), `CollectionSettlementApprovalPosting` (approve and post in the caller's transaction, also used for a zero-step workflow) and the production `IFinanceCollectionWriteOffSource` (`CollectionSettlementDocumentSource`). Real SQL. Receipt 1000 is posted through the real receipt posting service; the SYS engine is the 005b3a test double; the handler is called the way SYS calls it. File: `FinancePostingServiceTests.SettlementWorkflow.cs`. Red first: 8/8 failed before the services were registered, then 8/8 green.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-SWF-001 | Normal | Submitting a Draft makes it Pending (version 2). SYS receives `AR.SETTLEMENT`, ID, number, total and remark. No settlement, allocation or balance change | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-002 | Normal | Final approval posts in the same transaction: Approved (version 3 = posting source version), write-off posted (unapplied 1,000 → 100, receivables 600 → 0 and 700 → 400, one more journal), document Posted (version 4); posted fingerprint `FI-COLLECTION-SETTLEMENT-v1:` + 64 hex | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-003 | State | Rejection → Rejected, no ledger or balance effect. Submitting a Rejected document → 422 `SETTLEMENT_INVALID_STATUS`. After an edit it is Draft and can be submitted again | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-004 | Normal (zero-step) | SYS approves immediately → the submit transaction posts; result Posted with the posting receipt (allocation, open 0, unapplied 750, source version 3) | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-005 | Error, rollback, recheck | Another settlement uses up the receivable while one is Pending → final approval 422 `ALLOCATION_INVALID` with `lineErrors` naming the receivable; whole decision rolls back (Pending, version 2, balances unchanged). Submit re-checks a stale draft → same 422 with `lineErrors`, SYS not called, still Draft. Zero-step with the account map missing → 422 `MAPPING_MISSING`, submit rolls back, still Draft | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-006 | State, conflict | Withdrawing a Draft → 422; stale version → 409 and SYS not called; withdrawing a Pending one cancels the SYS round → Draft (version 3); can be edited and resubmitted | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-007 | Permission, relation, conflict | Without `AR.SETTLEMENT.SUBMIT` → 403 (submit and withdraw); another company → 404; stale version → 409; SYS state for another document → 409 `SETTLEMENT_APPROVAL_RESULT_INVALID` and rollback (still Draft); Pending → 422; soft-deleted → 404 | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-008 | State | Handler type `AR.SETTLEMENT`; non-Pending (Draft, or approving a Posted one again) → 409 `SETTLEMENT_APPROVAL_STATE_CHANGED`, nothing changes (one settlement only); unknown → 404; no transaction → InvalidOperation; Cancelled → ArgumentOutOfRange | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |
| FI-COLL-SWF-009 | Source port | Header and lines (line-number order) through the caller's transaction; Draft and Deleted mapped; another company / unknown → null; fingerprint stable across reads and status changes, changes when a line amount changes; version = row version; current MD base currency; foreign transaction → InvalidOperation | I | Pass | REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7 |

Not applicable / deferred:
- Field boundaries: enforced when the draft is saved (FI-COLL-SDOC-002); submit uses the saved values.
- Partial success: a settlement posts all lines or none (BR-FI-040), covered by SWF-005.
- Concurrent approvals of different settlements on one receivable: posting locks, FI-COLL-RACE-001–007.
- HTTP status mapping, 500/timeout, permission catalog and UI: 005b4 / 005c.

## WU-FI-005b4a collection receipt HTTP (2026-11-15T00:54:25+08:00, ADR-129, REQ_F4115.1.12, BR-FI-160)

`SalesCollectionReceiptHttpTests`: real API host, SQL, SYS authorization, number generator and approval engine. Red first: 9/9 failed before the routes existed (404 / undeclared permissions); after implementation 9/9 pass.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-HTTP-001 | Permission, Swagger | Anonymous list, create and submit → 401. OpenAPI has GET/POST on the collection, GET/PUT/DELETE on `{id}`, POST `submit` and `withdraw` | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-002 | Permission | VIEW only reads (create, update, delete, submit → 403); CREATE alone cannot list or read; without SUBMIT no withdraw; without DELETE no delete. The row is unchanged | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-003 | Normal, boundary, conflict | 201 + Location, number `RC202611…` from the SYS rule, trimmed reference and remark, MD labels, unapplied null. Update → version 2; stale → 409. Invalid fields → 400 naming customerId, amount, bankAccountId, bankReference, remark. USD fund account → 422 `FUND_ACCOUNT_CURRENCY_MISMATCH`. Same reference in other case → 409 `BANK_REFERENCE_DUPLICATE`. Delete with stale version → 409; delete → 204, then 404; the reference can be reused. Audit rows written | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-004 | Query, company scope | Default order business date descending; sort amount; status, keyword (case-insensitive), date range, customer and fund account filters; page 2 of 3; posted row shows unapplied amount and MD labels. Bad sort, status Deleted, reversed dates, customerId 0, pageSize 201 → 400. Another company: empty list, 404 on read, update and submit | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-005 | State, normal | Real one-step flow: submit → Pending (approval Pending, posting null); update, delete and resubmit → 422 `RECEIPT_INVALID_STATUS`; withdraw → Draft (approval Cancelled); submit again; SYS approve → Posted in the same decision, unapplied = amount, one journal; withdraw Posted → 422 | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-006 | State | SYS reject → Rejected, no receipt row; edit → Draft; submit again → Pending | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-007 | Normal (zero-step) | No flow → submit returns Posted with approval Approved and posting amount/unapplied | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-008 | Error, rollback | Fund account deactivated after submit → SYS approve 422 `FI.COLLECTION_POSTING.FUND_ACCOUNT_INVALID`; receipt and SYS round stay Pending, no rows. Submitting another receipt → 422 `FUND_ACCOUNT_INACTIVE` and no SYS round. Reactivated → the same round approves and posts | I | Pass | REQ_F4115.1.12 |
| FI-COLL-HTTP-009 | Configuration | No `AR.COLLECTION` number rule → 422 `SYS.NUMBER_RULE.NOT_CONFIGURED`, nothing saved | I | Pass | REQ_F4115.1.12 |

Not applicable / deferred:
- Partial success: a receipt is a single document; no batch operation.
- 500 / timeout: the shared ProblemDetails handler (traceId) is covered by SYS/P0 tests; UI handling in 005c.
- Concurrency of two writers: version 409 above; posting races in FI-COLL-RACE-001–007.
- Files: no import on this route.

## WU-FI-005b4b collection settlement HTTP (2026-11-15T01:20:10+08:00, ADR-130, REQ_F4115.5.8, BR-FI-161)

`CollectionSettlementHttpTests`: real API host, SQL, SYS authorization, number generator and approval engine. The receipt (1,000) is created and posted through the receipt HTTP routes (zero-step flow); invoice receivables A (400) and B (700) of the receipt customer and one of another customer are written to FI's own `ar_posted_receivable`. Red first: 9/9 failed before the routes and permissions existed; after implementation 9/9 pass (one failure on the way was a real company-filter leak, see optimization log).

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-SHTTP-001 | Permission, Swagger | Anonymous list, create and submit → 401. OpenAPI has GET/POST on the collection, GET/PUT/DELETE on `{id}`, POST `submit` and `withdraw` | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-002 | Permission | VIEW only reads (create, update, delete, submit → 403); CREATE alone cannot list or read; without SUBMIT no withdraw; without DELETE no delete; all `AR.COLLECTION.*` codes cannot list or submit settlements. Row unchanged | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-003 | Normal, boundary, conflict, error | 201 + Location, number `WS202611…`, customer from receipt, total 700.5 = line sum, lines in receivable ID order with open amounts, trimmed remark, receipt number and unapplied 1,000. Update → version 2; stale → 409. Invalid fields → 400 naming receiptId, remark, `lines[0].receivableId`, `lines[1].amount`. Lines exceeding open / other customer / unknown receivable → 422 `ALLOCATION_INVALID` with one `lineErrors` entry each (reason codes); total above unapplied → 422 `RECEIPT_INSUFFICIENT`; Draft receipt → 422 `RECEIPT_NOT_POSTED`; nothing saved. Delete stale → 409; delete → 204, then 404. Audit rows | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-004 | Query, company scope | Default order business date descending; sort totalAmount; status, date range, keyword (lower-case number), customer and receipt filters; page 2 of 3; row shows line count, MD label and receipt number. Bad sort, two sort fields, status Deleted, reversed dates, customerId 0, receiptId -1, pageSize 201 → 400. Another company: empty list, 404 on read, update and submit | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-005 | State, normal | Real one-step flow: submit → Pending; update and delete → 422 `SETTLEMENT_INVALID_STATUS`; withdraw → Draft (Cancelled); submit again; SYS approve → Posted in the same decision: receipt unapplied 449.75, receivable A open 0, B 549.75, one settlement row; withdraw Posted → 422 | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-006 | State | SYS reject → Rejected, unapplied unchanged, no settlement row; edit → Draft; submit again → Pending | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-007 | Normal (zero-step) | No flow → submit returns Posted, approval Approved, posting object; unapplied 901 | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-008 | Error, rollback | Two Pending settlements on receivable A (300, 200); approving the first succeeds; approving the second → 422 `ALLOCATION_INVALID` with `lineErrors` `[{line 1, A, EXCEEDS_OPEN}]`; settlement and SYS round stay Pending, still one settlement row. Withdraw, change to receivable B, resubmit, approve → Posted | I | Pass | REQ_F4115.5.8 |
| FI-COLL-SHTTP-009 | Configuration | No `AR.SETTLEMENT` number rule → 422 `SYS.NUMBER_RULE.NOT_CONFIGURED`, nothing saved | I | Pass | REQ_F4115.5.8 |

Not applicable / deferred:
- Partial success: BR-FI-040 forbids it; every bad line is reported and nothing is saved (003, 008).
- 500 / timeout: shared ProblemDetails handler covered by SYS/P0 tests; UI handling in 005c.
- Concurrent posting races: FI-COLL-RACE-001–007 and FI-COLL-SWF-005.
- Files: no import on this route.

## WU-FI-005c1 collection receipt screens (2026-11-15T01:49:40+08:00, ADR-131, REQ_F4115.1.13, interfaces 5.21–5.23)

Unit tests are in `collection-receipt.spec.ts` (Vitest). The mocked E2E is `tests/e2e/specs/finance-ar-collection-receipt.spec.ts`: an in-memory server that follows the ADR-129 contract. Every E2E step that changes data asserts both the screen message and the saved mock data.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-UI-U01 | Boundary | Required fields; amount 0 → must be > 0; 5 decimals, negative and 16 integer digits are refused; 999,999,999,999,999.9999 is accepted; reference 50 is accepted, 51 is too long, a line break is a control character; remark 501 is too long | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-U02 | Boundary | Request JSON writes 999999999999999.9999 exactly, trims the reference and sends a blank remark as null; a non-decimal amount throws | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-U03 | Error | 400 field names (`Amount`, `$.bankReference`) map to form fields; 422 maps to none | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-U04 | Translation | Every whitelisted code exists in three errors.json files; `fi.collectionReceipt` keys are identical in three languages | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-001 | Normal, state | Exact amounts; unapplied shows only once Posted; each state shows only its allowed actions | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-002 | Permission | VIEW only: no create button or row actions | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-003 | Empty, boundary | Empty and search-empty show different text; a reversed range is refused without a request | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-004 | Normal | Submit posts at once → success states the unapplied cash and that no invoice is settled; the row is re-read | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-005 | State | Submit → Pending notice; withdraw sends the version; delete asks for confirmation (danger) and sends the version; each notice names the document | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-006 | Conflict, 422 | 409 and `FI.COLLECTION_POSTING.MAPPING_MISSING` show the reason, re-read the list and show no success | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-007 | 500, detail | 500 shows the trace ID; after a 500 or network loss the table says "The list could not be loaded", never "No collections yet" (WU-FI-005c1-LOADFAIL); detail shows the state hint, unapplied and the journal | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-008 | Company | A company switch reloads the list and drops the detail | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-009 | Normal, validation | Empty save shows every field reason without a request; pickers fill customer and fund account; the 19-digit amount is posted exactly with JSON content type; navigation carries the document number; the unsaved flag clears | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-010 | Conflict, 422 | Edit loads exact amount text; Rejected hint; PUT carries the version; duplicate reference (409) appears under its field without a reload offer; an inactive fund account (422) moves the reason to the fund field | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-011 | State, 409 | Pending opens read-only with the reason and Save disabled, with no request; a 409 offers reload, and reloading clears the error | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-012 | Company | A switch while creating returns to the list without the unsaved prompt | U | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-101 | Normal, i18n, theme | Menu → list; exact amounts; newest first; three languages × two themes; dark contrast; detail state hint and journal; no horizontal overflow and no overflowing money cell (UX regression guard); bank reference header and a real-length reference keep ≥ 120 px and at most two lines (WU-FI-005c1-REFCOL) | E | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-102/103 | Validation, normal | On-screen validation with no write and focus on the first error; pickers; 19-digit amount and trimmed reference saved (data checked); submit posts → notice gives the unapplied cash and that no invoice is settled; row and data are Posted with the same unapplied amount | E | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-104/105 | Conflict, 422, state | Duplicate reference under the field, data unchanged; corrected save turns Rejected into Draft v4; missing map refuses posting and the row and data stay Draft; Pending flow; the locked form explains why; withdraw; delete after confirmation removes the row and the data | E | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-106 | Empty, error | Empty, search-empty, reversed range, 500 with trace ID, network loss (dark), table shows load-failed text and no empty text on both failures (WU-FI-005c1-LOADFAIL), recovery | E | Pass | REQ_F4115.1.13 |
| FI-COLL-UI-107 | Permission | VIEW only: no actions, `/new` forbidden, no writes; no permission: menu hidden, route forbidden, no read | E | Pass | REQ_F4115.1.13 |

Not applicable / deferred:
- Partial results: single-document actions; no batch operation on this screen.
- Files: no import or export on this screen. Export and print with the settlement list are left for a later P2 list improvement.
- Timeout: shared HTTP handling (network message) is covered here; a long-running timeout is the shared interceptor's job (P0 tests).
- Real API: WU-FI-005c3, after the number-rule seed.

## WU-FI-005c2a open receivable read API (2026-11-15T05:19:06+08:00, ADR-132, REQ_F4115.5.9, BR-FI-162)

`OpenReceivableHttpTests`: real API host, SQL and SYS authorization. Receivables are written directly to FI's own `ar_posted_receivable`: company A customer — Older (10-31, original 1,000, open 250.1234), SameDayFirst (11-02, 400), SameDaySecond (11-02, 700), settled (open 0); another customer (500); company B same customer ID (900). Red first: 5/5 failed without the route; after implementation 5/5 pass.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-OPEN-001 | Permission, Swagger | Anonymous → 401; OpenAPI has GET on the route | I | Pass | REQ_F4115.5.9 |
| FI-COLL-OPEN-002 | Permission | VIEW → 200; CREATE only, or all receipt permissions → 403 `COMMON.PERMISSION.DENIED` | I | Pass | REQ_F4115.5.9 |
| FI-COLL-OPEN-003 | Normal, boundary, company scope | Only open > 0 rows of the customer, posting date ascending with ID tie-break; exact 4-decimal amount, source type/ID, currency, date; settled, other customer and other company excluded; unknown customer → empty | I | Pass | REQ_F4115.5.9 |
| FI-COLL-OPEN-004 | Filter, sort, paging | postedOnOrBefore inclusive (11-01 → 1 row, 11-02 → 3, 10-30 → 0); openAmount asc/desc; -postingDate; page 2 of size 2 with total 3 | I | Pass | REQ_F4115.5.9 |
| FI-COLL-OPEN-005 | Error | Missing / 0 / negative customerId, sort outside whitelist, two sort fields, pageSize 201 → 400 naming the field | I | Pass | REQ_F4115.5.9 |

Not applicable / deferred:
- Writes, partial success, files, concurrency: read-only route; posting re-check covered by FI-COLL-SHTTP-008.
- Deleted records: receivables are never deleted; settled ones are covered by open = 0.
- 500 / timeout: shared ProblemDetails handler (SYS/P0 tests); UI handling in 005c2b.

## WU-FI-005c2b1 collection settlement list screen (2026-11-15T05:54:34+08:00, ADR-133, REQ_F4115.5.10, interface 5.24)

Unit tests are in `collection-settlement.spec.ts` (Vitest). The mocked E2E is `tests/e2e/specs/finance-ar-collection-settlement.spec.ts`. It uses an in-memory server that follows the ADR-130 contract and keeps receivable open amounts and collection unapplied cash as exact 4-decimal values. Every E2E step that changes data checks both the screen message and the mock data. The tests were written before the page was finished but passed on their first run, so no red run is recorded. The UX-review guards were added after the findings and failed before the fixes (line-error spacing, load-failed text).

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-SETL-UI-U01 | Error, boundary | 422 `lineErrors` are read in line order. Malformed entries, non-422 responses and non-array payloads give no line errors | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-U02 | Error | A known line reason maps to `errors.FI.COLLECTION_WRITEOFF.LINE.*`; an unknown one falls back to the generic line text | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-U03 | Translation | Every whitelisted code and line reason is in all three errors.json files. The menu label exists in three languages. `fi.collectionSettlement` keys are identical across the three languages | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-001 | Normal, state | 19-digit total is exact. The collection number is shown, or `#id` when it is missing. Each state shows only its allowed actions | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-002 | Permission | VIEW plus receipt SUBMIT/DELETE shows no row actions | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-003 | Filter, empty, boundary | Trimmed keyword, status and dates are sent. Empty and search-empty differ. A reversed range sends no request | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-004 | Normal | Submit sends the version and posts at once. The success notice gives the exact amount applied, the receivable count, the collection number and the unapplied cash left | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-005 | State | Pending notice says no receivable was reduced. Withdraw sends the version. Delete asks for confirmation (danger) and sends the version | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-006 | State | A cancelled delete sends nothing | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-007 | 422, partial | ALLOCATION_INVALID lists every bad line in line order with its reason, shows no success and re-reads the list. The next refusal (RECEIPT_INSUFFICIENT) clears the old line reasons | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-008 | Conflict, state | A 409 on delete and a 422 SETTLEMENT_INVALID_STATUS on submit show the reason and the current status | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-009 | 500, detail | 500 shows the trace ID, and the table says it could not load (not "No settlements yet"). Detail shows the state hint, exact total, collection unapplied, exact line amounts and open amounts, and closes | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-010 | Deleted record | A detail 404 shows "no longer exists" and re-reads the list | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-011 | Company, state | An unposted collection shows "Collection not posted". A company switch reloads the list and drops the detail | U | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-101 | Normal, i18n, theme | Menu → list. Exact totals, newest first, in three languages × two themes, with dark contrast. Detail lines and balances. No horizontal overflow | E | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-102/103 | 422 lines, normal, data | A line over its open amount is refused. The line reason is on screen, and the settlement, open amounts and unapplied cash are unchanged. After the receivable reopens, submit posts. The notice amounts match the mock balances (open 100 / 0, unapplied 250.3766), and the detail shows the same. Guards: numbers do not wrap; the caption sits above the lines | E | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-104 | State, conflict | Pending notice; open amount unchanged; withdraw back to Draft. A stale delete (409) keeps the row and the data. The retried delete removes the row and the data | E | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-105 | Empty, error | Empty, search-empty, reversed range, 500 with trace ID and load-failed text (guard), network loss (dark), recovery | E | Pass | REQ_F4115.5.10 |
| FI-SETL-UI-106 | Permission | VIEW plus receipt permissions: no actions, no writes. Receipt VIEW only: settlement menu hidden, route forbidden, no read | E | Pass | REQ_F4115.5.10 |

Not applicable / deferred:
- Create / edit, field validation, 400 `lines[i].*`: allocation form, WU-FI-005c2b2.
- Partial results: a settlement posts all lines or none (BR-FI-040). Refused lines are covered by FI-SETL-UI-007/102.
- Files: no import or export on this screen.
- Timeout: covered by shared HTTP handling (network message). Long timeouts are tested by the shared interceptor (P0).
- Real API: WU-FI-005c3.

## WU-FI-005c2b2 collection settlement allocation form (2026-11-15T06:28:29+08:00, ADR-134, REQ_F4115.5.11, BR-FI-163, interface 5.25)

Unit tests are in `collection-settlement-form.spec.ts` and `collection-settlement.spec.ts` (019–020). The mocked E2E extends `finance-ar-collection-settlement.spec.ts`: the in-memory server now accepts POST / PUT with the BR-FI-157 draft checks (collection posted, date, customer, posted-after-date, open amount, unapplied cash, `lineErrors`), serves open receivables (ADR-132 filters) and posted collections. Every E2E save checks the screen message and the mock data. The tests were written alongside the form and passed on their first run, so no red run is recorded; the two UX-review guards (open amount refresh, stale messages) were added after the findings and fail without the fixes.

| Test Case ID | Category | Scenario | Level | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-SETL-UI-U04 | Boundary | Exact 1/10000 units: 19-digit amounts add without rounding; grouping removed; >4 significant decimals, negative and empty are invalid | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-U05 | Boundary, validation | Required collection / date / lines; date before collection; empty, >4 decimals, zero, >15 integer digits, over open amount; total over unapplied (and exactly equal passes); 1001 lines; remark 501 | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-U06 | Normal | Request JSON keeps every digit in screen order, adds the version, blank remark → null; invalid amount throws | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-U07 | 400 | `lines[i].amount` / `$.lines[i].ReceivableId` / header fields map case-insensitively; non-400 maps to none | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-U08 | Permission | New needs CREATE, Edit needs EDIT; both have the unsaved-changes guard | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-012 | Validation | Empty save names collection and lines without a request; Add receivables disabled with its reason until a collection is chosen | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-013 | Normal | Collection picker reads Posted only; date moved to the collection date; receivable picker reads customer + postedOnOrBefore; prefill capped by unapplied (200 / 50.5 / empty); exact total and remaining; exact POST; list notice state | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-014 | Validation, boundary | Line over open and total over unapplied are refused on screen; remaining -0.0001; correcting an amount removes the stale messages | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-015 | Relation | Another customer's collection drops chosen lines; the same customer keeps them | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-016 | 400, 422 | Edit loads Rejected; PUT has the version; 400 line field on its line; 422 `lineErrors` on lines by receivable (unknown reason → generic text); open amounts re-read (missing → 0); screen then refuses the old amount; RECEIPT_INSUFFICIENT shown under the collection and clears line reasons | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-017 | State, 409 | Pending opens read-only with the reason (inputs disabled, no save request); 409 offers reload, which clears the error | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-018 | 500, company | Read 500 shows trace ID and no form; company switch returns to the list without the unsaved prompt | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-019/020 | Permission, state | New and Edit links (Draft / Rejected only) with CREATE / EDIT; none without; hints say editable | U | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-107 | Normal, validation, i18n, theme, data | New → empty-save reasons → collection → date before collection refused → receivables as of date (only 2 offered) → prefill → over-open / over-unapplied refused (no write) → correction drops messages (guard) → three languages × themes, no overflow → save; notice amount and line count equal the saved Draft; open and unapplied unchanged | E | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-108 | 422 lines, 409, state, data | Edit Rejected; open-0 line refused on screen; replace line; concurrent reduction → 422 on the line, "Open now" shows the server value (guard), data unchanged; corrected save → Draft v4 with the exact line; stale edit 409 → data unchanged → reload; Pending edit URL read-only, no writes | E | Pass | REQ_F4115.5.11 |
| FI-SETL-UI-109 | Permission | VIEW + SUBMIT + receipt CREATE/EDIT: no New / Edit, both form routes 403, no writes | E | Pass | REQ_F4115.5.11 |

Not applicable / deferred:
- Partial results: a save stores all lines or none (BR-FI-157).
- Files: no import or export on this form.
- Cross-company: IDs come from current-company pickers; a company switch leaves the form (FI-SETL-UI-018); the server scopes by company (FI-COLL-SHTTP).
- Timeout: shared HTTP handling (network message, P0 interceptor tests).
- Real API and SQL: WU-FI-005c3.

## WU-FI-005c3a Demo number rules through the SYS seed contract (REQ_F4115.1.14, BR-FI-164, ADR-135)

Test class: `tests/backend.integration/MyERP.IntegrationTests/Database/NumberRuleSeedTests.cs` (real SQL, seed serial group). Red first: with the SYS seeder and FI provider registrations removed, FI-COLL-NRSEED-001～004 failed (`Assert.Single()` empty); green after registration.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-NRSEED-001 | Normal | Number-rule seeder registered after the SYS seed and before the FI seed; FI provider registered; first run adds exactly the missing FI and SD rules (including sales invoice and return), second run adds 0 | I | Pass（2026-11-27 重試，5/5） | REQ_F4115.1.14 |
| FI-COLL-NRSEED-002 | Normal (saved data) | TW01 and HK01 each have AR.COLLECTION 銷售收款 RC and AR.SETTLEMENT 收款核銷 RS, YearMonth, 4 digits, Monthly, active (read back by SQL) | I | Pass | REQ_F4115.1.14 |
| FI-COLL-NRSEED-003 | Normal (usable) | `INumberGenerator` in TW01 issues RC202611nnnn and RS202611nnnn for 2026-11-15; the transaction is rolled back so no number is used | I | Pass | REQ_F4115.1.14 |
| FI-COLL-NRSEED-004 | Duplicate / user data kept | User changes the TW01 RC prefix to TWRC and deactivates HK01 RS; reseed adds 0, prefix, active flag and version unchanged, still one rule per type; restored afterwards | I | Pass | REQ_F4115.1.14 |
| FI-COLL-NRSEED-005 | Partial result (all or nothing) | One valid and one invalid declaration (prefix with a space) → exception naming QB, QB.SEED_BAD and prefix; the valid rule is not written either | I | Pass | REQ_F4115.1.14 |
| FI-COLL-NRSEED-006 | Boundary / conflict | FI plan normalized; trimmed/upper-cased type, name and prefix; same type from FI and SD (case-insensitive) refused naming both; monthly reset with year-only date, blank name, 101-char name, sequence length 2 and 11, type without a dot, 11-char prefix → refused naming the field | U | Pass | REQ_F4115.1.14 |

Not applicable:

- Permission / cross-company: the seed runs only from the Development command line (ADR-023, `DataSeedRunner` refuses other environments, SYS-SEED tests); it writes only the demo companies from `ISeedCompanyDirectory`.
- State: number rules have no workflow states; the inactive case is FI-COLL-NRSEED-004.
- Soft-deleted code: number rules cannot be deleted (no soft delete column).
- Concurrency (409): the seed is a single command-line run inside one transaction; the unique index `ux_sys_number_rule_company_id_document_type` stops a duplicate.
- Error display / files: no screen and no file; the Number rules screen shows the seeded rules (SYS tests).
- Real API E2E with the seeded rules: WU-FI-005c3b.

Traceability: REQ_F4115.1.14 → BR-FI-164, ADR-135 → `ISeedNumberRuleProvider`, `NumberRuleDemoSeeder`, `FinanceNumberRuleSeeds` → FI-COLL-NRSEED-001～006.

## WU-FI-005c3b1 Real-API E2E for sales collections (ADR-136, REQ_F4115.1.13／1.14, REQ_F4115.5.11)

Spec: `tests/e2e/specs/real-api-finance-collection.spec.ts` (R = Playwright against the running API, SYS approval and SQL Server via `tools/scripts/Invoke-RealApiE2E.ps1 -Specs specs/real-api-finance-collection.spec`; values read back with `sqlcmd`). Arrange through the MD API (admin): a fresh approved customer and a TWD bank fund account on ledger 1102, unique per run. Shared guards: no console error, no 5xx, no raw i18n key. Screenshots `tests/qa/FI/screenshots/6.26-real-*`.

| Test Case ID | Category | Scenario | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-COLL-REAL-001 | Normal (screen = data) | finance opens Sales collections from the menu, picks the customer and fund account by keyword, types a grouped amount and a padded reference, saves → green "已儲存收款單 RCyyyyMMnnnn（草稿）"; SQL: one Draft with customer, fund, exact amount, TWD, trimmed reference and the seeded RC number (ADR-135); no AR row; list shows 草稿, amount with TWD, unapplied — | R | Pass | REQ_F4115.1.13, REQ_F4115.1.14, REQ_F4115.5.11 |
| FI-COLL-REAL-002 | Normal (zero-step posting) | No active AR.COLLECTION flow: Submit → "已核准並過帳：未核銷款 n TWD", "尚未核銷任何發票", 已過帳, unapplied = amount; SQL: Posted, `ar_collection_receipt` amount = unapplied, journal Dr 1102 / Cr seeded unapplied-cash account; detail journal link = SQL journal ID | R | Pass | REQ_F4115.1.13, REQ_F4115.1.14, REQ_F4115.5.11 |
| FI-COLL-REAL-003 | State (SYS approval) | One-step flow (manager, no self-approval): Submit → "已送審，等待審批；尚未過帳", 審批中, unapplied —; SQL Pending and no AR row; manager approves via SYS API → list re-read shows 已過帳 and unapplied = amount, SQL Posted | R | Pass | REQ_F4115.1.13, REQ_F4115.1.14, REQ_F4115.5.11 |
| FI-COLL-REAL-004 | Empty (screen = data) | Settlement form: pick the posted receipt by number → customer and unapplied shown; SQL has no open receivable for the fresh customer and the receivable picker shows 暫無資料 with Confirm disabled; cancel keeps "no lines" | R | Pass | REQ_F4115.1.13, REQ_F4115.1.14, REQ_F4115.5.11 |
| FI-COLL-REAL-005 | Normal, state, relation, data | Via MD, INV and SD APIs create an Approved customer, stock, Approved order, Posted delivery and Posted invoice. Verify FI has one open AR source. On screen allocate a Posted collection to that AR, save Draft, submit to a one-step SYS flow, then manager approves. Draft and Pending leave both balances unchanged; Posted reduces AR to zero and collection unapplied by exactly 420. Screen notice, state and detail must agree with SQL document, allocation and balances. | R | DEFER: memory gate 2026-11-27; test authored, real API not run | REQ_F4115.1.13, REQ_F4115.1.14, REQ_F4115.5.11 |

Not applicable / covered elsewhere:

- Settling a real posted receivable (AR open and unapplied both reduced): WU-FI-005c3b2, waits for an AR source (SD-007a); ADR-136.
- Validation, 409, 422, 5xx, network loss and three languages / dark mode: E (mocked) FI-COLL-UI-101～106 and FI-SETL-UI-*; real 5xx cannot be produced on demand.
- Permission: AR.COLLECTION permissions are covered by FI-COLL-HTTP-*; files and batch results do not apply.
- FI-COLL-REAL-005 boundary: one line of 420.0000 is below the collection balance; exact four-place arithmetic is checked in SQL. Max 1000 lines and date limits are covered by FI-SETL-UI-U05 and FI-AR-COLL integration tests.
- FI-COLL-REAL-005 conflict, cross-company, invalid state, 400/409/422/500 and network: FI-COLL-SHTTP, FI-SETL-UI-007/008/009/014/016/018 and FI-SETL-UI-102/105 cover those paths. The real API spec covers the committed state transition and same-company link. A settlement is atomic; partial/all-skipped batch results do not apply (BR-FI-040). No file is involved.

Traceability: REQ_F4115.1.13／1.14, REQ_F4115.5.11 → ADR-129／135／136 → `SalesCollectionsController`, `CollectionReceiptPage`, `CollectionSettlementForm` → FI-COLL-REAL-001～004.

## WU-P0-043 DocGen source-reference consistency (2026-11-25T21:44:40+08:00)

This is a source-document validation unit for the existing FI, PUR and INV requirements. The initial real-SQL isolated DocGen run was red with 13 errors and 614 warnings; after source corrections and traceability tests the final run was green with 0 errors and 613 warnings. The warnings are incomplete module documentation and remain visible in the generated report. No business endpoint or screen changed.

| Test Case ID | Category | Description | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| FI-DOCGEN-001 | Normal and relationship | Real-SQL isolated output resolves each FI interface 5.21–5.25 and Save Draft reference to an explicit defined functional requirement; no `UNKNOWN_REQ_F`. | I | REQ_F4115.1.13, REQ_F4115.5.10, REQ_F4115.5.11 | Pass |
| FI-DOCGEN-002 | Duplicate and boundary | Each SRS data-structure ID is unique; FI source keeps ADR-106 ID 189, PUR receipt line receives unused ID 211, and the ID counter advances to 211. | I | REQ_F4115.8.1, REQ_F4113.2.2 | Pass |
| FI-DOCGEN-003 | Error and file | Invalid business-rule reference in INV test plan is kept as a rule citation outside the Related REQ_F column; generated consistency report returns 0 Error and process exit 0. | I | REQ_F4114.12.1 | Pass |

Partial results, permissions, document states and client errors 400/409/422/500/timeout are not applicable to WU-P0-043: it edits only read-only Markdown references. SQL schema is checked through the normal Windows-integrated connection; no file import or business data mutation occurs. DocGen unit tests (22/22) cover source parsing and output behavior; the real-SQL run covers the repository's actual references.
## WU-FI-002c2 sales source trace screen (interface 5.26)

WU-FI-SRC-URL supplements this read-only interface. Scenarios follow `myerp-test-scenarios`:

| ID | Category | Scenario / expected screen and saved data | Level | REQ_F | Result |
|---|---|---|---|---|---|
| FI-SRC-URL-001 | Normal | A direct link restores submitted type/customer/date filters, page, size, sort and FI source detail; reload repeats the same API query and saved detail, with no success toast. | U,E | REQ_F4115.8.3 | Pass: U and targeted E 1/1 |
| FI-SRC-URL-002 | Boundary | Invalid type, unsafe ID, impossible date, unsupported sort/size and source ID use defaults; a linked page beyond results re-reads page 1. Draft input does not alter URL or paging query before Search. | U | REQ_F4115.8.3 | Pass |
| FI-SRC-URL-003 | Permission/company | Route still requires VIEW; company switch drops prior filters, page and detail before re-reading, so stale company data cannot appear. | U; existing I,E | REQ_F4115.8.3 | Pass: U; existing FI-SRC-UI-005 |
| FI-SRC-URL-004 | Error/state | Opened source is a read-only committed FI ID. Closing it removes `source`; a missing/failed detail still shows the existing translated reason and retry. URL state never claims posting succeeded. | U,E | REQ_F4115.8.3 | Pass: U and targeted E 1/1; existing FI-SRC-UI-007 error states |

Duplicate/deleted code, 409 version conflicts, partial batch results, relation writes and files do not apply to this read-only URL change. Existing FI-SRC-UI-003/004/006/007/008 cover the relevant read and error states.

| ID | Category | Scenario / expected screen and saved data | Level | REQ_F | Result |
|---|---|---|---|---|---|
| FI-SRC-UI-001 | Normal | Invoice and return rows show exact amounts; detail shows receivable, GL ID, credit allocation and original SD invoice source key matching GET detail and saved FI/SD/GL rows. | U,E | REQ_F4115.8.3 | Pass: page U + mock E + FI-SRC-REAL-001 SQL/E |
| FI-SRC-UI-002 | Boundary | Empty list and filtered no match differ; customer ID must be positive safe integer, date range ordered, source key ID positive safe integer; 10/20/50/100 paging and ID/date sorting. | U,E | REQ_F4115.8.3 | Pass: page U + mock E; paging/sort from nz-table/API 002c1 |
| FI-SRC-UI-003 | Duplicate/conflict | Read-only history has no duplicate code, deleted-code or optimistic write; same permanent key lookup returns the one committed source, absent key gives 404. | I,E | REQ_F4115.8.3 | Pass: 002c1 API I + mock E + FI-SRC-REAL-001 |
| FI-SRC-UI-004 | Partial result | No batch write; zero matches is informational, never a success toast. | E | REQ_F4115.8.3 | Pass: mock E |
| FI-SRC-UI-005 | Permission | Route and menu need VIEW; anonymous 401, missing VIEW 403, other-company source 404; scope is company-wide because FI source lacks branch/owner dimension. | I,E | REQ_F4115.8.3 | Pass: 002c1 API I + menu/route E |
| FI-SRC-UI-006 | State/relation | Only committed FI sources appear. Draft/Pending SD rows have no FI record; linked invoice and return remain traceable after posting. No create, delete or disabled write action exists. | I,E | REQ_F4115.8.3 | Pass: 002c1 API I + FI-SRC-REAL-001 SQL/E |
| FI-SRC-UI-007 | Error | 400 validation, 403 permission, 404 source, 500 with trace ID, timeout and network each show a translated reason and a retry path; failed read never claims empty. 409/422 write conflicts do not apply to GET. | U,E | REQ_F4115.8.3 | Pass: service/page U, mock E, 002c1 API I |
| FI-SRC-UI-008 | File | Not applicable: page has no file input or export. | — | REQ_F4115.8.3 | N/A |

## WU-FI-003c2 purchase payable source trace screen (interface 5.28)

`myerp-test-scenarios` categories below; API-level permission/company/400 cases are covered by WU-FI-003c1 FI-PUR-READ-001～009.

| ID | Category | Scenario / expected screen and saved data | Level | REQ_F | Result |
|---|---|---|---|---|---|
| FI-PSRC-UI-001 | Normal | Foreign-currency (USD 105 at 32 → TWD 3,360) and TWD rows show exact amounts; detail shows components, rate, journal and payable original/open matching GET detail; FI-PSRC-REAL-001 matches saved `pur_purchase_invoice`, `ap_purchase_source`, `ap_posted_payable` and `gl_journal` (Posted, debit = credit = 8.4). | U,E | REQ_F4115.9.3 | Pass: page U + mock E + real SQL/E |
| FI-PSRC-UI-002 | Boundary | Empty and filtered no match differ; supplier and invoice IDs must be positive safe integers (0, 1.5, 2^53+1 refused without request); reversed dates refused; blank filters and unchecked open-only are not sent. | U,E | REQ_F4115.9.3 | Pass |
| FI-PSRC-UI-003 | Duplicate/key | Permanent key lookup returns the one committed source (mock and real); a never-posted PUR invoice gives 404 "may not be posted yet" and SQL has no FI row. Read-only: no duplicate code or optimistic write applies. | U,E | REQ_F4115.9.3 | Pass |
| FI-PSRC-UI-004 | Partial/state | Open-only filter removes the fully paid row; detail tag is Unpaid while base open > 0 and Fully paid at 0; a source whose payable is missing shows "Payable missing", never 0, and its detail shows the inconsistent-state error with trace ID. | U,E | REQ_F4115.9.3 | Pass |
| FI-PSRC-UI-005 | Permission | Without `AP.PURCHASE_SOURCE.VIEW` the menu item is hidden while other AP items stay, and the direct route goes to /forbidden with zero source reads; real VIEWER can read. | E | REQ_F4115.9.3 | Pass |
| FI-PSRC-UI-006 | Company | Company switch clears detail/lookup, reloads, and discards a late detail response from the previous company. | U | REQ_F4115.9.3 | Pass |
| FI-PSRC-UI-007 | Error | 400/403 mapped to translated messages; 404, 500 with trace ID, inconsistent 500, network and 15 s timeout each show a reason and retry; failed list never claims empty. 409/422 do not apply to GET. | U,E | REQ_F4115.9.3 | Pass |
| FI-PSRC-UI-008 | File | Not applicable: page has no file input or export. | — | REQ_F4115.9.3 | N/A |
| FI-PSRC-UI-009 | i18n | All `fi.purchaseSource` keys and `errors.FI.PURCHASE_SOURCE` exist in en / zh-Hant / zh-Hans. | U | REQ_F4115.9.3 | Pass |

### WU-FI-PSRC-URL shareable trace state

| ID | Class | Scenario | Level | Requirement | Result |
|---|---|---|---|---|---|
| FI-PSRC-URL-001 | Normal | Direct link restores submitted supplier/invoice/date/open-only filters, page, size, sort and FI detail. Reload repeats the same saved list/detail API reads; closing detail removes only `source`. No success toast. | U,E | REQ_F4115.9.3 | Pass: U and targeted E 1/1 |
| FI-PSRC-URL-002 | Boundary | Invalid or unsafe IDs, impossible/reversed dates, unknown open-only, unsupported size/sort/source fall back to defaults; a page beyond results re-reads page 1. Editing an unsubmitted filter leaves the URL and next-page request on the applied filter. | U | REQ_F4115.9.3 | Pass |
| FI-PSRC-URL-003 | Permission/company | Existing VIEW route guard still controls direct links; company switch removes the former company's query and FI detail before another read. | U; existing E | REQ_F4115.9.3 | Pass: U; FI-PSRC-UI-005 |
| FI-PSRC-URL-004 | Key/error/state | Permanent PUR invoice lookup writes the resolved FI ID to `source`; missing or failed detail retains the translated error and retry. Closing the read-only detail never claims a new posting. | U; existing E | REQ_F4115.9.3 | Pass: existing FI-PSRC-UI-003/007; URL guard |
| FI-PSRC-URL-005 | File, duplicate, partial, relation | Not applicable: URL state is read-only, with no file, write, batch, delete or relationship mutation; 409/422 write conflict does not apply. | — | REQ_F4115.9.3 | N/A |

Evidence 2026-12-03T16:17:27+08:00: targeted Angular unit 11/11 and mock Playwright screen 5/5; four URL-restored screenshots inspected in three languages and two themes. Existing FI-PSRC-UI cases cover empty, 400/403/404/500/network/timeout, payable state and permission.

Evidence 2026-11-30T05:54:59+08:00: frontend 1478/1478; mock Playwright `finance-ap-purchase-source` 4/4 (with AR source and other-payment specs 13/13); real API `real-api-purchase-invoice` 7/7 including FI-PSRC-REAL-001.

## WU-FI-008b3b other payment account map HTTP scenarios

`myerp-test-scenarios` categories: normal (FI-OP-MAP-HTTP-003/004), boundary (005), duplicate/concurrency (004), permission/company (001/002/003/005), state and relation (003/005/006), errors (005), partial/batch/file (N/A: one mapping per request; no file endpoint). HTTP tests assert the returned row and persisted SQL; UI messages and timeout handling belong to WU-FI-008c.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-OP-MAP-HTTP-001 | Auth/API | Anonymous GET/PUT 401; OpenAPI publishes GET/PUT and no DELETE. | I | REQ_F4115.4.7 | Pass |
| FI-OP-MAP-HTTP-002 | Permission | VIEW and EDIT are independent; unrelated AP/AR permissions denied; no write. | I | REQ_F4115.4.7 | Pass |
| FI-OP-MAP-HTTP-003 | Normal/company/state | One current-company row per Expense category, including inactive/unconfigured, current labels, ordered; exclude Income and other company. | I | REQ_F4115.4.7 | Pass |
| FI-OP-MAP-HTTP-004 | Version/audit | Create v1, identical save unchanged, update v2; stale/duplicate v0 409; inactive category allowed; CREATE/UPDATE audit. | I | REQ_F4115.4.7 | Pass |
| FI-OP-MAP-HTTP-005 | Boundary/relation/error | Blank/31-char code and negative version 400 by field; foreign/deleted/unknown category 404; Income or missing/inactive/nonpostable/non-Expense/Cost account 422 with reason; zero writes. | I | REQ_F4115.4.7 | Pass |
| FI-OP-MAP-HTTP-006 | Relation | MD rejects deletion of mapped account, allows unrelated account deletion. | I | REQ_F4115.4.7 | Pass |

The shared ProblemDetails path covers 500 with traceId; there is no front-end page in this work unit. Concurrent race is protected by the unique index and EF version token; explicit two-client collision remains for future focused verification.
## WU-FI-008c1 other payment list (REQ_F4115.4.1, REQ_F4115.4.7)

| Test Case ID | 類別 | 情境與預期 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OP-UI-001 | 正常／邊界 | 公司授權列表傳送分頁、關鍵字、狀態、含端點日期、排序；19,4 金額保留完整精度。 | U | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-002 | 權限／關聯 | 有對照查看權才載入 GL 對照；無權者只見付款，不將未取得的對照當作未設定。 | U | REQ_F4115.4.1, REQ_F4115.4.7 | 通過 |
| FI-OP-UI-003 | 正常／狀態 | 列表列顯示非 AP 費用、Draft／Pending／Rejected／Posted、MD 標籤、已過帳傳票；未設定／不可用對照有原因。 | U/E | REQ_F4115.4.1, REQ_F4115.4.7 | 部分通過：Draft／缺對照單元與模擬 E2E；其他狀態留 008c2/3 |
| FI-OP-UI-004 | 邊界／錯誤 | 反向日期在欄位旁拒絕；空列表、搜尋無結果與載入失敗各有不同訊息；500 含 traceId，可重試。 | U/E | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-005 | 重複／部分／檔案 | 不適用：此切片只讀單據，沒有寫入、批次或匯入；409／422 與保存結果由 008c2 驗。 | — | REQ_F4115.4.1 | N/A |
| FI-OP-UI-006 | 權限／跨公司／資料範圍 | 路由以 AP.OTHER_PAYMENT.VIEW 保護；API 由 008b3a 驗證公司隔離，畫面不繞過。 | U/I | REQ_F4115.4.1 | 通過：路由守衛與既有 HTTP；畫面權限截圖留 008c4 |

Playwright 008c3 須同時斷言畫面內容與從同公司 API 重新讀取的資料；本切片的模擬畫面不宣稱真實 SQL 驗收。

2026-11-27T21:47:00+08:00：定向前端 6/6、前端全量 1311/1311、模擬 Playwright 2/2；正常／空／搜尋無結果／反向日期／500 的亮暗截圖已審查。單據沒有寫入，E2E 確認請求皆為 GET；真實資料一致性屬 008c3。

## WU-FI-008c2 其他付款編輯、明細與費用對照畫面

| Test Case ID | 類別 | 情境與預期 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OP-UI-007 | 正常 | 新增 Draft、載入明細、Draft/Rejected 修改、送審（Pending 或零步驟 Posted）、Pending 撤回、Draft/Rejected 刪除；每次成功後重新讀取真實資料。 | U/E | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.6 | 通過（模擬） |
| FI-OP-UI-008 | 邊界 | 必填、真實日期、正數且最多 4 位小數、最大長度、未選類別/帳戶在欄位旁阻止請求；服務保留 19,4 原始金額文字。 | U/E | REQ_F4115.4.2 | 通過（模擬） |
| FI-OP-UI-009 | 重複/衝突 | 重複提款參考 409 指明欄位；已軟刪除的參考由後端規則決定可重用，Posted 保留參考；版本衝突 409 不覆寫，提示重新載入。 | U/I/E | REQ_F4115.4.2, REQ_F4115.4.3 | 通過（模擬） |
| FI-OP-UI-010 | 權限/公司 | CREATE/EDIT/DELETE/SUBMIT 分權，無權無動作；GL 對照 VIEW/EDIT 獨立；切換公司關閉編輯並重載；跨公司 404 不顯示其他公司明細。 | U/I/E | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6, REQ_F4115.4.7 | 通過（模擬） |
| FI-OP-UI-011 | 狀態/關聯 | Pending/Approved/Posted 不可改刪，只有 Pending 可撤回；映射缺失、類別或科目不可用顯示原因，送審 422 不宣稱成功。 | U/E | REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6, REQ_F4115.4.7 | 通過（模擬） |
| FI-OP-UI-012 | 錯誤 | 400 欄位訊息、409 重複/版本、422 業務拒絕、500 traceId、逾時和斷線都有三語可理解提示，保留輸入並可重試。 | U/E | REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6, REQ_F4115.4.7 | 通過（模擬） |
| FI-OP-UI-013 | 對照 | GL 編輯者以費用科目代碼存單列對照；changed=false 用警告；版本衝突重讀；停用類別及無效科目有原因。 | U/E | REQ_F4115.4.7 | 通過（模擬） |
| FI-OP-UI-014 | 部分/檔案 | 不適用：單筆寫入無批次部分結果、略過或檔案。 | — | REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5, REQ_F4115.4.6, REQ_F4115.4.7 | N/A |

模擬 E2E 須同時核對畫面結果與模擬伺服器資料；真實 API／SQL 與 GL 借貸斷言屬 008c3。

## WU-FI-008c3 其他付款 Playwright 真實 API／SQL 聯查

`tests/e2e/specs/real-api-finance-other-payment.spec.ts`（`Invoke-RealApiE2E.ps1 -Specs`）：admin 經 MD API 建立本輪專用 TWD 銀行資金帳戶（總帳 1102）與兩個費用類別，finance 經 `PUT /api/v1/gl/other-payment-account-map/{id}`（版本 0）把其中一個對照到 6102；`AP.OTHER_PAYMENT` 審批流程測後還原。每個情境同時斷言畫面與 sqlcmd 讀回的資料（必要時再以 API 重讀）。

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| FI-OP-REAL-001 | 正常／邊界 | 選單進入，畫面建立 Draft（收款對象與參考前後空白被修剪、中文收款對象）；SQL 欄位、OP+年月+4 位單號、版本 1；畫面修改金額與收款對象→版本 2；列表顯示「可供過帳」；無 source、AP 不變。 | E | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.7 | 通過 |
| FI-OP-REAL-002 | 正常／狀態 | 零步驟送審即過帳：畫面「已過帳」、唯讀提示、無修改／送審／刪除；source 記錄 6102 與對照版本；傳票借 6102／貸 1102 同額；AP 應付、核銷、付款 source 不變；API 重讀一致。 | E | REQ_F4115.4.3, REQ_F4115.4.4, REQ_F4115.4.5 | 通過 |
| FI-OP-REAL-003 | 狀態 | 一步 SYS 審批：送審只到待審批（可撤回、不可修改，無 GL），manager 經 SYS API 核准後列表與 SQL 為已過帳，借貸同額，AP 不變。 | E | REQ_F4115.4.3, REQ_F4115.4.4 | 通過 |
| FI-OP-REAL-004 | 重複／衝突 | 畫面持有版本 1，他人經 API 存版本 2；畫面修改得 409「其他人已修改…」，保留輸入、無成功提示；SQL 保持他人版本；重新載入顯示新值。 | E | REQ_F4115.4.2 | 通過 |
| FI-OP-REAL-005 | 關聯／錯誤 | 未對照類別：列表顯示缺對照原因；零步驟送審 422「缺少費用科目對照…」；仍為 Draft 原版本、無 source、無新傳票、無 SYS 審批實例、AP 不變。 | E | REQ_F4115.4.4, REQ_F4115.4.7 | 通過 |
| FI-OP-REAL-006 | 權限 | viewer 無新增、修改、送審、撤回、刪除及對照編輯按鈕，可看列表、明細與對照；API 送審 403，SQL 不變。 | E | REQ_F4115.4.1, REQ_F4115.4.7 | 通過 |

不適用：部分結果／批次／檔案（單筆單據）；跨公司 404 已由 FI-OP-HTTP 真實 HTTP 驗證。重複提款參考 409、刪除與撤回的真實畫面留 008c4 UX QA 截圖時一併覆蓋（後端已由 FI-OP-HTTP-002～006 驗證）。

2026-11-28T00:33:43+08:00：記憶體守衛 PASS 16.99 GiB；真實 API E2E 6/6 首次通過（56 秒）；E2E typecheck 僅既有 4 個錯誤、新 spec 無錯誤；6 張亮色繁中截圖已檢視。

## WU-FI-008c4 其他付款三語亮暗 UX QA（2026-11-28T00:54:18+08:00）

| Test Case ID | 類別 | 情境 | 層 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OP-UI-018 | 狀態 | 零步驟送審回傳 Posted：提示寫「付款 {單號} 已核准並過帳」，不得說等待審批。 | U/E/R | REQ_F4115.4.4 | 通過（單元、模擬、真實 API FI-OP-REAL-002） |
| FI-OP-UI-019 | 狀態 | 一步審批送審回傳 Pending：提示寫單號、等待審批且尚未過帳。 | U/E/R | REQ_F4115.4.4 | 通過（單元、模擬、真實 API FI-OP-REAL-003） |
| FI-OP-UI-020 | 正常 | 刪除 Draft 後編輯器把單號交給列表。 | U | REQ_F4115.4.3 | 通過 |
| FI-OP-UI-021 | 錯誤 | 409 版本衝突後「重新載入付款」為正常寬度；重複提款參考 409 不顯示重新載入（重新載入會丟棄輸入且無助修正），原因顯示在提款參考欄位下並聚焦、aria-invalid。 | U/E | REQ_F4115.4.2, REQ_F4115.4.3 | 通過 |
| FI-OP-UI-022 | 正常 | 刪除後列表顯示「草稿付款 {單號} 已刪除，提款參考已釋出」，重新讀取的列表不再有該列。 | U/E | REQ_F4115.4.3 | 通過 |
| FI-OP-UI-108 | 綜合 | 模擬 E2E：重複參考 409（保留輸入、只在欄位旁顯示原因，頁首無錯誤；WU-FI-007c4b）、版本 409、送審 500 traceId、Pending、撤回、零步驟 Posted、刪除；每步同時斷言畫面提示與模擬伺服器資料，並截三語亮暗圖。 | E | REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.4 | 通過 |

欄位驗證訊息改放在各欄位容器內（FI-OP-UI-107 斷言金額與資金帳戶原因在同一欄位內）；部分結果／檔案不適用（單筆寫入）。

## WU-FI-008c5 其他付款列表 URL 狀態（REQ_IO_A5.7.5，REQ_F4115.4.1）

依 myerp-test-scenarios 列出；只改列表前端讀取狀態，無新 API、寫入、批次或檔案。

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OP-UI-030 | 正常 | 分享連結的 keyword（去空白）、status、from、to、page、pageSize、sort 進入第一次列表請求，並還原到輸入框、下拉、日期與排序欄頭。（追溯：REQ_IO_A5.7.5） | U/E | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-031 | 邊界 | URL 關鍵字超過 50 字、未知狀態、2 月 30 日、反向日期、負頁碼、非選項筆數、非白名單排序都回預設；不顯示錯誤、不送無效請求。（追溯：REQ_IO_A5.7.5） | U/E | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-032 | 正常 | 搜尋寫入已提交條件並回第 1 頁；換頁、筆數、排序沿用已提交條件（不含未送出的輸入）並寫入 URL；預設值不寫入，使用 replaceUrl。（追溯：REQ_IO_A5.7.5） | U/E | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-033 | 邊界 | 畫面輸入反向日期不改 URL、不送請求；超出最後一頁的連結改讀第 1 頁並更正 URL；重新整理與返回後畫面請求等於 URL；1280px 下目前頁碼不需橫向捲動即可見。（追溯：REQ_IO_A5.7.5） | U/E | REQ_F4115.4.1 | 通過（頁碼可見先紅後綠） |
| FI-OP-UI-034 | 權限／公司 | 切換公司清除已還原的篩選與頁碼，重讀第 1 頁並清 URL；排序與筆數保留。路由權限沿用 FI-OP-UI-006。（追溯：REQ_IO_A5.7.5） | U | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-103 | 綜合 | 模擬 E2E：深連結 → 搜尋 → 換頁 → 重新整理 → 離開後返回 → 手改無效連結，每步斷言 URL 與實際列表請求參數一致；三語亮暗 6 張 `6.10-url-restored-*` 截圖。（追溯：REQ_IO_A5.7.5） | E | REQ_F4115.4.1 | 通過 |

不適用：重複與衝突、部分結果、檔案（唯讀查詢狀態，無寫入）；後端 400／500 錯誤提示沿用 FI-OP-UI-004／102，URL 還原不改變錯誤處理。

## WU-FI-008c6 其他付款單號深連結（REQ_IO_A5.7.6，REQ_F4115.4.1）

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OP-UI-035 | 正常 | 有效正整數 `payment` 在首輪載入還原編輯器與原有列表篩選，正規化查詢時保留 ID。（追溯：REQ_IO_A5.7.6） | U | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-036 | 正常／無障礙 | 單號是可複製的語意連結；普通點擊只在頁內開啟並更新 URL；Ctrl／Cmd／中鍵保留原生分頁操作。（追溯：REQ_IO_A5.7.6） | U/E | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-037 | 邊界／權限 | 小數、零、負數及超安全整數 ID 不開編輯器；關閉清 ID；切公司清 ID 和舊公司篩選；路由仍須 VIEW 權限，跨公司／不存在付款仍由原明細 API 拒絕。（追溯：REQ_IO_A5.7.6） | U | REQ_F4115.4.1 | 通過 |
| FI-OP-UI-104 | 正常／狀態／錯誤 | 瀏覽器點擊、重載、Ctrl 開新分頁顯示同一已保存付款，關閉清 URL；列表及詳情只發 GET，三語亮暗截圖供 UX 審查；原有 404／500 提示沿用 FI-OP-UI-107。（追溯：REQ_IO_A5.7.6） | E | REQ_F4115.4.1 | 通過（1/1） |

不適用：重複代碼／版本 409、部分成功與全部略過、批次／檔案、狀態寫入限制（本工作單元只讀深連結，既有編輯動作按文件狀態／權限管控）。

## WU-FI-003b PUR three-way-match POST with the FI public contract over real HTTP (2026-11-30T04:58:46+08:00)

Scope check: PUR-008b1～b6 already implemented `POST /api/v1/pur/invoices/{id}/post` (`PUR.INVOICE.POST`), the PUR `IFinancePurchaseInvoiceSource` and the same-transaction call to FI `IPurchaseInvoicePostingService` (service-level real SQL PUR-POST-001～006／105～108, real API Playwright PUR-INV-REAL-007). The missing piece was an authorized HTTP success path that starts from a saved invoice and its saved RESOLVE decision, plus HTTP evidence that an FI refusal does not mark the invoice Posted. The first full run exposed one product defect (PUR-POST-109 below), fixed in `PurchaseInvoicePostService`.

| Test Case ID | Class | Scenario and assertion | Level | Status | Related REQ_F |
|---|---|---|---|---|---|
| FI-PUR-HTTP-001 | Normal／state／partial／duplicate | Real API create (USD 5×2.1, order 5×2.0, rate snapshot 31.5) → MATCH Disputed v2 → POST 422 `PUR.INVOICE.INVALID_POST_STATUS` → RESOLVE Accept v3 → POST without FI map 422 `FI.PURCHASE_POSTING.MAPPING_MISSING`, invoice Matched v3, reservation 5, 0 FI rows → map saved → same version 200 Posted v4 with FI IDs; SQL: source USD 12.6／base 330.75＋66.15＝396.90 at 31.5, equal to order baseline 12＋saved accepted gross difference 0.6; payable original/open 12.6／396.90; journal debit＝credit 396.90; receipt reservation 0, invoiced 5; replay with v3 or v4 200 `replayed=true`, v2 409, counts unchanged; detail GET shows the same FI IDs. | I (HTTP＋SQL) | Pass | REQ_F4115.9.1 |
| FI-PUR-HTTP-002 | Permission／relation | MATCH-only user 403; saved receipt reservation changed outside PUR after MATCH (5→3, below invoice quantity 4) → POST re-reads saved evidence and returns 422 `PUR.INVOICE.INVALID_SOURCE_QUANTITY` before FI; invoice stays Matched v2, 0 FI rows. | I (HTTP＋SQL) | Pass | REQ_F4115.9.1 |
| PUR-POST-109 | Boundary (time precision) | Clock with 100 ns ticks (09:30:00.1234567): first POST response `postedAt` = saved `datetime2(6)` value 09:30:00.123456 = replay result. Red first (response kept .1234567, so FI-PUR-HTTP-001 replay comparison failed intermittently in the full run), then green after rounding down to microseconds. | I (SQL) | Pass | REQ_F4115.9.1 |

Not repeated here: anonymous 401／400 version／404 (PUR-POST-007), concurrent POST (PUR-POST-105～107), FI fault rollback after writes (FI-PUR-POST-012), UI (PUR-INV-UI-020～025, PUR-INV-REAL-007). File scenarios N/A. FI read API and trace screen remain with WU-FI-003c (FI-PUR-013 read side, FI-PUR-021／022).
# WU-BI-003a3c FI open AR owner evidence (2026-12-02T21:05:55+08:00)

| Test Case ID | Category | FI owner assertion | Level | Related REQ_F | Status |
|---|---|---|---|---|---|
| BI-FI-AR-009 | Normal, boundary, permission, immutable | Empty complete Snapshot captures zero; saved row cannot UPDATE/DELETE; actor/date/permission/expiry are checked on read. | I | REQ_F4116.5.2, REQ_F4115.13.1 | PASS |
| BI-FI-AR-010 | Normal, date, relation | Posted invoice, credit and settlement on three dates give 105/84/54 base AR; prior manifest remains fixed. | I | REQ_F4116.5.2 | PASS |
| BI-FI-AR-011 | Incomplete, permission | Posted GL invoice without FI source returns 422 without manifest; effective Self scope is denied. | I | REQ_F4116.5.2 | PASS |

Pure rule tests `FiOpenArKpiRulesTests` 5/5 cover exact gross arithmetic, empty/prior date, duplicates, missing journal, cross-company/currency, source state, zero exclusion and SQL-decimal overflow. No product HTTP, UI or file operation is delivered in this FI owner contract; BI-KPI-014/016 remain TODO for WU-BI-003b. The owner manifest uses REQ_DS43.145. See ADR-245 for the effective company-scope requirement.

FI-STMT-017 checkpoint (2026-12-04T12:55:57+08:00): real OpenAPI POST/GET response declarations and authenticated saved-read isolation (401, 403 cross-company/revoked grant, 409 different actor, 400 pageSize, 404 customer) 1/1 PASS. Saved zero-line result is byte-equivalent on reread; rejected requests do not add a manifest. The three FI-STMT-017 HTTP cases pass together 3/3 after scoping manifest counts to the fixture company. Client timeout/network E2E is deferred to WU-FI-009b because its page does not exist. No batch, file, soft-delete, or partial-result operation applies to this read-only source; Posted/Draft source filtering is covered by FI-STMT-014.

FI-STMT-008 checkpoint (2026-12-04T17:03:51+08:00): new real HTTP/SQL case covers normal Posted capture and reread, a later Posted source versus saved cutoff, fresh capture, same-permission role reassignment conflict (409), narrowed Self scope (403), and exactly two manifests. It compiles with 0 warnings/errors; execution was stopped when physical memory dropped to 0.881 GiB and is in deferredVerifications. Other scenario categories remain mapped above: FI-STMT-004–006 boundary, 007/009 conflict, 010–011 partial/not-applicable batch, 012–013 permission, 014 state, 015–016 relation, 017 error, 018–019 read/audit, 020 file/export. No SQL PASS is claimed for this case.

### FI-FA-DRAFT-HTTP（WU-FI-012a2，2026-12-08T20:54:13+08:00）

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-FA-DRAFT-HTTP-001 | 正常 | 受權建立、讀取與編輯 Draft；保存值與回應一致，GL 與 audit 以外寫入按規格核對。 | I | REQ_F4115.15.1 | 真實 HTTP 建立／讀取／編輯及資產、GL、audit 計數 1/1 PASS；其他欄位與來源仍待驗 |
| FI-FA-DRAFT-HTTP-002 | 邊界 | GET 零 ID 回具名 400；建立／編輯空白、長度、金額精度及日期越界拒絕。 | U,I | REQ_F4115.15.1 | GET 零 ID、建立零成本及七種建立邊界真實 HTTP 400 含具名欄位，拒絕後資產／GL／audit 計數不變；代碼 31、描述 201、成本／殘值精度、服役日早於取得日、壽命 601、來源參照 101，整類 5/5 PASS；編輯及缺失／畸形日期 HTTP 待驗 |
| FI-FA-DRAFT-HTTP-003 | 重複／衝突 | 重複或軟刪代碼、舊版本與雙連線修改只容許合規結果。 | I | REQ_F4115.15.1 | 真實 HTTP 重複及軟刪代碼均回具名 409（軟刪案含 traceId）、舊版本 409、改代碼 422；雙客戶端同版本 PUT 只一份 200，另一份 `409 COMMON.CONCURRENCY.CONFLICT` 含 traceId；重讀版本只增一次、內容等於勝出回應、audit 只增一筆、GL 不變。整類 4/4 PASS |
| FI-FA-DRAFT-HTTP-004 | 部分結果／檔案 | 單筆 Draft API 無批次與檔案輸入。 | — | REQ_F4115.15.1 | 不適用 |
| FI-FA-DRAFT-HTTP-005 | 權限／關聯 | 匿名、無 grant、跨公司、停用／已刪類別分別拒絕；拒絕後資料、GL、audit 不變。 | I | REQ_F4115.15.1 | 真實 HTTP 匿名 401、分權限與跨公司 403、缺卡 404；停用／已刪類別建立均回具名 `assetClassId` 400；拒絕後資產／GL／audit 計數不變，2/2 PASS |
| FI-FA-DRAFT-HTTP-006 | 狀態 | Pending／Posted 不可編輯；軟刪 Draft 不可讀取／編輯，且無 GL 變更。 | I | REQ_F4115.15.1, REQ_F4115.15.2 | 真實 SQL 服務及真實 HTTP Pending／Posted 422、軟刪 Draft GET／PUT 404；拒絕後資產／GL／audit 計數不變，2/2 PASS |
| FI-FA-DRAFT-HTTP-007 | 錯誤 | 400／409／422／500 含正確狀態、errorCode、traceId；前端逾時及斷網顯示可理解訊息。 | I,E | REQ_F4115.15.1 | 2026-12-08T21:06:19+08:00 真實 HTTP 400／404／409／422 均有 traceId；資產讀取故障注入 500 含 traceId、不洩漏內部例外，資產／GL／audit 計數不變，正常主機仍讀得原卡；定向整類 3/3 PASS。前端逾時／斷網待驗 |

### FI-FA-CAPITALIZE（WU-FI-012a2）

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| FI-FA-CAP-001 | 正常 | 最終核准在 SYS 同一交易內重讀卡、類別、映射、兩科目與 Open 期間；借資產、貸清算，保存 Posted 卡、永久來源及 audit；傳票借貸平衡。 | U,I | REQ_F4115.15.2 | 零步及配置兩步真實 HTTP／SQL PASS：第一步無 GL、最終 Posted、永久來源一份及 GL 兩行；逐表完整摘要與 audit 故障原子性 TODO |
| FI-FA-CAP-002 | 邊界 | 最低及最高合法成本、幣別小數、跨年取得日與期間邊界；來源指紋在相同快照下穩定，任何會計欄位改變即變。 | U,I | REQ_F4115.15.2 | 指紋穩定／成本／參照／來源版本變更 U PASS；其餘 TODO |
| FI-FA-CAP-003 | 重複／衝突 | 同一審批重放不再過帳；雙客戶端最終核准只一份 Posted，舊版、不同指紋與已保留來源鍵回 409；SYS 送審／撤回回應的實例、單據類型、資產 ID 或狀態錯誤時回具名 409，不可改卡。 | U,I | REQ_F4115.15.2 | 實例／狀態守衛 U、零步 409、兩步撤回後舊實例 422／新實例、最終回放 422 且 GL 不增 PASS；雙客戶端同版最終決定真實 HTTP／SQL PASS：一份 200、一份具名 409／traceId，Posted 卡、Approved 審批 v2、永久來源一份、借貸兩行各 1000，重放 422 且 audit 計數不變。直接舊回呼 409 TODO |
| FI-FA-CAP-004 | 部分結果／檔案 | 單張資產取得為原子操作，無批次或檔案輸入。 | — | REQ_F4115.15.2 | 不適用 |
| FI-FA-CAP-005 | 權限／關聯 | 無權限或跨公司不可送審／核准；MD 類別停用、映射缺失、科目缺失／停用／不可過帳／類型錯誤、AP 來源不合規均拒絕，FI/GL/SYS/audit 不變。 | U,I | REQ_F4115.15.2 | 錯類別、缺借方科目及錯類型借方在請求建構時 U PASS；受權交易與 AP TODO |
| FI-FA-CAP-006 | 狀態 | 只有 Draft／Rejected 可送審、Pending 可撤回或最終決定；Posted、Disposed、軟刪及過期審批不可再資本化。 | U,I | REQ_F4115.15.2 | 請求建構拒絕 Draft U；配置兩步 Pending、撤回 Draft、重送 Pending、最終 Posted、駁回 Rejected 且無來源 PASS；Disposed／軟刪仍 TODO |
| FI-FA-CAP-007 | 錯誤／回滾 | 400／403／404／409／422／500 含具名錯誤與 traceId；期間關閉、GL 寫入故障、審批或 audit 故障均回滾卡、來源、傳票與審批，未知結果重讀永久來源再決定。 | I,E | REQ_F4115.15.2 | 缺映射零步、MD 類別停用及期間關閉的最終核准真實 HTTP／SQL 422／traceId，卡、來源、GL、審批版本、audit 回滾，同版本重試成功 PASS；GL／audit 故障及未知結果 TODO |

GL 映射版本來源（2026-12-09T06:59:54+08:00）：先在 DI 架構測試加入 `FixedAssetMappingVersionSource` 期待，編譯紅燈 CS0246；實作 scoped 資產類別來源後，架構定向 12/12、全量通過。真實 SQL 在同交易中驗兩個類別版本 3／7、缺類別 0、跨公司 0（1/1）。`FixedAssetPostingScope.AssetClassId` 必須由最終核准 handler 在呼叫 joined GL 前設定，尚未完成；本測試不代表過帳成功。

最終核准過帳服務檢查點（2026-12-09T07:06:05+08:00）：`FixedAssetApprovalPosting` 在呼叫方交易內重驗公司類別、永久來源、映射及兩個 MD 科目；將 Pending 保存為 Approved 以固定來源版本，再設定類別 scope 呼叫 joined GL，成功後保存永久 FI 來源及 Posted 卡，故障拋出具名錯誤交由呼叫方回滾。錯誤狀態映射測試先編譯紅燈 CS0103，後定向 4/4、Architecture 2523/2523 通過。FI-FA-CAP-001/003/005/007 的 SYS handler、受權 HTTP 與真實 SQL 原子性仍 TODO；本檢查點沒有宣稱過帳端到端 PASS。

SYS caller 檢查點（2026-12-09T07:22:04+08:00）：送審／撤回入口及最終回呼已接，`fa_asset.approval_instance_id` 綁定回呼實例；單元測試先因缺守衛編譯紅燈後綠燈。零步核准真實 SQL／受權 HTTP 兩案通過：缺映射 422、traceId 且卡／SYS 審批／GL 全回滾；有效映射與 Open 期間產生 Posted、永久 FI 來源、GL 兩行，舊版重放 409。固定資產 HTTP 整類回歸 exit 0；配置多步流程的 SYS 最終批准／駁回、撤回、並行與失敗注入仍 TODO。本案不包含批次或檔案，前端訊息情境待 UI 工作單元。

### FI-FA-POSTING-READ（WU-FI-012a2，2026-12-08T21:28:52+08:00）

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 結果 |
| --- | --- | --- | --- | --- | --- |
| FI-FA-POSTING-READ-001 | 正常／狀態 | 同公司 Posted 卡只在 FI 取得來源、GL 來源鍵及已過帳傳票身分一致時回傳傳票 ID、日期、金額、來源版本；Draft 即使存在來源也不顯示。 | I | REQ_F4115.15.3 | 真實 SQL 定向 1/1 PASS |
| FI-FA-POSTING-READ-002 | 邊界／重複 | 無來源的 Posted 卡回空 posting；重複來源由永久唯一鍵拒絕，屬 FI-FA-SOURCE-003。 | I | REQ_F4115.15.3 | TODO；重複來源已驗 |
| FI-FA-POSTING-READ-003 | 權限／關聯 | 無 VIEW、外公司或已軟刪卡不能讀取；錯誤來源鍵、版本或指紋不能冒充已提交來源。 | I | REQ_F4115.15.3 | 真實 SQL 外公司 404，來源鍵 asset ID、版本、指紋三種不一致均不顯示 posting，定向 1/1 PASS；無 VIEW／軟刪的 Draft HTTP 已驗 |
| FI-FA-POSTING-READ-004 | 錯誤 | 400/404/500 與 traceId、逾時及網絡中斷依共用錯誤規範；讀取不改資產、來源、GL 或 audit。 | I,E | REQ_F4115.15.3 | Draft HTTP 400/404/500 已驗；posting 專屬與 E2E TODO |
| FI-FA-POSTING-READ-005 | 部分結果／檔案 | 單筆唯讀查詢沒有批次部分成功或檔案輸入。 | — | REQ_F4115.15.3 | 不適用 |

### FI-FA-CLASS-UI（WU-FI-012a2，2026-12-08T04:36:40+08:00）

| Test Case ID | 情境 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|
| FI-FA-CLASS-UI-001 | 正常：列表、新增、停用後重讀；畫面與儲存集合一致，三語亮暗可辨識 | U,E | REQ_F4115.15.1 | 定向 U 2/2、E 1/1；正常畫面四張已檢視 |
| FI-FA-CLASS-UI-002 | 邊界：空列表、無結果、空白及最大長度欄位 | U,E | REQ_F4115.15.1 | 空列表／無結果／必填驗證亮暗截圖及 E2E 通過；最大長度由表單及 HTTP／SQL 覆蓋 |
| FI-FA-CLASS-UI-003 | 重複／衝突：代碼已存在、軟刪代碼保留、舊版本及雙人並行 | I,E | REQ_F4115.15.1 | 重複代碼 409 保留表單與原資料，亮暗 E2E 通過；軟刪代碼／舊版本／並行 HTTP／SQL 已驗 |
| FI-FA-CLASS-UI-004 | 部分結果與檔案：單筆維護，無批次與上傳 | — | REQ_F4115.15.1 | 不適用 |
| FI-FA-CLASS-UI-005 | 權限／關聯：唯讀隱藏新增編輯；跨公司不可見；FI 引用前無刪除入口 | I,E | REQ_F4115.15.1 | API 權限已驗；唯讀亮暗 E2E 無新增／編輯，無刪除入口已驗 |
| FI-FA-CLASS-UI-006 | 狀態：停用仍可搜尋，FI Draft 應具名拒絕停用類別 | I,E | REQ_F4115.15.1, REQ_F4115.15.2 | 頁面停用已驗；FI Draft 待做 |
| FI-FA-CLASS-UI-007 | 錯誤：400／409／422／500 traceId／逾時保持表單與原資料 | I,E | REQ_F4115.15.1 | HTTP 400／409／500 已驗；列表 400／500、儲存 409／500、網絡中斷及重試亮暗 E2E 與截圖通過，表單內容及原資料不變；422 待 FI Draft 驗證 |

### FI-AP-PAY-WF（WU-FI-006b1，ADR-255，2026-12-10T00:31:36+08:00）

採購付款送審／撤回與 SYS 最終審批同交易過帳；`PurchasePaymentWorkflowHttpTests`，真實 HTTP＋真實 SQL＋真實 SYS 審批引擎與授權。

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 結果 |
| --- | --- | --- | --- | --- | --- |
| FI-AP-PAY-WF-001 | 正常／狀態 | 一步流程送審 → Pending v2、posting null、無來源列；Pending 修改／刪除／再送審 422 INVALID_STATUS；舊版本撤回 409；撤回 → Draft v3、SYS Cancelled；再送審後審批人核准 → Posted，傳票借 1191／貸 1102 750.25，`ap_payment_source` 金額＝未核銷，現金帳一筆；Posted 撤回／送審／刪除 422 | I | REQ_F4115.3.4 | 先紅（缺 AP.PAYMENT.SUBMIT）後綠 |
| FI-AP-PAY-WF-002 | 狀態（駁回） | SYS 駁回 → Rejected v3、無來源列與傳票；修改回 Draft 後再送審 Pending，SYS 新輪次金額為新金額 480 | I | REQ_F4115.3.5 | 先紅後綠 |
| FI-AP-PAY-WF-003 | 錯誤／零步驟／關聯 | 無映射時零步驟送審 422 `FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING`，單據 Draft v1、無 SYS 輪次、無傳票；補映射後同單送審即 Posted 並回傳 posting（金額、未核銷、銀行參考、傳票）；資金帳戶停用 → 422 FUND_ACCOUNT_INACTIVE，不建 SYS 輪次 | I | REQ_F4115.3.4 | 先紅後綠 |
| FI-AP-PAY-WF-004 | 權限 | 匿名 401；無 SUBMIT 送審／撤回 403；他公司 404；不存在 404；已軟刪 404；版本 0 409；均不改單據、不建輪次；OpenAPI 有 submit／withdraw | I | REQ_F4115.3.4 | 先紅後綠 |
| FI-AP-PAY-WF-005 | 重複與衝突 | 零步驟下同版本兩個送審同時到達 → 一個 200、一個 409；只有一筆來源列、一張傳票、一個 SYS 輪次 | I | REQ_F4115.3.4 | 先紅後綠 |
| FI-AP-PAY-WF-006 | 邊界 | 備註超過 200 字時 SYS 摘要截斷；金額與日期邊界已由 Draft（FI-AP-PAY-DRAFT）與過帳（FI-AP-PAY-POST）覆蓋 | U,I | REQ_F4115.3.4 | 截斷沿用其他付款同一實作（FI-OP-WF-001）；本單元未另測 |
| FI-AP-PAY-WF-007 | 部分結果／檔案 | 單筆送審，無批次或檔案 | — | REQ_F4115.3.4 | 不適用 |
| FI-AP-PAY-WF-008 | 錯誤（前端） | 400／409／422／500 的畫面提示 | E | REQ_F4115.3.4 | 006c |

### FI-AP-SETTLE-WF（WU-FI-006b2，ADR-255，2026-12-10T01:00:24+08:00）

付款核銷送審／撤回與 SYS 最終審批同交易過帳；`PurchasePaymentSettlementWorkflowHttpTests`，真實 HTTP＋真實 SQL＋真實 SYS 審批引擎與授權。付款經真實 API 零步驟過帳，應付以已過帳列直接寫入。

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 結果 |
| --- | --- | --- | --- | --- | --- |
| FI-AP-SETTLE-WF-001 | 正常／狀態／部分核銷 | 一步流程送審 → Pending v2、posting null、無核銷列；Pending 修改／刪除／再送審 422 INVALID_STATUS；舊版本撤回 409；撤回 → Draft v3、SYS Cancelled；再送審後核准 → Posted，傳票借 2141／貸 1191 350，付款未核銷 500→150，兩應付 300→100、200→50，分配兩列，現金帳不新增；Posted 撤回／送審／刪除 422 | I | REQ_F4115.6.4 | 先紅（缺 AP.SETTLEMENT.SUBMIT）後綠 |
| FI-AP-SETTLE-WF-002 | 狀態（駁回） | SYS 駁回 → Rejected v3，GL／付款／應付／核銷／分配／現金帳快照不變；修改回 Draft 再送審 Pending，新輪次金額 80 | I | REQ_F4115.6.5 | 先紅後綠 |
| FI-AP-SETTLE-WF-003 | 零步驟／送審重驗（逐行） | 無流程送審即 Posted 並回傳 posting（總額 200、付款未核銷 300、分配與應付餘額 0、傳票）；另一張同應付 Draft 送審 → 422 `FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID`，lineErrors 第 1 行 EXCEEDS_OPEN；Draft v1、無 SYS 輪次、快照不變 | I | REQ_F4115.6.4 | 先紅後綠 |
| FI-AP-SETTLE-WF-004 | 超額（最終核准重驗）／回滾 | 兩張 Pending 各分配同應付 150（應付 200）；核准甲 Posted；核准乙 → 422 `FI.PAYMENT_WRITEOFF_POSTING.ALLOCATION_INVALID` lineErrors 第 1 行 EXCEEDS_OPEN；乙仍 Pending v2、SYS 輪次仍 Pending、快照不變；乙可撤回為 Draft v3 | I | REQ_F4115.6.4 | 先紅後綠 |
| FI-AP-SETTLE-WF-005 | 權限 | 匿名 401；無 SUBMIT 送審／撤回 403；他公司送審／撤回 404；不存在 404；已軟刪 404；版本 0 409；Draft 撤回 422；均不改單據、不建輪次；OpenAPI 有 submit／withdraw | I | REQ_F4115.6.4 | 先紅後綠 |
| FI-AP-SETTLE-WF-006 | 重複與衝突 | 零步驟下同版本兩個送審同時到達 → 一個 200、一個 409；只有一筆核銷、一筆分配、一個 SYS 輪次，付款未核銷只減一次（400） | I | REQ_F4115.6.4 | 先紅後綠 |
| FI-AP-SETTLE-WF-007 | 邊界 | 金額、行數與日期邊界已由 Draft（FI-AP-SETTLE-DRAFT）與過帳服務（FI-AP-PAY-WO）覆蓋；備註截斷沿用付款同一實作 | U,I | REQ_F4115.6.4 | 本單元未另測 |
| FI-AP-SETTLE-WF-008 | 錯誤（前端） | 400／409／422（lineErrors）／500 的畫面提示 | E | REQ_F4115.6.4 | 006c |

### FI-AP-LIST（WU-FI-006b3，2026-12-10T01:33:06+08:00）

採購付款與付款核銷列表 GET 及端到端讀回；`PurchasePaymentSettlementWorkflowHttpTests.List.cs`，真實 HTTP＋真實 SQL＋真實 SYS。

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 結果 |
| --- | --- | --- | --- | --- | --- |
| FI-AP-LIST-001 | 正常／端到端 | 付款甲 500 零步驟 Posted、付款乙 80 Draft；核銷 350（兩應付 300→100、200→50）一步流程核准 Posted；付款列表（supplierId、sort=amount）：甲未核銷 150、傳票＝`ap_payment_source`、S1／BANK1／銀行參考／TWD；乙未核銷與傳票 null；unappliedOnly 只回甲；核銷列表（paymentId）：Posted、付款單號、總額 350、2 行、傳票＝`ap_payment_settlement`；列表與明細的未核銷、單號一致；應付未清合計 150 | I | REQ_F4115.3.1, REQ_F4115.6.1 | 先紅（405）後綠 |
| FI-AP-LIST-002 | 邊界／篩選／分頁／軟刪除 | 預設 businessDate 降冪；keyword（不分大小寫）、from/to 含當日、status＋bankAccountId；pageSize=1 第 2 頁（總數 3）；已軟刪付款與核銷不列出；核銷依 status＋keyword；400 逐欄 supplierId／bankAccountId／to／keyword（51 字）、核銷 paymentId／supplierId；未知 status 400；不支援排序 400 | I | REQ_F4115.3.1, REQ_F4115.6.1 | 先紅後綠 |
| FI-AP-LIST-003 | 權限 | 匿名 401；無 AP.PAYMENT.VIEW 讀付款列表 403；無 AP.SETTLEMENT.VIEW 讀核銷列表 403；他公司使用者 0 筆；OpenAPI 公開兩個列表 GET | I | REQ_F4115.3.1, REQ_F4115.6.1 | 先紅後綠 |
| FI-AP-LIST-004 | 正常／狀態 | 付款明細 GET：Draft 的 unappliedAmount／journalId 為 null；零步驟過帳後未核銷 500、傳票＝SQL ap_payment_source.gl_journal_id；核銷 200 過帳後明細未核銷 300＝列表＝SQL、傳票不變（WU-FI-006c4）（追溯：REQ_IO_A5.6.5） | I | REQ_F4115.3.1 | 先紅後綠 |
|  | 重複與衝突／狀態 | （情境說明；原列重用 FI-AP-LIST-004，該 ID 屬於上一列的測試方法 `FI_AP_LIST_004_PaymentDetailShowsCommittedUnappliedAmountAndJournal`）唯讀，無版本衝突；各狀態以 status 篩選覆蓋（Draft／Posted），Pending／Rejected 由 FI-AP-SETTLE-WF 狀態轉換覆蓋 | — | REQ_F4115.3.1 | 不適用（唯讀） |
| FI-AP-LIST-005 | 部分結果／檔案 | 列表無批次或檔案；0 筆回空頁（他公司） | I | REQ_F4115.3.1 | 由 003 覆蓋 |
| FI-AP-LIST-006 | 錯誤（前端） | 空狀態、400／403／500 畫面提示 | E | REQ_F4115.3.1, REQ_F4115.6.1 | 006c |

## WU-FI-006c1 採購付款畫面與付款科目設定頁（2026-12-10T02:02:51+08:00，REQ_IO_A5.4–5.6、5.29）

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-PP-UI-001 | 正常／邊界 | 列表參數修剪、unappliedOnly 只在勾選時送出；19,4 金額與未核銷保持精確文字 | U | REQ_F4115.3.1 | 通過 |
| FI-PP-UI-002 | 正常 | 建立、修改（含版本）、送審、撤回、刪除的請求與十進位文字 | U | REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.4, REQ_F4115.3.5, REQ_F4115.3.6 | 通過 |
| FI-PP-UI-003 | 錯誤 | 參考重複、版本、不存在、狀態、MD 供應商、資金帳戶、本位幣、單號規則、映射缺失、科目、過帳、GL 期間碼對應具名訊息；未知碼走共用訊息 | U | REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.4 | 通過 |
| FI-PP-UI-004 | 邊界 | 前端預檢：金額 0／負／5 位小數／16 位整數／科學記號、最大值；參考 50/51 字與控制字元；2/30 與閏年日期；備註 500/501 | U | REQ_F4115.3.2 | 通過 |
| FI-PP-UI-005 | 正常 | 列表顯示供應商、精確金額；未過帳顯示「尚未過帳」，已過帳顯示已提交未核銷與傳票；非 AP 清帳提示；無 CREATE 不顯示新增（追溯：REQ_IO_A5.4.4） | U | REQ_F4115.3.1 | 通過 |
| FI-PP-UI-006 | 邊界 | 空、篩選後空（含 unappliedOnly）、反向日期不發請求、重設清除勾選（追溯：REQ_IO_A5.4.1–3） | U | REQ_F4115.3.1 | 通過 |
| FI-PP-UI-007 | 錯誤 | 500 顯示 traceId 與重試，重試後恢復（追溯：REQ_IO_A5.4.6） | U | REQ_F4115.3.1 | 通過 |
| FI-PP-UI-008/008b | 權限／關聯 | 付款科目未設定、不可用、讀取失敗分別警告並連到 6.34；無 GL.PAYMENT_MAP.VIEW 不讀不猜（追溯：REQ_IO_A5.4.5） | U | REQ_F4115.3.8 | 通過 |
| FI-PP-UI-009 | 正常／邊界 | 建立：前端錯誤不送請求；只列已核准供應商；送出修剪後十進位文字，成功後重讀明細與列表（追溯：REQ_IO_A5.5.2–4） | U | REQ_F4115.3.2 | 通過 |
| FI-PP-UI-010 | 狀態 | Pending 提示尚未過帳、隱藏送審；撤回回草稿；再送審帶新版本，422 狀態變更具名並重讀列表（追溯：REQ_IO_A5.6.3） | U | REQ_F4115.3.4, REQ_F4115.3.5 | 通過 |
| FI-PP-UI-011 | 狀態／錯誤 | 零步驟 Posted 提示「過帳為未核銷付款、應付帳款不變」；映射缺失 422 不顯示成功；Posted 隱藏修改／撤回（追溯：REQ_IO_A5.6.3） | U | REQ_F4115.3.4, REQ_F4115.3.5 | 通過 |
| FI-PP-UI-012 | 重複與衝突 | 參考重複 409 標在欄位、版本 409 保留輸入並提供重新載入、離開前提示未儲存（追溯：REQ_IO_A5.6.2） | U | REQ_F4115.3.3 | 通過 |
| FI-PP-UI-013 | 錯誤 | 400 標記並聚焦欄位；MD.SUPPLIER 422 具名（追溯：REQ_IO_A5.5.4） | U | REQ_F4115.3.2 | 通過 |
| FI-PP-UI-014 | 狀態 | 刪除確認後列表不再有該筆並以單號確認；Pending 隱藏修改與刪除並說明原因（追溯：REQ_IO_A5.6.4） | U | REQ_F4115.3.6 | 通過 |
| FI-PP-UI-015 | 狀態 | 明細過帳前未核銷顯示「尚未過帳」、傳票「—」；送審零步驟過帳後重讀明細顯示精確未核銷 300.0001 TWD 與 #55（WU-FI-006c4）（追溯：REQ_IO_A5.6.5） | U | REQ_F4115.3.1 | 先紅後綠 |
| FI-PAY-MAP-UI-001–016 | 綜合 | 6.34 與 6.25 同一套情境：已保存科目、未設定、唯讀、不可用、建立／修改／未變更、空白／過長／相同科目、422 逐欄、409 重讀、400／500／403、讀取失敗、切換公司、還原、與採購發票應付科目不同警告、字眼不出現收款／應收 | U | REQ_F4115.3.8 | 通過 |
| FI-PP-UI-101 | 正常／空／錯誤 | 模擬 E2E：列表精確金額、未核銷 vs 尚未過帳、付款科目警告、unappliedOnly 寫入 URL 與請求、空、500 traceId 與重試；三語亮暗截圖（追溯：REQ_IO_A5.4.*） | E | REQ_F4115.3.1, REQ_F4115.3.8 | 通過 |
| FI-PP-UI-102 | 正常／錯誤／狀態 | 模擬 E2E：驗證錯誤不寫入；建立後畫面金額＝模擬伺服器保存值；明細草稿未核銷「尚未過帳」、傳票「—」；送審 422 映射缺失狀態仍草稿；零步驟過帳提示與列表、明細的未核銷、傳票一致（006c4）（追溯：REQ_IO_A5.5–5.6） | E | REQ_F4115.3.2, REQ_F4115.3.1, REQ_F4115.3.3, REQ_F4115.3.4, REQ_F4115.3.5, REQ_F4115.3.6 | 通過 |
| FI-PAY-MAP-UI-101 | 正常 | 模擬 E2E：未設定、已保存與應付科目不同警告，三語亮暗截圖（追溯：REQ_IO_A5.29.*） | E | REQ_F4115.3.8 | 通過 |

部分結果／檔案：不適用（單筆寫入，無批次或匯入）。跨公司：切換公司清除篩選與明細（沿用 6.10 行為，FI-PAY-MAP-UI-012 覆蓋地圖頁）；伺服器端公司隔離由 FI-AP-LIST-003 覆蓋。真實 API／SQL 對帳屬 006c3。

## WU-FI-006c2 付款核銷畫面（2026-12-10T04:48:44+08:00，REQ_IO_A5.10–5.11，ADR-257）

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-PSET-UI-U01 | 錯誤 | 422 lineErrors 依行號排序、丟棄格式錯誤項；非 422 無行原因；未知原因用通用文字（追溯：REQ_IO_A5.10.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-U02 | 正常 | 白名單錯誤碼、行原因、選單、畫面文字三語齊全且鍵一致（追溯：REQ_IO_A5.10.*） | U | REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-U03 | 權限 | 路由 VIEW／CREATE／EDIT 守衛、表單離開未儲存提示；選單需 AP.SETTLEMENT.VIEW（追溯：REQ_IO_A5.10–11） | U | REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-U04 | 正常／邊界 | 列表參數修剪、未設不送；19,4 金額保持精確文字（追溯：REQ_IO_A5.10.1） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-U05 | 邊界 | 付款／日期／明細必填、早於付款日、閏日、0／5 位小數／16 位整數／科學記號、超過未清、合計超過未核銷、1000/1001 行、備註 500/501（追溯：REQ_IO_A5.11.2–5） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-U06 | 正常 | 請求 JSON 依畫面順序保留全部位數、含版本、空備註為 null、不送供應商（追溯：REQ_IO_A5.11.5） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-U07 | 錯誤 | 400 欄位對應表頭與行索引；其他狀態不對應（追溯：REQ_IO_A5.11.4） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-001 | 狀態 | 精確總額、付款單號或 #id、傳票或「尚未過帳」；各狀態只顯示允許的操作（Rejected 可送審）（追溯：REQ_IO_A5.10.2–3） | U | REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-002 | 權限 | 只有 VIEW：無新增、無列操作；付款權限不授予核銷操作（追溯：REQ_IO_A5.10.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-003 | 邊界 | 篩選送伺服器；空與篩選後空不同；反向日期不送請求；重設（追溯：REQ_IO_A5.10.1） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-004 | 正常 | 零步驟過帳：傳票、合計、付款剩餘未核銷、每筆應付減少與目前未清；關閉提示一併關閉（追溯：REQ_IO_A5.10.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-005/006 | 狀態 | 待審提示應付尚未減少；撤回、刪除（先確認、取消不送）具名（追溯：REQ_IO_A5.10.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-007 | 部分結果／錯誤 | 送審 422 逐行原因、不顯示成功；過帳拒絕（ALLOCATION_INVALID、MAPPING_MISSING）具名「沒有減少任何應付」（追溯：REQ_IO_A5.10.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-008 | 重複與衝突 | 409 版本衝突與 422 狀態變更顯示原因並重讀列表（追溯：REQ_IO_A5.10.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-009/010 | 錯誤／狀態 | 500 traceId 與「無法載入」；已過帳明細行金額、目前未清、傳票、付款未核銷；草稿付款未過帳；切換公司清除明細（追溯：REQ_IO_A5.10.4） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-011 | 邊界 | 空表單：付款與明細必填、未選付款不能加應付且說明原因，不送請求（追溯：REQ_IO_A5.11.1–3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-012 | 正常 | 付款選擇器 Posted＋unappliedOnly；應付選擇器供應商、截至日期、openOnly、最舊在前，無應付列不提供；以採購發票 ID 搜尋、其他文字不送請求；金額按剩餘未核銷預填；精確保存並帶回列表（追溯：REQ_IO_A5.11.1–5） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-013 | 邊界 | 行超過未清、合計超過未核銷、日期早於付款日在畫面拒絕且不送請求；修正後訊息即消失（追溯：REQ_IO_A5.11.2–5） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-014 | 關聯 | 換其他供應商的付款清除明細，同供應商保留（追溯：REQ_IO_A5.11.1） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-015 | 權限 | 無 AP.PURCHASE_SOURCE.VIEW：加入應付停用並說明（追溯：REQ_IO_A5.11.3） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-016 | 錯誤 | 修改：載入已存行顯示採購發票與過帳日期（不再「—」，WU-FI-006c5a 先紅後綠）；400 行欄位、422 lineErrors 標在對應行並重讀目前未清；422 付款不足標在付款欄（追溯：REQ_IO_A5.11.4） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-017 | 狀態／衝突 | 待審唯讀並說明；409 提供重新載入（追溯：REQ_IO_A5.11.5） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-018 | 錯誤／權限 | 讀取 500 traceId 不顯示表單；切換公司返回列表不詢問（追溯：REQ_IO_A5.11.5） | U | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-101 | 正常／錯誤／空 | 模擬伺服器 E2E：送審 422 行原因且資料不變；零步驟過帳提示與每筆應付減少＝伺服器保存值，列表狀態與傳票更新；空、500 traceId；三語亮暗截圖（追溯：REQ_IO_A5.10.*） | E | REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-102 | 正常／邊界 | 模擬伺服器 E2E：驗證錯誤不寫入；只列截至日期的應付；精確保存請求＝畫面；列表提示筆數金額＝保存值；草稿不保留餘額；修改頁載入並顯示各行採購發票與過帳日期（006c5a）（追溯：REQ_IO_A5.11.*） | E | REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-020 | 正常 | 6.15 由共享連結還原關鍵字、狀態、日期、頁、每頁筆數與排序到第一個請求，表頭排序指示一致（WU-FI-006c5b）（追溯：REQ_IO_A5.10.1–2） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-021 | 邊界 | URL 無效值（超長關鍵字、Approved 暫態、非法日期、負頁、非選項筆數、非白名單排序）回預設且不報錯；URL 反向日期區間丟棄不阻擋列表（追溯：REQ_IO_A5.10.1） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-022 | 正常 | 搜尋把已送出條件寫入 URL（replaceUrl、省略預設、回第 1 頁）（追溯：REQ_IO_A5.10.1） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-023 | 邊界 | 換頁與排序使用已送出條件而非未送出輸入，並寫入 URL（追溯：REQ_IO_A5.10.2） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-024 | 邊界 | 輸入反向區間不改 URL 不送請求；連結頁碼超過最後一頁重讀第 1 頁並修正 URL（追溯：REQ_IO_A5.10.1–2） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-025 | 關聯 | 切換公司清除還原條件與已開明細，讀第 1 頁並清 URL（排序保留）（追溯：REQ_IO_A5.10.2–4） | U | REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |
| FI-PSET-UI-026 | 正常 | 連結 `settlement=<id>` 開啟明細並顯示列表列的傳票；關閉明細清除 ID、保留篩選（追溯：REQ_IO_A5.10.4） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-027 | 狀態 | 連結開啟的已過帳核銷不在本頁時，傳票顯示「—」而非「尚未過帳」（追溯：REQ_IO_A5.10.4） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-028 | 正常 | 單號是真實連結（href 含目前條件與 settlement）；修飾鍵點擊保留瀏覽器行為，一般點擊就地開啟並寫 URL（追溯：REQ_IO_A5.10.2） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-029 | 錯誤 | 無效 ID（0、負、超過安全整數、小數、文字）不送請求並清 URL；連結的核銷已不存在（404）顯示原因、保留列表、清除 ID（追溯：REQ_IO_A5.10.4） | U | REQ_F4115.6.1 | 通過 |
| FI-PSET-UI-030 | 版面 | 表頭不換行（.table-scroll th nowrap）；E2E 斷言表頭單行、英文列操作不被裁切、重新載入保留明細與傳票（追溯：REQ_IO_A5.10.2） | U／E | REQ_F4115.6.1 | 通過 |

檔案：不適用（無匯入匯出）。逾時：沿用共用錯誤處理（網絡錯誤訊息），未另寫。跨公司資料：伺服器端公司隔離由 FI-AP-LIST-001～003 與 FI-AP-SETTLE-DRAFT 真實 HTTP 覆蓋；畫面切換公司清除明細／返回列表。真實 API 與 SQL 對帳屬 006c3。

## WU-FI-006c3 採購付款與付款核銷 Playwright 真實 API／SQL 聯查

`tests/e2e/specs/real-api-finance-purchase-payment.spec.ts`（`Invoke-RealApiE2E.ps1 -Specs`）：兩筆未清應付來自真實 PUR 發票（訂單與收貨以 sqlcmd 佈置，同 ADR-204；發票經 PUR API 建立→MATCH→POST，應付 2,100／1,050 TWD）；admin 經 MD API 建立本輪 TWD 銀行資金帳戶（總帳 1102）；付款科目沿用種子（1191／2101，未設定時經 GL API 設定）；AP.PAYMENT／AP.SETTLEMENT 審批流程測後還原。每案同時斷言畫面與 sqlcmd 讀回的資料（2026-12-10 首次 5/5 通過）。

| Test Case ID | 類別 | 情境與斷言 | 層級 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| FI-PP-REAL-001 | 正常／狀態 | 選單進入 6.7，畫面建立付款（參考前後空白修剪）；SQL Draft、PY+年月+4 位、版本 1、無 ap_payment_source；零步驟送審提示「已核准並過帳為未核銷付款…應付帳款要到付款核銷核准後才會減少」；SQL Posted、來源金額＝未核銷 3,500、傳票 Dr 1191／Cr 1102；應付筆數與未清不變；列表未核銷金額與傳票＝SQL；unappliedOnly 仍列出（追溯：REQ_IO_A5.4.*、6.8.*、6.9.*） | E | REQ_F4115.3.1, REQ_F4115.3.8, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.4, REQ_F4115.3.5, REQ_F4115.3.6 | 通過 |
| FI-PP-REAL-002 | 正常／邊界 | 6.16 以參考選付款、以發票 ID 加入兩筆應付；預設行金額（2,100、上限剩餘 1,050），改 900.25（4 位小數內）；SQL 草稿總額 3,000.25 與行＝畫面，草稿不保留任何餘額；送審零步驟過帳：ap_payment_settlement、兩筆 allocation、傳票 Dr 2101／Cr 1191 3,000.25；應付未清 0／149.75、付款未核銷 499.75；提示、逐筆減少、明細目前未清及 6.7 未核銷＝SQL（追溯：REQ_IO_A5.10.*、6.16.*） | E | REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |
| FI-PP-REAL-003 | 狀態 | AP.PAYMENT 一步 SYS 審批：送審只待審（Pending、無來源、列表尚未過帳）；manager 經 SYS API 核准後 Posted，來源與傳票＝畫面（追溯：REQ_IO_A5.6.3） | E | REQ_F4115.3.4, REQ_F4115.3.5 | 通過 |
| FI-PP-REAL-004 | 重複與衝突／錯誤 | 兩張草稿各核銷應付 B 100，第一張先過帳；畫面送審第二張得 422 行原因「第 1 行（應付 #…）：金額超過此應付目前的未清金額（可能已被其他核銷沖抵）」；狀態仍草稿、版本不變，未清、未核銷、allocation、傳票與 SYS 輪次都不變（追溯：REQ_IO_A5.10.3） | E | REQ_F4115.6.2 | 通過 |
| FI-PP-REAL-005 | 權限 | viewer 在 6.7／6.15 無新增、修改、送審、撤回、刪除；API 送審核銷與建立付款 403，SQL 不變（追溯：REQ_IO_A5.4.*、6.15.*） | E | REQ_F4115.3.1, REQ_F4115.3.8, REQ_F4115.6.1, REQ_F4115.6.2 | 通過 |

部分結果：不適用（單張單據，整張成功或整張拒絕，FI-PP-REAL-004 已驗拒絕時零寫入）。檔案：不適用。跨公司：伺服器端公司隔離由 FI-AP-LIST、FI-AP-SETTLE-DRAFT 真實 HTTP 覆蓋。500／逾時：模擬 E2E FI-PP-UI-101、FI-PSET-UI-101 覆蓋。

## WU-FI-007b2b other collection income account map HTTP scenarios

`myerp-test-scenarios` categories for `/api/v1/gl/other-collection-account-map` (`OtherCollectionAccountMapHttpTests`, real SQL + real API; mirrors FI-OP-MAP-HTTP). Normal: 003/004. Boundary: 005 (blank, 31-char code, negative version). Duplicate/concurrency: 004 (stale version and version 0 on an existing row → 409; the unique company+category index and EF version token turn a concurrent create/update into the same 409). Partial/batch: not applicable — one mapping per request, no batch route. Permission/company: 001/002/003/005. State: 003/004 (inactive category listed and still mappable; Posted sources keep their snapshot — covered by FI-OC-POST mapping-version cases). Relation: 006 and FI-GL-USAGE-010 (mapped account cannot be deleted in MD; another company's map with the same ID does not count). Errors: 005 (400/404/422, all with traceId); 500 is the shared ProblemDetails path. File: not applicable. Red first: 6/6 failed (route and permissions missing); after implementation 6/6 green. Mutation: comparing a negated account ID in `FinanceAccountUsage` turned FI-OC-MAP-HTTP-006 and FI-GL-USAGE-010 red; restored → green.

| Test Case ID | Category | Scenario | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-OC-MAP-HTTP-001 | Auth/API | Anonymous GET/PUT 401; OpenAPI publishes GET and PUT `/{incomeCategoryId}`, no DELETE. | I | REQ_F4115.2.7 | Pass: 007b2b I |
| FI-OC-MAP-HTTP-002 | Permission | VIEW and EDIT are independent; AR.OTHER_COLLECTION, GL.COLLECTION_MAP and GL.OTHER_PAYMENT_MAP permissions are denied 403; no row written. | I | REQ_F4115.2.7 | Pass: 007b2b I |
| FI-OC-MAP-HTTP-003 | Normal/company/state | One row per current-company Income category (inactive and unconfigured included, Expense excluded), ordered by code, with MD category/account labels and `isUsable`; another company's map is not shown. | I | REQ_F4115.2.7 | Pass: 007b2b I |
| FI-OC-MAP-HTTP-004 | Version/audit | Create v1 (trimmed code), identical save changed=false v1, update v2; stale or version 0 on an existing row 409 VERSION_CONFLICT; inactive category mappable; SQL row and audit CREATE,UPDATE,CREATE. | I | REQ_F4115.2.7 | Pass: 007b2b I |
| FI-OC-MAP-HTTP-005 | Boundary/relation/error | Blank code + negative version 400 naming both fields; 31-char code 400; unknown/foreign category 404 CATEGORY_NOT_FOUND; Expense category 422 CATEGORY_INVALID; 422 ACCOUNT_INVALID with `field` and `reason` (MD.ACCOUNT.NOT_FOUND／INACTIVE／NOT_POSTABLE; NOT_REVENUE_ACCOUNT for AR control, unapplied collection, bank, expense, cost); zero rows. | I | REQ_F4115.2.7 | Pass: 007b2b I |
| FI-OC-MAP-HTTP-006 | Relation | MD delete of a mapped revenue account 409 MD.ACCOUNT.IN_USE; an unmapped account deletes 204. | I | REQ_F4115.2.7 | Pass: 007b2b I |
| FI-GL-USAGE-010 | Relation/company | `FinanceAccountUsage` reports the mapped account code in use for its company only (same ID in another company's map does not count; parent, prefix and unknown codes not in use); MD `DeleteAsync` throws IN_USE. | I | REQ_F4115.2.7 | Pass: 007b2b I |

`OtherCollectionHttpTests` now creates its MISCINC→4101 map through this API instead of raw SQL. UI and Playwright for the map are WU-FI-007c.

## WU-FI-007c1 other collection list (REQ_F4115.2.1, REQ_F4115.2.7)

`myerp-test-scenarios` 各類別逐一檢查；仿 FI-OP-UI-001～006。

| Test Case ID | 類別 | 情境與預期 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OC-UI-001 | 正常／邊界 | 公司授權列表傳送分頁、去空白關鍵字、狀態、含端點日期、排序；19,4 金額 999999999999999.9999 保留完整精度。 | U | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-002 | 權限／關聯 | 有 GL.OTHER_COLLECTION_MAP.VIEW 才載入收入對照；無權者不發請求，只顯示「請向有科目對照檢視權的人員查詢」，不當作未設定。 | U | REQ_F4115.2.1, REQ_F4115.2.7 | 通過 |
| FI-OC-UI-003 | 正常／狀態 | 列顯示非 AR 收入提示、MD 類別／資金帳戶標籤、Draft 無傳票（—）、Posted 傳票 #id；缺對照、類別停用、對照科目不可用（非收入科目）各有原因。 | U/E | REQ_F4115.2.1, REQ_F4115.2.7 | 通過：單元＋模擬 E2E；真實資料留 007c4 |
| FI-OC-UI-004 | 邊界／錯誤 | 反向日期在欄位旁拒絕且不發 API；空列表、搜尋無結果與載入失敗訊息不同；500 含 traceId，可重試；對照讀取失敗顯示「無法讀取」而非缺少。 | U/E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-005 | 重複／部分／檔案 | 不適用：此切片只讀，沒有寫入、批次或匯入；409／422 與保存結果由 007c2／c4 驗。 | — | REQ_F4115.2.1 | N/A |
| FI-OC-UI-006 | 權限／跨公司／資料範圍 | 路由以 AR.OTHER_COLLECTION.VIEW 保護；切換公司清除篩選並從第 1 頁重讀；API 公司隔離由 FI-OC-HTTP 驗證，畫面不繞過。 | U/I | REQ_F4115.2.1 | 通過：單元＋既有 HTTP；viewer 截圖留 007c4 |
| FI-OC-UI-101 | E2E 正常／三語亮暗 | 模擬 API：列、精確金額、缺對照原因、非 AR 提示三語亮暗截圖；所有請求皆 GET；頁面無水平溢出。 | E | REQ_F4115.2.1, REQ_F4115.2.7 | 通過 |
| FI-OC-UI-102 | E2E 空／錯誤 | 空、搜尋無結果、反向日期（請求數不變）、500 traceId、重試恢復。 | E | REQ_F4115.2.1 | 通過 |

狀態類（Pending／Rejected 標籤）沿用共用 StatusTag 映射，與 008c1 相同；真實畫面＋SQL 雙斷言屬 007c4。

## WU-FI-007c2 other collection create / edit (REQ_F4115.2.2/.3/.4/.6)

`myerp-test-scenarios` 各類別逐一檢查；仿 FI-OP-UI-007～021。後端寫入契約（含十進位文字金額）已由 FI-OC-HTTP 真實 HTTP 驗證，本切片無後端變更。

| Test Case ID | 類別 | 情境與預期 | 層級 | Related REQ_F | 結果 |
|---|---|---|---|---|---|
| FI-OC-UI-008 | 正常／邊界 | POST/PUT 送出十進位文字 999999999999999.9999；PUT/submit/withdraw/DELETE 帶持有版本；明細讀回不經 JS 數字捨入。 | U | REQ_F4115.2.2, REQ_F4115.2.3 | 通過 |
| FI-OC-UI-009 | 錯誤 | FI.OTHER_COLLECTION* 錯誤碼（重複參考、版本、不存在、狀態、缺對照、類別、資金帳戶、科目、本位幣、單號規則、過帳）對應收款專用文字。 | U | REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 | 通過 |
| FI-OC-UI-010 | 邊界 | 付款對象 1～200、參考 1～50、備註 ≤500、真實日期（含閏日）、金額 >0 且 ≤15 位整數 4 位小數；0、負數、千分位、科學記號、控制字元皆拒絕並逐欄指出。 | U | REQ_F4115.2.2 | 通過 |
| FI-OC-UI-011 | 邊界 | 空白表單儲存：欄位旁顯示原因，不發 POST。 | U/E | REQ_F4115.2.2 | 通過 |
| FI-OC-UI-012 | 重複/衝突 | 409 重複存入參考：參考欄位標示 aria-invalid、原因在欄位旁、保留輸入；改參考後保存成功並讀回。軟刪除釋出參考、Posted 保留參考由後端規則與 FI-OC-HTTP 驗證。 | U/E | REQ_F4115.2.2 | 通過 |
| FI-OC-UI-013 | 狀態 | 零步驟送審回 Posted：提示「已核准並過帳」，不說等待審批。 | U/E | REQ_F4115.2.4 | 通過 |
| FI-OC-UI-014 | 狀態 | 送審回 Pending：提示等待審批、尚未過帳；Pending 只剩撤回。 | U/E | REQ_F4115.2.4 | 通過 |
| FI-OC-UI-015 | 正常 | 刪除確認後回報單號給列表，列表提示單號保留、參考釋出且列消失。 | U/E | REQ_F4115.2.6 | 通過 |
| FI-OC-UI-016 | 重複/衝突 | 版本衝突 409：保留輸入，出現自然寬度的「重新載入收款」，重新載入前確認捨棄。 | U/E | REQ_F4115.2.3 | 通過 |
| FI-OC-UI-017 | 關聯 | 類別選項只向 MD 查詢 direction=Income；停用類別／帳戶不列為選項（已存的仍顯示）。 | U | REQ_F4115.2.2 | 通過 |
| FI-OC-UI-018 | 狀態 | Posted 唯讀：顯示傳票 #id 與唯讀提示，無修改／送審／撤回／刪除按鈕。 | U/E | REQ_F4115.2.3 | 通過 |
| FI-OC-UI-019 | 錯誤 | 400 欄位錯誤：對應欄位 aria-invalid，保留輸入。 | U | REQ_F4115.2.2 | 通過 |
| FI-OC-UI-020 | 錯誤 | 送審 422 缺收入科目對照：顯示原因，無成功提示、無重新載入鈕，狀態仍為草稿。 | U/E | REQ_F4115.2.4 | 通過 |
| FI-OC-UI-021 | 權限 | 無 CREATE 不顯示新增鈕；單號按鈕開啟已存明細；EDIT/SUBMIT/DELETE 各自控制按鈕（編輯器以 PermissionService 判斷）。 | U | REQ_F4115.2.1, REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 | 通過 |
| FI-OC-UI-022 | 狀態 | 未儲存輸入：路由離開由 unsavedChangesGuard 攔截；改開其他列或新增先確認，取消則保留原編輯器且不讀取。 | U | REQ_F4115.2.3 | 通過 |
| FI-OC-UI-023 | 正常 | 刪除後列表成功提示含單號與「存入參考已釋出」。 | U | REQ_F4115.2.6 | 通過 |

WU-FI-007c3 其他收款收入科目對照畫面（6.35，REQ_IO_A5.30.1～4，2026-12-10）：

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| FI-OC-MAP-UI-001 | 正常／關聯 | 列出所有收入類別（含停用、未設定）、對照科目與可用狀態（可過帳、缺少、類別停用、非收入科目）；列動作可及名稱含類別。（追溯：REQ_IO_A5.30.1–2） | U/E | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-002 | 權限 | 無 EDIT：顯示唯讀說明、沒有列動作，直接呼叫 begin 也不開表單。（追溯：REQ_IO_A5.30.2） | U | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-003 | 正常 | 未設定列以版本 0、去空白代碼建立；成功（綠）提示含類別與科目，表單關閉並通知頁面重讀。（追溯：REQ_IO_A5.30.4） | U/E | REQ_F4115.2.7 | 通過；E2E 斷言模擬伺服器列已改為 4101、版本 1，列表欄改「可供過帳」 |
| FI-OC-MAP-UI-004 | 重複／部分 | 同科目再存 changed=false：警告樣式「沒有變更」，不出現成功樣式；版本保持。（追溯：REQ_IO_A5.30.4） | U/E | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-005 | 邊界 | 空白與 31 字在欄位旁拒絕（aria-invalid）且不送出；30 字可送出。（追溯：REQ_IO_A5.30.3） | U | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-006 | 錯誤 422 | 非收入科目／科目不存在：原因在欄位下、保留輸入、無成功提示、不重讀；修改代碼即清除原因。（追溯：REQ_IO_A5.30.3） | U/E | REQ_F4115.2.7 | 通過；E2E 斷言模擬列仍未設定 |
| FI-OC-MAP-UI-007 | 錯誤 400／422 | 科目停用、有下層科目、未知原因與 400 incomeAccountCode 都是欄位訊息。（追溯：REQ_IO_A5.30.3） | U | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-008 | 衝突 409 | 版本過期：關閉表單、說明他人已修改並重讀，畫面顯示對方的科目。（追溯：REQ_IO_A5.30.4） | U/E | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-009 | 錯誤 404／500／斷線 | 類別已刪除 404 關閉並重讀；500 顯示 traceId 並保留輸入可重試；斷線有提示。（追溯：REQ_IO_A5.30.4） | U/E | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-010 | 狀態 | 儲存中按鈕停用並顯示儲存中，再按只送一次。（追溯：REQ_IO_A5.30.4） | U | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-011 | 邊界／錯誤 | 空、載入中、讀取失敗（含 traceId 與重試）文字不同。（追溯：REQ_IO_A5.30.1） | U/E | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-012 | 正常 | 取消不送出；關閉發出 dismissed。（追溯：REQ_IO_A5.30.2） | U | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-013 | 正常／關聯 | 頁首按鈕需 VIEW、aria-expanded 切換；存檔後重讀使列表「收入科目設定」欄與對照一致。（追溯：REQ_IO_A5.30.1, REQ_IO_A5.1.7） | U/E | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-014 | 權限／公司 | 無 VIEW 無按鈕；無 EDIT 唯讀；切換公司關閉面板。（追溯：REQ_IO_A5.30.1–2） | U | REQ_F4115.2.7 | 通過 |
| FI-OC-MAP-UI-015 | 檔案／批次 | 不適用：單列寫入，無匯入、批次或部分成功。 | — | REQ_F4115.2.7 | N/A |
| FI-OC-MAP-UI-016 | 真實 API／SQL | 對照存檔後 SQL 列版本、非收入科目 422 零寫入、viewer 403。 | R | REQ_F4115.2.7 | 通過（FI-OC-REAL-001、007） |
| FI-OC-UI-103 | E2E 正常 | 模擬 API：新增（驗證失敗不寫入）→ 保存 → 修改 → 送審 422 缺對照 → 送審 Pending → 撤回 → 刪除；每步斷言畫面與模擬資料一致；6.5/6.6 三語亮暗截圖。 | E | REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 | 通過 |
| FI-OC-UI-104 | E2E 錯誤／狀態 | 重複參考（焦點與欄位旁原因，頁首無錯誤；WU-FI-007c4b）、版本衝突、送審 500 traceId、Pending、撤回、零步驟 Posted（#501、三語）、刪除提示。 | E | REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 | 通過 |
| FI-OC-UI-024 | 部分結果／檔案 | 不適用：單筆單據，無批次、匯入或匯出。 | — | - | N/A |
| FI-OC-UI-025 | 跨公司／資料範圍 | 切換公司關閉編輯器並重讀；API 公司隔離與 viewer 403 由 FI-OC-HTTP 驗證，真實畫面＋SQL 於 007c4。 | U/I | REQ_F4115.2.1 | 通過（畫面）；真實 viewer 畫面＋SQL 見 FI-OC-REAL-007 |

WU-FI-007c5 其他收款列表 URL 狀態、單號深連結與對照面板（REQ_IO_A5.1.5–6，REQ_F4115.2.1，2026-12-10T14:53:34+08:00）：依 myerp-test-scenarios 列出；只改列表前端讀取狀態，無新 API、寫入、批次或檔案。

| Test Case ID | 類別 | 情境 | 層級 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| FI-OC-UI-030 | 正常 | 分享連結的 keyword（去空白）、status、from、to、page、pageSize、sort 進入第一次列表請求，並還原到輸入框、下拉、日期與排序欄頭（預設日期排序不再同時亮起）。（追溯：REQ_IO_A5.1.5） | U/E | REQ_F4115.2.1 | 通過（先紅 TS2341／TS2339 後綠） |
| FI-OC-UI-031 | 邊界 | URL 關鍵字超過 50 字、未知狀態、2 月 30 日、反向日期、負頁碼、非選項筆數、非白名單排序都回預設；不顯示錯誤、不送無效請求。（追溯：REQ_IO_A5.1.5） | U/E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-032 | 正常 | 搜尋寫入已提交條件並回第 1 頁；換頁、筆數、排序沿用已提交條件（不含未送出輸入）並寫入 URL；預設值不寫入，replaceUrl。（追溯：REQ_IO_A5.1.5） | U/E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-033 | 邊界 | 畫面反向日期不改 URL、不送請求；超出最後一頁的連結改讀第 1 頁並更正 URL；重新整理、返回後請求等於 URL；還原頁碼不需橫向捲動即可見。（追溯：REQ_IO_A5.1.5） | U/E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-034 | 權限／公司 | 切換公司清除已還原篩選、頁碼、編輯器與面板，重讀第 1 頁並清 URL；排序與筆數保留。（追溯：REQ_IO_A5.1.5） | U | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-035 | 正常 | 有效正整數 `collection` 首輪還原編輯器並保留列表篩選，正規化查詢時保留 ID。（追溯：REQ_IO_A5.1.6） | U | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-036 | 正常／無障礙 | 單號是語意連結；普通點擊頁內開啟並更新 URL；Ctrl／中鍵保留瀏覽器原生分頁。（追溯：REQ_IO_A5.1.6） | U/E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-037 | 邊界／狀態 | 小數、零、負數、超安全整數及非數字 ID 不開編輯器；關閉、新增、切公司清 ID；有未存輸入且使用者取消切換時，URL 保留原 ID。跨公司／不存在 ID 仍由明細 API 拒絕（沿用既有錯誤提示）。（追溯：REQ_IO_A5.1.6） | U | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-038 | 權限／狀態 | `map=1` 只在有對照 VIEW 時還原面板；開關面板寫入／移除 `map`；其他值（0、true、空、yes）忽略。（追溯：REQ_IO_A5.1.5） | U/E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-105 | E2E 綜合 | 模擬 API：深連結 → 搜尋 → 換頁 → 重新整理 → 離開後返回 → 手改無效連結（含 collection=0、map=yes），每步斷言 URL 與實際列表請求參數一致；三語亮暗 `6.4-url-restored-*` 6 張。（追溯：REQ_IO_A5.1.5） | E | REQ_F4115.2.1 | 通過 |
| FI-OC-UI-106 | E2E 正常／狀態 | 點單號開明細、開對照面板 → URL 有 collection=7 與 map=1；重新整理還原兩者；Ctrl 點擊新分頁顯示同一收款；關面板／關明細只移除各自參數；全程只有 GET。`6.4-collection-open-*` 4 張。（追溯：REQ_IO_A5.1.5–6） | E | REQ_F4115.2.1 | 通過 |

不適用：重複與衝突、部分結果、檔案（唯讀查詢狀態，無寫入）；400／500 錯誤提示沿用 FI-OC-UI-004／102。

### 其他收款真實 API／SQL（WU-FI-007c4，`tests/e2e/specs/real-api-finance-other-collection.spec.ts`）

安排：admin 經 MD API 建 TWD 銀行資金帳戶（總帳 1102）、兩個收入類別（一個於畫面對照 4101、一個不對照）；AR.OTHER_COLLECTION 審批流程測後還原。每步畫面與 sqlcmd 讀回雙斷言；共用守衛（console error、5xx、未翻譯 key）。

| Test Case ID | 類別 | 情境 | 層 | Related REQ_F | 狀態 |
|---|---|---|---|---|---|
| FI-OC-REAL-001 | 正常／錯誤／重複 | 選單進入→「收入科目對照」：新類別顯示缺對照；輸入 6102（費用）→欄位下「這不是收入科目」，SQL 無對照列；改 4101→成功提示含類別與科目，SQL 版本 1，列顯示「可供過帳」；同科目再存→「沒有變更」警告，SQL 仍版本 1。（追溯：REQ_IO_A5.30.1～4） | E/R | REQ_F4115.2.7 | 通過 |
| FI-OC-REAL-002 | 正常／邊界 | 畫面建立 Draft（付款對象與參考前後空白修剪、中文付款對象）；SQL 欄位、OC+年月+4 位單號、版本 1；畫面修改→版本 2；列表「可供過帳」；無 source、AR 不變。 | E/R | REQ_F4115.2.2, REQ_F4115.2.3 | 通過 |
| FI-OC-REAL-003 | 正常／狀態 | 零步驟送審即過帳：提示「已核准並過帳」不說等待審批；唯讀、無修改／送審／刪除；source 記 4101、對照版本、資金帳戶；傳票借 1102／貸 4101 同額；`fi_cash_book_line` 一筆借方於該資金帳戶；AR 應收、核銷、銷售收款不變；API 重讀一致。 | E/R | REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.7 | 通過 |
| FI-OC-REAL-004 | 狀態 | 一步 SYS 審批：送審只到待審批（可撤回、不可修改、無 GL）；manager 經 SYS API 核准後列表與 SQL 已過帳，傳票與現金帳同上，AR 不變。 | E/R | REQ_F4115.2.4, REQ_F4115.2.5 | 通過 |
| FI-OC-REAL-005 | 重複／衝突 | 同資金帳戶重用存入參考：409 只在欄位旁「存入參考已被使用」（頁首錯誤 0 個）、無重新載入按鈕、保留輸入；SQL 同參考仍只有 1 筆。 | E/R | REQ_F4115.2.2 | 通過 |
| FI-OC-REAL-006 | 關聯／錯誤 | 未對照類別：列表顯示缺對照；送審 422「缺少收入科目對照…」；仍為 Draft 原版本、無 source、無新傳票、無 SYS 實例、AR 不變。 | E/R | REQ_F4115.2.4, REQ_F4115.2.7 | 通過 |
| FI-OC-REAL-007 | 權限 | viewer 無新增、修改、送審、撤回、刪除及對照編輯按鈕，對照面板顯示唯讀提示；API 送審與對照 PUT 均 403，SQL 收款與對照不變。 | E/R | REQ_F4115.2.1, REQ_F4115.2.7 | 通過 |

## WU-FI-008c7 其他付款列表切換另一列時重建編輯器（REQ_IO_A5.7.6，2026-12-10T15:02:13+08:00）

| ID | 類別 | 情境 | 層級 | 需求 | 結果 |
|---|---|---|---|---|---|
| FI-OP-UI-011 | 狀態 | 已開付款 7 時改開 8：重新請求 `/api/v1/ap/other-payments/8`，編輯器只顯示 OP…0008、不殘留 0007，畫面只有一個編輯器。 | U | REQ_IO_A5.7.6 | 通過（先紅：未請求 8，舊實例沿用） |
| FI-OP-UI-012 | 狀態／錯誤 | 新增中有未存輸入時改開 7 或按新增：先確認；取消保留同一編輯器與輸入、不發明細請求；確認後換成新實例並讀 7、無未存變更。 | U | REQ_IO_A5.7.6 | 通過（先紅） |
| FI-OP-UI-037 | 邊界 | 有未存輸入且使用者取消切換時 URL 保留原 `payment` ID（不呼叫 navigate）。 | U | REQ_IO_A5.7.6 | 通過（先紅） |
| FI-OP-UI-109 | 綜合 | 模擬 E2E：開 7→開 8 顯示 8 且只讀 7、8 各一次；新增輸入後點 7 取消對話框保留輸入與 URL，確認後 URL payment=7 並顯示 7；全程無寫入。 | E | REQ_IO_A5.7.6 | 通過 |

不適用：重複與衝突、部分結果、權限、檔案（只改畫面切換行為，寫入與權限沿用 FI-OP-UI-010／107／108）。

WU-FI-009a3 supplier statement owner (2026-12-10T16:23:31+08:00, ADR-260, BR-FI-174): `FiSupplierStatementTests` real SQL — first run red 6/6 (model change without migration), then green 6/6 after `Finance_SupplierStatementManifestKind`: FI-STMT-002/014/015 normal payable + partial allocation with unapplied payment, other supplier and after-range exclusion; FI-STMT-014 rolled-back write-off contributes zero; FI-STMT-010/015 Posted PUR GL without FI purchase source → 422, no manifest; FI-STMT-009/013 customer and supplier captures with the same partner ID are not readable through each other (409) and are saved with distinct `partner_kind`; FI-STMT-012/013 AR-only and Self-scope actors 403, absent supplier 404, reversed range/zero supplier 400 with field, zero manifests; FI-STMT-008 second connection commits a backdated write-off after capture — saved page unchanged, fresh capture includes it. Real HTTP `FI_STMT_002_012_017_HTTP_SupplierStatementSourceCapturesPostedPayableUnderApGrant` 1/1: 401 anonymous, 403 AR-only (POST and GET), 400 `supplierId`, 404 absent supplier, 200 capture/reread with one Charge line, one Supplier manifest. Architecture route test now covers both AR and AP routes (404 documented). Statement regression `FiStatement*`/`FiSupplierStatement*`/`DashboardFinanceHttpTests` 25/26 — the only failure is the pre-existing FI_STMT_024 fixture constraint (deferred, backlog order 6). Duplicate codes, batch partial results and file upload do not apply to a single read-only capture; deleted relation is covered by the rolled-back write-off case.

Integration part (WU-BI-001a13, ADR-270, 2026-12-11T06:32:30+08:00): `FiArDetailSourceTests` (8 real-SQL tests) covers the I level of FI-RPT-001 (AR as-of invoice minus dated return credit and collection write-off, allocation keys, provenance, totals), FI-RPT-004 (empty earlier as-of, zero-open history versus outstanding only, partner filter totals, missing GL source, negative open, credit total mismatch and missing customer label are a whole-read 422 with source IDs), FI-RPT-005 (a backdated credit appears only in a fresh read; ordering by business date, posting time and principal ID) and FI-RPT-013 (missing permission or narrower scope 403, hidden customer 404, invalid as-of or customer 400, no open transaction or tracked entity after reading). Manifest, token, paging, export, AP and other income/expense remain TODO for WU-BI-001a14 to WU-BI-001a16.

Integration part (WU-BI-001a14, ADR-271, 2026-12-11T06:59:45+08:00): `FiArDetailReportManifestTests` (partial of `FiArDetailSourceTests`, 6 real-SQL tests) covers the I level of FI-RPT-005 (backdated credit and new invoice after page 1: old continuation and export keep the saved set, a fresh first page sees them and saves a second manifest), FI-RPT-006 (5 rows × page size 2: pages 1–3 cover every principal once in order, same full-set totals, no token after the last page, export token only on page 1; tampered／blank token, changed as-of／page size and changed role IDs → 400 `continuationToken`; expired manifest → 409 `FI.REPORT.MANIFEST_EXPIRED` for paging and export), FI-RPT-009 (revoked `AR.DETAIL.VIEW`, Self scope or no role → 403 before loading; another company's token → 400), FI-RPT-013 (page size 0／201 → 400 before reading, hidden customer 404, export without token 400, nothing saved; empty as-of still saves a manifest and exports scope lines and headers with 0 rows), FI-RPT-014 (export through the export token or a continuation token yields the same whole-manifest CSV) and FI-RPT-015 (manifest UPDATE／DELETE rejected by trigger; reading and exporting leave `ar_posted_receivable` unchanged and track nothing). Too-large (> 10,000 rows) stays at U level (`FiReportManifestRulesTests`).

Traceability: REQ_F4115.13.1 → BR-FI-130／131, ADR-271 → FI-RPT-005／006／009／013／014／015 (`FiArDetailReportManifestTests`).

### WU-BI-001a15 AP detail SQL checkpoint (ADR-272, 2026-12-14T19:17:13+08:00)

`FiApDetailSourceTests` (same partial `FiArDetailSourceTests` fixture) covers the currently Posted AP evidence. The accepted requirement's purchase-credit leg remains TODO because BR-FI-022 forbids invoiced PUR returns and there is no FI purchase credit-note source.

| Test Case ID | Class | Scenario and expected result | Level | Related REQ_F | Result |
|---|---|---|---|---|---|
| FI-RPT-AP-001 | Normal | Posted purchase invoice 100, payment allocation 35 effective on Day 2: Day 1 open 100, Day 3 open 65, credit 0; allocation key, supplier label and provenance retained. Unapplied payment 5 contributes no allocation. | I | REQ_F4115.13.2 | PASS |
| FI-RPT-AP-002 | Boundary | Fully paid principal omitted in outstanding mode, included as zero-open history, with full-set original/settled/open totals. | I | REQ_F4115.13.2 | PASS |
| FI-RPT-AP-003 | Duplicate/conflict | A saved two-page set and export remain unchanged after a backdated payment allocation; fresh first page reflects the new allocation. Changed date/token is 400, grant revoked before next page is 403. | I | REQ_F4115.13.2 | PASS |
| FI-RPT-AP-004 | Partial result | A Posted PUR GL key without FI source fails the whole read as 422 with source ID; wrong saved base currency does the same. No partial AP row is returned. | I | REQ_F4115.13.2 | PASS |
| FI-RPT-AP-005 | Permission | AR-only permission or AP Self scope is 403; a saved supplier outside the current company is 404. | I | REQ_F4115.13.2 | PASS |
| FI-RPT-AP-006 | State | Draft/Pending/Rejected and unapplied payments are not AP allocations. Invoiced purchase returns are currently refused by BR-FI-022, so no valid Posted AP credit exists. | I | REQ_F4115.13.2 | PARTIAL: unapplied payment proven; credit source TODO |
| FI-RPT-AP-007 | Relation | An inactive but saved MD supplier retains its historical label; a missing supplier label on committed evidence is 422. | I | REQ_F4115.13.2 | TODO |
| FI-RPT-AP-008 | Error | Bad as-of/supplier 400, expired AP manifest 409, source gap/negative open 422, unexpected storage error 500; HTTP traceId and timeout message are deferred to WU-BI-001b/c. | I,E | REQ_F4115.13.2 | PARTIAL: token mismatch 400 and source gap 422 |
| FI-RPT-AP-009 | File | Frozen AP CSV has the same rows and totals; empty/header/formula escaping and max 10,000 rows are covered by existing `ArApDetailExportRulesTests` for U. Upload is not applicable: the read accepts no file. | U,I | REQ_F4115.13.2 | PASS for frozen SQL export; remaining edge I TODO |
| FI-RPT-AP-010 | Read/audit | AP read, paging and export change no FI/GL/business audit rows. No UI yet; E2E is not applicable until WU-BI-001c. | I,E | REQ_F4115.13.2 | PARTIAL: no tracked writes; full table digest TODO |

Traceability: REQ_F4115.13.2 → BR-FI-124–128,130–132, ADR-272 → FI-RPT-AP-001–010 (`FiApDetailSourceTests` I; `ArApDetailAsOfRulesTests` and `ArApDetailExportRulesTests` U). Purchase credit requires a separate FI Posted credit-note origin and allocation before this work unit can close.

### FI purchase credit allocation (WU-FI-003e1; REQ_F4115.9.7, BR-FI-175)

| Test Case ID | Class | Scenario and expected result | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-AP-CREDIT-001 | Normal | Two Posted payables of one supplier; input order differs from payable order; exact open remainder is accepted and output is ordered by payable ID. | U | PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-002 | Boundary | Zero, negative, five-decimal or DECIMAL(19,4)-overflow total/line, no lines or over 1000 lines: named field error, no plan. Exact four decimals and 1000 lines: accepted. | U/I | U PASS; SQL pending 003e2/e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-003 | Duplicate/conflict | Duplicate payable ID, duplicate source key, stale document version, two simultaneous credits against the same open balance: one wins; loser 409/422, no duplicate journal. | U/I | U duplicate PASS; SQL pending 003e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-004 | Partial result | One invalid line rejects every line; no partial, all-skipped or zero-change success. Batch imports are inapplicable because there is no batch API. | U/I | U PASS; SQL pending 003e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-005 | Permission | Missing CREDIT permission 403; anonymous 401; other-company or out-of-scope target hidden; no state or audit change. | I | Pending 003e2/e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-006 | State | Only Posted payable targets with open balance; Draft/Pending/Rejected credit has no AP or GL effect; Posted credit immutable; credit date cannot precede target posting. | U/I | U date and missing target PASS; SQL pending 003e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-007 | Relation | Supplier, company, base currency and valid original/open evidence must match; foreign, deleted or inactive supplier history must not be silently relabelled. | U/I | U mismatch PASS; SQL pending 003e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-008 | Errors | Malformed request 400 field map; stale version/duplicate 409; ineligible target/over-allocation 422 per line; unexpected 500 has traceId; timeout resolves source key before retry. | I/E | Pending 003e2/e3 and UI slice | REQ_F4115.9.7 |
| FI-AP-CREDIT-009 | File | Not applicable: purchase credit has no import or file endpoint. | — | N/A | REQ_F4115.9.7 |
| FI-AP-CREDIT-010 | Accounting | Same transaction saves one FI credit source, allocations, balanced GL, payable reduction and audit; injected failure rolls all back. Original PUR invoice and posted payable original remain unchanged. | I | Pending 003e3 | REQ_F4115.9.7 |
| FI-AP-CREDIT-011 | Reporting | AP as-of excludes credits after cutoff and Draft credits; includes committed allocations by credit business date; missing source/journal or negative balance refuses whole report with source ID; frozen manifest stays fixed. | I | Pending WU-BI-001a15c | REQ_F4115.9.7 |

WU-FI-003e1 delivered the pure preflight. WU-FI-003e2 now has Draft API, permission and number-rule implementation on the feature branch; the remaining SQL/HTTP gates below must pass before closing it.

### FI purchase credit Draft (WU-FI-003e2; REQ_F4115.9.7, REQ_DS43.162–163)

| Test Case ID | Class | Scenario and expected result | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-AP-CREDIT-012 | Normal/schema | Migration creates company-keyed header and allocation line tables; unique number/payable/line indexes and positive amount, status and soft-delete CHECKs exist. | I | PASS, real SQL, red then green | REQ_F4115.9.7 |
| FI-AP-CREDIT-013 | Normal | Authorized create, read, replace entire line set and soft delete; Draft total equals line sum; no GL/AP balance change; audit and version advance. | I | PASS in targeted real HTTP/SQL; broader regression pending | REQ_F4115.9.7 |
| FI-AP-CREDIT-014 | Boundary | Empty/over 1000 lines, zero/negative/five-decimal/overflow amount, date default, long remark and total mismatch yield named 400; exact limits accepted. | U/I | U exact four decimals/1000 PASS; I empty/1001/zero/negative/five-decimal/overflow/default date/501-char remark/mismatched total 400 and 500-char remark success PASS; 1000 distinct valid Posted payables and HTTP lines persist with exact number, count and sum, unchanged AP/GL PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-015 | Duplicate/conflict | Duplicate payable in a Draft, reused deleted number, concurrent same-key create and stale edit/delete version reject with no partial write. | I | Duplicate payable 400, soft-deleted number remains reserved, stale edit PASS; two real HTTP clients creating the same input receive distinct permanent numbers and stale delete 409 leaves the newer Draft intact PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-016 | Partial result | One invalid allocation rejects the entire create/replace; no zero-change success. No batch or import endpoint is provided. | I | Mixed valid/invalid create and replace reject whole request; saved Draft/version, GL/AP remain unchanged PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-017 | Permission | Anonymous 401, missing VIEW/CREATE/EDIT/DELETE 403, other-company document 404, other-company payable hidden; no leak or audit change. | I | Anonymous, four separate grants, cross-company GET/PUT/DELETE and payable hiding PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-018 | State/relation | Only Draft or Rejected may edit/delete; Pending/Approved/Posted cannot. A payable must be Posted, same company/supplier/base currency, dated no later than credit and have sufficient open amount; inactive supplier decision is explicit. | I | Pending/Approved/Posted edit/delete, Rejected edit→Draft/delete, wrong supplier/date/company and overdraw PASS; inactive supplier and payable with non-base currency each return 422 with no Draft PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-019 | Errors | 400 field map, 409 stale version/number, 422 ineligible target with line reason, 500 traceId and injected fault rollback. Timeout retry must read permanent number before resubmission. | I/E | 400/409/422 PASS; injected line-save 500 has traceId, hides SQL detail, rolls back header/line/number/audit/GL/AP, retry uses 0001 PASS; deterministic post-commit lost-response simulation finds the permanent number in SQL, GET confirms saved content and no retry/duplicate PASS | REQ_F4115.9.7 |
| FI-AP-CREDIT-020 | File | Not applicable: Draft has no upload, import or attachment endpoint. | — | N/A | REQ_F4115.9.7 |

### FI purchase credit committed evidence mapping (WU-FI-003e3a; REQ_F4115.9.7, REQ_DS43.164–165)

| Test Case ID | Class | Scenario and expected result | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-AP-CREDIT-021 | Normal/schema | The committed source has a company-scoped document key and unique journal; each allocation has a company-scoped source and payable FK, unique source/payable pair, positive four-decimal amount, and source/allocation immutability triggers. | I | PASS, real SQL metadata; actual committed rows pending 003e3b | REQ_F4115.9.7 |
| FI-AP-CREDIT-022 | Boundary | Zero/negative amount and missing IDs fail SQL constraints; valid four-decimal allocations and application-level over-precision rejection are verified with committed rows. | I | Source zero amount and missing company references reject with SQL 547 PASS; remaining writes pending 003e3b | REQ_F4115.9.7 |
| FI-AP-CREDIT-023 | Duplicate/conflict | Reusing a document, journal or payable within one source fails a unique key; a soft-deleted Draft number cannot be reused as a second committed source. | I | 2026-12-17T23:53:51+08:00 manual rollback-only SQL: inserting a second allocation for committed source 1/payable 2 returned 2601; source allocation count remained 1. Document/journal replay and deleted-number checks remain pending 003e3c. | REQ_F4115.9.7 |
| FI-AP-CREDIT-024 | Partial result | There is no batch endpoint; a transaction inserting a source then one invalid allocation rolls back both. | I | Pending 003e3b/003e3c | REQ_F4115.9.7 |
| FI-AP-CREDIT-025 | Permission | No read/write API exists for these tables; only the FI posting service may write after its own company, scope and grant checks. | I | Pending 003e3b | REQ_F4115.9.7 |
| FI-AP-CREDIT-026 | State/relation | Draft, Pending and Rejected documents must have no source; a Posted source stays immutable, including when its Draft header is later deleted or modified. | I | Pending 003e3b/003e3c | REQ_F4115.9.7 |
| FI-AP-CREDIT-027 | Errors | Foreign-company source, payable, document or journal fails FK validation; direct update/delete of source or allocation fails without changing committed rows. | I | Missing company-keyed document/journal FK insert rejects with SQL 547 PASS; 2026-12-17 manual SQL against two committed credits: source UPDATE 51026, source DELETE 547 (allocation FK), allocation UPDATE/DELETE 51026, both sources and allocations unchanged. 2026-12-17T23:53:51+08:00 rollback-only SQL inserted company 3/source 1 with company 13/payable 13 and received FK 547; allocation count remained 1. Other cross-company source/document/journal combinations remain pending 003e3c. | REQ_F4115.9.7 |
| FI-AP-CREDIT-028 | File | Not applicable: committed evidence has no file/import endpoint. | — | N/A | REQ_F4115.9.7 |

### FI purchase credit approval and joined posting (WU-FI-003e3b; REQ_F4115.9.7)

| Test Case ID | Class | Scenario and expected result | Layer | Result | Related REQ_F |
|---|---|---|---|---|---|
| FI-AP-CREDIT-029 | Normal/error/partial result | Zero-step submission with no account map returns 422; Draft version, SYS instance, FI source, GL and payable balance remain unchanged. No partial success or skipped lines is reported. | I | PASS, real HTTP/SQL | REQ_F4115.9.7 |
| FI-AP-CREDIT-030 | Normal/accounting | With current map and valid Posted payable, zero-step submit returns Posted; the joined GL path writes Dr AP/Cr purchase adjustment, one committed source/allocation, and AP open decreases. | I | PASS, real HTTP/SQL; 2026-12-17 manual SQL on both committed sources confirmed exactly two GL lines: Dr 2141 25.0000, Cr 5101 25.0000; durable automated line assertion remains pending 003e3c. | REQ_F4115.9.7 |
| FI-AP-CREDIT-031 | Normal/conflict/rollback | One-step SYS flow returns Pending without ledger effect; withdraw cancels to Draft; resubmit and final approval with missing map returns 422 and keeps SYS Pending plus all ledgers unchanged; configure map and approve same round/version to post once. | I | PASS, real HTTP/SQL | REQ_F4115.9.7 |
| FI-AP-CREDIT-032 | Boundary/relation/permission/state | Empty or over 1000 lines, duplicate payable, amount precision, later posting date, inactive supplier and changed base currency are refused at Draft/submit/final read; four-decimal and 1000 valid lines accepted. Anonymous 401, no SUBMIT 403, cross-company 404, stale version 409, Posted resubmit 422. | U/I | Draft and pure-rule coverage PASS; final-read race and submit rights matrix pending 003e3c | REQ_F4115.9.7 |
| FI-AP-CREDIT-033 | Duplicate/conflict | Two credits race for one open payable, replay of identical or changed claim, journal/source unique keys and locked reread permit only one committed reduction. | I | Pending 003e3c | REQ_F4115.9.7 |
| FI-AP-CREDIT-034 | Error/immutability | Injected source/allocation/audit failure rolls back SYS, FI, GL and AP; direct UPDATE/DELETE of committed source/allocation fails; unexpected 500 includes traceId. | I | Pending 003e3c | REQ_F4115.9.7 |
| FI-AP-CREDIT-035 | File/E2E | No import, attachment or UI is introduced by this backend slice; file and visual E2E cases are inapplicable. | — | N/A | REQ_F4115.9.7 |
| FI-AP-CREDIT-036 | Relation/currency | A Posted payable whose document currency is USD but base currency is TWD is rejected by a TWD purchase credit before Draft save; committed AP and GL remain unchanged. | I | PASS, fresh single-node Debug build then real HTTP/SQL `FI_AP_CREDIT_018` and credit class 18/18 on 2026-12-17; no Draft, AP or GL change | REQ_F4115.9.7 |

WU-FI-003e3c checkpoint (2026-12-17T23:46:08+08:00): the SQL memory gate passed once (12.466/12.472/12.212 GiB); Debug solution build had zero warnings/errors; existing purchase-credit HTTP/SQL class passed 21/21. The first-phase sprint rule in MASTER_PROMPT §14 pauses new automated tests. FI-AP-CREDIT-033 concurrent credit claims/replay and FI-AP-CREDIT-034 injected source/allocation/audit faults therefore remain open; the manual immutable-evidence and exact-line checks above are evidence only for their stated rows, not a substitute for those scenarios.

WU-FI-003e3c checkpoint (2026-12-17T23:53:51+08:00): the SQL memory gate passed once (12.618/12.609/12.597 GiB). On `myerp_test`, rollback-only inserts against an existing committed source proved a cross-company allocation FK rejection (547) and a duplicate source/payable rejection (2601); the source still has exactly one allocation. These checks do not exercise HTTP replay, concurrent approvals or injected source/allocation/audit failures. No new automated test was added under the first-phase rule, and 003e3c remains in progress.

WU-FI-003e3c checkpoint (2026-12-18T00:02:44+08:00): the single SQL memory gate passed (12.808/12.797/12.798 GiB). In rollback-only transactions against committed source 1, replay of its company/document key failed on `ux_ap_purchase_credit_source_company_id_document_id` with SQL 2601; a temporary same-company draft with the committed journal ID failed on `ux_ap_purchase_credit_source_company_id_gl_journal_id` with SQL 2601. Source count remained 1 before and after each probe; the temporary draft count after rollback was 0. Debug solution build passed with zero warnings/errors. This is database uniqueness evidence for FI-AP-CREDIT-023/033, not an HTTP replay, concurrency or fault-injection acceptance result. The remaining FI-AP-CREDIT-033/034 cases stay open; no automated tests were added under the first-phase rule.

> WU-FI-003e3c checkpoint (2026-12-18T00:11:00+08:00): the single SQL memory gate passed (12.734/12.733/12.722 GiB). Existing `FI_AP_CREDIT_030` authorized HTTP/SQL passed 1/1 and Debug solution build finished with zero warnings/errors. Code review confirmed supplier then ascending payable application locks in the SYS transaction, locked-balance reread, and GL/source/allocation/AP/status writes before commit. This is baseline evidence, not replay, two-credit concurrency or injected-fault acceptance. For FI-AP-CREDIT-033, submit two separate 75.0000 credits simultaneously against one 100.0000 Posted payable using authorized clients; require exactly one Posted, one rejected, one source/allocation/journal and 25.0000 open balance. Replay the winning submit with its original and current versions; require no second ledger effect. For FI-AP-CREDIT-034, inject SQL errors separately at source, allocation and audit insert; after each failed HTTP submit/final approval compare SYS instance, credit status/version, FI evidence, GL journal/lines, AP open amount and audit rows to pre-call snapshots. Remove every injection object and retry the document. These cases remain open until real HTTP/SQL evidence is recorded. No automated tests were added under the first-phase rule.

> WU-FI-003e3c checkpoint (2026-12-18T00:21:32+08:00): the one SQL memory gate passed (12.256/12.249/12.266 GiB). Existing `FI_AP_CREDIT_030` and `FI_AP_CREDIT_031` were run separately and each passed 1/1; the initial combined filter selected zero tests and supplies no evidence. Debug solution build completed with zero warnings/errors. `031` confirms missing-map final approval leaves the payable and source unchanged and the same pending decision can post after configuration. It does not exercise failures after GL/source/allocation writes. FI-AP-CREDIT-033 and 034 remain open exactly as specified above; no new automated tests were added under the first-phase rule.

> WU-FI-003e3c checkpoint (2026-12-18T00:30:59+08:00): the single SQL memory gate passed (12.649/12.652/12.653 GiB), and a single-node Debug solution build completed with zero warnings/errors. Code inspection located the replay boundary in `PurchaseCreditSubmissionService.RunAsync`: a current-company, live-document SQL update lock precedes the version and Draft/Rejected status checks; EF company and soft-delete filters apply to the tracked read. The final posting path still locks supplier then ascending payable IDs and rereads balances. This is static review only. No two-credit HTTP race, HTTP replay, or injected source/allocation/audit failure was executed this round; FI-AP-CREDIT-033/034 remain pending. No automated test was added under the first-phase rule.

> WU-FI-003e3c checkpoint (2026-12-18T00:43:31+08:00): the SQL memory gate passed once (12.822/12.816/12.809 GiB). Against the Development API and `myerp` SQL database, two authorized clients submitted separate 1575.0000 Draft credits (document IDs 1/2) concurrently against the same Posted payable 4 with 2100.0000 open. One returned 200 Posted (document 2), the other 422 `TARGET_INVALID` because the locked current open balance was insufficient. SQL showed document 1 Draft v1, document 2 Posted v4, payable open 525.0000, one source (journal 119), one allocation and two journal lines (Dr 2101/Cr 5111, 1575.0000 each). Replaying document 2 with original v1 returned 409; replay with current v4 returned 422 `INVALID_STATUS`; SQL reread showed the same statuses, balance and row counts. This is an equivalent amount race for FI-AP-CREDIT-033, not the illustrative 100/75 fixture. FI-AP-CREDIT-034 source/allocation/audit fault injection and before/after snapshots remain pending. No automated test was added under the first-phase rule.

> WU-FI-003e3c completion (2026-12-18T04:19:47+08:00): the single SQL memory gate passed (12.322/12.320/12.320 GiB). FI-AP-CREDIT-034 used the authorized Development HTTP API and three new Draft credits (IDs 3/4/5, each 25.0000 against payable 5). A targeted, temporary SQL AFTER INSERT trigger threw 51997 at the credit source, allocation and Posted document audit row respectively. Each failed submit returned 500; SHA-256 hashes of ordered, full-row JSON for company 1 in `sys_approval_instance`, `sys_approval_instance_step`, `ap_purchase_credit_doc`, `ap_purchase_credit_doc_line`, `ap_purchase_credit_source`, `ap_purchase_credit_allocation`, `gl_journal`, `gl_journal_line`, `ap_posted_payable` and `sys_audit_log` matched exactly before and after its call. Every trigger was removed in `finally`; no probe trigger remained. Retrying each same document and version returned 200 Posted, with one source, one allocation, two GL lines (Dr 2101/Cr 5111 at 25.0000 each), Approved SYS instance and one Posted document audit row per credit. Payable 5 moved from 1050.0000 to 975.0000 in three 25.0000 steps. The Debug solution build passed with zero warnings/errors and frontend production build passed. FI-AP-CREDIT-033 evidence is in the preceding checkpoint; 033/034 and WU-FI-003e3c are complete. The first-phase sprint rule paused new automated tests.

WU-BI-001a16 source-capture scenarios for REQ_F4115.13.3 and BR-FI-124/129–132 (first-phase §14 pauses new automated tests; all I/E rows remain TODO):

| ID | Category | Scenario and expected evidence | Level | Status |
|---|---|---|---|---|
| FI-RPT-SQL-016 | Normal | Posted collection and payment sharing a numeric source ID yield two ordered lines, opposite signed amounts and full-set totals; labels remain saved after MD rename. | I | TODO |
| FI-RPT-SQL-017 | Boundary | Empty set returns zero; inclusive leap/day/year boundaries, 366 versus 367 days, 10,000 versus 10,001 rows, four-decimal amount and overflow are explicit. | I | TODO |
| FI-RPT-SQL-018 | Duplicate/conflict | Replayed Posted source adds no row; duplicate GL key or journal rejects all; concurrent backdated post appears only in a fresh Snapshot. | I | TODO |
| FI-RPT-SQL-019 | Partial result | One valid source beside a missing label, document, key, journal or mapped line rejects the entire capture with the bad source ID; all invalid also rejects. | I | TODO |
| FI-RPT-SQL-020 | Permission | Missing FI grant, cross-company actor and narrower data scope return 403; a kind filter cannot hide broken evidence in the other kind. | I | TODO |
| FI-RPT-SQL-021 | State | Draft, Pending, Rejected and Approved documents are absent; Posted without source returns 422; historical Posted label remains visible after MD inactivation. | I | TODO |
| FI-RPT-SQL-022 | Relation | Later MD category/account inactivation does not alter saved label or GL account; wrong document, mapped account or mapping version returns 422. | I | TODO |
| FI-RPT-SQL-023 | Error | Invalid date/kind 400, missing currency or evidence 422, SQL failure/timeout propagates; 409 expiry and UI 500 traceId belong to the later manifest/page unit. | I,E | TODO |
| FI-RPT-SQL-024 | File | N/A: this DTO source has no file operation. Frozen export and file limits belong to the later manifest/export unit. | E | N/A |

Existing `OtherIncomeExpenseRulesTests` cover the pure U layer. No new I/E test or assertion was added under the first-phase rule.

WU-FI-SETTLE-PICKER-LABEL scenarios (2026-12-19T02:35:00+08:00; REQ_F4115.5.9/.5.11/.6.1/.6.2; first-phase §14 pauses new automated tests):

| ID | Category | Scenario and expected evidence | Level | Status |
|---|---|---|---|---|
| FI-SETLBL-001 | Normal | Authorized AR picker and saved line show SD invoice number; AP picker, saved line and detail show PUR supplier invoice number. UI label identifies the same FI allocation ID and amount returned by API. | I,E | PASS |
| FI-SETLBL-002 | Boundary | Empty page and missing owner number return null label; UI uses `#` plus FI ID. At page size 200 and 1000 saved lines, batching keeps order and all amounts. | I,E | PASS |
| FI-SETLBL-003 | Duplicate/conflict | Duplicate invoice ID in requested lines is looked up once; a stale version remains 409 and the label cannot change allocation identity. | U,I | PASS |
| FI-SETLBL-004 | Partial result | A page with labelled and unlabelled sources shows numbers only for matches; no row or amount is skipped because one label is missing. | I,E | PASS |
| FI-SETLBL-005 | Permission | FI read grant and current-company filter run before the owner port; foreign invoice IDs never return labels; switching company clears former labels. | I,E | PASS |
| FI-SETLBL-006 | State | Draft/Rejected/Pending/Posted saved lines use the same display lookup; labels never authorize edit or imply posting. | I,E | PASS |
| FI-SETLBL-007 | Relation | A soft-deleted owner invoice or absent historical owner row gives the FI ID fallback; saved FI line and posting evidence remain unchanged. | I | PASS |
| FI-SETLBL-008 | Error | FI 400/409/422/500/timeout retains existing translated field/line messages and trace ID; a known invoice label appears in the line refusal, unknown ID falls back. | E | PASS |
| FI-SETLBL-009 | File | N/A: these read responses and forms do not import or upload files. | E | N/A |

WU-FI-SETTLE-PICKER-LABEL-T (2026-12-25T15:41:45+08:00) added the tests and ran them:

- Real SQL and HTTP (001 to 007): own, foreign, missing, soft-deleted and other-type sources on both pickers; saved lines in Draft, Rejected, Pending and Posted; stale save 409 and locked save 422; 1000 lines and a 200-row page labelled in order by one owner lookup; no owner lookup after a 403, a 404 or for an empty page. Receivable saved-line states are covered by FI-SETBNR-003.
- Unit (001, 004, 005, 008): picker, line and button names, #id fallback, ID-only request, labels kept after 400, 409, 422, 500 and a lost connection, and a late label read ignored after a search or company switch.
- Mocked E2E (001, 002, 004, 008): both screens from picker to posted detail with one labelled and one unlabelled line, checked against the saved IDs, amounts and balances.

## WU-FI-SETTLE-BANNER-T — Settlement invoice labels and decided notice (ADR-279)

| ID | Category | Scenario and expected result | Level | Result |
|---|---|---|---|---|
| FI-SETBNR-001 | Normal / boundary | The invoice-number port returns own-company numbers; duplicate IDs collapse; no IDs give an empty result. | I | PASS |
| FI-SETBNR-002 | Permission / relation | Other-company, missing, zero and negative IDs are absent; a company other than the current one gives nothing. | I | PASS |
| FI-SETBNR-003 | Permission / relation | Settlement detail shows the own invoice number; a receivable whose invoice is missing or belongs to another company has a null number. Only AR.SETTLEMENT permissions are needed. | I | PASS |
| FI-SETBNR-004 | State | journalId is null in Draft, Pending and Rejected and equals the saved GL journal once Posted. | I | PASS |
| FI-SETBNR-005 | State | Still Pending, or the row is not on the page read: the waiting notice stays. | U,E | PASS |
| FI-SETBNR-006 | Normal | The list shows Posted: the waiting text goes at once, then one success notice with journal, amount and unapplied cash. | U | PASS |
| FI-SETBNR-007 | Normal | Opening the detail reveals Posted: same notice; the panel shows the journal, invoice numbers and #id fallback. | U | PASS |
| FI-SETBNR-008 | Boundary | Posted without a journal ID: the notice leaves the journal out. | U | PASS |
| FI-SETBNR-009 | State | Rejected (warning) or withdrawn (info), read from the list or the detail, replaces the waiting notice. | U | PASS |
| FI-SETBNR-010 | Conflict | A second search before the posting details return does not lose the posted notice. | U | Red, fixed, PASS |
| FI-SETBNR-011 | Error | A failed details read claims nothing; the next read tells the outcome. | U | Red, fixed, PASS |
| FI-SETBNR-012 | State | A company switch or another action stops the tracking, even while the details read is under way. | U | Red, fixed, PASS |
| FI-SETBNR-013 | State | Withdrawn elsewhere, then rejected: notice, status tag and saved balances agree. | E | PASS |
| FI-SETBNR-014 | Normal | Posted: notice, status tag, detail journal, invoice numbers and unapplied cash agree; dark theme readable. | E | PASS |

Partial results and files: not applicable, the notice follows one document and no file is involved.

FI-STMT-019 extreme-page result (2026-12-25T21:58:51+08:00): PASS, U. The withdrawn design above was rebuilt and extended. No product defect was found and no product code changed.

- Data: one verified saved capture with an opening movement of 100, a charge of 25.1234 and a credit of 10, so the period has two lines and closes at 115.1234.
- Normal (U): with one line per page, the first and the last valid page return their own line and running balance with the same totals.
- Boundary (U): nine requests past the end return no lines. They cover the page directly after the last one, `int.MaxValue` with page sizes 1, 50 and 200, the first page whose offset exceeds the 32-bit limit, and two pages whose offset is exactly 2^32. Capture identity, period, currency, capture and expiry times, opening, charges, credits, allocations, closing and `totalLines=2` are unchanged.
- State (U): the saved record is identical before and after each read. A second codec read and a later first page still show both original lines.
- Contract (U): the published statement source returns the same empty page and totals for `int.MaxValue`.
- Reverse check: when the offset is calculated with 32-bit arithmetic, six of the eleven cases fail because lines of the first page are returned. All cases pass again after the code is restored.
- The HTTP route was not asserted. Permission and error cases are covered by FI-STMT-009, FI-STMT-012 and FI-STMT-017. Duplicate code, partial result, relation and file cases do not apply to one saved read.

FI-STMT-019 fifteen-table result (2026-12-25T22:24:25+08:00): PASS, I (real HTTP and SQL Server). The withdrawn design above was rebuilt and extended. No product defect was found and no product code changed.

- Data: one posted invoice of 100, a posted credit of 30 and a receipt settled for 10, with GL lines and one approved workflow. The capture has three lines and closes at 60. Every one of the fifteen tables has at least one company row before the comparison starts.
- Method: for each table, the row count and a SHA-256 digest of all physical columns in primary key order are compared after each successful read (the two pages together) and after each rejected read.
- Normal (I): a full read returns the captured document unchanged. Two pages of two lines return the same three lines and the same totals.
- Error and conflict (I): page size 201 returns 400, a changed range 409, an unknown customer 404. No table changes.
- Permission (I): another actor receives 409, another company 403, an anonymous request 401 and a revoked grant 403. No table changes. Revoking the grant writes audit rows by itself, so the comparison restarts after that step.
- Control: a change to one column with the same row count is reported for that table only.
- Reverse check: a temporary write in the successful path and one in the changed-range path each make the test fail and name the changed table. The code was restored.
- Rows of another company, and rows without a company such as sign-in events, are outside the comparison. Print, export and the supplier statement were not compared. Duplicate code, partial result and file cases do not apply to one saved read.

FI-STMT-006 HTTP date result (2026-12-25T22:51:43+08:00): PASS, I (real HTTP and SQL Server), eight cases. The withdrawn design was rebuilt and extended. No product defect was found and no product code changed.

- Cases: POST JSON and GET query, each with `from` or `through` missing or malformed. Each case first proves that the same request with two valid dates succeeds.
- Boundary (I): a missing date returns 400 with the error under `from` or `through`.
- Error (I): text that is not a date, 30 February and month 13 return 400 on both routes. The JSON body also refuses a day-first date, an empty string, `null` and a number.
- Error format: a malformed query date is reported under the field name. A malformed JSON date is reported under its JSON path, `$.from` or `$.through`. Both are refused by request binding and carry no `errorCode`; a missing date carries `COMMON.REQUEST.VALIDATION_FAILED`. The other date is never reported.
- State (I): after every refusal the fifteen tables of FI-STMT-019 are unchanged, so no manifest is added.
- Reverse check: with the missing-date rule and the field name changed and automatic binding refusal switched off, all eight cases fail. The code was restored.
- The supplier statement route was not tested. Permission and conflict cases are covered by FI-STMT-009, FI-STMT-012 and FI-STMT-017. Duplicate code, partial result, relation and file cases do not apply to one date field.

FI-STMT-008 Posted HTTP result (2026-12-25T23:33:51+08:00): PASS, I (real HTTP and SQL Server). The case compiled on 2026-12-04 but was stopped for low memory. It already covered every deferred point, so no test was added and no product code changed.

- Conflict (I): after a second Posted invoice (25) the saved statement is returned byte for byte as first captured (100). A fresh capture has two lines and closes at 125.
- Permission (I): reassigning the same permission through another role returns 409 `FI.STATEMENT.MANIFEST_INVALID`. Narrowing the scope to Self returns 403 `COMMON.PERMISSION.DENIED`.
- State (I): only the two captures leave a manifest; the reads and both refusals add none.
- Reverse check: four temporary faults, tried one at a time in a separate copy, each fail at the matching assertion: a read that returns live data, a read that writes a manifest, a role left out of the saved digest, and a missing scope check. The unchanged build passes.
- The supplier statement route was not tested for these points. Client E2E and export remain as marked in the matrix.
