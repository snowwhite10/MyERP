# BI optimization log

## 2026-12-25T17:43:17+08:00 — WU-BI-001c-T finance report pages

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Turning the page (or running again after 409) during an export left the button at "Exporting…" and dropped the file. | The export was tied to the read counter, which every page read increases. | Tie the export to the saved set; discarding the set also ends the export. | BI-FIN-UI-007, 008 |
| 403 on the next page left the earlier rows on screen. | Only 400, 404, 409 and 422 discarded the set. | A refused read discards it; a refused export keeps it. | BI-FIN-UI-010 |
| A failed next page left its message after going back. | Showing a cached page did not clear the failure. | Cached pages clear the failure and the notice. | BI-FIN-UI-012 |
| The source column showed codes such as SD · Invoice. | No labels existed. | Translated labels in three languages. | BI-FIN-UI-016 |
| The wide table pushed the whole page 164px past a 1280px window. | A grid column grows to its content by default. | `minmax(0, 1fr)` on the page grid. | BI-FIN-UI-017 |

Screenshots of all states in zh-Hant and zh-Hans, light and dark, were viewed: no P1 or P2. Not fixed here: the document column still shows references such as PUR/PurchaseInvoice/13 (WU-BI-FIN-DOCREF-P3); other BI pages use the same export and grid patterns (WU-BI-EXPORT-PAGING, WU-BI-GRID-OVERFLOW-P3; found by reading the code, not reproduced).

## 2026-12-19T04:32:29+08:00 — WU-BI-002c6d tracking export review

Existing cursor codec rejects page 1; ADR-281 uses its valid page-2 signed position only as the `sourceSetToken` collection marker, and owner reopens page 1 on that parameter path. A direct page-1 signed cursor was removed before delivery. The new export checks all saved pages and writes SECURITY/EXPORT audit before file bytes. UX review of 7.1/7.5 prompt, populated, empty, validation and expired states in light/dark (re-shot under `tests/qa/BI/screenshots/7.1-*` and `7.5-*`) found a misleading missing-token reason after a successful mocked read; changed it to ask an administrator to check the report service. Export completion uses information style because it changes no business data. Web Interface Guidelines review of both pages: buttons remain native and keyboard accessible, disabled reasons are adjacent, async notice uses aria-live, errors use existing trace handling, text and numeric columns remain readable in dark mode. No new P1/P2 issue remains in inspected states. The first-phase §14 rule defers new export-specific automated tests to WU-BI-002c6d-T; no real SQL/export run is claimed.

## 2026-12-07T23:24:15+08:00 — WU-BI-003a2a fixed-source order count review

The first version added a per-row commit sequence to the pure rule. Review found that `sal_order` has no such persisted sequence; deriving one from `first_approved_at` would falsely equate approval time with SQL commit time. Removed it and assigned cutoff proof to the later SD Snapshot manifest owner. The count reads only the supplied set and never writes business rows. An unreachable integer overflow branch was also removed because an `IReadOnlyList` cannot expose more than `int.MaxValue` entries. Tests now cover leap day and 366-day bounds, duplicates, missing evidence, invalid identity/status, company mismatch, non-Approved states and historical soft-delete. Red compilation failure for the missing source type preceded implementation; architecture 2485/2485, DocGen 22/22 and Debug build (0 warnings/errors) pass. SQL owner, authorisation, cutoff and BI card remain 003a2b/003b2.

## 2026-12-04T22:16:43+08:00 — WU-BI-003b1 account-map HTTP 500 isolation

The full backend run in `logs/bi003b1-backend-test.txt` returned 500 instead of 400 for `SalesInvoiceAccountMapHttpTests.InvalidInputAndAccountsAreRejectedWithFieldNamesWithoutWriting` at the negative-version request. The same test filter passed 2/2 this round (`--no-build --filter-method '*InvalidInputAndAccountsAreRejectedWithFieldNamesWithoutWriting*' --max-threads 2`); the SQL memory gate passed at 18.488/18.495/18.496 GiB. There is no evidence that account-map field validation changed.

The full-run trace `5d09a89c2aa2b0bb7d4a1be5157924fd` shows SQL error 1205 in `UserAuthorizationStore.GetAsync` while reading role grants before the FI action. SQL Server `system_health` contains the matching 2026-12-04 02:19:03.886 deadlock graph: the victim's grant SELECT ran at `serializable (4)`, held `RangeS-S` on `ux_sys_role_permission_role_id_permission_code`, and waited for `pk_sys_role`; a concurrent role-grant `MERGE` held the role key and waited for `RangeI-N` on the grant index. The victim had no active transaction (`trancount 0`). The origin of that connection's Serializable session setting is not yet established. This is a cross-module authorization read/write collision, not a deterministic FI account-map validation failure.

Next diagnosis is WU-SYS-AUTH-ISOLATION: build a repeatable pooled-connection isolation regression at the real authorization seam, establish how Serializable reaches an ordinary request, and change the responsible connection/transaction boundary under a red test. Do not add a generic 1205 retry or relax the expected 400 without that evidence. BI 003b1 remains open for its existing deferred full-run gate.

## 2026-12-04T02:12:52+08:00 — WU-BI-003b1 leap and negative saved-value review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Leap day and cross-year UI paths had no saved-source comparison. | Existing E2E covered ordinary dates and empty manifests only. | Added one Playwright scenario with eight exact current/prior FI owner requests, independent manifest IDs, negative four-decimal values, source counts and light/dark screenshots. | Focused 1/1 and dashboard suite 10/10 pass; both reviewed screenshots retain readable signed values, dates and cutoffs. No product code change was needed. |

Full backend regression: 4435/4443. Seven failures are the previously tracked BI/SD movement summary `currency` GROUP BY error and affected HTTP 500 responses (WU-BI-002a4p2c deferred). The remaining `SalesInvoiceAccountMapHttpTests.InvalidInputAndAccountsAreRejectedWithFieldNamesWithoutWriting` returned 500 instead of 400 in the full run; isolated filter rerun passed 2/2. Its exact cause is not established, so no product fix is claimed. SQL memory guard was PASS (15.860/15.746/15.035 GiB); isolated DocGen reported 0 Error/614 Warning.

## 2026-12-04T02:04:44+08:00 — WU-BI-003b1 FI card continuation review

| Finding | Cause | Change and evidence | Remaining |
|---|---|---|---|
| Grant and scope changes lacked a dedicated late-reply regression. | Existing company test used full-access authorization and did not change FI grants. | Added restricted-authorization Playwright test: scope narrows during four pending FI requests, then FI grants are removed; neither old card value returns. Dashboard spec 9/9. | None for this race. |
| Two valid zero FI manifests lacked independent visual evidence. | Prior partial case showed only one zero card beside an error. | Added exact four-decimal zero and source-count assertions for both cards; reviewed light/dark screenshots and independent cutoffs. | Leap/date boundary and negative UI examples remain in BI-KPI-FI-UI-003. |

Web Interface Guidelines review of `finance-dashboard.page.ts`: date controls have wrapping labels, actions use native buttons, status/error text uses semantic roles, numeric values use tabular digits, and cards wrap at narrow widths. No new P1/P2 finding. URL-backed filters remain a separate design consideration. DocGen isolated consistency: 0 errors, 614 warnings; E2E typecheck passed. Existing BI-SD currency grouping/backend full regression remains deferred under WU-BI-002a4p2c.

## 2026-12-03T21:21:49+08:00 — WU-BI-003b1 FI cards review

| Finding | Cause | Change and evidence | Remaining |
|---|---|---|---|
| Dashboard menu produced a browser console error. | New `bar-chart` icon was absent from `APP_ICONS`. | Used the already registered `account-book` icon. Targeted Playwright went red then green 2/2 under the shared console guard. | None. |
| Raw ISO timestamps made the committed cutoff hard to scan. | FI snapshot timestamps were displayed without UI formatting. | Used the shared `displayTime` convention, retained seconds and labelled UTC+8; inspected six light/dark and language screenshots. | None. |
| A date or company change could leave a prior card value visible. | Requests complete independently. | Generation guard clears values on filter, company and FI grant changes and ignores late responses. | Add dedicated race E2E in continuation. |
| Card-specific 422 was treated as a generic error. | The common error mapping does not know the FI KPI source code. | Displayed a translated incomplete-source reason while keeping the independent AR card. Targeted E2E checks visible amount and reason. | Add 400/409/500/network E2E and real authorised HTTP in continuation. |

Web Interface Guidelines review: labelled date inputs, native buttons, semantic headings, keyboard/focus support, responsive two-column layout, tabular numeric values and dark contrast checked. No P1/P2 visual issue in the six reviewed screenshots. The requirement for URL-backed filters is pending; the page currently clears old values on filter change.

## 2026-12-03T11:42:01+08:00 — WU-BI-002a4p2c offline handoff

| Finding | Cause | Change and evidence | Remaining |
|---|---|---|---|
| Saved currency values differing only by case could collapse into one SQL group. | Database default collation is case insensitive, while the legacy JSON grouping compares ordinal strings. | Applied binary collation to currency totals, group counts and grouped SQL pages; BI-SD-PERF-023 asserts both currencies stay separate. Sales and IntegrationTests projects compile with 0 warnings/errors. | SQL execution of BI-SD-PERF-023 is deferred because Runner memory precheck was 0.987 GiB. |
| New test assertions did not compile under CA1861. | Inline constant arrays in two assertions triggered the analyzer. | Changed to ordered `Assert.Collection`; IntegrationTests project rebuilt with 0 warnings/errors. | No further compile work. |

This round did not execute the previous round's SQL benchmarks. The earlier timing figures below are retained as earlier evidence; all SQL/HTTP and backend solution verification for this final source state is deferred.

## 2026-12-03T07:22:45+08:00 — WU-BI-002a4p2c saved-row read review

| Finding | Cause | Change and evidence | Remaining |
|---|---|---|---|
| Three report views retained a complete `SalesDetailRow[]` and grouped it in process. | `FrozenAsync` called `LoadAsync` after bounded capture and on every continuation. | Replaced response reads with one-page `ReadPageAsync`. It streams the complete ordinal/SHA/column verification in a SQL Snapshot, then obtains full counts, per-currency sums and one detail/group page from saved SQL rows. Removed the unused full-list response path. | Legacy JSON manifests still decode fully, bounded by their ten-minute expiry. |
| Integrity verification and SQL aggregates could observe different row versions. | The row table permits direct SQL edits for corruption detection. | Bound validation, count, aggregate and page queries to one read Snapshot; injected tampering continues to reject. | None for this owner path. |
| Aggregate labels and sort could drift from prior JSON behavior. | SQL groups do not inherently preserve the first saved label or ordinal currency order. | Group by saved item/client ID and currency, take label from minimum saved ordinal, order by ID plus binary currency, and keep view-specific signed cursors. | Verify mixed-currency and multiple-group pagination in final HTTP regression. |
| 100,000-row response memory was unmeasured. | Writer benchmark only measured capture. | BI-SD-PERF-019: writer 1m48.71s; three saved-view reads 7.35s; 200-row final detail page, exact 100,000 counts and 1,000,000.0000 TWD ordered net; post-read retained managed memory +388,128 bytes. | These are local test-VM timings, not a production SLA. |
| 100,000-row read needed HTTP and current authority evidence. | The store benchmark did not cross routing, authorization or JSON serialization. | BI-SD-PERF-022 injected a 100,000-row saved set using the current actor/scope digest, then read all three SD owner HTTP views with one source token: 7.41s combined, retained managed memory +992,768 bytes, each returned exact 100,000 source count and 1,000,000 TWD ordered net. | BI facade for these two summaries belongs to WU-BI-002c; this owner test uses SD routes. |

Debug loop (diagnosing-bugs): `dotnet test --project tests/backend.integration/MyERP.IntegrationTests/MyERP.IntegrationTests.csproj --filter-method '*BI_SD_PERF_021*' --max-threads 2` reproduced `required column 'delivery_count' was not present` on a five-row real SQL fixture. Ranked causes: (1) EF snake_case mapping expected `delivery_count` while SQL projected `DeliveryCount`; (2) grouped SELECT omitted the field; (3) stale compiled test binary. Inspection showed the field present with PascalCase alias and a fresh build still failed, confirming (1). Explicit `[Column]` names fixed all projected fields; the same test passed. No debug instrumentation remains.

## 2026-12-03T06:42:55+08:00 — WU-BI-002a4p2b final review

| Finding | Cause | Change and evidence | Remaining |
|---|---|---|---|
| A failed source read after one flushed batch could leave a partial set if the transaction boundary regressed. | The writer can flush many SQL batches before its final header. | Added SQL fault cases after the first batch and through the HTTP route. Both leave zero parent/child rows; HTTP returns 500 without a token. | Keep all source reads and writes inside the same Snapshot transaction. |
| A new row header could break old JSON report tokens. | `LoadAsync` has two storage formats. | Added explicit old JSON round trip beside 0/200-row new format and five tamper variants. | p2c must preserve the same compatibility when moving totals and pages to SQL. |
| Writer memory and latency at 100,000 rows were unmeasured. | Small fixtures cannot reveal full-array retention. | Real SQL persisted 100,000 rows in 1m 51s with isolated process managed peak 60.3 MiB. The first full-suite run failed an absolute 128 MiB heap assertion because `GC.GetTotalMemory` includes all concurrent tests (940,840,416 bytes). A subsequent `ChangeTracker` probe read zero because the writer buffers rows before EF AddRange. The final regression checks persisted counts at four batch boundaries, retains process heap and allocation measurements, and caps writer time at 5m. | This measures the writer only. `LoadAsync` still materializes every row and p2c owns end-to-end measurement. |

## 2026-12-03T03:22:16+08:00 — WU-BI-002a4p2b capture integration review (partial)

- Issue: first-page movement reports still built four full source sets and a complete JSON manifest. The bounded writer was unreachable from the report route.
- Change: four queries now sort in SQL before DTO projection, merge four live heads in deterministic date/type/document/line order, and feed the 200-row writer inside one Snapshot. The manifest is committed before any token is signed. A SQL/HTTP four-source test first failed on the legacy manifest and then passed with the row store.
- Finding: EF cannot translate an `OrderBy` on `SalesDetailRow` constructor properties; sorting must precede the projection. The first attempted query returned HTTP 500 and was corrected before acceptance.
- Remaining: `LoadAsync` materializes the complete saved set for response totals and pages. p2c must use SQL grouping and paging and measure 100,000 rows; p2b still needs fault-injection and scope-change proof. No bounded end-to-end memory claim is made.

## 2026-12-03T02:59:05+08:00 — WU-BI-002a4p2b bounded storage review (partial)

| Problem | Cause | Change | Result and remaining work |
|---|---|---|---|
| Whole-array JSON persistence allocates a complete report copy before a token can be issued. | The original manifest stores one JSON array and the service reads all source rows into memory. | Add an SD-owned asynchronous writer with 200-row EF flushes and a versioned row-store header, complete-stream SHA-256 and per-row SHA-256. | Empty and 200-row real SQL round trips pass. The service is still on its old path; four-source bounded capture and large-set measurement remain. |
| A partial batch might leave a visible manifest. | A write can fail after earlier batches have flushed. | Own a Snapshot transaction when no caller transaction exists; on failure roll back and clear tracked entities. | A duplicate source after 201 rows fails SQL uniqueness and leaves no new parent or child rows. Caller-owned transactions require the caller to roll back on error. |

## 2026-12-02T21:49:49+08:00 WU-BI-003a4 INV owner review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| An unconfigured warehouse's movements could exhaust the source-row cap although they cannot affect low-stock count. | The first Snapshot query selected every company movement through the date. | Restrict movement capture with an EXISTS against the same live-threshold query inside the Snapshot. | The fixed set contains exactly relevant Posted rows; missing thresholds stay excluded without false source-limit failures. |
| A saved low-stock count needs stable threshold values as well as movement rows. | Safety thresholds can be edited and soft-deleted after capture. | Persist both collections with SHA-256 and counts in an immutable manifest; add a trigger and a real-SQL mutation assertion. | Later backdated movement and threshold deletion affect new captures only; the old count remains readable after reauthorisation. |
| Historical threshold semantics were ambiguous. | Threshold rows have no effective-date history. | ADR-246 states that each capture uses the threshold value committed at capture and Posted movement business dates through `asOf`. | The dashboard can label the cutoff accurately without claiming an unproven historical threshold. |

## 2026-12-02T20:33:09+08:00 WU-BI-003a3b SQL isolation review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| The missing-source test reported two manifests after a failed capture. | Its count included other companies in the shared integration database. | Scope the assertion to the test company; keep the failure and no-write assertions together. | Targeted SQL test is green with isolated company evidence. |
| A stored manifest could be replayed after scope changes or have a malformed digest. | The first reader test only covered actor, grant, interval and expiry. | Add a changed effective-scope read and insert a malformed-hash manifest fixture. | Both reads reject the saved value; current and prior interval captures are tested independently. |

## 2026-12-02T16:47:08+08:00 WU-BI-003a3b FI reader review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A saved FI source row alone cannot prove the full committed set. | A Posted GL SD key may exist without its matching AR source. | Drive capture from GL source keys, compare one-to-one with saved FI rows in one Snapshot and reject unmatched evidence. | Real SQL test proves failure leaves zero manifests, then a matched invoice and later credit yield correct fixed values. |
| A manifest can outlive an actor's grant or interval. | Storage binding is not current authority. | Recheck permission, company, actor/role/scope digest, dates and expiry on every read, then verify SHA and row count. | Targeted SQL test denies actor switch, date change, revocation and expiry. |

## 2026-12-02T16:22:37+08:00 WU-BI-003a3b partial schema review

Review: The first generated migration created an actor/date-bound table but did not prevent mutation. Added an UPDATE/DELETE rejection trigger and a real-SQL mutation assertion so a captured set cannot be rewritten. The manifest has no source reader yet; no dashboard revenue value is claimed. The generated composite-index array also triggered CA1861; a static readonly array preserves the index and makes the build clean.

Verification at 2026-12-02T16:29:41+08:00: real SQL 1/1, Architecture 2431/2431 and Debug solution build with zero warnings/errors passed. The single SQL memory gate passed at 4.338/4.255/4.341 GiB; available memory reached 2.449 GiB during the backend full suite, so the run was stopped and deferred. No full-suite result is claimed.

## 2026-12-02 WU-BI-003a3a FI revenue calculation

Review: The first pass used a single checked decimal sum and rejected malformed eligible evidence. Review confirmed the sign comes from saved FI source classification; tax, cash and other journals cannot enter the sum. A pure calculation does not verify SQL completeness, actor authority or manifest expiry, so those remain explicit 003a3b acceptance gates. The focused tests passed 4/4 after the initial missing-type compile failure. No database or product route changed.

## 2026-12-02T15:43:10+08:00 WU-BI-002c3 sales tracking facade

- Review: The BI route must not open SD tables or reconstruct tracking quantities. It accepts and returns the SD owner contract unchanged; the controller has only two permission attributes and a single owner call. This keeps saved source-set, actor and scope checks in one place.
- Verification: Debug solution build passed with zero warnings and errors. The real SQL/HTTP test was written and started after the one allowed memory gate passed; available physical memory then fell to 2.199 GiB, so it was stopped under the resource rule. Its result and full regression remain deferred; no pass is claimed.
- Boundary: No UI, export or database change is in this slice. Existing SD owner tests cover source state, token integrity and saved values; the new BI test specifically checks independent BI/SAL permissions and delegation across a backdated commit.

## 2026-12-01T11:04:01+08:00 — WU-BI-002c2 purchase movement facade review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| BI detail and summaries could drift if each reconstructed PUR movement rows. | The committed movement set and totals belong to PUR. | Delegate each complete query to the corresponding `IPurchaseReportSource` method; return the typed owner response without mapping. | The detail source token works in both summaries, while each view retains its own continuation token. |
| A BI-only permission would expose an owner source after PUR authority was revoked. | BI and PUR permission boundaries are separate. | Require both permissions on all three actions; PUR checks actor, company and SYS scope again. | Missing authority returns 403 and a narrowed scope invalidates an old token. |

No BI table, migration, EF reference or front-end change was needed. The integration test first failed with 404, then passed after implementation and after a scope-change assertion was added. On 2026-12-02 the directed real SQL/HTTP test passed 1/1. Shared, DocGen and Architecture passed in the full run; integration regression was stopped when available memory fell to 2.320 GiB and is recorded in `state.json.deferredVerifications`.

## 2026-12-01T10:53:39+08:00 — WU-BI-002c1 purchase tracking facade review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A BI route could bypass an owner's source authority if it checked only BI permission. | The BI and PUR permissions serve different boundaries. | Apply both independent permission policies and delegate the query unchanged to `IPurchaseReportSource`. | Either permission missing returns 403; PUR still enforces company, actor and SYS scope on every page. |
| A BI copy of PUR calculations would risk divergent quantities or a new snapshot between pages. | Derived values belong to PUR. | Return the PUR contract result directly, including the owner cursor and full-set totals. | The BI facade preserves the saved source set; a backdated commit enters only a fresh report. |

The module contains no EF reference or PUR table read. Debug build and BI_PUR_FACADE_001 pass. The full backend regression is deferred because available memory dropped to 1.877 GiB after the one allowed SQL gate passed.

## 2026-12-01T10:18:52+08:00 — WU-BI-002a5d3 SD movement source review

Review found that saving the manifest after the source Snapshot committed would leave a gap between capture and persistence. The SD movement reader now saves the complete four-kind rows in the same Snapshot transaction, commits, and only then signs the source and view cursors. Both summaries derive totals and ordered groups from the saved detail rows; a continuation does not issue a new source query. The store rejects duplicate/invalid source identities, verifies SHA-256 and saved counts, and fails closed on corrupt content. The query still materializes all eligible rows in memory; high-volume SQL aggregation and the 100,000-row pressure test remain WU-BI-002a4p.

## 2026-12-01T09:51:19+08:00 — WU-BI-002a5d2 SD tracking continuation review

| Problem | Cause | Change | Effect |
|---|---|---|---|
| Numeric pages could see different committed rows after a backdated order was approved. | Each request queried live SD rows independently. | Materialize every eligible line and related quantity in one SQL Snapshot, save the owner manifest within that transaction and sign a continuation only after commit. | Continuations retain row IDs and full-set totals; fresh requests see new commits. |
| A saved cursor could be reused after actor authority changed. | A cursor alone does not grant current SAL.REPORT.VIEW. | Recheck permission, company, role IDs, effective data scope, filters and page size, then verify saved payload integrity before slicing. | Changed authority or binding fails closed; no cached row is returned. |

Review limit: the complete row set is currently held in memory and JSON; high-volume cost belongs to WU-BI-002a4p. SD movement detail and both summaries belong to WU-BI-002a5d3.

## 2026-12-01T05:45:24+08:00 — WU-BI-002a5d1 SD manifest review

| Issue | Cause | Change | Result |
|---|---|---|---|
| A caller could save an invalid actor digest or a 367-day binding and encounter a late SQL failure or store an unusable set. | The first store validation checked digest length and date order only. | Added exact lowercase hexadecimal, positive optional ID and 366-day validation before persistence, with SQL store assertions. | Invalid bindings fail before writing; valid round-trip, company/actor isolation, expiry and tamper rejection still pass. |
| EF-generated migration failed CA1861 during test build. | EF emits a literal index-column array under warnings-as-errors. | Applied the existing migration-scoped CA1861 pragma. | Debug build and SQL tests pass without weakening project-wide analyzers. |
| A stored row set could retain a valid digest while its separate total count was changed. | The count is saved in a separate SQL column. | Added a SQL round-trip assertion for count mismatch, plus duplicate and zero line ID cases. | Load rejects inconsistent saved totals; full backend suite passes 4378/4378. |

The SD HTTP read remains single-request Snapshot until WU-BI-002a5d2. No UI or export is delivered here.

## 2026-12-01T05:17:16+08:00 — WU-BI-002a5c movement manifest review

| 問題 | 原因 | 修改 | 效果與餘項 |
|---|---|---|---|
| 明細和兩個匯總各查即時 SQL；倒填提交會移動頁面、跨視圖對帳可能讀到不同集合。 | 三個路由各自做單請求 Snapshot。 | 在一個 SQL Snapshot 物化完整明細來源與保存名稱，儲存 SHA-256 manifest；三視圖以同一行集分組，`sourceSetToken` 可跨視圖重用，`nextToken` 綁定視圖頁。 | 真實 SQL／受權 HTTP 紅燈轉綠，舊集合跨頁及跨視圖不受倒填影響；100k 行的記憶體與持久化成本由 WU-BI-002a4p 壓測優化。 |
| 單靠頁面 token 無法檢出 SQL 保存內容被改，且過期時不應悄悄重查。 | 續頁必須重建持久化完整來源。 | 讀時核對 SHA-256、行數、actor 摘要、日期與全部篩選；損壞與過期回具名 409，簽名或 binding 不符回 400。 | 真實 SQL／HTTP 覆蓋 SHA 損壞、過期、換 actor／角色、篡改及混用視圖 token；不改 PUR 業務行。 |
| 回退 migration 時新 report kind 會違反舊 CHECK。 | 原 schema 只允許追蹤種類。 | Down 先刪除短期 movement manifest，再還原 tracking-only CHECK。 | 結構可回退；回退使未到期的 movement 續頁失效，須重開報表。 |

本工作單元沒有前端頁；三語亮暗頁與匯出在 WU-BI-002c。舊的 SQL 分組私有方法尚未移除，後續可在測試保護下清理；目前路由只走新的完整來源路徑。

2026-12-01T05:27:21+08:00 文件檢查：隔離 DocGen 首跑 1 Error，因 `REQ_DS43.141` 的功能追溯寫成 `REQ_F4116.1.1–4` 範圍，解析器當成單一未知 ID。改成四個完整 ID 後重跑 0 Error／614 Warning；未放寬檢查。

## 2026-12-01T04:39:14+08:00 — WU-BI-002a5b HTTP review

| 問題 | 原因 | 修改 | 效果與餘項 |
|---|---|---|---|
| 倒填提交會移動第二頁，單請求計數無法跨頁對帳。 | 舊路徑每次只查即時 offset 頁。 | 在 SQL Snapshot 物化完整來源、引用名稱與總數；交易內保存 manifest，提交後簽 token；續頁只讀已驗 manifest。 | HTTP 紅燈轉綠，後續新提交不進舊頁；直接數字頁保留單請求語意，BI UI 須使用 token。 |
| 換角色但有效範圍相同可能沿用舊 token。 | 首版 digest 只含有效權限。 | SYS 授權結果帶有效角色 ID；PUR digest 排序角色、權限與資料範圍。 | 角色指派／權限／範圍變更令舊 token 400；續頁仍獨立重驗權限。 |
| 來源 ID 或時間不能證明提交順序。 | 併發倒填可晚提交較早業務日的行。 | ADR-243 說明完整物化集合為權威，token cutoff 欄位作 manifest 身分標記。 | 不以來源最大 ID／牆鐘過濾；大集合記憶體壓力由 002a4p 處理。 |

2026-12-01T04:49:02+08:00 測試診斷：全量 4372/4373 唯一失敗是新 HTTP 測試先重指派角色、再以原 token 斷言過期 409。角色摘要已變，服務先驗綁定而正確回 400。將過期斷言移到改角色之前，定向真實 SQL／HTTP 1/1 通過；未修改產品拒絕順序或削弱斷言。2026-12-01T04:56:22+08:00 全量重跑 4373/4373 通過。

## 2026-12-01T00:34:19+08:00 — WU-BI-002a5b SQL store review（部分）

| 問題 | 原因 | 修改 | 效果與餘項 |
|---|---|---|---|
| 既有 `pur_report_manifest` 有資料結構但沒有應用讀寫，保存內容無法在新請求重建。 | schema 先行，服務仍只讀當前頁。 | 增加 PUR owner store；保存完整行 JSON／SHA-256 與全集合計；讀取時核對公司、actor 摘要、所有篩選、頁長及到期時刻，再校驗摘要與重新計數。 | 真實 SQL 先紅後綠 1/1，篡改內容拒絕；尚未在同一 Snapshot 捕獲完整 SQL 行，也未發 HTTP token。 |
| 繞過 token 驗證直接以 ID 讀另一份 manifest 可能洩漏來源。 | 載入器只憑 ID 查表。 | 以目前公司與完整 binding 限制載入。 | 跨公司、actor 摘要及頁長變更回空，不傳來源行；正式 HTTP 還需每次重驗 `PUR.REPORT.VIEW`。 |

## 2026-11-30T23:59:17+08:00 — WU-BI-002a5b 封存規則檢查（部分）

- 問題：現有 PUR 路由以 offset 直接讀活資料，倒填提交可能移動第二頁。先建立完整來源集合的不可變分頁規則，後續 SQL／HTTP 只可從持久化的此集合讀頁。
- 檢查：來源容器清空後頁面仍完整；同一來源行重複會拒絕；全集合計從全部封存列計算，不受頁長影響。每頁回傳獨立陣列，避免呼叫者改動持有的集合。
- 限制：尚未接 SQL 持久化、受權 HTTP 或真正提交截止；現有產品路由不得稱為跨請求凍結。

## 2026-11-30T23:44:54+08:00 — WU-BI-002a5a token review

- Finding: an initial validation path dereferenced an absent actor digest; a malformed owner binding could throw instead of returning a named rejection. Fixed with a null check and a regression assertion.
- Finding: continuation fields need canonical serialization to prevent alternate encodings from bypassing binding checks. Validation now rejects noncanonical base64url and signed payload representations and compares HMAC in constant time.
- Scope: pure token rule only. No SQL manifest or HTTP route is claimed. Future owner code must provide a true committed cutoff and verify stored rows/totals before paging.

## 2026-10-24T17:36:23+08:00 WU-BI-000d design review

| Finding | Cause | Decision | Verification |
|---|---|---|---|
| A row ID cutoff could include an uncommitted earlier transaction only after the first page. | Row sequence is not commit order. | Require FI durable committed source-set cutoff and filter-bound continuation/export token. | BI-FIN-008–009 planned. |
| BI could silently restate historical balances from current AR/AP or MD data. | Report ownership and source ownership were mixed. | Restrict BI to authorised FI Posted read DTOs and saved values. | BI-FIN-002–5,014–15 planned. |
| A financial page could imply completeness when an FI source is absent. | UI might sum only available rows. | Expose incomplete reason and block unsupported export/totals. | BI-FIN-010–11 planned. |

Documentation-only design; no product code was optimized or tested against SQL.
## 2026-10-24T17:41:07+08:00 WU-BI-001d design review

Finding: WU-BI-000d named AR/AP detail and other-income sources without specifying the owner DTO, as-of allocation date, full-set totals or the FI authority check on continuation. Cause: the BI presentation boundary was defined before FI report source contracts. Change: REQ_F4115.13.1–3, BR-FI-124–132 and FI API design now fix saved provenance, durable committed manifest, actor-scope recheck and exact base-currency formulas; BI bindings and FI/BI scenario matrices trace the contract. Effect: implementation can write failing real-SQL tests against one source set and distinguish incomplete accounting from empty results. Runtime performance and correctness remain unverified until FI source tables and SQL service are available. No code optimisation or product test is claimed.

## 2026-10-24T17:48:32+08:00 WU-BI-002d design review

The operational report list contains sixteen reports, including five PP reports despite PP having no implementation. An empty PP response would falsely imply no production activity; the design requires a named unavailable-source result until PP and its INV movement references exist. INV stock-flow currently offers a per-request snapshot, which is insufficient for a stable multi-page BI report; owner implementation must add a durable committed source manifest. PUR/SD tracking measures were separated from Posted stock and invoice/GL measures to avoid double counting. Planned BI-OPS-005,006,010–11,015 prove these decisions when code and SQL are available. No runtime optimisation or product test is claimed.

## 2026-10-24T21:58:49+08:00 WU-BI-003d design review

Finding: the existing home page has three static demonstration cards, so reusing their labels or values as live KPIs would mislead users. Cause: the BI owner sources and cutoffs have not been implemented. Decision: specify four owner-owned read metrics with distinct interval versus as-of semantics, committed manifests and per-card unavailable/incomplete states. A cross-owner dashboard never claims an atomic cutoff. Effect: BI-KPI-001–017 can later prove real values and failure states before replacing demonstration cards. No runtime optimisation or product test is claimed.

## 2026-10-24T22:01:09+08:00 WU-BI-004d design review

| Finding | Cause | Design correction | Planned verification |
|---|---|---|---|
| A two-period comparison could imply one atomic cutoff or divide by zero. | Owner sets commit independently and prior total may be zero. | Show two cutoffs; require same metric/unit and undefined percentage for zero denominator. | BI-ADV-001,005,010–11. |
| Drill could show rows newly committed after its aggregate. | Requerying current owner data would break reconciliation. | Bind group, filters and owner manifest to each detail page and export. | BI-ADV-002,010–11. |
| A scheduled preview or retained file could bypass revoked authority. | Creation-time authority is not enough for background delivery. | Revalidate at execution and download; store only an in-app artifact with unique occurrence key and no report rows in notification. | BI-ADV-008,014–15,023. |
| A partial or zero-row job could be presented as successful delivery. | File generation and source completeness are separate states. | Persist named run outcome; publish file atomically only after full validation; label genuine zero rows. | BI-ADV-012–13,019,021. |

This is a documentation-only design review. No code optimisation, SQL verification or product test is claimed.

## 2026-10-25T03:09:02+08:00 WU-BI-005d source review

Finding: DocGen reported 32 `MISSING_SUBFUNCTION` warnings for existing BI requirements even though their IDs and acceptance criteria were present. Cause: BI `requirements.md` lacked the `Sub-function No.` / `Sub-function` index required by the source parser. Change: add the seven English SRS group names for BI 7.1–7.7 without modifying any requirement ID, description or acceptance criterion. Effect: isolated DocGen warnings fell from 608 to 576 with zero errors; all 32 BI sub-function warnings disappeared. The remaining warnings belong to other incomplete sources and SQL schema was not checked because the service is stopped. No runtime product behaviour changed.

## 2026-11-30 WU-BI-002a1 PUR order tracking review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| BR-BI-013's formula `ordered − received + returned` would show reopened quantity that PUR does not let anyone receive. | PUR keeps `posted_received` on the order line and never lowers it on return; receipt options use `quantity − posted_received − pending`. | Follow owner semantics: open = ordered − Posted received; returns shown separately; documented in ADR-240 and the BR clarification. | The report agrees with what the receipt form offers. |
| Totals and the page could come from different moments. | Separate count/page queries without a transaction. | Count, open/cancelled counts, page and returned sums run in one Snapshot transaction (same pattern as PUR CSV exports). | Totals reconcile with the page in one request; a fixed set across pages remains WU-BI-002a5. |
| Possible N+1 for names. | Per-row MD lookups. | One batched `PurchaseReferenceNames.LoadAsync` per page. | At most two MD queries per request. |

Verification: targeted real SQL 1/1, mutation red, architecture 5/5; full backend recorded in progress.

## 2026-11-30T18:34:49+08:00 WU-BI-002a2 PUR movement report review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A Posted return could be represented by its line's quantity and also by the receipt's return counter. | The detail specification mixed source links and accumulated counters. | Use one row per saved source line, distinguish Order/Receipt/Return, and sum only order-row commercial amounts. | Product and supplier groups reconcile with the detail and do not double count a return or monetary amount. |
| A summary page could disagree with its total. | Independent count and group reads can see different commits. | Read source counts, currency totals and groups in one SQL Snapshot transaction per request; sort and page groups afterward. | Full-set totals are internally consistent for that request. Cross-request stability remains WU-BI-002a5. |
| The first test fixture violated the immutable Posted-return line trigger. | It inserted lines after setting the header Posted. | Insert Draft header and lines, then advance status. | Real SQL test now reaches the report and passes while preserving the production trigger. |

Review limitation: MD display-reference lookup follows the SQL snapshot and may observe a later name change; the report's numeric source set and totals remain fixed within each request. Historical inactive references remain visible. No new schema or frontend is in this slice.

## 2026-11-30T18:53:25+08:00 WU-BI-002a3 SD order tracking review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A return or invoice could be treated as new delivery capacity. | SD's saved delivery balance counts Posted delivery separately from return and invoice. | Report exposes all three facts independently; Approved open is ordered minus Posted delivery, Cancelled open is zero. | Tracking agrees with SD delivery eligibility and does not imply a second delivery. |
| Counts and rows could straddle a commit. | Several SQL reads are needed for total, status counts and page. | All reads, including correlated Posted/Pending quantities, run under one SQL Snapshot transaction. | One response reconciles internally; a durable cross-page set remains WU-BI-002a5. |
| Initial fixture failed before exercising the report. | The test DbContext omitted SD models, then the SQL trigger rejected adding a line to an Approved order. | Register SD models and create the Draft line before advancing the order to Approved. | The same authorised HTTP test now reaches a real SQL query without weakening production constraints. |

No schema or frontend changes are in this owner-read slice. The source query uses saved SD code/name snapshots and avoids per-row MD lookups.

## 2026-11-30T19:16:12+08:00 WU-BI-002a3 completion review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| The original zero-return and zero-invoice fixture could not detect a status mix-up. | Both excluded and included sources had zero quantity. | Add valid Posted return 1 versus Pending return 3, and Posted invoice 2 versus Issuing invoice 2; temporarily change the return predicate to Pending and confirm the assertion fails 1 versus 3, then restore it. | The test now detects a realistic omitted or wrongly included source without changing product logic. |
| A report read could be mistaken for a state transition. | The first fixture asserted only returned values. | Compare saved order, delivery, return and invoice versions before and after repeated authorised reads. | Protects the owner read contract against accidental writes. |

The implementation already met these cases; this completion slice adds coverage and leaves the service unchanged. BI's cross-page manifest remains a separate work unit.

## 2026-11-30T19:39:15+08:00 WU-BI-002a4 review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| The first contract exposed saved return amounts in detail but omitted them from currency and group totals. | Summary design initially focused on order and invoice sales amounts. | Add distinct returned original net/tax/gross to currency, product and client totals; assert return, delivery and invoice separately in a real SQL fixture. | Return reversal cannot be mistaken for delivery or a second invoice; original currencies stay separate. |
| Four separate source reads could see different commits under ordinary read committed isolation. | Each source is queried independently. | Read all four under one SQL Snapshot transaction and sort stable source identities after the read. | Each response and its full-set totals use one committed view. Cross-page persistence remains WU-BI-002a5. |
| The current read materializes all eligible rows before paging. | This slice prioritises exact full-set reconciliation and source status correctness. | Record a follow-up performance task for SQL-side grouping and bounded memory before BI UI/export. | Limits remain visible; large datasets need load testing before production acceptance. |

## 2026-12-01T00:04:18+08:00 WU-BI-002a5b partial review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| An in-memory frozen set cannot be reconstructed after a request. | The existing manifest has no stable persistence payload. | Add whole-row JSON encoding with a SHA-256 digest and verify it before reconstruction; test two-page round trip and changed payload/digest. | A future PUR SQL store can persist and validate the exact complete set. No HTTP token or durable store is issued yet. |

## 2026-12-01T00:19:18+08:00 WU-BI-002a5b schema review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| The first manifest table draft omitted the standard audit columns. | It was treated only as a technical cache. | Regenerate the reversible migration with company, creator, timestamp and version columns; require immutable initial version with a SQL CHECK. | The owner manifest has a traceable creator and cannot silently present an updated audit state. Application writes and HTTP authority still need their own tests. |
| The generated migration failed the repository analyzer CA1861. | EF emitted a constant `new[]` for an index. | Use a collection expression for the index column list. | Build and SQL schema test pass without analyzer suppression. |

## 2026-12-01T10:40:51+08:00 WU-BI-002b1 review

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Per-request INV stock-flow pages can change membership after a backdated Posted commit. | The existing read keeps a Snapshot only during one request. | Capture the entire eligible movement set and pre-period opening rows into an INV-owned SQL manifest in one Snapshot transaction; verify actor, filters, expiry, count, order and SHA on load. | Initial true SQL test passed; final audit-schema and supplemental assertions await resource-safe verification. |
| A report manifest without audit fields would violate the database table convention. | The first model only stored creator and timestamp. | Add `updated_at`, `updated_by`, `version = 1` and a SQL CHECK requiring initial audit state; regenerate reversible migration. | Compile/architecture tests pass; final true SQL run was stopped when free memory fell below 2.5 GiB. |
## 2026-12-03T02:36:36+08:00 — WU-BI-002a4p2a SD row-store schema review

| Problem | Cause | Change | Result and remaining work |
|---|---|---|---|
| A single `nvarchar(max)` manifest forces a full managed array and JSON allocation before page and group calculation. | The saved set has no ordered SQL row representation. | Add SD-owned `sal_report_movement_row` with same-company parent FK, stable ordinal, unique source key, grouping columns, saved full row JSON and digest. The migration is reversible. | True SQL schema test was red before migration and 2/2 green after. Existing read path is unchanged; p2b must write bounded rows and verify integrity, then p2c must aggregate and page in SQL and measure 100,000 rows. |
| A row could be attached to another company or overwrite a source position. | Parent identity and uniqueness were previously only in the full JSON payload. | Composite company/manifest FK, unique ordinal and source keys, and SQL CHECKs for identity, kind, JSON and nonnegative values. | True SQL rejects foreign company, duplicate ordinal and negative amount. A future reader must also compare grouped columns with the row JSON before accepting a manifest. |

2026-12-03T02:49:38+08:00 verification: Debug build 0 warnings/errors; directed true SQL 2/2; full backend 4403/4403; production `myerp` migration Up and test `myerp_test` Down/Up; isolated SQL DocGen 0 Error/613 Warning. No performance or memory claim is made for the dormant table.

## 2026-12-03T01:54:09+08:00 — WU-BI-002a4p1 SD source scan allocation review

| Problem | Cause | Change | Result and remaining work |
|---|---|---|---|
| Four full source lists plus concatenation and ordered copy inflate transient managed memory before the immutable manifest is saved. | Each `ToListAsync` materialised a source kind; LINQ `Concat` and `OrderBy` allocated further references while all four lists remained live. | Stream each EF projection sequentially into one result list inside the existing SQL Snapshot, then sort that list in place with the same date/source/document/line ordering. | Debug build has no warnings; real SQL four-source and saved cross-view continuation tests pass. This reduces reference-list copies but still materialises all source rows and JSON; 002a4p2 must provide SQL aggregation, bounded capture and the 100,000-row pressure result. |

The initial combined `--filter-method` expression selected zero tests under Microsoft.Testing.Platform. Running each method separately selected and passed one test. This was a command filter error, not a product failure.

Full backend validation was started but `SalesInvoiceAccountMapHttpTests.InvalidInputAndAccountsAreRejectedWithFieldNamesWithoutWriting` returned 500 while creating an FI account; it is outside the changed SD reader path. The isolated method then passed 2/2. The full run was stopped for this round's time limit, so p1 remains in progress pending a clean full run. No SQL memory DEFER was observed.

2026-12-03T02:18:00+08:00 follow-up: the first complete Debug run passed 4400/4401. The sole failure was `BI_INV_KPI_002`: its test selected a newly inserted corrupt manifest via `Local.Single(x => x.RowsSha256[0] == '0')`. A valid tracked manifest can also have a SHA beginning with `0`, so this predicate is not an identity. The test now keeps the inserted entity and reads its generated ID directly; the corrupt-manifest rejection assertion remains. Debug rebuild had zero warnings/errors and the targeted SQL case passed 1/1. The complete-suite retry passed 4401/4401. This test reliability fix does not alter production code or report contracts.
## 2026-12-04T01:57:57+08:00 — WU-BI-003b1 saved FI cutoff and dashboard review

| Problem | Cause | Change | Result and remaining work |
|---|---|---|---|
| First FI KPI HTTP response could differ from a saved manifest reread in subsecond timestamp or expiry. | Capture used `clock.Now` for the response but persisted `clock.LocalNow` at SQL `datetime2(6)` precision. | Derive capture and expiry from one persisted-precision local clock value in both FI owners. | BI real SQL/HTTP 2/2 checks exact reread equality, including cutoff; owner SQL 6/6 passes. |
| BI HTTP validation previously covered only empty sources. | Prior slice had controller unit tests and UI mocks but no authorised saved amount over the actual database. | Add dual-grant, company and revoked-grant HTTP checks; seed Posted FI/GL/AR evidence, then backdate a second posting and compare old and fresh manifests. | Exact `100.2500`/`105.2500` and `150.2500`/`155.2500` responses, row versions and audit count verified. |
| Failure and late-response presentation had thin regression coverage. | Only ready and incomplete mock states were captured. | Add 400/409/500 with trace, network timeout retry, company/date stale reply and denied state E2E. | Seven dashboard E2E cases pass; reviewed ready, partial, server-error and denied screenshots in both themes. A live grant/scope switch and explicit empty-state capture remain. |

The web interface review found no new P1/P2 issue in the reviewed states. The date controls are labelled, FI values preserve decimal strings, errors identify the source, the 500 trace is visible, and the forbidden page gives a recovery action. The existing BI/SD currency grouping regression prevents a clean backend full-suite claim for this unit; it is tracked under WU-BI-002a4p2c.

## 2026-12-10T19:49:14+08:00 — WU-FI-009b1 BI statement facade review

| Problem | Cause | Change | Result and remaining work |
|---|---|---|---|
| A first request with `pageSize=201` returned 400 but left an unused FI statement manifest (real SQL count 2 instead of 1). | BI captured first and only FI's later `ReadAsync` validated paging. | BI validates `page`/`pageSize` with FI's bounds and field names before `CaptureAsync`; unit tests prove no FI call for three invalid inputs. | `BI_STMT_HTTP_001` asserts one manifest after the whole flow; passes. |
| Export could emit a truncated or mixed file if a later page failed or came from another set. | Streaming while paging would commit headers before later reads. | Collect every page (≤10,000 lines) and check manifest, total, opening, closing, currency and line count before writing; otherwise 422 with empty body. | Unit tests for oversize, changed manifest and short page pass. Each FI page read reloads the manifest (O(n²/200)); acceptable under the cap, revisit if FI adds a bulk read. |

## 2026-12-10T20:08:08+08:00 WU-FI-009b2 client statement page review

| Problem | Cause | Change | Effect |
|---|---|---|---|
| Export notice stayed in the previous language after switching (UX P2, screenshot 6.15-ready-dark-en). | The page stored an already translated string. | Store only the line count; translate in the template. | E2E asserts English text after switch. |
| After a 409/500 the empty table still said "choose a customer and dates" (UX P2, 7.20-expired/server-error). | No-result text only distinguished loaded vs not loaded. | Failure shows "No statement is shown. See the message above." | E2E asserts the text in both states. |
| "Load again" button stretched full width (P3). | Grid child stretch. | `justify-self: start`. | Screenshot re-checked. |
| Server CSV export counts lines only, but file has Opening/Closing rows, so the shared `checkCsvExport` would always reject. | Different row contract (ADR-261). | Statement-specific `checkStatementExport`: manifest header must match and rows = count + 2. | U 009/012. |
| Web guidelines: identifiers (currency, source, journal) could be machine-translated. | — | `translate="no"`. | — |
| Open: server CSV headers/row types are English invariant, MASTER_PROMPT 9.1 asks export to follow the user language. | b1 backend writes fixed headers. | Not changed here (backend); added to backlog as WU-FI-009b4. | — |

## 2026-12-10T20:30:53+08:00 WU-FI-009b3 supplier statement page review

| Problem | Cause | Change | Effect |
|---|---|---|---|
| Client page could not serve the supplier statement without copying 270 lines. | Kind, grants, picker service and wording were hard-coded in ClientStatementPage. | Extracted `StatementPageBase` + shared template/styles; each page passes a `StatementPageConfig` (kind, grants, MD partner service, credits row, i18n keys, movement kind map). Picker test IDs renamed to `bi-stmt-partner*`. | Supplier page is a 30-line config; client tests unchanged apart from test IDs. |
| UX P2 (real-API screenshot 7.21-real-exported): summary showed "Payments applied 6,100.5" positive while lines were negative; opening + payables + 6,100.5 ≠ closing. Same on the client page. | FI totals credits/allocations as positive magnitudes (FiStatementRules); 009b2 mocks wrongly assumed negative totals. | `statementReduction` exact text negation; credits/allocations shown signed and red; mocks corrected to positive totals; real-API asserts shown components sum to closing. | Screen arithmetic matches closing and the lines. |
| web-design-guidelines: partner code · name could be machine-translated. | Identifiers without translate="no". | translate="no" on picker value (when chosen) and summary partner. | — |
| P3 not fixed: a very long partner name wraps the export button to a second filter row. | Flex wrap. | Acceptable; no backlog item. | — |

## 2026-12-10T21:08:04+08:00 WU-BI-002b1 deferred verification

- Problem: the final audit-schema SQL run, Down/Up and full regression had been deferred since 2026-12-01 because memory dropped.
- Action: one guard PASS at 13.37 GiB. Ran BI_INV_FREEZE_001 on the final schema (1/1). Checked the migration's own Up/Down scripts on a scratch DB with a valid row and four invalid writes. Ran the full backend suite.
- Result: the CHECK constraints reject version/updated_* drift and non-JSON rows after every Up. Full suite 4808/4816; the 8 failures are pre-existing (SD GROUP BY ×7, FI_STMT_024) and outside INV. No code change was needed.

## 2026-12-10T21:21:01+08:00 WU-BI-002b2 INV owner flow report views

| Finding | Cause | Change | Effect |
|---|---|---|---|
| The shared cursor binding has no warehouse/location slots. | ADR-243 binding was designed for PUR/SD partner + item filters. | Warehouse goes into `PartnerId`; location is hashed with the INV actor digest into the binding digest (ADR-263). Cursor format unchanged. | Changing location or warehouse on a continuation is 400; PUR/SD tokens unaffected. |
| Red test asserted a 2027-01-01 → 2028-01-01 span is rejected. | 2027 is not a leap year, so that span is 365 days and valid. | Test data corrected to 2028-01-02 (367 days); the 365-day leap-day span stays as the accepted case. | Boundary covered on both sides; no assertion weakened. |
| Every call builds all three views from the saved set. | One `Build` keeps detail, balance, summary and totals in one place. | Kept: totals need the balance grouping anyway and the set is capped at 100,000 rows; revisit in 002b3 high-volume run if latency shows. | Simple single derivation; reconciliation by construction. |
## WU-BI-002b3 INV flow report high volume and error injection (2026-12-11, ADR-264)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| A saved source rewritten with a matching SHA could include rows outside the saved item/warehouse/location filter, or rows with no source reference, and still paged with 200. | The loader checked only SHA, JSON, count, order, ID, quantity and end date. | `InventoryMovementManifestSource.LoadAsync` checks every row's reference fields, direction and saved filters before building any view. One bad row → 422 `INV.REPORT.SOURCE_INCOMPLETE`. | No partial or out-of-filter report from a damaged set. Red before the fix (`other-item` 200), green after. |
| Loading a 100,000-row `rows_json` (about 40 MB) on continuation was slow. | A normal async read of a large nvarchar(max) is reassembled packet by packet in SqlClient. | Header columns are read first; `rows_json` is read only after the binding matches, through `SequentialAccess` + `GetTextReader`. | Capture + first page about 4 s, two continuations about 2 s for 100,000 rows. The single `Build` per call (002b2 note) is fast enough, so it stays as is. |
| The 100k test deadlocked a parallel test class's posting. | A single 100,000-row INSERT escalates to a table lock on `inv_reference`/`inv_stock_movement`. | The test seed inserts in 4,000-row batches, below the 5,000-lock escalation threshold. | Targeted run 5/5 with the HTTP tests in parallel. Test-only, no product change. |
| Every backend build failed on 2026-12-11 with NU1903 (treated as error) for `Microsoft.Bcl.Cryptography` 10.0.2. | GHSA-jhxf-6qff-p2jg (CVE-2026-128145, published 2026-12-10) covers 10.0.0–10.0.15; JWT bearer pulls 10.0.2 transitively through `Microsoft.IdentityModel.Tokens` 8.19.2. | Pin 10.0.16 in `Directory.Packages.props` and reference it directly from `MyERP.Shared.Infrastructure`, the same pattern as the earlier Pkcs pin (ADR-265). No suppression. | Solution Debug build 0 warnings/errors; restore resolves 10.0.16. |
| Before the facade there was no BI route for inventory reports (`/api/v1/bi/reports/inventory-*` returned 404). | WU-BI-002c covered three sources in one unit. | WU-BI-002c4 adds a thin controller that only delegates to `IInventoryFlowReportSource`. It requires both VIEW grants and reuses INV tokens instead of issuing BI tokens, so the sets cannot diverge. | Real SQL/HTTP 1/1: BI rows equal INV rows for the same saved set. |

## 2026-12-11T01:20:33+08:00 WU-BI-002c5 sales movement facade (ADR-266)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| `/api/v1/bi/reports/sales-detail`, `sales-by-product` and `sales-by-client` returned 404, so BI could not show SD detail or summaries. | 002c3 only exposed SD tracking. | Thin actions in `ReportingSalesReportsController` that require BI and SAL VIEW and pass the whole query to `ISalesReportSource`. | Real SQL/HTTP `BI_SD_FACADE_002` red (404) → green; unit 6/6. |
| Review: an HTTP test asserting summary rows would fail for an SD owner defect, not a facade defect. | SD summary SQL selects `currency` but groups by `currency COLLATE ...` (sprint order 6). | The test checks that the BI status equals the SD route status for the same request, plus permission gates on all routes; summary content stays with `BI_SD_MOVE_001`. | The facade test proves delegation now and keeps passing after order 6 fixes SD. No product change needed; review found no other issue in the four-line delegates. |

## 2026-12-11T01:35:34+08:00 WU-BI-002c6a purchase report frozen export (ADR-267)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Design: reading pages of 200 like the statement export would fail. | PUR source-set tokens bind the viewed page size. | The export repeats the viewed page size and follows `nextToken`. | The real HTTP test shows that a changed page size with the token gives 400 and the viewed size exports. |
| Review: pageSize 1 with 10,000 rows would make 10,000 owner manifest loads in one request. | The page count was bounded only by the row limit. | Added a 500-read cap (`MaxPages`, so 10,000 rows need pageSize ≥ 20) that returns the same 422 before writing. | New unit theory: 3 rows; pageSize 20 × 10,000 is still allowed. |
| Test: the first real run expected `10` but got `10.0000`. | PUR keeps saved decimal(19,4) scale through the manifest JSON. | Kept the saved scale (same as the JSON report) and documented it in ADR-267. | The file matches the report values exactly. |

## 2026-12-11T01:47:15+08:00 WU-BI-002c6b sales report frozen export (ADR-268)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Design: SD totals have three amount triples but detail has one amount column set. | SD reports ordered, returned and invoiced totals per currency. | Detail writes three labelled total rows per currency; summaries one nine-amount row. Zero rows are kept so every currency shows all three. | Every owner total appears once; BI does no arithmetic (unit 001/002). |
| Review: fingerprint first drafted with only ordered amounts would miss a changed return or invoice total. | Copying the PUR fingerprint shape. | Fingerprint includes all four line counts and all nine amounts per currency. | Unit cases "changed invoiced total" and "changed delivery count" give 422. |
| Review: Swagger 409 text did not name the SD error codes. | Generic wording. | Named `SAL.REPORT.MANIFEST_EXPIRED` / `MANIFEST_CORRUPT`. | API docs match the owner's codes. |

## 2026-12-11T01:58:53+08:00 WU-BI-002c6c inventory report frozen export (ADR-269)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Design: INV full-set totals are counts only. | Items have different base units, so INV does not sum quantities. | No total row; all seven counts go into the page fingerprint instead. | BI does no arithmetic; a changed count on any page gives 422 (unit 005). |
| Review: the c6b controller built an `ExportHead` record from each page; INV pages already carry dates and totals. | Copied shape. | INV `CollectAsync` keeps the first owner page as head and derives the fingerprint from it. | Less code; same consistency checks. |
| Test: real SQL quantities come back with scale 6 (`2.000000`). | `decimal(19,6)` round-trip keeps scale. | Real HTTP test compares quantity cells by value; file keeps the owner's value text. | No false failure; no BI rounding. |
| Test: INV posting rejects `=` in a source type. | Owner validation. | Real test uses an unknown plain code; formula-safe unknown type is covered by unit 001/008. | Both paths covered. |

## WU-BI-002c7a purchase report page (2026-12-11T02:14:25+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| UX P2: export stayed enabled on an empty set and would save a header + nothing file. | Button only checked that a report existed. | Disabled when `totalCount === 0`; `exportCsv()` also refuses. | No empty download (consistent with ADR-141); unit 012 and E2E-002 assert it. |
| UX P3: screenshots caught nz-button colour transition after a view switch. | 0.3 s CSS transition. | Screenshots use `animations: 'disabled'`. | Screens show the settled state. |
| i18n key check rejected kebab-case view keys. | Key segments must be camelCase. | `views.detail/byProduct/bySupplier` mapped per view. | Key consistency test green. |
| Name clash: response interface and component both `PurchaseReportPage`. | Angular page naming. | Response type renamed `PurchaseReportResult`. | Compiles. |
| P3 (not fixed): empty state message appears both above and inside the table, same as the statement pages. | Shared pattern. | Left as is. | — |

## WU-BI-002c7b sales report page (2026-12-11T05:39:55+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Previous round stopped (quota) with page, service, spec and i18n written but no route/menu/E2E/docs. | Interrupted run. | Reviewed against `ReportingSalesReportsController` and `SalesReportContracts` (field names, nine amount keys, detail 3 / summary 1 total rows per currency), then added route, menu, E2E and docs. | Unit 14/14, E2E 2/2, frontend full 1682/1682. |
| UX P3 (not fixed): by-product/by-client tables are wide (22 numeric columns); full-page screenshots widen with the horizontal scroll area. | Nine amounts + counts per row is the SD contract. | Kept horizontal scroll with grouped two-row headers. | Same as purchase page; readable in light/dark. |
| P3 (not fixed): empty state message appears both above and inside the table. | Shared pattern with c7a and statement pages. | Left as is. | — |
| Possible shared base with c7a not extracted. | Two pages differ in amount model (one triple vs. three triples) and source counts. | Deferred until c7c, when three instances show the real common part. | No premature abstraction. |

## WU-BI-002c7c inventory report page (2026-12-11T05:53:50+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| INV rows carry only item/warehouse/location IDs. | INV owner contract (ADR-263) has no names. | Display-only lookup from INV selection options (INV.REPORT.VIEW is allowed there): items/warehouses once per company, locations only for warehouses that appear with a location; failure keeps `#id` and shows a note. | No extra BI/INV API; quantities never depend on names. |
| `InventorySelectionOptionsService.choose()` uses `inv.selection.*` titles, which are not loaded on BI routes (inv i18n scope). | Scope guard loads inv.json only under /inv. | Page opens `ErpDialogService.select` with `layout.inventoryReport.chooseTitle.*` keys and the INV loaders. | Picker titles translated on /bi. |
| UX P3: detail table wrapped item names and the quantity header at 1100px. | 9 columns. | Detail view scroll width 1400px. | One line per row in the refreshed screenshots. |
| UX P3 (not fixed): empty message above and inside the table. | Shared pattern with c7a/c7b. | Left for consistency. | — |
| web-design-guidelines (rules as applied in c7a/c7b; no fetch tool in this unattended run): labelled inputs, aria-pressed views, aria-live alerts, `translate="no"` on codes/names, tabular-nums, "…" in loading labels, disabled location picker with aria-describedby reason. | — | No findings. | — |
| Shared base for the three report pages not extracted. | The token protocol (clear/load/rerun/switch/next/previous/fail) is now repeated in three pages, but criteria, export check and 422 codes differ. | Recorded as backlog WU-BI-002c7d (P3 refactor under the 42 existing unit tests). | Keeps this unit to one page; no change to c7a/c7b. |

## WU-BI-002c7e1 purchase order tracking page (2026-12-11T06:05:17+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| c7e covered two pages (7.1 PUR, 7.5 SD) with different contracts. | One round fits one page with tests, E2E and UX. | Split into c7e1 (PUR, this unit) and c7e2 (SD). | Each page fully verified. |
| Tracking facade returns only `nextToken`, no `sourceSetToken`; page 1 cannot be reread without a new capture. | PUR owner tracking manifest (ADR-240/002a5b) binds continuation only. | Page keeps the captured page-1 result; Previous to page 1 shows it without a request; pages > 1 reread stored (stateless, reusable) tokens; 409/400 drop the kept page. | Previous never silently swaps in a newer capture (unit BI-POT-UI-004, E2E-001 asserts only two reads). |
| Order-tracking export does not exist (c6d). | Backend export not built. | Disabled button with a visible reason pointing to Purchase reports. | No dead control without explanation. |
| UX P3: order/line wrapped at "PO-… /" in screenshots. | Narrow column. | `white-space: nowrap` on that cell. | One line per order/line. |
| UX P3 (not fixed): empty message above and inside the table. | Shared pattern with c7a–c7c. | Left for consistency (c7d). | — |
| web-design-guidelines (rules as applied in c7a–c7c; no fetch tool in this unattended run): labelled inputs incl. wrapped checkbox, aria-live alerts, `translate="no"` on codes, tabular-nums, "…" loading label, disabled export with aria-describedby reason. | — | No findings. | — |

## WU-BI-002c7e2 sales order tracking page (2026-12-11T06:11:44+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| SD tracking row adds Posted invoiced and uses customer/item instead of supplier/material. | SD contract (SalesOrderTrackingRow). | Ported the c7e1 page with renamed criteria and one extra exact-decimal column; quantity note says invoiced is reference only (open = ordered − Posted delivered for Approved). | Same protocol and states as 7.1 (unit 10/10, E2E 2/2). |
| UX P3 (not fixed): "Order line gross" header wraps in zh at 1,644 px; empty message above and inside the table. | Narrow column; shared pattern with c7a–c7e1. | Left for c7d shared base. | — |
| web-design-guidelines (rules as applied in c7a–c7e1; no fetch tool in this unattended run). | — | No findings. | — |
| Four report pages now repeat the token protocol. | No shared base yet. | WU-BI-002c7d scope extended to include both tracking pages. | — |

## WU-BI-SD-GROUPBY-P1 saved sales summary (2026-12-15T18:40:33+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Product/client summary SQL rejected `currency` as an ungrouped column. | `GROUP BY currency COLLATE Latin1_General_100_BIN2` differed from bare `SELECT currency` under SQL Server's aggregation rules. | Select the same BIN2 expression used for grouping; leave the existing grouped counts, sums and parameters intact. | `BI_SD_PERF_021/023` real SQL now passes, including `TWD` and `twd` as distinct groups. |
| BI summary export had only status parity with SD. | Earlier SQL failure prevented content assertions. | Extend `BI_SD_EXP_009` with BI-SD-EXP-012 assertions for two original currencies, frozen row count, gross totals and export permission. | Real HTTP/SQL 1/1; a later order is absent from the viewed set. |

## WU-BI-SD-GROUPBY-P1 full-suite host diagnosis (2026-12-15T19:10:36+08:00)

| Finding | Cause / prediction | Probe | Result |
|---|---|---|---|
| All-suite output alone looked idle. | MTP summary hides per-case progress. | Run integration executable with `-maxThreads 2 -longRunning 30 -reporter verbose`. | Located two long-running non-BI POST cases; Shared, DocGen and Architecture passed. |
| PUR case hangs in isolation after fixture setup. | Ranked: (1) route/model-binding/controller activation waits after authorization; (2) permission or company middleware awaits a lock; (3) test host HTTP scheduler waits. Each predicts a different last reached boundary marker. | Single `-method '*UnprocessableSubmitsAreWholeOrderAndCarryExtensions'` with temporary tagged markers, then remove markers. | User, grant, master, requisitions and draft complete; first submit POST waits >2 min, no SQL request. Cause not yet proven. |
| BI/SD currency fix. | Earlier SQL grouping mismatch. | Six non-deferred cases in one host, including export 009/012. | 6/6 passed; 019/022 remain deferred. |

## WU-BI-SD-GROUPBY-P1 approval service resolution (2026-12-15T23:20:05+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| Authorized PUR submit stopped before the controller action. | Resolving `ISupplierLookup` constructs `SupplierService`, which requests `IApprovalWorkflowService`. Eagerly constructing all approval result handlers then constructs purchase-credit posting, which requests `ISupplierLookup` again. The scoped factory dependencies made this cycle wait during service activation. | Register the SYS workflow with a deferred enumerable of result handlers; enumerate it only at final decision. Existing direct constructor callers retain their supplied handlers. Remove all temporary `[DEBUG-7b31]` probes. | The previously stalled PUR HTTP case passed 1/1 in 5.8 seconds; FI zero-step payment HTTP passed 1/1 in 7.0 seconds. |

2026-12-15T23:35:52+08:00: Debug integration build passed with zero warnings/errors. SQL memory gate passed at 12.228/12.219/12.217 GiB. Full backend suite completed 4,958/4,959 in 15m 07s; the sole failure was the already deferred `FI_STMT_024` fixture insert at `FiStatementStoreTests.cs:88` (`A posted FI collection receipt starts fully unapplied`). Every BI/SD case, including the seven prior GROUP BY failures and the 100k row cases, passed. The branch is not merged into main until the deferred FI failure is repaired and the suite passes.

## WU-BI-002c7d report / tracking page shared base (2026-12-19T05:04:46+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| The purchase, sales and inventory report pages (7.2–7.16) and the purchase / sales order tracking pages (7.1, 7.5) each repeated ~150 lines of identical state, continuation and error handling. | Pages were built one after another (c7a → c7e2) by copying the previous page. | New `pages/bi/bi-report-page.base.ts`: `BiReportPageBase` (signals, date validation, clear, next page, request generation, company/grant reset effect, `amount`/`optional`/`party`/`message`, MD picker columns) with `classifyBiReportFailure` (409/400 discard the set binding with rerun; 403; 422 too-large / inconsistent (rerun) / owner codes such as `INV.REPORT.SOURCE_LIMIT` / incomplete). Two protocol subclasses: `BiSavedSetReportPageBase` (sourceSetToken reopen, switchView, previous via page tokens) and `BiTrackingPageBase` (kept first page, previous to page 1 without refetch). Pages keep their templates, filters, labels, export row-count checks and wording. | Five pages −728 / +96 lines plus a 250-line base; no template, i18n or behaviour change. Production build OK; existing BI page unit tests 62/62; existing mock E2E (bi-purchase/sales/inventory-report, bi-purchase/sales-order-tracking) 10/10; regenerated screenshots restored after spot check. No tests added (phase-1 §14). |

## WU-BI-EMPTY-DUP empty message shown twice (2026-12-19T05:12:45+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| UX P3 (c7a–c7e2, statements): an empty result showed the same sentence above the table (`role="status"`) and inside it (`nzNoResult`). | The status paragraph was added for screen readers but was also visible. | New global `.erp-sr-only` in `styles.scss`; the seven status paragraphs (7.1, 7.2, 7.5, 7.6, 7.14, 7.20/7.21, 7.23 and the finance detail page) use it. Text, test ids and keys unchanged. | One visible message in the table; screen readers still get the status. ng build OK, BI unit 82/82, BI mock E2E 29/29; 18 empty-state screenshots re-shot and checked light/dark, others restored. No new tests (phase 1 §14). |

## WU-BI-TRACK-NOWRAP tracking numeric headers wrap (2026-12-19T05:16:37+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| UX P3 (c7e1): on 7.1 / 7.5 the "訂單行含稅金額" / "订单行含税金额" header and some quantity headers broke onto two lines in Chinese. | Numeric columns had no `white-space` rule, so the auto table layout squeezed headers even though the table already scrolls horizontally (`nzScroll x 1400px`). | `.number` on both tracking pages adds `white-space: nowrap` (headers and cells). CSS only. | zh-Hant light / zh-Hans dark / en dark page-1 screenshots re-shot and viewed: every header on one line, amounts unbroken. Existing tracking E2E 4/4. |

## WU-DOC-P1-UI-SHOTS BI capture observations (2026-12-21T19:18:33+08:00)

| Finding | Cause | Change | Effect |
|---|---|---|---|
| 7.17 Cash & bank report cannot show any rows in the Development `myerp` database: every fund account returns "no Posted opening balance". | `fi_cash_opening` has 0 rows; the E2E fund accounts have cash-book lines but no Posted opening. | None (data gap, not a defect). 7.17 stays MISSING in the UI screenshot inventory. | Phase 2: demo seed should post one fund-account opening (with the SYS demo-seed item). |
| UX P3: 7.23 Finance dashboard shows amounts with four decimals (`TWD 6,400.0000`) and its From/Through/Load controls are unstyled native inputs/button, unlike the other BI pages. | Dashboard page predates the shared BI filter layout and money formatting. | None this round (documentation sprint). | Candidate follow-up: reuse `formatDecimalText` currency scale and nz-button / filter layout. |
| UX P3: wide BI tables (7.2–7.4 etc.) make the full-page screenshot wider than the 1280 px viewport; the header bar stops at 1280 px. | `nzScroll x` tables at 1200–1400 px plus the sidebar exceed the viewport, so the document overflows horizontally (not yet confirmed whether the table or the page should own the scroll). | None. | Check in the next BI UX pass at 1280 px; fix layout if the page itself scrolls. |

## 2026-12-29 現金銀行報表（6.12）補測試時發現的缺陷

- 問題：(1) 匯出期間翻頁，檔案被丟棄且按鈕一直停在「匯出中」；(2) 凍結報表在匯出期間過期後重新查詢，按鈕同樣卡住；(3) 翻頁時回 400／403／404／422，舊頁資料仍留在畫面。
- 原因：匯出以每次讀取都遞增的 generation 判斷是否過時；只有 409 會清除已讀頁。
- 修改：匯出改以「查詢條件與第一頁是否仍為同一份」判斷；新增 discardSet，拒絕類錯誤一律清除已讀頁並釋放匯出按鈕；500 與網路錯誤保留已讀頁。做法與 6.13／6.14／6.17 相同。
- 效果：BI-CB-UI-007／009／010 由失敗轉為通過；單元、模擬 E2E 與真實 API E2E 全過。
