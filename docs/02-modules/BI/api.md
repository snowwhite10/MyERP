# BI API design

## WU-FI-010b1 implemented cash book facade (2026-12-19T15:27:16+08:00, ADR-286)

| Method | Route | Permissions (all checked every request) | Behaviour |
|---|---|---|---|
| GET | `/api/v1/bi/reports/cash-book` | `BI.CASH_BOOK.VIEW` + `CM.CASH_BOOK.VIEW` | `fundAccountId`, `from`, `through` (1–366 days), `pageSize`=50 (1–200), optional `continuationToken`. Calls FI `IFinanceCashBookSource.ReadPageAsync` only and returns `FinanceCashBookPage` unchanged (opening effective date, opening, debits, credits, closing and row count for the whole frozen range; ordered lines with running balance; `nextToken` null on the last page; `expiresAt`). 400 input/token, 401, 403, 404 account not in company, 409 frozen set expired, 422 named `FI.CASH_BOOK.*` reasons (unknown opening never zero), 500. Export: see next row. |
| GET | `/api/v1/bi/reports/cash-book/export` | `BI.CASH_BOOK.VIEW` + `BI.CASH_BOOK.EXPORT` + `CM.CASH_BOOK.VIEW` | `fundAccountId`, `from`, `through` (WU-FI-010b2, ADR-287). Opens its own FI frozen cutoff (page size 200) and follows `nextToken` to the last page; pages must share page number order, row count and totals fingerprint, and Σdebit／Σcredit／last running balance must equal FI totals／closing, else 422 `BI.REPORT.SOURCE_INCONSISTENT`; >10,000 rows 422 `BI.REPORT.EXPORT_TOO_LARGE` (FI may answer `FI.CASH_BOOK.TOO_MANY_ROWS`); FI 400/403/404/409/422 pass through. Every refusal before any byte. `text/csv` UTF-8 BOM, formula-safe text; header + Opening + movements + Closing (range debit／credit totals), titles／row types by Accept-Language; `X-Export-Row-Count` = movements, `X-Cash-Book-Closing`, `Content-Language`; Export security audit (report, rowCount, from, through). |

## WU-FI-009b1 implemented statement facades (2026-12-10T19:49:14+08:00, ADR-261)

| Method | Route | Permissions (all checked every request) | Behaviour |
|---|---|---|---|
| GET | `/api/v1/bi/reports/client-statement` | `BI.CLIENT_STATEMENT.VIEW` + `AR.STATEMENT.VIEW` | `customerId`, `from`, `through`, optional `manifestId`, `page`=1, `pageSize`=50 (1–200). No manifest → FI `CaptureAsync` (then `ReadAsync` if another page is asked); manifest → FI `ReadAsync`. Returns `FinanceCustomerStatementPage` unchanged. |
| GET | `/api/v1/bi/reports/client-statement/export` | above + `BI.CLIENT_STATEMENT.EXPORT` | Required `manifestId`; UTF-8 BOM CSV of eleven columns (row type, date, posted at, posting sequence, movement, source module, source ID, journal, amount, running balance, base currency) with opening, lines, closing; titles, row types and movement kinds follow `Accept-Language` (zh-Hant default / zh-Hans / en, ADR-262), echoed in `Content-Language`; dates ISO, amounts invariant; headers `X-Export-Row-Count`, `X-Statement-Manifest-Id`. |
| GET | `/api/v1/bi/reports/supplier-statement` | `BI.SUPPLIER_STATEMENT.VIEW` + `AP.STATEMENT.VIEW` | `supplierId`, same paging and manifest rules; returns `FinanceSupplierStatementPage` unchanged. |
| GET | `/api/v1/bi/reports/supplier-statement/export` | above + `BI.SUPPLIER_STATEMENT.EXPORT` | Same CSV and language rules as client export; movement kinds use payable wording (應付／Payable, 付款核銷／Payment applied). |

Errors: 400 invalid partner/range/page/pageSize or export without `manifestId` (paging is rejected before any capture); 401 anonymous; 403 missing BI or FI grant, other company or non-company FI scope; 404 FI partner not found; 409 FI manifest expired, foreign actor or changed filter; 422 FI source incomplete, `BI.STATEMENT.EXPORT_TOO_LARGE` (>10,000 lines) or `BI.STATEMENT.SOURCE_INCONSISTENT` (pages not one set) — export errors write no file; 500 with traceId. Swagger documents all eight statuses. Pages are WU-FI-009b2/009b3.

WU-BI-003a2a exposes no route or response. SD's authorised owner contract, fixed manifest and cutoff are 003a2b; BI's visible KPI facade is 003b2.

WU-BI-002a4p2c (2026-12-03T07:22:45+08:00): The three SD sales movement routes and Swagger response types remain unchanged. For a row-backed manifest, SD verifies the complete stored set under one SQL Snapshot and queries saved-row full counts, per-currency amounts, one ordered detail page or one ordered item/client group page in SQL. The sourceSetToken still names the common saved set; each nextToken remains bound to its own view. Legacy JSON manifests remain readable until their existing expiry.

WU-BI-002a4p2b historical stage: `SalesMovementManifestStore.SaveBoundedAsync` accepts an asynchronous SD row stream in batches of 200, reuses an existing Snapshot transaction, and writes a versioned row-store header. `LoadAsync` accepts both the legacy JSON array and the new row-store header, checking manifest and row digests, ordinals, counts and grouping columns. First-page detail and summary requests merge four ordered SD source streams inside one Snapshot and persist through the bounded writer; signing follows commit. At the p2b stage the response still materialized all saved rows through `LoadAsync`; p2c replaces that response path above. Routes, permissions and cursor format are unchanged.

WU-BI-002a4p2a adds SD-owned row persistence structure only. No route, response, permission or cursor changes are active. The following p2b/p2c slices will keep the existing `SAL.REPORT.VIEW` and BI facade authority checks and the three-view source token contract.

WU-BI-003a4 adds `IInventoryLowStockSource.CaptureAsync(asOf, warehouseId)` and `ReadAsync(manifestId, asOf, warehouseId)` to INV Contracts. INV requires current-company `INV.SAFETY_STOCK.VIEW` with company-wide SYS data scope, then freezes positive live thresholds and relevant Posted movements in one SQL Snapshot. The response gives integer low/threshold counts, manifest ID, as-of, filter, capture time and expiry. Read rechecks current grant, company, actor/role/scope, filter, expiry, SHA-256 and counts. There is no BI dashboard route in this unit; WU-BI-003b will add the BI authority and product card.

WU-BI-003a3a adds FI domain calculation `FiRevenueKpiRules.Calculate`. WU-BI-003a3b now adds `IFinanceRevenueSource.CaptureAsync` and `ReadAsync` in FI Contracts. Each call requires `AR.REVENUE.VIEW` in the current company. Capture reads complete FI GL sales journal keys and FI AR sales sources under one SQL Snapshot, checks their identities and saved net amounts, then commits an immutable FI manifest. Read rechecks actor, company, role/scope digest, interval, expiry, row count and SHA-256 before using the pure rule. It returns amount, source count, currency, manifest ID, captured time and expiry. BI facade and product route remain outstanding; no revenue route is registered. Open AR remains WU-BI-003a3c.

## WU-BI-002c5 implemented sales movement facades (2026-12-11T01:20:33+08:00, ADR-266)

| Method | Route | Permissions (both, every page) | Owner call |
|---|---|---|---|
| GET | `/api/v1/bi/reports/sales-detail` | `BI.SALES_REPORT.VIEW` + `SAL.REPORT.VIEW` | `ISalesReportSource.ReadSalesDetailAsync` |
| GET | `/api/v1/bi/reports/sales-by-product` | same | `ReadSummaryByProductAsync` |
| GET | `/api/v1/bi/reports/sales-by-client` | same | `ReadSummaryByClientAsync` |

These routes take the same query as the SD owner routes (`from`, `through`, `customerId`, `itemId`, `page`, `pageSize`, `continuationToken`, `sourceSetToken`; `sort` is rejected) and return `SalesDetailReport` / `SalesSummaryReport<T>` unchanged. SD rechecks actor, company and SYS scope; 400 and 409 ProblemDetails pass through. Tokens are SD tokens. The summaries share SD's current currency GROUP BY defect (sprint order 6) and return the same status as the SD routes until it is fixed. Export is WU-BI-002c6.

## WU-BI-002c4 implemented inventory flow facades (2026-12-11T01:01:05+08:00, ADR-265)

| Method | Route | Permissions (both, every page) | Owner call |
|---|---|---|---|
| GET | `/api/v1/bi/reports/inventory-flow-detail` | `BI.INVENTORY_REPORT.VIEW` + `INV.REPORT.VIEW` | `IInventoryFlowReportSource.ReadDetailAsync` |
| GET | `/api/v1/bi/reports/inventory-balance` | same | `ReadBalanceAsync` |
| GET | `/api/v1/bi/reports/inventory-flow-summary` | same | `ReadSummaryAsync` |

These routes take the same query as the INV owner routes: `from`, `through`, `itemId`, `warehouseId`, `locationId`, `page`, `pageSize`, `continuationToken` and `sourceSetToken`. Each returns `InventoryFlowReport<T>` unchanged. INV also rechecks company data scope. Error codes are passed through unchanged:

- 400 `COMMON.REQUEST.VALIDATION_FAILED`
- 403 `COMMON.PERMISSION.DENIED`
- 409 `INV.REPORT.MANIFEST_EXPIRED`
- 422 `INV.REPORT.SOURCE_LIMIT` or `INV.REPORT.SOURCE_INCOMPLETE`

Tokens are INV tokens, so a `sourceSetToken` issued through BI also opens the INV route for the same saved set, and the reverse also holds. BI reads no `inv_*` tables. Export is WU-BI-002c6.

## WU-BI-002c2 implemented purchase movement facades

## WU-BI-002c1 implemented purchase tracking facade

`GET /api/v1/bi/reports/purchase-detail`, `/purchase-by-product`, and `/purchase-by-supplier` are in Swagger. Each requires both `BI.PURCHASE_REPORT.VIEW` and `PUR.REPORT.VIEW`, then delegates the entire `PurchaseMovementQuery` to the matching `IPurchaseReportSource` method. They accept the PUR owner range, filters, page size, `continuationToken`, and `sourceSetToken` unchanged and return the owner response unchanged. A detail `sourceSetToken` can be used on both summary routes with identical filters and page size; `nextToken` belongs to its own view. PUR rechecks actor, company and SYS scope on each request. Invalid or changed tokens produce 400, expired or corrupt manifests 409. BI has no direct PUR table access. Frontend and export are later work.

`GET /api/v1/bi/reports/purchase-order-tracking` is registered in Swagger and returns `PurchaseOrderTrackingReport` unchanged from `IPurchaseReportSource.ReadOrderTrackingAsync`. Both `BI.PURCHASE_REPORT.VIEW` and `PUR.REPORT.VIEW` are required on every request. PUR also rechecks current company, actor and SYS scope for continuation. The query and response fields, 366-day inclusive limit, fixed ordering, page size 1–200, full-set totals, `nextToken`/`continuationToken`, and 400/409 failure semantics match the owner route below. Anonymous gets 401 and either missing permission or inaccessible company gets 403. The BI module has no PUR table access and this read does not create business documents. BI UI and export are separate work units.

`GET /api/v1/bi/reports/sales-order-tracking` exposes `ISalesReportSource.ReadOrderTrackingAsync` without changing its query or response. Both `BI.SALES_REPORT.VIEW` and `SAL.REPORT.VIEW` are required on every page. SD rechecks actor, company, role and effective SYS scope on continuation. Inclusive `from`/`through` is limited to 366 days; optional positive `customerId`/`itemId`, `openOnly`, page size 1–200 and fixed ordering follow the owner route. `nextToken` is passed back as `continuationToken` with unchanged filters. Invalid bindings return 400 and expired/corrupt saved sets return 409. Swagger documents the two permissions and responses. BI does not access SD tables. The UI and export remain separate work.

WU-BI-002c6d (ADR-281): both tracking GET responses now include `sourceSetToken` even for a one-page or empty saved set. `GET /api/v1/bi/reports/{purchase-order-tracking,sales-order-tracking}/export` accepts the first page token, identical filters and pageSize, page=1 and no continuation. Owner rechecks company, actor and scope for every page; BI requires its matching VIEW and EXPORT plus PUR/SAL REPORT.VIEW. A missing/mismatched token is 400; expired saved set is 409; more than 10,000 rows, more than 500 pages or inconsistent saved pages is 422 with no file bytes. Success has UTF-8 BOM CSV, `Content-Language`, `X-Export-Row-Count`, safe cells and ISO dates. A SECURITY/EXPORT audit with report name, date range and row count is committed before bytes are written; tokens and row contents are excluded. The UI downloads only after checking the header row count and actual CSV lines. These routes change no business row.

## WU-BI-000d proposed financial reads

The routes below are plans, not implemented endpoints. BI calls FI Application/Contracts; it cannot open FI repositories or tables. Each FI call validates company, partner/account identity, SYS data scope and its source-specific authority. BI checks report VIEW/EXPORT authority separately.

| Method | Proposed route | BI permission | FI source and response |
|---|---|---|---|
| GET | `/api/v1/bi/reports/cash-bank` | `BI.CASH_BANK.VIEW` | `GetCashBookAsync` (FI-010a); fund account, range, cutoff, opening, debit/credit lines, closing, page token. |
| GET | `/api/v1/bi/reports/ap-details` | `BI.AP_DETAIL.VIEW` | Planned FI Posted payable detail read; supplier, original/allocated/open base amounts and source IDs. |
| GET | `/api/v1/bi/reports/ar-details` | `BI.AR_DETAIL.VIEW` | Planned FI Posted receivable detail read; customer, original/allocated/open base amounts and source IDs. |
| GET | `/api/v1/bi/reports/client-statement` | `BI.CLIENT_STATEMENT.VIEW` | `GetCustomerStatementAsync` (FI-009a); opening, ordered lines, closing, cutoff and page token. |
| GET | `/api/v1/bi/reports/supplier-statement` | `BI.SUPPLIER_STATEMENT.VIEW` | `GetSupplierStatementAsync` (FI-009a); opening, ordered lines, closing, cutoff and page token. |
| GET | `/api/v1/bi/reports/other-income-expenses` | `BI.OTHER_INCOME_EXPENSE.VIEW` | Planned FI Posted other collection/payment read; signed categories, lines and totals. |
| GET | `/api/v1/bi/reports/other-income-expenses/export` | `BI.OTHER_INCOME_EXPENSE.EXPORT` | Same filter-bound committed cutoff as the view; Excel with safe text and totals. |

Query accepts company context, inclusive `from`/`through`, report-specific account/partner, page size and opaque continuation token. The initial bounded range is at most 366 days. First response returns a durable committed cutoff and deterministic order; continuation and export must pass the same cutoff token. No client-supplied SQL column, journal, account mapping or row-state override is accepted. 400 means invalid range/filter/token, 401 anonymous, 403 missing BI or FI authority, 404 hidden identity, 409 expired/stale cutoff, 422 unavailable or inconsistent FI source/currency/overflow, and 500 includes traceId. Swagger and authorised SQL/HTTP proof belong to implementation units.

## WU-BI-001d FI source bindings

The proposed `ap-details` and `ar-details` routes bind respectively to FI `GetPayableDetailsAsync` and `GetReceivableDetailsAsync` (REQ_F4116.19.1–2). Their filter is one company, optional scoped partner, inclusive `asOf` date and include-zero-open flag; FI returns all-page original/credit/settled/open base totals. They do not reuse today's open-balance query. FI now provides `IFinanceOtherIncomeExpenseSource.ReadSnapshotAsync` for one authorised SQL Snapshot of Posted collections and payments (REQ_F4116.19.3), including saved category/account evidence, signed lines and full-set totals. The proposed `other-income-expenses` view and Excel export bind to FI `FiOtherIncomeExpenseReportService` (WU-BI-001a17, ADR-274), whose saved manifest serves signed continuation and frozen export of the same source set. Export needs both `BI.OTHER_INCOME_EXPENSE.EXPORT` and FI `FI.OTHER_REPORT.VIEW` authority. Each detail route needs its own BI VIEW and corresponding FI DETAIL.VIEW authority. FI rechecks current authority for every page; a once-valid cutoff never bypasses a revoked role. BI renders FI's named incomplete/expired reason and source IDs, and does not calculate a replacement balance. No new route or Swagger change is claimed.

## WU-BI-002d proposed operational read contracts

WU-BI-002a5a defines the shared owner continuation protocol (ADR-242). WU-BI-002a5b adds a durable complete-set manifest and `nextToken` to PUR order tracking (ADR-243). WU-BI-002a5c adds the same owner-backed continuation to PUR detail and both summaries. Their first page also returns `sourceSetToken`, which either summary can pass with identical dates, supplier/material filters and page size to reuse the exact saved detail-row set. `continuationToken` and `sourceSetToken` cannot be combined; view-specific continuation tokens cannot be mixed across routes. Every read rechecks PUR.REPORT.VIEW and actor scope. Changed filters or tampered tokens return 400; expired, missing or corrupt saved source sets return 409. Direct numeric page requests retain one-request Snapshot behavior. SD tracking now has the owner continuation; SD detail and summaries belong to WU-BI-002a5d3. BI routes remain WU-BI-002c.

WU-BI-002a5d1 prepares SD's owner manifest and full tracking-row codec. WU-BI-002a5d2 extends `GET /api/v1/sal/reports/order-tracking` with optional `continuationToken` and response `nextToken`. The first page saves all eligible rows in one SQL Snapshot transaction and signs the cursor after commit. A continuation rechecks SAL.REPORT.VIEW, company, actor roles, effective scope, filters and page size, then reads only the saved set. Invalid or changed tokens return 400; expired or corrupt saved sets return 409. Numeric pages without a cursor retain one-request snapshot semantics. Detail and summaries remain WU-BI-002a5d3.

Except for the implemented purchase and sales tracking routes above, the BI routes below remain designs and are absent from Swagger. Some PUR/SD owner reads now exist, as detailed later in this file. Future `GET /api/v1/bi/reports/{slug}` routes take inclusive `from`/`through` (maximum 366 days), owner-scoped optional item/partner/warehouse/location, stable page size and opaque continuation. First page obtains a filter-bound, durable committed owner manifest; continuation and future export reuse it. Response carries cutoff, source status, totalCount, full-set totals, rows and next token. Owner rechecks its own permission and SYS scope per page. BI never queries owner tables.

| Slugs | Owner read contract proposed | BI permission | Owner permission/dependency |
|---|---|---|---|
| `purchase-order-tracking`, `purchase-detail`, `purchase-by-product`, `purchase-by-supplier` | `IPurchaseReportSource` has four owner reads. Tracking uses its complete SQL Snapshot manifest. Detail and both summaries use the same saved movement detail-row shape, with view-specific `nextToken` and shareable `sourceSetToken`. | `BI.PURCHASE_REPORT.VIEW` | `PUR.REPORT.VIEW`; rechecked on every continuation and shared-source read. |
| `sales-order-tracking`, `sales-detail`, `sales-by-product`, `sales-by-client` | `ISalesReportSource` has four owner reads for tracking, detail and two summaries; saved order/delivery/return/invoice lines and full-set totals are present. All four BI routes implemented (002c3 tracking; 002c5 detail and summaries, ADR-266). | `BI.SALES_REPORT.VIEW` | `SAL.REPORT.VIEW` with SYS scope; rechecked every page. |
| `production-plan-tracking`, `material-requisition-detail`, `material-requisition-summary`, `production-inbound-detail`, `production-inbound-summary` | `IProductionReportSource.ReadPlanAndPostedFlowAsync` returns saved PP lines and confirmed INV movement references. | `BI.PRODUCTION_REPORT.VIEW` | `PP.REPORT.VIEW`; PP is unimplemented, so all five must return named unavailable-source result until contract and INV confirmation exist. |
| `inventory-balance`, `inventory-flow-detail`, `inventory-flow-summary` | Implemented (WU-BI-002c4, ADR-265): `IInventoryFlowReportSource.ReadDetailAsync`/`ReadBalanceAsync`/`ReadSummaryAsync` (INV Contracts) over one saved Posted source set with opening, full-set totals, `nextToken` and shareable `sourceSetToken`. | `BI.INVENTORY_REPORT.VIEW` | `INV.REPORT.VIEW` with company data scope; rechecked on every page by both BI and INV. |

Owner reports must return 401/403/404 according to authentication, report/source authority and scoped identity; 400 for invalid dates/filter/token, 409 for expired or changed manifest, 422 for unavailable/inconsistent source or overflow, 500 with traceId. A future `/export` requires both BI EXPORT and owner source VIEW, unchanged manifest and a complete safe file. No upload route applies.

## WU-BI-003d proposed dashboard contract

WU-BI-003b1 delivers `GET /api/v1/bi/dashboard/revenue?from=&through=[&manifestId=]` and `GET /api/v1/bi/dashboard/open-ar?asOf=[&manifestId=]`. Both require `BI.DASHBOARD.VIEW` and the corresponding FI owner permission (`AR.REVENUE.VIEW` or `AR.OPEN_REPORT.VIEW`). An omitted manifest ID captures a new committed FI set; a supplied ID reauthorises and rereads the same saved set. Each response has key, decimal amount as invariant string, base currency, manifest ID, capture/expiry timestamps and source count (open AR: principal plus applied-allocation rows). Owner validation/errors propagate as ProblemDetails; the two routes fail independently. The earlier combined four-card route below remains proposed for the later SD/INV dashboard work and is absent from Swagger.

`GET /api/v1/bi/dashboard/kpis?from=YYYY-MM-DD&through=YYYY-MM-DD` is a proposed route, absent from Swagger. It accepts one company context and an inclusive interval of 1–366 days. The response has four independent card results: key, unit/currency, current value, prior value, comparison kind (`interval` or `asOf`), owner, owner cutoff, status and named reason. No aggregate cutoff is claimed. FI `ReadPostedSalesRevenueAsync` and `ReadOpenReceivablesAsOfAsync`, SD `ReadFirstApprovedOrderCountAsync`, and INV `ReadLowStockCountAsOfAsync` are proposed owner read contracts; each returns exact full-set total and durable committed manifest. BI requires `BI.DASHBOARD.VIEW`; the respective owner requires `FI.REVENUE_REPORT.VIEW`, `FI.AR_REPORT.VIEW`, `SAL.ORDER_REPORT.VIEW` or `INV.STOCK_REPORT.VIEW`, plus current SYS data scope. Missing owner source is a card-level unavailable result. Anonymous request is 401; missing BI authority is 403; invalid dates are 400; revoked owner authority is denied, never cached; expired manifest is 409; incomplete source is 422; unexpected server failure is 500 with traceId. No export/upload is in this slice.

## WU-BI-004d proposed comparison, drill and schedule contracts

All routes are design only and absent from Swagger. `GET /api/v1/bi/reports/{slug}/compare` takes two inclusive `from`/`through` pairs (each 1–366 days), one shared filter/group/sort and two opaque owner manifests. Its response names both cutoffs, units, currencies, full-set group totals, difference, percentage status and completeness for each side. `GET /api/v1/bi/reports/{slug}/drill` takes one aggregate key and its filter-bound owner manifest; continuation returns the same source IDs and full-set total. `GET .../compare/export` and `GET .../drill/export` require the corresponding `BI.{REPORT}.EXPORT` plus owner VIEW, and preserve the view manifests. BI's comparison/drill VIEW permission follows the underlying report's `BI.{REPORT}.VIEW`; owner permission follows its existing report source. The owner Application contract must explicitly support comparable metrics and group-to-source membership; BI cannot query owner tables to reconstruct it.

| Method | Proposed route | Permission | Response / invariant |
|---|---|---|---|
| GET, POST | `/api/v1/bi/report-schedules` | `BI.SCHEDULE.VIEW`, `BI.SCHEDULE.CREATE` | Company-scoped list/create; creation validates report, recipient, bounded filters, cadence and current owner source authority. |
| GET, PUT, DELETE | `/api/v1/bi/report-schedules/{id}` | `BI.SCHEDULE.VIEW`, `BI.SCHEDULE.EDIT`, `BI.SCHEDULE.DELETE` | Scoped definition, version/ETag conflict 409; delete cancels future occurrences and keeps history. |
| POST | `/api/v1/bi/report-schedules/{id}/pause` | `BI.SCHEDULE.EDIT` | Versioned pause; no invented successful run. |
| GET | `/api/v1/bi/report-schedules/{id}/runs` | `BI.SCHEDULE.VIEW` | Occurrence key, resolved local time, status, reason, row count, owner cutoff and artifact expiry; no owner rows in metadata. |
| GET | `/api/v1/bi/report-runs/{runId}/artifact` | `BI.SCHEDULE.DOWNLOAD` plus report EXPORT and owner VIEW | Current recipient/company/scope recheck, complete digest-checked file only. |

The worker is an internal hosted service using BI's own job/run persistence, not an unauthorised HTTP caller. Its lease and occurrence-key protocol is specified by BR-BI-030–33. No email route or external recipient is implied. Invalid input/token is 400; anonymous 401; revoked BI/owner authority 403; hidden company/recipient/source 404; version or expired manifest 409; unavailable/incomplete owner, overflow or size limit 422; 500 includes traceId. An unknown timeout is not labelled completed. Implementation units add Swagger, true SQL and HTTP tests.

## WU-BI-002a1 implemented PUR owner read

WU-BI-002a5b 已加入 PUR owner 的內部 `PurchaseTrackingManifestStore`，可在 SQL 保存／驗證完整行及全集合計。目前 `/order-tracking` 仍是單請求快照，尚無續頁參數或 token；先完成同一 Snapshot 擷取、受權 HTTP 和提交後簽發，才更新公開 API 契約。

`GET /api/v1/pur/reports/order-tracking` (PUR owner, `PUR.REPORT.VIEW`, ADR-240) is in Swagger. Query: `from`, `through` (required, inclusive, ≤ 366 days), `supplierId`, `materialId` (positive), `openOnly`, `page`, `pageSize` (1–200). `sort` is rejected with 400 because the order is fixed: business date → order ID → line number. Response: `from`, `through`, `generatedAt`, `totalCount`, `page`, `pageSize`, `totals { lineCount, openLineCount, cancelledLineCount }` and `items[]`. Each item has `orderId, documentNo, businessDate, status, supplierId/Code/Name, currency, lineId, lineNo, materialId/Code/Name, orderedQuantity, postedReceived, postedReturned, pendingReceipt, openQuantity, originalGross`. Errors: 401, 403 `COMMON.PERMISSION.DENIED` (including company not assigned) and 400 field errors. The same DTOs are exposed to BI through `MyERP.Modules.Purchasing.Contracts.IPurchaseReportSource`. The BI facade requires both `BI.PURCHASE_REPORT.VIEW` and this owner permission.

## WU-BI-002a2 implemented PUR owner reads

`GET /api/v1/pur/reports/purchase-detail`, `/summary-by-product` and `/summary-by-supplier` (ADR-241) are in Swagger and `IPurchaseReportSource`. All need `PUR.REPORT.VIEW` and apply its current-company owner/branch/department scope to each source document. Required inclusive `from`/`through` cover at most 366 days; optional positive `supplierId`/`materialId`, `page` ≥ 1 and `pageSize` 1–200. `sort` is rejected with 400. Anonymous gets 401; missing permission or company assignment gets 403.

Detail includes Approved order lines, Posted receipt lines and Posted return lines once each, filtered on each source's own business date. Rows carry source type, source document/line IDs and numbers, order and receipt links, saved status, supplier/material identity and code/name, currency, base-unit quantity and order unit price. Original net/tax/gross exist only on order rows; movement rows return null amounts. Detail sort: business date, Order/Receipt/Return, document ID, line number. Product groups by material ID and currency, with separate ordered/received/returned quantities and ordered amounts. Supplier groups by supplier ID and currency, with source counts and ordered amounts; no quantity sum across materials. Both summaries sort by group ID then currency. Every response has `generatedAt`, total row/group count, pagination and full-set source counts plus ordered net/tax/gross per currency. Totals are per-request SQL snapshot values; cross-request frozen pagination belongs to WU-BI-002a5. BI's own route and additional `BI.PURCHASE_REPORT.VIEW` check belong to WU-BI-002c.

## WU-BI-002a3 implemented SD owner tracking read

`GET /api/v1/sal/reports/order-tracking` requires `SAL.REPORT.VIEW` and applies its current-company data scope. The `ISalesReportSource` contract exposes the same read to BI. Required inclusive `from`/`through` span at most 366 days; optional positive `customerId`/`itemId`, `openOnly`, `page` and `pageSize` (1–200). `sort` is rejected with 400; rows use business date → order ID → line number. Full-set counts and page rows share one SQL Snapshot. Response has ordered, Posted delivered, Posted returned, Pending delivery, Posted invoiced and open quantities as distinct fields; Approved open is ordered minus Posted delivered, Cancelled open is zero. Anonymous gets 401; missing owner authority gets 403. BI's own route and fixed cross-page manifest remain WU-BI-002c and 002a5.

## WU-BI-002b1 INV owner source (internal)

`InventoryMovementManifestSource.CaptureAsync` persists all matching Posted `inv_stock_movement` rows through the inclusive end date in one SQL Snapshot, including pre-period rows needed for opening. `LoadAsync` checks current company, actor ID, actor scope digest, every filter, page size, 10-minute expiry, SHA-256, count, unique movement IDs and row order. The owner allows at most 100,000 source rows and returns `INV.REPORT.SOURCE_LIMIT` above that limit. There is no public route or issued continuation in this unit; WU-BI-002b2 adds current authority checks and three report views over the saved set.

## WU-BI-002b2 INV owner flow reports (ADR-263)

`GET /api/v1/inv/reports/inventory-flow-detail`, `/inventory-balance` and `/inventory-flow-summary` are INV-owned Swagger routes behind `IInventoryFlowReportSource` (INV Contracts), all requiring `INV.REPORT.VIEW` with company data scope in the current company. Query: required `from`/`through` (inclusive, ≤ 366 days), optional positive `itemId`, `warehouseId`, `locationId`, `page` ≥ 1, `pageSize` 1–200, `continuationToken` or `sourceSetToken` (not both); `sort` → 400. Response: `from`, `through`, `queriedAt`, `expiresAt`, `totalCount`, `page`, `pageSize`, `totals` (`sourceRowCount`, `openingRowCount`, `movementCount`, `inboundCount`, `outboundCount`, `balanceRowCount`, `negativeClosingCount`), `items`, `nextToken` (null on the last page) and `sourceSetToken`. Detail rows: `movementId`, `sourceType`, `sourceId`, `sourceLineNo`, `direction` (`In`/`Out`), `itemId`, `warehouseId`, `locationId`, `quantity`, `businessDate`, `postedAt`. Balance rows: key + `openingQuantity`, `inboundQuantity`, `outboundQuantity`, `closingQuantity`, `negativeClosing`. Summary rows: key + `direction`, `movementCount`, `quantity`. Errors: 400 `COMMON.REQUEST.VALIDATION_FAILED` (filters, page, sort, token tampered or bound to other view/filter/actor/page); 401; 403 `COMMON.PERMISSION.DENIED` (missing permission, narrower scope, other company); 409 `INV.REPORT.MANIFEST_EXPIRED`; 422 `INV.REPORT.SOURCE_LIMIT` / `INV.REPORT.SOURCE_INCOMPLETE`; 500 with traceId. BI routes `inventory-balance`, `inventory-flow-detail`, `inventory-flow-summary` (BI VIEW + this contract) remain WU-BI-002c.

## WU-BI-002a4 implemented SD detail and summaries

`GET /api/v1/sal/reports/sales-detail`, `/summary-by-product` and `/summary-by-client` are SD-owned Swagger routes and `ISalesReportSource` methods under `SAL.REPORT.VIEW`. Required inclusive `from`/`through` span at most 366 days; optional positive `customerId`/`itemId`, `page` ≥ 1, `pageSize` 1–200. `sort` is rejected with 400. The current company and SYS data scope apply through the saved order owner/branch/department. Anonymous gets 401; missing permission or company assignment gets 403. Page one persists the complete four-kind source set in `sal_report_manifest`; `sourceSetToken` starts either summary from the same rows and each view has a distinct `nextToken`. Tokens bind company, actor, effective role/scope, filters and page size; changed/tampered tokens return 400, expired/missing/corrupt manifests return 409. A direct numeric page starts a fresh Snapshot. Full-set currency totals are identical across views.

Detail returns Approved order, Posted delivery, Posted return and Posted invoice source lines, with each source's own business date and line/document links. Order, return and invoice rows have their saved original currency net/tax/gross; delivery amounts are null. Product groups by saved item ID and currency, separating four quantities. Client groups by saved customer ID and currency, separating source counts and ordered/invoiced gross; quantities across item units are not summed. Full-set counts and ordered/invoiced currency totals accompany each page. One-request SQL Snapshot consistency is provided; a cross-page frozen set is WU-BI-002a5. BI routes, frozen export and UI are WU-BI-002c.

## WU-BI-002c6a implemented purchase report frozen CSV export (2026-12-11T01:35:34+08:00, ADR-267)

| Method | Route | Permissions (all, every owner read) | Owner calls |
|---|---|---|---|
| GET | `/api/v1/bi/reports/purchase-detail/export` | `BI.PURCHASE_REPORT.VIEW` + `BI.PURCHASE_REPORT.EXPORT` + `PUR.REPORT.VIEW` | `IPurchaseReportSource.ReadPurchaseDetailAsync` with `sourceSetToken`, then each `nextToken` |
| GET | `/api/v1/bi/reports/purchase-by-product/export` | same | `ReadSummaryByProductAsync` |
| GET | `/api/v1/bi/reports/purchase-by-supplier/export` | same | `ReadSummaryBySupplierAsync` |

Query: the viewed `from`, `through`, `supplierId`, `materialId`, `pageSize` and the viewed `sourceSetToken` (required). `continuationToken` or `page` other than 1 returns 400. Response: `text/csv; charset=utf-8` with BOM, `Content-Disposition: attachment; filename=<view>-<yyyyMMdd>-<yyyyMMdd>.csv`, `Content-Language`, `X-Export-Row-Count` (data rows). Columns: detail 16 (source type, document no/ID, business date, status, line no, supplier code/name, material code/name, quantity, unit price, currency, original net/tax/gross; receipt/return amounts blank); by product 12; by supplier 9. Each file ends with one total row per currency from the owner totals. Errors: 400 validation or PUR token, 401, 403, 409 `PUR.REPORT.MANIFEST_EXPIRED`/`MANIFEST_CORRUPT`, 422 `BI.REPORT.EXPORT_TOO_LARGE` / `BI.REPORT.SOURCE_INCONSISTENT` (no file).

## WU-BI-002c6b implemented sales report frozen CSV export (2026-12-11T01:47:15+08:00, ADR-268)

| Method | Route | Permissions (all, every owner read) | Owner calls |
|---|---|---|---|
| GET | `/api/v1/bi/reports/sales-detail/export` | `BI.SALES_REPORT.VIEW` + `BI.SALES_REPORT.EXPORT` + `SAL.REPORT.VIEW` | `ISalesReportSource.ReadSalesDetailAsync` with `sourceSetToken`, then each `nextToken` |
| GET | `/api/v1/bi/reports/sales-by-product/export` | same | `ReadSummaryByProductAsync` |
| GET | `/api/v1/bi/reports/sales-by-client/export` | same | `ReadSummaryByClientAsync` |

Query: the viewed `from`, `through`, `customerId`, `itemId`, `pageSize` and the viewed `sourceSetToken` (required); `continuationToken` or `page` other than 1 returns 400. Response headers as purchase export (BOM, `Content-Disposition` `<view>-<yyyyMMdd>-<yyyyMMdd>.csv`, `Content-Language`, `X-Export-Row-Count`). Columns: detail 14 (source type, document no/ID, business date, line no, customer code/name, item code/name, quantity, currency, original net/tax/gross; outbound amounts blank), then ordered/returned/invoiced total rows per currency; by product 20 (3 identity, 4 line counts, 4 quantities, 9 amounts); by client 16 (3 identity, 4 counts, 9 amounts), then one total row per currency. Errors: 400, 401, 403, 409 `SAL.REPORT.MANIFEST_EXPIRED`/`MANIFEST_CORRUPT`, 422 `BI.REPORT.EXPORT_TOO_LARGE` / `BI.REPORT.SOURCE_INCONSISTENT` (no file).

## WU-BI-002c6c implemented inventory report frozen CSV export (2026-12-11T01:58:53+08:00, ADR-269)

| Method | Route | Permissions (all, every owner read) | Owner calls |
|---|---|---|---|
| GET | `/api/v1/bi/reports/inventory-flow-detail/export` | `BI.INVENTORY_REPORT.VIEW` + `BI.INVENTORY_REPORT.EXPORT` + `INV.REPORT.VIEW` | `IInventoryFlowReportSource.ReadDetailAsync` with `sourceSetToken`, then each `nextToken` |
| GET | `/api/v1/bi/reports/inventory-balance/export` | same | `ReadBalanceAsync` |
| GET | `/api/v1/bi/reports/inventory-flow-summary/export` | same | `ReadSummaryAsync` |

Query: the viewed `from`, `through`, `itemId`, `warehouseId`, `locationId`, `pageSize` and the viewed `sourceSetToken` (required); `continuationToken` or `page` other than 1 returns 400. Response headers as purchase export (BOM, `Content-Disposition` `<view>-<yyyyMMdd>-<yyyyMMdd>.csv`, `Content-Language`, `X-Export-Row-Count`). Columns: detail 11 (source type, movement ID, source ID, source line no, direction, item/warehouse/location ID, base-unit quantity, business date, posted at), balance 8 (three IDs, opening/inbound/outbound/closing quantity, negative closing), summary 6 (three IDs, direction, movement count, quantity). No total row. Errors: 400, 401, 403, 409 `INV.REPORT.MANIFEST_EXPIRED`, 422 `INV.REPORT.SOURCE_INCOMPLETE` / `BI.REPORT.EXPORT_TOO_LARGE` / `BI.REPORT.SOURCE_INCONSISTENT` (no file).

WU-BI-001b (2026-12-18T18:40:02+08:00, ADR-275): the proposed `/api/v1/bi/reports/{ar-details,ap-details,other-income-expenses}` routes and `BI.AR_DETAIL／AP_DETAIL／OTHER_INCOME_EXPENSE.*` grants are **superseded**. The page and row types are FI Domain records, so FI owns the routes at `/api/v1/fi/reports/{ar-details,ap-details,other-income-expenses}[/export]`, with grants `AR.DETAIL.VIEW/EXPORT`, `AP.DETAIL.VIEW/EXPORT` and `GL.OTHER_REPORT.VIEW/EXPORT` (see FI `api.md`). The BI page (WU-BI-001c) calls those routes.
