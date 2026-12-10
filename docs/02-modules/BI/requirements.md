# BI reporting requirements

Change record: 2026-12-03T07:22:45+08:00 WU-BI-002a4p2c connects REQ_F4117.2.2–4 v1.1 to saved-row SQL counts, currency totals, product/client aggregates and pages under a read Snapshot after complete-set integrity verification. Old JSON manifests retain their prior meaning. Requirement IDs, versions and response shape do not change.

Change record: 2026-12-03T06:42:55+08:00 WU-BI-002a4p2b completes the existing REQ_F4117.2.2–4 bounded capture acceptance. The same SQL Snapshot saves all four ordered SD sources in 200-row batches, a versioned complete-set digest and row hashes; legacy JSON sets remain readable. Real SQL covers 0/200/100,000 rows, rollback after a flush and HTTP failure with no token, current actor/company/role/scope checks, later backdated rows and tamper rejection. Requirement versions and product response shape stay unchanged. SQL totals, groups, pages and end-to-end bounded memory remain WU-BI-002a4p2c.

Change record: 2026-12-03T03:22:16+08:00 WU-BI-002a4p2b continuation connects the four SD source streams to the bounded manifest writer under one Snapshot. HTTP first-page capture and four-source ordering pass; response aggregation still loads the whole saved set and the 100,000-row limit remains unverified. Acceptance and requirement versions stay open for p2b/p2c.

Change record: 2026-12-03T02:59:05+08:00 WU-BI-002a4p2b partial implementation adds an SD-owned bounded row writer and integrity reader for REQ_F4117.2.2–4. Product reads still use the previous full JSON path. The acceptance condition remains: one SQL Snapshot must capture all four ordered source types without a complete managed row collection, preserve the shared token and authorisation contract, and reject partial or damaged sets. This requirement is not yet accepted.

Change record: 2026-12-03T02:36:36+08:00 WU-BI-002a4p2a prepares the SD-owned row store for REQ_F4117.2.2–4. This is an internal storage slice; the existing functional acceptance and requirement versions are unchanged. SQL aggregation, bounded capture and 100,000-row acceptance remain p2b/p2c.

Change record: 2026-12-01T11:02:11+08:00 WU-BI-002c2 implements the existing REQ_F4117.1.2–4 v1.1 BI authorised HTTP acceptance. All three routes require BI and PUR VIEW, preserve one owner source-set token across views, and enforce view-specific continuation and current actor/company/SYS scope. Requirement wording and version are unchanged; UI and export remain later slices.

Change record: 2026-12-01T10:17:53+08:00 WU-BI-002a5d3 raises REQ_F4117.2.2–4 to 1.1: detail and both summaries must use one complete committed SD movement source set, with a shared source token and distinct view continuations.

Change record: 2026-12-01T05:34:06+08:00 WU-BI-002a5d1 raises REQ_F4117.2.1 to 1.1 to require a complete authorised SD tracking source set across continuation pages. This slice implements the owner manifest foundation; SD SQL/HTTP continuation remains WU-BI-002a5d2.

Change record: 2026-12-01T09:51:19+08:00 WU-BI-002a5d2 implements the existing REQ_F4117.2.1 v1.1 continuation acceptance: one committed source set, full-set counts, current authority on each page and explicit invalid/expired outcomes. No requirement wording or version changed.

Change record: WU-BI-002c3 exposes the existing REQ_F4117.2.1 v1.1 SD tracking source through a BI route with independent BI and SAL VIEW gates. No requirement wording or version changed; no UI or export is included.

Change record: 2026-12-11T01:20:33+08:00 WU-BI-002c5 (ADR-266) exposes the existing REQ_F4117.2.2–4 v1.1 SD detail and summary sources through BI routes `sales-detail`, `sales-by-product` and `sales-by-client`, each requiring BI.SALES_REPORT.VIEW and SAL.REPORT.VIEW on every request. No requirement wording or version changed; no UI or export is included.

Change record: 2026-12-01T05:17:16+08:00 WU-BI-002a5c raises REQ_F4117.1.2–4 to 1.1 so the owner must retain a complete authorised source set across pages and permit the two summaries to reuse the detail source set. The BI page and frozen export remain WU-BI-002c.

## SRS sub-function index

| Sub-function No. | Sub-function |
|---|---|
| 7.1 | Purchase Reports |
| 7.2 | Sales Reports |
| 7.3 | Production Reports |
| 7.4 | Inventory Reports |
| 7.5 | Financial Reports |
| 7.6 | Management Dashboard KPIs |
| 7.7 | Report Comparison, Drill-down and Scheduling |

These names group the existing REQ_F4117 requirements in SRS 4.1.1.7. They do not change requirement IDs, acceptance criteria or implementation status. WU-BI-005d addresses the 32 `MISSING_SUBFUNCTION` warnings for BI in the isolated DocGen report dated 2026-10-25.

## WU-BI-000d financial read boundary (design only)

This unit fixes the BI side of BlueWhale financial reports 4.1.1.7.5.1–7. BI owns presentation, filtering and export. FI owns Posted accounting facts and their authorised read contracts. No report endpoint, page, table or executable product behaviour is delivered here.

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4117.5.1 | 1.0 | System should enable user to view Cash & Bank Report. | Developer | An authorised report for one company, fund account and inclusive date range shows FI's saved book opening, ordered Posted cash movements and closing at one committed cutoff. Bank statement balance is separately labelled and never substituted for book balance. |
| REQ_F4117.5.2 | 1.0 | System should enable user to view Accounts Payable Details Report. | Developer | FI's authorised Posted payable and committed allocation source supplies supplier, original amount, allocated amount, open amount, business date and immutable source links at one cutoff; Draft, Pending and unapplied payment are excluded. |
| REQ_F4117.5.3 | 1.0 | System should enable user to view Accounts Receivable Details Report. | Developer | FI's authorised Posted receivable and committed allocation source supplies customer, original amount, allocated amount, open amount, business date and immutable source links at one cutoff; Draft, Pending and unapplied collection are excluded. |
| REQ_F4117.5.4 | 1.0 | System should enable user to view Client Statement. | Developer | FI's authorised customer statement supplies opening, ordered charges, credits and allocations, closing and stable cutoff. Every page and export uses the same source set and company base currency. |
| REQ_F4117.5.5 | 1.0 | System should enable user to view Supplier Statement. | Developer | FI's authorised supplier statement supplies opening, ordered payables and allocations, closing and stable cutoff. Every page and export uses the same source set and company base currency. |
| REQ_F4117.5.6 | 1.0 | System should enable user to view Other Income & Expenses Detail Report. | Developer | Only FI Posted other collections and other payments appear, signed and separately classified with saved category, business date, base amount and journal/source IDs. They do not affect AR/AP open balances. |
| REQ_F4117.5.7 | 1.0 | System should allow user to export Other Income & Expenses Detail Report as Excel. | Developer | Export contains exactly the authorised frozen filtered set and totals seen in the report, escapes formula-leading text, names its cutoff and changes no accounting data. An expired cutoff fails explicitly instead of silently refreshing. |

The BI read layer must not query another module's tables. FI source contracts for cash book and partner statements are specified in REQ_F4116.12.1–3 and REQ_F4116.11.1–3; AR/AP detail and other income/expense report sources still require implementation slices. UI field IDs are allocated when pages exist. The other 15 BlueWhale report requirements remain in `reference-notes.md` and EP-BI1 for later slices.

Change record: 2026-10-24T17:36:23+08:00 WU-BI-000d records the BI financial read boundary and acceptance criteria without claiming a working report.

## WU-BI-002d operational report baseline (design only)

The following sixteen BlueWhale reports use owner-module authorised read contracts. PUR, SD and PP own their document status and quantities; INV owns Posted stock movements and balance. BI owns filters, grouping, presentation and frozen export only. A tracking row is a saved document state, never a stock or accounting balance. PP has no module implementation yet, so its five source contracts are proposals with an explicit dependency. No report route, UI, table or executable product test is delivered by this unit.

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4117.1.1 | 1.1 | System should enable user to view Purchase Order Tracking Report. | Developer | The BI read requires both BI.PURCHASE_REPORT.VIEW and PUR.REPORT.VIEW; PUR returns current-company and SYS-scoped saved orders with ordered, Posted received, Posted returned, pending receipt and open quantities. A complete committed source set keeps rows and full-set totals stable across continuation pages, including after a backdated commit; invalid/expired continuation fails closed. |
| REQ_F4117.1.2 | 1.1 | System should enable user to view Purchase Detail Report. | Developer | PUR returns immutable order and Posted receipt/return source links, dates, item, supplier, base-unit quantities and saved commercial amounts; each movement is counted once. A saved complete source set keeps rows and totals fixed across continuation pages, and can be shared with both summaries through an authorised source-set token. |
| REQ_F4117.1.3 | 1.1 | System should enable user to view Purchase Summary Report (By Product). | Developer | Group only the same authorised PUR detail set by saved product identity, currency and unit; full-set quantities and saved amounts reconcile to detail, with returns shown separately. Continuation and a shared source-set token preserve that exact set. |
| REQ_F4117.1.4 | 1.1 | System should enable user to view Purchase Summary Report (By Supplier). | Developer | Group the same PUR detail set by saved supplier identity and currency; totals reconcile to detail and retain inactive historical suppliers. Continuation and a shared source-set token preserve that exact set. |
| REQ_F4117.2.1 | 1.1 | System should enable user to view Sales Order Tracking Report. | Developer | SD returns saved order-line status, ordered, Posted delivered, Posted returned and open base-unit quantities at one cutoff; invoices and credit exposure are separately labelled. A saved complete source set preserves rows and full-set totals across continuation pages, with permission and data scope rechecked per request. |
| REQ_F4117.2.2 | 1.1 | System should enable user to view Sales Detail Report. | Developer | SD returns authorised saved order, Posted delivery/return and Posted invoice source links with distinct business dates, quantities, currency and saved commercial amounts; a delivery is not a sale invoice. Page one saves the complete source set and returns a source set token and, when needed, a detail continuation token. Later committed sources do not enter saved pages. |
| REQ_F4117.2.3 | 1.1 | System should enable user to view Sales Summary Report (By Product). | Developer | Group the same complete SD detail source set by saved product identity and currency; separate ordered, delivered, returned and invoiced measures and reconcile full-set totals to detail. A source set token from detail or either summary starts this view; its continuation token advances its own groups. |
| REQ_F4117.2.4 | 1.1 | System should enable user to view Sales Summary Report (By Client). | Developer | Group the same complete SD detail source set by saved client identity and currency; current MD labels or prices do not restate historical sales. A source set token from detail or either summary starts this view; its continuation token advances its own groups. |
| REQ_F4117.3.1 | 1.0 | System should enable user to view Production Planning Tracking Report. | Developer | Once PP exists, its authorised saved plans and orders supply planned, released, completed and cancelled quantities with status and stable cutoff; a plan is not a Posted inventory movement. |
| REQ_F4117.3.2 | 1.0 | System should enable user to view Material Requisition Detail Report. | Developer | Once PP exists, its saved requisition lines and independently confirmed Posted INV issue references supply requested, issued and reversed base-unit quantities; unposted requests stay distinct. |
| REQ_F4117.3.3 | 1.0 | System should enable user to view Material Requisition Summary Report. | Developer | Group the same PP requisition detail by material and base unit; full-set totals reconcile, with shortages and reversals identified. |
| REQ_F4117.3.4 | 1.0 | System should enable user to view Production Inbound Detail Report. | Developer | Once PP exists, its saved completion lines and Posted INV inbound references supply completed and accepted quantities; rejected or pending completions do not increase stock. |
| REQ_F4117.3.5 | 1.0 | System should enable user to view Production Inbound Summary Report. | Developer | Group the same PP completion detail by product and base unit; totals reconcile to Posted inbound source links and distinguish unposted completions. |
| REQ_F4117.4.1 | 1.0 | System should enable user to view Product Inventory Balance Report. | Developer | INV returns authorised opening, Posted in/out and closing base-unit quantities by item/warehouse/location at one committed cutoff; no monetary value is implied. The BI read (WU-BI-002c4, ADR-265) requires both BI.INVENTORY_REPORT.VIEW and INV.REPORT.VIEW on every page and returns the INV owner result unchanged. |
| REQ_F4117.4.2 | 1.0 | System should enable user to view Product Inbound & Outbound Detail Report. | Developer | INV returns every authorised Posted movement once with source, direction, business date, posted time, location and base-unit quantity, including both transfer legs. The BI read (WU-BI-002c4, ADR-265) requires both BI.INVENTORY_REPORT.VIEW and INV.REPORT.VIEW on every page and returns the INV owner result unchanged. |
| REQ_F4117.4.3 | 1.0 | System should enable user to view Product Inbound & Outbound Summary Report. | Developer | Group the same INV Posted detail set by item/warehouse/location and direction; opening plus inbound minus outbound equals closing and totals reconcile across all pages. The BI read (WU-BI-002c4, ADR-265) requires both BI.INVENTORY_REPORT.VIEW and INV.REPORT.VIEW on every page and returns the INV owner result unchanged. |

Each report is limited to one company, an inclusive business-date interval of at most 366 days, and a filter-bound durable committed source set. The owner enforces document/warehouse/partner scope on every page and export. The BI permission does not grant an owner permission. Historical snapshots retain saved IDs and labels after MD inactivation. Currency amounts are never combined across currencies, and quantities are grouped by base unit. Source contract, HTTP and page implementation are separately scheduled in backlog; UI item IDs are allocated with pages. Change record: 2026-10-24T17:48:32+08:00 WU-BI-002d defines design and acceptance only.

Change record: 2026-11-30T23:42:03+08:00 WU-BI-002a5a adds the shared signed owner continuation protocol (ADR-242). The acceptance condition for a frozen cross-page report remains pending owner-persisted manifest and real SQL/HTTP proof; existing requirement versions and current HTTP behavior are unchanged.

## WU-BI-003d dashboard KPI baseline (design only)

WU-BI-003b1 (2026-12-03T21:16:42+08:00) delivers REQ_F4117.6.1 and .6.3 as two FI-owned cards at `/bi/dashboard`. Acceptance: an authorised user selects an inclusive 1–366 day interval; revenue and open AR show exact saved base-currency values, independent committed cutoffs, source counts and separately captured prior interval/as-of values. An unavailable card identifies its own reason without replacing another card's value. Changed dates, company or FI grant clear prior displayed values. SD/INV cards remain later work.

The existing home page displays static demonstration values; they are not business KPIs. Each future card must name its owner, unit, interval, committed cutoff and source status. Cards from different owners may have different cutoffs and must not be presented as one atomic company snapshot. The following requirements add BI subfunction 6; no route, page, table or product test is delivered here.

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4117.6.1 | 1.0 | System should enable user to view Posted Sales Revenue KPI. | Developer | FI supplies net Posted sales revenue in company base currency for an inclusive business-date interval, from saved sales invoice and credit journal sources once each; pending invoices and cash receipts do not count. Current and equal-length prior intervals use independently fixed committed source sets. |
| REQ_F4117.6.2 | 1.0 | System should enable user to view Approved Sales Order Count KPI. | Developer | SD supplies distinct approved order IDs whose first approval business date falls in the interval; reapproval and duplicate events do not increase count. Current and prior counts are nonnegative integers. WU-BI-003a2a validates an already fixed SD source set; SQL capture, authorisation and the visible KPI belong to 003a2b/003b2. |
| REQ_F4117.6.3 | 1.0 | System should enable user to view Open Receivables KPI. | Developer | FI supplies company base-currency open AR as of the inclusive through date using Posted invoices, credit notes and committed allocations at one fixed source set; unapplied collections are separate. The prior comparison uses the day immediately before the current interval starts and is labelled as an as-of balance, not interval revenue. |
| REQ_F4117.6.4 | 1.0 | System should enable user to view Low Stock Item Count KPI. | Developer | INV supplies distinct authorised item/warehouse keys below their saved safety threshold at the through-date Posted movement cutoff; zero or missing threshold is excluded with a named reason, and transfers count both legs. The count is an integer, not inventory value. |

For all four cards, absent owner implementation, incomplete provenance, revoked authority or an expired committed manifest produces a named unavailable/incomplete/denied/expired state, never a fabricated zero. BI does not combine card values across currencies or owner cutoffs. `REQ_IO_A7` fields are reserved for the page implementation. Change record: 2026-10-24T21:57:56+08:00 WU-BI-003d records acceptance criteria only.

WU-BI-003a4 owner acceptance: INV exposes only its own authorised fixed source for REQ_F4117.6.4. One SQL Snapshot freezes live positive thresholds and eligible Posted movement rows through `asOf`; each item/warehouse key contributes at most one integer count when on-hand is below its threshold. The saved manifest must survive later backdated commits or threshold edits and reject changed actor/company/scope/filter, expiry or corrupt contents. BI route and UI remain WU-BI-003b; this owner unit allocates no `REQ_IO_A7` field.

## WU-BI-004d comparison, drill and scheduled delivery (design only)

These capabilities extend only a report whose owner already provides a complete authorised committed source set. Comparison never treats different owner cutoffs as one atomic snapshot. Drill opens rows from the aggregate's exact source set. Scheduling creates a new frozen run at execution time; it cannot silently reuse an old preview. Initial delivery is an authorised in-app artifact, without email or external recipients. This unit adds no endpoint, job, table, page or executable product behaviour.

| Requirement ID | Version | Description | Author | Acceptance Criteria |
|---|---|---|---|---|
| REQ_F4117.7.1 | 1.0 | System should enable user to compare two periods of a supported report. | Developer | Same company, report, owner scope, grouping, unit and currency are applied to two explicit inclusive periods of 1–366 days; each side has its own committed manifest and cutoff. Full-set totals, signed difference and percentage (only when denominator is nonzero) reconcile independently. Unsupported cross-owner or mixed-unit comparison returns a named unavailable result. |
| REQ_F4117.7.2 | 1.0 | System should enable user to drill from a report group to its source details. | Developer | The selected aggregate key, filters, owner manifest and current authority are bound to every detail page; detail source IDs and full-set totals reconcile to the selected group, while out-of-scope and expired links fail explicitly. |
| REQ_F4117.7.3 | 1.0 | System should allow user to create, edit, pause and delete a scheduled report. | Developer | Only a supported complete report and safe bounded filters may be scheduled, for one company and one in-app recipient within the creator's scope. Schedule stores local time, IANA/Windows-compatible configured time zone, daily/weekly cadence, next run and version; nonexistent or ambiguous local times follow a documented rule. Edit and pause use optimistic concurrency, and delete cancels future runs without erasing prior audit or artifacts. |
| REQ_F4117.7.4 | 1.0 | System should enable user to view scheduled run status and download a completed report. | Developer | Each due occurrence has one durable run identity and independently frozen owner source set; the worker checks active schedule, current recipient and owner permissions at run time, and download rechecks them. Success contains complete safe file, filters, owner cutoff, row count and totals. Zero rows, unavailable source, revoked authority, expired manifest, timeout and partial generation have distinct recorded outcomes; no partial file is downloadable. |
| REQ_F4117.7.5 | 1.0 | System should allow user to export a comparison or drilled detail set. | Developer | Export uses the exact authorised manifests, grouping and selected drill key seen in the view, with both cutoffs and complete totals, deterministic order and escaped spreadsheet text. Changed filters, expired manifest, excessive row/file size or revoked authority reject without a partial file. |

Only reports with a delivered owner source contract and full-set reconciliation can opt in. Initial scheduling supports in-app artifact access only; there is no promise of email, external delivery or creation of accounting records. Interface and data-structure IDs are assigned with implementation. Change record: 2026-10-24T22:01:09+08:00 WU-BI-004d fixes acceptance criteria and planned slices without claiming runtime delivery.

## WU-BI-002a1 PUR order tracking owner read (implemented)

REQ_F4117.1.1 is delivered at owner level by PUR (ADR-240). `GET /api/v1/pur/reports/order-tracking` and the Contracts interface `IPurchaseReportSource` return one row per line of non-deleted Approved or Cancelled orders in the current company and the `PUR.REPORT.VIEW` data scope. `from`/`through` are required and inclusive, with at most 366 days. Ordered, Posted received, Posted returned and pending-receipt quantities are separate. Pending receipt is never counted as received. `open = ordered − Posted received` for Approved lines and 0 for Cancelled ones; following PUR semantics, a Posted return does not reopen receiving. Full-set totals give line, open-line and cancelled-line counts. Read-only. WU-BI-002a5b supplies the fixed cross-page owner set. WU-BI-002c1 supplies the BI HTTP facade; the BI page and export remain later slices. Change record: 2026-11-30T06:09:50+08:00 WU-BI-002a1; 2026-12-01T10:50:41+08:00 version 1.1 clarifies BI dual authority and frozen continuation.

Change record 2026-12-10T19:49:14+08:00 WU-FI-009b1: REQ_F4117.5.4–5 now have authorised BI HTTP views and same-manifest CSV export over FI's statement contracts (ADR-261, BR-BI-035, BI-STMT-001～007). Pages and `REQ_IO_A7.20/21.*` field IDs remain WU-FI-009b2/009b3.

Change record 2026-12-10T20:08:08+08:00 WU-FI-009b2: REQ_F4117.5.4 Client Statement page delivered at `/bi/client-statement` (interface 7.20, REQ_IO_A7.20.1–8, BI-STMT-UI-001～012). Supplier page 7.21 remains WU-FI-009b3.

Change record 2026-12-10T20:30:53+08:00 WU-FI-009b3: REQ_F4117.5.5 Supplier Statement page delivered at `/bi/supplier-statement` (interface 7.21, REQ_IO_A7.21.1–8, BI-SSTMT-UI-001～008, real-API BI-SSTMT-REAL-001～002 for both statements). Both summaries now show credits/allocations with their signed effect so the screen adds up to closing. CSV header localisation remains WU-FI-009b4.
Change record 2026-12-10T20:45:51+08:00 WU-FI-009b4: REQ_F4117.5.4–5 CSV export now follows the user's language — titles, row types and movement kinds in zh-Hant / zh-Hans / en, `Content-Language` echoed (ADR-262, BR-BI-036, BI-STMT-009). Acceptance: switching the UI language and exporting the same manifest gives the same rows and values with translated text.

Change record: 2026-12-11T01:35:34+08:00 WU-BI-002c6a (ADR-267) adds frozen CSV export to REQ_F4117.1.2–4 through `purchase-detail/export`, `purchase-by-product/export` and `purchase-by-supplier/export`. Acceptance: the file equals the viewed PUR saved source set (a later commit is absent), carries owner per-currency totals, and follows the request language. Export requires BI.PURCHASE_REPORT.VIEW, BI.PURCHASE_REPORT.EXPORT and PUR.REPORT.VIEW. Oversize or inconsistent pages give 422 without a file. Order-tracking export (c6d), SD (c6b) and INV (c6c) follow separately.

Change record: 2026-12-11T01:47:15+08:00 WU-BI-002c6b (ADR-268) adds frozen CSV export to REQ_F4117.2.2–4 through `sales-detail/export`, `sales-by-product/export` and `sales-by-client/export`. Acceptance: the file equals the viewed SD saved source set (a later commit is absent), carries SD's ordered/returned/invoiced totals per currency, follows the request language and needs BI.SALES_REPORT.VIEW, BI.SALES_REPORT.EXPORT and SAL.REPORT.VIEW. Summary file content is accepted by unit tests until sprint order 6 fixes the SD summary GROUP BY.

Change record: 2026-12-11T01:58:53+08:00 WU-BI-002c6c (ADR-269) adds frozen CSV export to REQ_F4117.4.1–3 through `inventory-flow-detail/export`, `inventory-balance/export` and `inventory-flow-summary/export`. Acceptance: the file equals the viewed INV saved source set (a later Posted movement is absent and no new capture is made), quantities are base units with no total row, wording follows the request language, and the routes need BI.INVENTORY_REPORT.VIEW, BI.INVENTORY_REPORT.EXPORT and INV.REPORT.VIEW.

Change record: 2026-12-11T02:14:25+08:00 WU-BI-002c7a delivers the REQ_F4117.1.2–4 page at `/bi/purchase-report` (interfaces 7.2–7.4, REQ_IO_A7.2.1–8, BI-PUR-UI-001～016). Requirement wording and versions unchanged. Sales (c7b) and inventory (c7c) pages follow.

Change record: 2026-12-11T05:39:55+08:00 WU-BI-002c7b delivers the REQ_F4117.2.2–4 page at `/bi/sales-report` (interfaces 7.6–7.8, REQ_IO_A7.6.1–8, BI-SD-UI-001～016). Requirement wording and versions unchanged. Summary-view content acceptance against real SD data waits for the SD currency GROUP BY fix (sprint order 6); inventory (c7c) follows.

Change record: 2026-12-11T05:53:50+08:00 WU-BI-002c7c delivers the REQ_F4117.4.1–3 page at `/bi/inventory-report` (interfaces 7.14–7.16, REQ_IO_A7.14.1–8, BI-INV-UI-001～016). Requirement wording and versions unchanged. Item/warehouse/location names are display-only lookups from INV selection options; IDs remain the saved facts.

Change record: 2026-12-11T06:05:17+08:00 WU-BI-002c7e1 delivers the REQ_F4117.1.1 page at `/bi/purchase-order-tracking` (interface 7.1, REQ_IO_A7.1.1–7, BI-POT-UI-001～013) over the WU-BI-002c1 facade. Requirement wording and version unchanged. Page 1 of the captured set is kept client-side because the tracking facade has no source-set token; export follows WU-BI-002c6d. Sales order tracking page (7.5) is WU-BI-002c7e2.

Change record: 2026-12-11T06:11:44+08:00 WU-BI-002c7e2 delivers the REQ_F4117.2.1 page at `/bi/sales-order-tracking` (interface 7.5, REQ_IO_A7.5.1–7, BI-SOT-UI-001～013) over the WU-BI-002c3 facade. Requirement wording and version unchanged. Same kept-page-1 / nextToken protocol as 7.1; export follows WU-BI-002c6d. Sprint order 4 page work is complete.
