# BI interface design

WU-BI-003a2a has no page or interface field ID. The approved-order card and its translated empty/error states are delivered with 003b2.

WU-BI-002c2 adds HTTP source reads only. Purchase detail and summary screens, three-language labels, dark mode and screenshots remain later BI page work; no interface item ID is allocated here.

WU-BI-000d reserves the interface order: 4.4.1.6.12 Cash & Bank Report, 7.18 Accounts Payable Detail, 7.19 Accounts Receivable Detail, 7.20 Client Statement, 7.21 Supplier Statement, 7.22 Other Income & Expense Detail. No page or `REQ_IO_A6.*` field ID is allocated by this design unit (7.20 allocated by WU-FI-009b2, 7.21 by WU-FI-009b3).

Each future page shows company, base currency, source-specific identity, inclusive dates, committed cutoff, empty/incomplete state, deterministic rows and total arithmetic. Client/Supplier Statement shows opening and closing around signed lines; Cash & Bank distinguishes book from external bank statement; Other Income & Expense exposes an export action and its frozen cutoff. A disabled action has a visible reason. Three languages and light/dark screenshots are required at page implementation.

SRS 4.4 and 4.5 and SDS 4.2 will use the same interface order. The actual field specification and prototype are deferred to the matching implementation units, not presented as completed screens.

WU-BI-003d reserves a future Dashboard Interface after the existing report interface order. Each card will show metric title, unit, interval or as-of date, owner cutoff, current and prior values, comparison explanation, source status and retry/disabled reason. Different owner cutoffs remain visible; an unavailable card never displays the current static home-page demonstration number as live data. Three languages, light/dark themes and actual `REQ_IO_A6` field IDs belong to the page implementation unit.

### 7.23 Finance Dashboard View Interface (WU-BI-003b1)

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.18 | Finance Dashboard View Interface | REQ_F4116.5.1, REQ_F4116.5.2, REQ_F4116.5.3, REQ_F4116.5.4 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.18.1 | From (Date Picker) | Inclusive revenue and approved-order start and prior as-of boundary. | Select KPI period. | yyyy-MM-dd | 1–366 days with Through | REQ_IO_A6.18.2 | Developer | REQ_F4116.5.1, REQ_F4116.5.2, REQ_F4116.5.3, REQ_F4116.5.4 |
| REQ_IO_A6.18.2 | Through (Date Picker) | Inclusive revenue and approved-order end, and the open AR and low-stock as-of date. | Select KPI cutoff date. | yyyy-MM-dd | Through >= From | REQ_IO_A6.18.1 | Developer | REQ_F4116.5.1, REQ_F4116.5.2, REQ_F4116.5.3, REQ_F4116.5.4 |
| REQ_IO_A6.18.3 | Load metrics (Button) | Captures current and prior FI, SD and INV sources independently. | Request authorized source sets. | Button | BI and owner VIEW grants; only cards the user may view are requested | REQ_IO_A6.18.1, REQ_IO_A6.18.2 | Developer | REQ_F4116.5.1, REQ_F4116.5.2, REQ_F4116.5.3, REQ_F4116.5.4 |
| REQ_IO_A6.18.4 | Posted revenue (Card) | Current and prior amounts in base currency, dates, cutoff, source count or named error; the prior cutoff is shown only when it differs from the current one. | View Posted sales net revenue. | Decimal text in currency precision (non-zero saved digits beyond it are kept) | Signed saved FI amount | REQ_IO_A6.18.3 | Developer | REQ_F4116.5.1 |
| REQ_IO_A6.18.5 | Open AR (Card) | Current and prior as-of balance, currency, cutoff, source count or named error; the prior cutoff is shown only when it differs from the current one. | View open receivables. | Decimal text in currency precision (non-zero saved digits beyond it are kept) | Signed saved FI amount | REQ_IO_A6.18.3 | Developer | REQ_F4116.5.2 |
| REQ_IO_A6.18.6 | Approved sales orders (Card) | Current and prior counts of orders first approved in the interval, dates, cutoff, source row count or named error; the prior cutoff is shown only when it differs from the current one. | View approved sales order count. | Integer with digit grouping | Non-negative saved SD count; company-wide sales order view grant | REQ_IO_A6.18.3 | Developer | REQ_F4116.5.3 |
| REQ_IO_A6.18.7 | Low stock items (Card) | Current and prior as-of counts of item/warehouse keys below their positive safety threshold, cutoff, number of keys with a threshold, a note that keys without a positive threshold are not counted, or named error. | View low stock item count. | Integer with digit grouping | Non-negative saved INV count; company-wide safety stock view grant | REQ_IO_A6.18.3 | Developer | REQ_F4116.5.4 |

WU-BI-004d reserves Comparison View Interface, Report Drill View Interface, Report Schedule Edit Interface and Scheduled Run View Interface after the report and dashboard interfaces in SRS 4.4/4.5 and SDS 4.2, in that order. Comparison shows both periods, units and independent owner cutoffs; percentage is visibly undefined at zero denominator. Drill shows the selected group, source identity, sum reconciliation and the original cutoff. Schedule edit shows recipient, bounded filters, local time, time zone, cadence, next run and pause/edit reason. Run view distinguishes queued/running/completed/empty/skipped/failed/expired, includes per-occurrence reason and only enables download after fresh authority check. Zero or partial completion never uses a success message. Three languages, light/dark and actual `REQ_IO_A6` field IDs belong to implementation units; no screen is claimed here.

### 7.17 Cash & Bank Report Interface (WU-FI-010b1, ADR-286)

Route `/bi/cash-book` (menu "Cash & bank report"); guarded by `BI.CASH_BOOK.VIEW` and FI `CM.CASH_BOOK.VIEW`. Read-only: no posting, no success message for a read. Three languages (layout scope `layout.cashBook.*`, shared date/summary words from `layout.statement.*`) and light/dark. CSV export (REQ_IO_A6.12.9–10) added in WU-FI-010b2 (ADR-287); Playwright screenshots `tests/qa/BI/screenshots/7.17-*` deferred to the second phase (WU-FI-010b3, sprint rule: no new E2E).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.12 | Cash & Bank Report Interface | REQ_F4116.4.1, REQ_F4115.12.1, REQ_F4115.12.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.12.1 | Fund Account (Select Dialog) | MD fund account picker (code, name, cash/bank type, active status); inactive accounts stay selectable for history; changing it clears the shown report. | Choose the fund account. | Code · Name | Required; MD.FUND_ACCOUNT.VIEW for the list | REQ_IO_A6.12.4 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.12.2 | From (Date Picker) | Inclusive start; opening balance is the book balance before this date. | Select period. | yyyy-MM-dd | 1–366 days with Through; not before the opening effective date | REQ_IO_A6.12.3 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.12.3 | Through (Date Picker) | Inclusive end; closing balance is at this date. | Select period. | yyyy-MM-dd | Through >= From | REQ_IO_A6.12.2 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.12.4 | Load report (Button) | Freezes a new FI cutoff without a token; inline reason for missing account or invalid range, no request. | Request the authorized book. | Button | BI and FI VIEW grants | REQ_IO_A6.12.1–3 | Developer | REQ_F4116.4.1, REQ_F4115.12.2 |
| REQ_IO_A6.12.5 | Report summary (Description List) | Account (inactive marked), period, base currency, opening effective date, frozen until (expiresAt with server offset), opening, receipts (debit), payments (credit), closing, row count for the whole range; note that balances are Finance book balances, not bank statement balances; empty period explains closing = opening. | View balances of one frozen set. | Exact decimal text + currency | FI values | REQ_IO_A6.12.4 | Developer | REQ_F4116.4.1, REQ_F4115.12.2 |
| REQ_IO_A6.12.6 | Cash movements (Table) | Ordered FI lines: date, posted at, source (document number with its translated source type; the translated source type alone when the source has no document number, such as a fund account opening), journal #id, ledger account, debit, credit (zero cells blank), running balance (negative red); 50 per page inside a horizontal scroll container. | Trace each movement. | Table | Frozen FI order | REQ_IO_A6.12.5 | Developer | REQ_F4116.4.1, REQ_F4115.12.1, REQ_F4115.12.2 |
| REQ_IO_A6.12.7 | Previous / Next page (Buttons) | "Page n of m"; Next follows FI nextToken (or a page already read), Previous reshows pages already read from the same cutoff; never re-freezes. | Page one frozen set. | Buttons | Shown when more than one page | REQ_IO_A6.12.6 | Developer | REQ_F4116.4.1, REQ_F4115.12.2 |
| REQ_IO_A6.12.8 | Status messages (Alert) | 409 expired frozen set hides every read page and offers "Load again" (new cutoff); a next page refused with 400, 403, 404 or 422 also hides the pages already read, while a server or network failure keeps them; 404 account not in company; 422 named FI reasons (opening missing, before opening, non-base currency, base currency missing, too many rows, overflow, incomplete source) with no amount shown; 400 validation; 403; 500 with trace ID; network. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.12.4, REQ_IO_A6.12.7 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.12.9 | Export CSV (Button) | Enabled only while a report is shown and not loading/exporting; without `BI.CASH_BOOK.EXPORT` the button is disabled with the visible reason "Export needs the cash & bank report export permission." (`aria-describedby`). The server opens its own FI cutoff and writes the whole range: Opening, every movement, Closing. | Take the book to a spreadsheet. | Button → `cash-book-{accountId}-{yyyyMMdd}-{yyyyMMdd}.csv` | BI VIEW + EXPORT and FI VIEW grants; ≤ 10,000 movements | REQ_IO_A6.12.1–5 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.12.10 | Export result (Alert) | Downloads only when `X-Export-Row-Count` is a non-negative integer and the file has exactly that many movement rows plus Opening and Closing; success "Exported n movements with opening and closing rows."; if the file's closing differs from the screen a warning says the file used a newer cutoff and suggests loading again; incomplete file, too large, inconsistent pages, 403/404/422 named reasons download nothing; an export 409 asks to retry and keeps the screen pages. | Report the export truthfully. | Alert | — | REQ_IO_A6.12.9 | Developer | REQ_F4116.4.1 |

### 7.20 Client Statement Interface (WU-FI-009b2)

Route `/bi/client-statement` (menu "Client statement"); guarded by `BI.CLIENT_STATEMENT.VIEW` and FI `AR.STATEMENT.VIEW`. Read-only: no posting, no success message for a read. Three languages (layout scope `layout.statement.*`) and light/dark; screenshots `tests/qa/BI/screenshots/7.20-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.15 | Client Statement Interface | REQ_F4116.4.4, REQ_F4115.11.1, REQ_F4115.11.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.15.1 | Customer (Select Dialog) | MD customer picker (code · name); changing it clears the shown statement. | Choose statement partner. | Code · Name | Required; MD.CUSTOMER.VIEW for the list | REQ_IO_A6.15.4 | Developer | REQ_F4116.4.4 |
| REQ_IO_A6.15.2 | From (Date Picker) | Inclusive start; opening balance is the balance before this date. | Select period. | yyyy-MM-dd | 1–366 days with Through | REQ_IO_A6.15.3 | Developer | REQ_F4116.4.4 |
| REQ_IO_A6.15.3 | Through (Date Picker) | Inclusive end; closing balance is at this date. | Select period. | yyyy-MM-dd | Through >= From | REQ_IO_A6.15.2 | Developer | REQ_F4116.4.4 |
| REQ_IO_A6.15.4 | Load statement (Button) | Captures a new committed FI set without manifestId; inline reason for missing customer or invalid range, no request. | Request authorized statement. | Button | BI and FI VIEW grants | REQ_IO_A6.15.1–3 | Developer | REQ_F4116.4.4, REQ_F4115.11.1, REQ_F4115.11.3 |
| REQ_IO_A6.15.5 | Statement summary (Description List) | Customer, period, base currency, source cutoff (capturedAt with server offset), saved until (expiresAt), opening, charges, credits, collections applied, closing, line count; empty period explains closing = opening. | View balances of one saved set. | Exact decimal text + currency | Saved FI values | REQ_IO_A6.15.4 | Developer | REQ_F4116.4.4, REQ_F4115.11.1, REQ_F4115.11.3 |
| REQ_IO_A6.15.6 | Movement lines (Table) | Ordered FI lines: date, posted at, movement (Charge/Credit/Collection applied), source document number (the translated document type when no number is available), journal #id, signed amount (negative red), running balance; 50 per page, later pages reread the same manifestId. | Trace each movement. | Table | Saved FI order | REQ_IO_A6.15.5 | Developer | REQ_F4116.4.4, REQ_F4115.11.1, REQ_F4115.11.3 |
| REQ_IO_A6.15.7 | Export CSV (Button) | Exports the viewed manifestId; downloads only when X-Statement-Manifest-Id matches and data rows = X-Export-Row-Count + 2 (Opening, Closing). Without BI.CLIENT_STATEMENT.EXPORT it is disabled with a visible reason. | Export the same saved set. | CSV (UTF-8 BOM) | ≤ 10,000 lines | REQ_IO_A6.15.6 | Developer | REQ_F4116.4.4, REQ_F4115.11.1, REQ_F4115.11.3 |
| REQ_IO_A6.15.8 | Status messages (Alert) | 409 expired/mismatched manifest hides the old page and offers "Load again" (fresh capture); 404 customer not found; 422 incomplete source / export too large / changed during export; 400 validation; 403; 500 with trace ID; network. Export success shows the line count in the current language. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.15.4, REQ_IO_A6.15.7 | Developer | REQ_F4116.4.4 |

Sign rule (WU-FI-009b3 UX P2, 2026-12-10T20:30:53+08:00): FI totals credits and allocations as positive magnitudes (closing = opening + charges − credits − allocations). Both statement summaries show those two components with their signed effect (negative, red, with "-") so opening + charges + credits + allocations as shown equals closing and matches the signed lines.

### 7.21 Supplier Statement Interface (WU-FI-009b3)

Route `/bi/supplier-statement` (menu "Supplier statement"); guarded by `BI.SUPPLIER_STATEMENT.VIEW` and FI `AP.STATEMENT.VIEW`. Same shared component as 7.20 (`StatementPageBase`, configured per kind); party wording under `layout.statement.supplier.*`. Three languages and light/dark; screenshots `tests/qa/BI/screenshots/7.21-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.16 | Supplier Statement Interface | REQ_F4116.4.5, REQ_F4115.11.2, REQ_F4115.11.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.16.1 | Supplier (Select Dialog) | MD supplier picker (code · name, not translated); changing it clears the shown statement. | Choose statement partner. | Code · Name | Required; MD.SUPPLIER.VIEW for the list | REQ_IO_A6.16.4 | Developer | REQ_F4116.4.5 |
| REQ_IO_A6.16.2 | From (Date Picker) | Inclusive start; opening balance is the balance before this date. | Select period. | yyyy-MM-dd | 1–366 days with Through | REQ_IO_A6.16.3 | Developer | REQ_F4116.4.5 |
| REQ_IO_A6.16.3 | Through (Date Picker) | Inclusive end; closing balance is at this date. | Select period. | yyyy-MM-dd | Through >= From | REQ_IO_A6.16.2 | Developer | REQ_F4116.4.5 |
| REQ_IO_A6.16.4 | Load statement (Button) | Captures a new committed FI AP set with supplierId and no manifestId; inline reason for missing supplier or invalid range, no request. | Request authorized statement. | Button | BI and FI VIEW grants | REQ_IO_A6.16.1–3 | Developer | REQ_F4116.4.5, REQ_F4115.11.2, REQ_F4115.11.3 |
| REQ_IO_A6.16.5 | Statement summary (Description List) | Supplier, period, base currency, source cutoff, saved until, opening, payables, payments applied (signed), closing, line count; no credits row (AP has no credit movements); empty period explains closing = opening. | View balances of one saved set. | Exact decimal text + currency | Saved FI values | REQ_IO_A6.16.4 | Developer | REQ_F4116.4.5, REQ_F4115.11.2, REQ_F4115.11.3 |
| REQ_IO_A6.16.6 | Movement lines (Table) | Ordered FI lines: date, posted at, movement (Payable/Payment applied; unknown kinds shown as sent), source document number (the translated document type when no number is available), journal #id, signed amount (negative red), running balance; 50 per page, later pages reread the same manifestId. | Trace each movement. | Table | Saved FI order | REQ_IO_A6.16.5 | Developer | REQ_F4116.4.5, REQ_F4115.11.2, REQ_F4115.11.3 |
| REQ_IO_A6.16.7 | Export CSV (Button) | Exports the viewed manifestId as supplier-statement-<id>.csv; same manifest/row-count check as 6.15. Without BI.SUPPLIER_STATEMENT.EXPORT (the client export grant does not count) it is disabled with a visible reason. | Export the same saved set. | CSV (UTF-8 BOM) | ≤ 10,000 lines | REQ_IO_A6.16.6 | Developer | REQ_F4116.4.5, REQ_F4115.11.2, REQ_F4115.11.3 |
| REQ_IO_A6.16.8 | Status messages (Alert) | Same as 6.15 with supplier wording: 409 "Load again", 404 supplier not found, 422, 400, 403, 500 with trace ID, network; export success shows the line count. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.16.4, REQ_IO_A6.16.7 | Developer | REQ_F4116.4.5 |

### 7.1 Purchase Order Tracking Report Interface (WU-BI-002c7e1)

Route `/bi/purchase-order-tracking` (menu "Purchase order tracking"); guarded by `BI.PURCHASE_REPORT.VIEW` and PUR `PUR.REPORT.VIEW` (both rechecked by the server on every page). One table over one PUR saved tracking set. "Run report" captures page 1 with `sourceSetToken` (kept in the page), Next follows `nextToken`, Previous rereads stored tokens and returns to the kept page 1. Export requires `BI.PURCHASE_REPORT.EXPORT` and reopens the same set; disabled buttons explain missing permission or empty data. Read-only; three languages (`layout.purchaseOrderTracking.*`) and light/dark; screenshots `tests/qa/BI/screenshots/7.1-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.1 | Purchase Order Tracking Report Interface | REQ_F4116.1.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.1.1 | From / Through (Date Picker) | Inclusive order business-date range; changing it clears the shown report. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.1.4 | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.1.2 | Supplier / Material (Select Dialog) | Optional MD supplier and item pickers (code · name) with Clear; default "All". | Narrow the set. | Code · Name | Optional; MD VIEW for the lists | REQ_IO_A6.1.4 | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.1.3 | Open lines only (Checkbox) | Sends `openOnly=true`: only Approved lines with open quantity > 0; changing it clears the shown report. | Focus on outstanding receipts. | Checkbox | Default off | REQ_IO_A6.1.4 | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.1.4 | Run report (Button) | Captures a new committed PUR tracking set (no token); invalid range gives an inline reason and no request. | Request authorized report. | Button | BI and PUR VIEW | REQ_IO_A6.1.1–3 | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.1.5 | Summary (Description List) | Period, data as of (generatedAt), full-set order lines, open lines, cancelled lines; note that quantities are base units not added across lines, pending receipt is not received and a Posted return does not reopen open quantity. Empty set states its reason (open-only reason when filtered). | Reconcile the set. | Counts | Saved PUR totals | REQ_IO_A6.1.4 | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.1.6 | Lines (Table) | Order date, order/line (`#id` without number), status (Approved/Cancelled; unknown shown as sent; cancelled de-emphasized), supplier, material, ordered, Posted received, Posted returned, pending receipt, open (bold when > 0), currency, saved line gross ("—" when none). Exact decimal text; numeric headers and cells do not wrap (the table scrolls horizontally); deleted MD references show `#id`. 50 per page; Previous/Next with "Page x of y". | Track each order line. | Table | Saved PUR order | REQ_IO_A6.1.5 | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.1.7 | Export CSV (Button) / Status messages (Alert) | Export reopens the saved set using sourceSetToken and requires BI EXPORT; unavailable, empty and denied states show reasons. Success shows exact CSV row count; incomplete download and 422 show errors. 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 500 with trace ID; network. | Export the same viewed lines or explain non-normal outcome. | Button / Alert | UTF-8 BOM CSV, 10,000 rows / 500 pages | REQ_IO_A6.1.4 | Developer | REQ_F4116.1.1, REQ_F4116.1.5 |

### 7.5 Sales Order Tracking Report Interface (WU-BI-002c7e2)

Route `/bi/sales-order-tracking` (menu "Sales order tracking"); guarded by `BI.SALES_REPORT.VIEW` and SD `SAL.REPORT.VIEW` (both rechecked by the server on every page). One table over one SD saved tracking set, same protocol as 7.1: "Run report" captures page 1 with `sourceSetToken` (kept in the page), Next follows `nextToken`, Previous rereads stored tokens and returns to the kept page 1. Export requires `BI.SALES_REPORT.EXPORT` and reopens the same set; disabled buttons explain missing permission or empty data. Read-only; three languages (`layout.salesOrderTracking.*`) and light/dark; screenshots `tests/qa/BI/screenshots/7.5-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.5 | Sales Order Tracking Report Interface | REQ_F4116.2.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.5.1 | From / Through (Date Picker) | Inclusive order business-date range; changing it clears the shown report. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.5.4 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.5.2 | Customer / Product (Select Dialog) | Optional MD customer and item pickers (code · name) with Clear; default "All". | Narrow the set. | Code · Name | Optional; MD VIEW for the lists | REQ_IO_A6.5.4 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.5.3 | Open lines only (Checkbox) | Sends `openOnly=true`: only Approved lines with open quantity > 0; changing it clears the shown report. | Focus on outstanding deliveries. | Checkbox | Default off | REQ_IO_A6.5.4 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.5.4 | Run report (Button) | Captures a new committed SD tracking set (no token); invalid range gives an inline reason and no request. | Request authorized report. | Button | BI and SAL VIEW | REQ_IO_A6.5.1–3 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.5.5 | Summary (Description List) | Period, data as of, full-set order lines, open lines, cancelled lines; note that quantities are base units not added across lines, pending delivery is not delivered, a Posted return does not reopen open quantity and invoiced is reference only. Empty set states its reason (open-only reason when filtered). | Reconcile the set. | Counts | Saved SD totals | REQ_IO_A6.5.4 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.5.6 | Lines (Table) | Order date, order/line (`#id` without number), status (Approved/Cancelled; unknown shown as sent; cancelled de-emphasized), customer, product, ordered, Posted delivered, Posted returned, pending delivery, Posted invoiced, open (bold when > 0), currency, saved line gross ("—" when none). Exact decimal text; numeric headers and cells do not wrap (the table scrolls horizontally); deleted MD references show `#id`. 50 per page; Previous/Next with "Page x of y". | Track each order line. | Table | Saved SD order | REQ_IO_A6.5.5 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.5.7 | Export CSV (Button) / Status messages (Alert) | Export reopens the saved set using sourceSetToken and requires BI EXPORT; unavailable, empty and denied states show reasons. Success shows exact CSV row count; incomplete download and 422 show errors. 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 500 with trace ID; network. | Export the same viewed lines or explain non-normal outcome. | Button / Alert | UTF-8 BOM CSV, 10,000 rows / 500 pages | REQ_IO_A6.5.4 | Developer | REQ_F4116.2.1, REQ_F4116.2.5 |

### 7.2–7.4 Purchase Detail / Summary (By Product) / Summary (By Supplier) Report Interfaces (WU-BI-002c7a)

Route `/bi/purchase-report` (menu "Purchase reports"); guarded by `BI.PURCHASE_REPORT.VIEW` and PUR `PUR.REPORT.VIEW` (both rechecked by the server on every page). One page with three view buttons over one PUR saved source set: the first read captures, other views reopen it with `sourceSetToken` (page 1), later pages follow the view's `nextToken`, and Previous rereads stored tokens, never a fresh capture. Read-only; three languages (`layout.purchaseReport.*`) and light/dark; screenshots `tests/qa/BI/screenshots/7.2-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.2 | Purchase Detail Report Interface | REQ_F4116.1.2 |
| 6.3 | Purchase Summary Report (By Product) Interface | REQ_F4116.1.3 |
| 6.4 | Purchase Summary Report (By Supplier) Interface | REQ_F4116.1.4 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.2.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the shown report. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.2.3 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.2 | Supplier / Material (Select Dialog) | Optional MD supplier and item pickers (code · name) with Clear; default "All". | Narrow the set. | Code · Name | Optional; MD VIEW for the lists | REQ_IO_A6.2.3 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.3 | Run report (Button) | Captures a new committed PUR set (no token) in the current view; invalid range gives an inline reason and no request. | Request authorized report. | Button | BI and PUR VIEW | REQ_IO_A6.2.1–2 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.4 | View (Button group) | Purchase detail / By material / By supplier; switching after a read reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.2.5–6 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.5 | Summary (Description List) | Period, data as of (generatedAt), order/receipt/return source lines, detail rows or groups, order amount totals per currency (never added across currencies; "no order amounts" when none). | Reconcile views. | Exact decimal text | Saved PUR totals | REQ_IO_A6.2.3 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.6 | Rows (Table) | Detail: date, source (Order/Receipt/Return), document/line (kept on one line in a fixed-width column), status, supplier, material, base-unit quantity, unit price, currency, net/tax/gross ("—" for receipt/return, which carry no saved amount). By material: material, currency, order/receipt/return lines, ordered/Posted received/Posted returned quantity, net/tax/gross. By supplier: supplier, currency, line counts, net/tax/gross. Deleted MD references show `#id`. 50 per page; Previous/Next with "Page x of y". | Trace each source. | Table | Saved PUR order | REQ_IO_A6.2.5 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.7 | Export CSV (Button) | Sends the viewed sourceSetToken with the same filters/page size to `<view>/export`; downloads `<view>-<from>-<through>.csv` only when data rows = X-Export-Row-Count + currency total rows. Disabled on an empty set; without BI.PURCHASE_REPORT.EXPORT disabled with a visible reason. | Export the viewed set. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.2.6 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |
| REQ_IO_A6.2.8 | Status messages (Alert) | 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 422 too large / changed during export (with Run again) / incomplete; 500 with trace ID; network. Export success names rows and currency total rows. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.2.3, REQ_IO_A6.2.7 | Developer | REQ_F4116.1.2, REQ_F4116.1.3, REQ_F4116.1.4 |

The two summary views use the same page controls and saved PUR set. Their separate item IDs keep each interface and its requirement traceable in SRS 4.4/4.5.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.3.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the current summary. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.3.3 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.2 | Supplier / Material (Select Dialog) | Optional MD supplier and item pickers with Clear; default All. | Narrow the source set. | Code · Name | Optional; MD VIEW for pickers | REQ_IO_A6.3.3 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.3 | Run report (Button) | Captures a committed PUR set in the By product view; invalid range shows an inline reason without a request. | Request authorized summary. | Button | BI and PUR VIEW | REQ_IO_A6.3.1, REQ_IO_A6.3.2 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.4 | View (Button group) | By product is selected; switching views reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.3.5 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.5 | Summary (Description List) | Period, data as of, source line counts, product group count and order amounts per currency. | Reconcile grouped results. | Exact decimal text | Saved PUR totals | REQ_IO_A6.3.3 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.6 | Product rows (Table) | Product, currency, order/receipt/return lines, ordered/Posted received/Posted returned quantity and net/tax/gross; deleted MD reference shows #id. Fifty rows per page with Previous/Next. | Inspect product groups. | Table | Saved PUR order | REQ_IO_A6.3.5 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.7 | Export CSV (Button) | Exports the viewed sourceSetToken and verifies data and currency total row counts before download; empty or unauthorized sets show a disabled reason. | Export product summary. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.3.6 | Developer | REQ_F4116.1.3 |
| REQ_IO_A6.3.8 | Status messages (Alert) | Explains expired/rejected set, permission, size, incomplete source, server trace ID, network and export result; retry opens a new set. | Explain non-normal outcomes. | Alert | — | REQ_IO_A6.3.3, REQ_IO_A6.3.7 | Developer | REQ_F4116.1.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.4.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the current summary. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.4.3 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.2 | Supplier / Material (Select Dialog) | Optional MD supplier and item pickers with Clear; default All. | Narrow the source set. | Code · Name | Optional; MD VIEW for pickers | REQ_IO_A6.4.3 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.3 | Run report (Button) | Captures a committed PUR set in the By supplier view; invalid range shows an inline reason without a request. | Request authorized summary. | Button | BI and PUR VIEW | REQ_IO_A6.4.1, REQ_IO_A6.4.2 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.4 | View (Button group) | By supplier is selected; switching views reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.4.5 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.5 | Summary (Description List) | Period, data as of, source line counts, supplier group count and order amounts per currency. | Reconcile grouped results. | Exact decimal text | Saved PUR totals | REQ_IO_A6.4.3 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.6 | Supplier rows (Table) | Supplier, currency, order/receipt/return line counts and net/tax/gross; deleted MD reference shows #id. Fifty rows per page with Previous/Next. | Inspect supplier groups. | Table | Saved PUR order | REQ_IO_A6.4.5 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.7 | Export CSV (Button) | Exports the viewed sourceSetToken and verifies data and currency total row counts before download; empty or unauthorized sets show a disabled reason. | Export supplier summary. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.4.6 | Developer | REQ_F4116.1.4 |
| REQ_IO_A6.4.8 | Status messages (Alert) | Explains expired/rejected set, permission, size, incomplete source, server trace ID, network and export result; retry opens a new set. | Explain non-normal outcomes. | Alert | — | REQ_IO_A6.4.3, REQ_IO_A6.4.7 | Developer | REQ_F4116.1.4 |

### 7.6–7.8 Sales Detail / Summary (By Product) / Summary (By Client) Report Interfaces (WU-BI-002c7b)

Route `/bi/sales-report` (menu "Sales reports"); guarded by `BI.SALES_REPORT.VIEW` and SD `SAL.REPORT.VIEW` (both rechecked by the server on every page). Same layout and token protocol as 7.2–7.4: one page, three view buttons over one SD saved source set (`sourceSetToken` across views, view `nextToken` paging). Read-only; three languages (`layout.salesReport.*`) and light/dark; screenshots `tests/qa/BI/screenshots/7.6-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.6 | Sales Detail Report Interface | REQ_F4116.2.2 |
| 6.7 | Sales Summary Report (By Product) Interface | REQ_F4116.2.3 |
| 6.8 | Sales Summary Report (By Client) Interface | REQ_F4116.2.4 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.6.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the shown report. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.6.3 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.2 | Customer / Product (Select Dialog) | Optional MD customer and item pickers (code · name) with Clear; default "All". | Narrow the set. | Code · Name | Optional; MD VIEW for the lists | REQ_IO_A6.6.3 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.3 | Run report (Button) | Captures a new committed SD set in the current view; invalid range gives an inline reason and no request. | Request authorized report. | Button | BI and SAL VIEW | REQ_IO_A6.6.1–2 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.4 | View (Button group) | Sales detail / By product / By customer; switching after a read reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.6.5–6 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.5 | Summary (Description List) | Period, data as of, order/outbound/return/invoice source lines, detail rows or groups, ordered/returned/invoiced net/tax/gross per currency (never added across currencies; "no amounts" when none). | Reconcile views. | Exact decimal text | Saved SD totals | REQ_IO_A6.6.3 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.6 | Rows (Table) | Detail: date, source (Sales order/Outbound/Sales return/Invoice), document/line (kept on one line in a fixed-width column), customer, product, base-unit quantity, currency, net/tax/gross ("—" for outbound, which has no commercial amount). By product: product, currency, four line counts, four quantities, nine amounts. By customer: customer, currency, four line counts, nine amounts. Deleted MD references show `#id`. 50 per page; Previous/Next with "Page x of y". | Trace each source. | Table | Saved SD order | REQ_IO_A6.6.5 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.7 | Export CSV (Button) | Sends the viewed sourceSetToken with the same filters/page size to `<view>/export`; downloads `<view>-<from>-<through>.csv` only when data rows = X-Export-Row-Count + total rows (detail 3, summaries 1 per currency). Disabled on an empty set; without BI.SALES_REPORT.EXPORT disabled with a visible reason. | Export the viewed set. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.6.6 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |
| REQ_IO_A6.6.8 | Status messages (Alert) | 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 422 too large / changed during export (with Run again) / incomplete; 500 with trace ID; network. Export success names rows, currencies and total rows. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.6.3, REQ_IO_A6.6.7 | Developer | REQ_F4116.2.2, REQ_F4116.2.3, REQ_F4116.2.4 |

The two summary views share the SD saved set and page controls; each has separate interface items for document traceability.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.7.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the current summary. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.7.3 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.2 | Customer / Product (Select Dialog) | Optional MD customer and item pickers with Clear; default All. | Narrow the source set. | Code · Name | Optional; MD VIEW for pickers | REQ_IO_A6.7.3 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.3 | Run report (Button) | Captures a committed SD set in the By product view; invalid range shows an inline reason without a request. | Request authorized summary. | Button | BI and SAL VIEW | REQ_IO_A6.7.1, REQ_IO_A6.7.2 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.4 | View (Button group) | By product is selected; switching views reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.7.5 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.5 | Summary (Description List) | Period, data as of, order/outbound/return/invoice line counts, product group count and per-currency amounts. | Reconcile grouped results. | Exact decimal text | Saved SD totals | REQ_IO_A6.7.3 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.6 | Product rows (Table) | Product, currency, four source line counts, four quantities and ordered/returned/invoiced net/tax/gross; deleted MD reference shows #id. Fifty rows per page with Previous/Next. | Inspect product groups. | Table | Saved SD order | REQ_IO_A6.7.5 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.7 | Export CSV (Button) | Exports the viewed sourceSetToken and verifies data plus one total row per currency before download; empty or unauthorized sets show a disabled reason. | Export product summary. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.7.6 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.7.8 | Status messages (Alert) | Explains expired/rejected set, permission, size, incomplete source, server trace ID, network and export result; retry opens a new set. | Explain non-normal outcomes. | Alert | — | REQ_IO_A6.7.3, REQ_IO_A6.7.7 | Developer | REQ_F4116.2.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.8.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the current summary. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.8.3 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.2 | Customer / Product (Select Dialog) | Optional MD customer and item pickers with Clear; default All. | Narrow the source set. | Code · Name | Optional; MD VIEW for pickers | REQ_IO_A6.8.3 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.3 | Run report (Button) | Captures a committed SD set in the By customer view; invalid range shows an inline reason without a request. | Request authorized summary. | Button | BI and SAL VIEW | REQ_IO_A6.8.1, REQ_IO_A6.8.2 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.4 | View (Button group) | By customer is selected; switching views reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.8.5 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.5 | Summary (Description List) | Period, data as of, order/outbound/return/invoice line counts, customer group count and per-currency amounts. | Reconcile grouped results. | Exact decimal text | Saved SD totals | REQ_IO_A6.8.3 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.6 | Customer rows (Table) | Customer, currency, four source line counts and ordered/returned/invoiced net/tax/gross; deleted MD reference shows #id. Fifty rows per page with Previous/Next. | Inspect customer groups. | Table | Saved SD order | REQ_IO_A6.8.5 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.7 | Export CSV (Button) | Exports the viewed sourceSetToken and verifies data plus one total row per currency before download; empty or unauthorized sets show a disabled reason. | Export customer summary. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.8.6 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.8.8 | Status messages (Alert) | Explains expired/rejected set, permission, size, incomplete source, server trace ID, network and export result; retry opens a new set. | Explain non-normal outcomes. | Alert | — | REQ_IO_A6.8.3, REQ_IO_A6.8.7 | Developer | REQ_F4116.2.4 |

### 7.14–7.16 Product Inventory Balance / Inbound & Outbound Detail / Inbound & Outbound Summary Report Interfaces (WU-BI-002c7c)

Route `/bi/inventory-report` (menu "Inventory reports"); guarded by `BI.INVENTORY_REPORT.VIEW` and INV `INV.REPORT.VIEW` (both rechecked by the server on every page). Same layout and token protocol as 7.2–7.4: one page, three view buttons over one INV saved source set (`sourceSetToken` across views, view `nextToken` paging). INV rows carry IDs only; names come from INV selection options (active MD records, allowed by INV.REPORT.VIEW), anything else shows `#id`. Read-only; three languages (`layout.inventoryReport.*`) and light/dark; screenshots `tests/qa/BI/screenshots/7.14-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.9 | Product Inventory Balance Report Interface | REQ_F4116.3.1 |
| 6.10 | Product Inbound & Outbound Detail Report Interface | REQ_F4116.3.2 |
| 6.11 | Product Inbound & Outbound Summary Report Interface | REQ_F4116.3.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.9.1 | From / Through (Date Picker) | Inclusive business-date range; opening is the balance before From. Changing it clears the shown report. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.9.3 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.2 | Item / Warehouse / Location (Select Dialog) | Optional INV pickers (code · name) with Clear; default "All". Location is disabled with a visible "Choose a warehouse first" until a warehouse is chosen; clearing or changing the warehouse clears the location. | Narrow the set. | Code · Name | Optional; INV.REPORT.VIEW for the lists | REQ_IO_A6.9.3 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.3 | Run report (Button) | Captures a new committed INV set (no token) in the current view; invalid range gives an inline reason and no request. | Request authorized report. | Button | BI and INV VIEW | REQ_IO_A6.9.1–2 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.4 | View (Button group) | Stock balance (default) / Movement detail / Movement summary; switching after a read reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.9.5–6 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.5 | Summary (Description List) | Period, data as of (queriedAt), opening balances and movements (in/out), item/warehouse/location keys with negative-closing count, rows or groups of the view; a note that quantities are base units, never added across items, with no amount. | Reconcile views. | Integers | Saved INV counts | REQ_IO_A6.9.3 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.6 | Rows (Table) | Balance: item, warehouse, location ("—" = none), opening, in, out, closing; negative closing row in error color with a "Negative" label. Detail: date, posted at, source type (11 INV types; unknown shown as sent), source #id / line, direction (In/Out), item, warehouse, location, quantity; transfers show both legs. Summary: item, warehouse, location, direction, movement count, quantity. Quantities are exact decimal text; names unavailable keeps #id with a note. 50 per page; Previous/Next with "Page x of y". | Trace each movement. | Table | Saved INV order | REQ_IO_A6.9.5 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.7 | Export CSV (Button) | Sends the viewed sourceSetToken with the same filters/page size to `<view>/export`; downloads `<view>-<from>-<through>.csv` only when data rows = X-Export-Row-Count (INV has no total row). Disabled on an empty set; without BI.INVENTORY_REPORT.EXPORT disabled with a visible reason. | Export the viewed set. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.9.6 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |
| REQ_IO_A6.9.8 | Status messages (Alert) | 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 422 more than 100,000 source rows (INV.REPORT.SOURCE_LIMIT) / too large / changed during export (with Run again) / incomplete; 500 with trace ID; network. Export success names the rows and that there is no total row. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.9.3, REQ_IO_A6.9.7 | Developer | REQ_F4116.3.1, REQ_F4116.3.2, REQ_F4116.3.3 |

The two movement views share the INV saved set and page controls; each has separate interface items for document traceability.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.10.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the movement detail. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.10.3 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.2 | Item / Warehouse / Location (Select Dialog) | Optional INV pickers with Clear; location needs a warehouse and clears when the warehouse changes. | Narrow the source set. | Code · Name | Optional; INV.REPORT.VIEW for pickers | REQ_IO_A6.10.3 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.3 | Run report (Button) | Captures a committed INV set in the Movement detail view; invalid range shows an inline reason without a request. | Request authorized detail. | Button | BI and INV VIEW | REQ_IO_A6.10.1, REQ_IO_A6.10.2 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.4 | View (Button group) | Movement detail is selected; switching views reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.10.5 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.5 | Summary (Description List) | Period, data as of, opening and in/out movement counts, balance-key and negative-closing counts, and detail row count. | Reconcile movements. | Integers | Saved INV counts | REQ_IO_A6.10.3 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.6 | Movement rows (Table) | Date, posted at, source type, document number/line ("—" when the source has no document number, such as opening stock), In/Out, item, warehouse, location and exact base-unit quantity; transfers show both legs. Fifty rows per page with Previous/Next. | Inspect each movement. | Table | Saved INV order | REQ_IO_A6.10.5 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.7 | Export CSV (Button) | Exports the viewed sourceSetToken and verifies X-Export-Row-Count before download; no total row. Empty or unauthorized sets show a disabled reason. | Export movement detail. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.10.6 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.10.8 | Status messages (Alert) | Explains expired/rejected set, permission, 100,000-source-row limit, size, incomplete source, server trace ID, network and export result; retry opens a new set. | Explain non-normal outcomes. | Alert | — | REQ_IO_A6.10.3, REQ_IO_A6.10.7 | Developer | REQ_F4116.3.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.11.1 | From / Through (Date Picker) | Inclusive business-date range; changing it clears the movement summary. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.11.3 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.2 | Item / Warehouse / Location (Select Dialog) | Optional INV pickers with Clear; location needs a warehouse and clears when the warehouse changes. | Narrow the source set. | Code · Name | Optional; INV.REPORT.VIEW for pickers | REQ_IO_A6.11.3 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.3 | Run report (Button) | Captures a committed INV set in the Movement summary view; invalid range shows an inline reason without a request. | Request authorized summary. | Button | BI and INV VIEW | REQ_IO_A6.11.1, REQ_IO_A6.11.2 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.4 | View (Button group) | Movement summary is selected; switching views reopens the same set with sourceSetToken. | Compare views of one set. | aria-pressed buttons | — | REQ_IO_A6.11.5 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.5 | Summary (Description List) | Period, data as of, opening and in/out movement counts, balance-key and negative-closing counts, and group count. | Reconcile movements. | Integers | Saved INV counts | REQ_IO_A6.11.3 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.6 | Movement groups (Table) | Item, warehouse, location, In/Out direction, movement count and exact base-unit quantity. Fifty groups per page with Previous/Next. | Inspect grouped movements. | Table | Saved INV order | REQ_IO_A6.11.5 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.7 | Export CSV (Button) | Exports the viewed sourceSetToken and verifies X-Export-Row-Count before download; no total row. Empty or unauthorized sets show a disabled reason. | Export movement summary. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.11.6 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.11.8 | Status messages (Alert) | Explains expired/rejected set, permission, 100,000-source-row limit, size, incomplete source, server trace ID, network and export result; retry opens a new set. | Explain non-normal outcomes. | Alert | — | REQ_IO_A6.11.3, REQ_IO_A6.11.7 | Developer | REQ_F4116.3.3 |

### 7.18 Accounts Payable Detail / 7.19 Accounts Receivable Detail / 7.22 Other Income & Expense Detail Interfaces (WU-BI-001c)

One shared page (`FinanceReportPage`) at `/bi/ap-detail`, `/bi/ar-detail` and `/bi/other-income-expense`, over FI routes `/api/v1/fi/reports/{ap-details,ar-details,other-income-expenses}` (ADR-275). The first read freezes one FI report set (10-minute TTL); Next follows `nextToken`, Previous shows pages already read from the same set, and Export sends the first page's `exportToken` with the same filters and page size. The page is read-only.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.13 | Accounts Payable Detail Report Interface | REQ_F4116.4.2, REQ_F4115.13.2 |
| 6.14 | Accounts Receivable Detail Report Interface | REQ_F4116.4.3, REQ_F4115.13.1 |
| 6.17 | Other Income & Expense Detail Report Interface | REQ_F4116.4.6, REQ_F4116.4.7, REQ_F4115.13.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.14.1 | As of (Date Picker) | As-of date for receivables; credits and collections after it are not counted. Changing it clears the shown report. | Select the balance date. | yyyy-MM-dd | Required, valid date | REQ_IO_A6.14.4 | Developer | REQ_F4116.4.3 |
| REQ_IO_A6.14.2 | Customer (Select Dialog) | Optional MD customer picker (code · name) with Clear; default "All customers". A customer no longer in the company returns a named message. | Narrow to one customer. | Code · Name | Optional; MD VIEW for the list | REQ_IO_A6.14.4 | Developer | REQ_F4116.4.3 |
| REQ_IO_A6.14.3 | Include fully settled items (Checkbox) | Sends `includeZeroOpen=true` to also list items with zero open balance; default off. | Show history. | Checkbox | Default off | REQ_IO_A6.14.4 | Developer | REQ_F4116.4.3 |
| REQ_IO_A6.14.4 | Run report (Button) | Freezes a new FI set; an invalid date gives an inline reason and no request. | Request authorized report. | Button | AR.DETAIL.VIEW | REQ_IO_A6.14.1–3 | Developer | REQ_F4116.4.3, REQ_F4115.13.1 |
| REQ_IO_A6.14.5 | Summary (Description List) | As-of date, settled items included or not, data cutoff number, full-set rows and outstanding items, base-currency original / credited / settled / open totals. Empty set states its reason. | Reconcile the set. | Exact decimal text | Saved FI totals | REQ_IO_A6.14.4 | Developer | REQ_F4116.4.3, REQ_F4115.13.1 |
| REQ_IO_A6.14.6 | Rows (Table) | Date, customer (saved label), document (sales invoice number, on one line), source document (translated; an unknown source shown as sent), document currency, original, credited, settled, open (bold when outstanding), allocation count. Base-currency amounts as exact decimal text. 50 per page; Previous/Next with "Page x of y". | Trace each receivable. | Table | Saved FI order | REQ_IO_A6.14.5 | Developer | REQ_F4116.4.3, REQ_F4115.13.1 |
| REQ_IO_A6.14.7 | Export CSV (Button) | Downloads `ar-detail-<asOf>.csv` of the viewed set only when data rows = X-Export-Row-Count + 10 scope / trailer rows. Disabled on an empty set; without AR.DETAIL.EXPORT disabled with a visible reason. | Export the viewed set. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.14.6 | Developer | REQ_F4116.4.3, REQ_F4115.13.1 |
| REQ_IO_A6.14.8 | Status messages (Alert) | 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 404 customer not found; 422 incomplete source / missing base currency / too many rows; 500 with trace ID; network. Export success names the row count. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.14.4, REQ_IO_A6.14.7 | Developer | REQ_F4116.4.3 |
| REQ_IO_A6.13.1 | As of (Date Picker) | As-of date for payables; credits and payments after it are not counted. Changing it clears the shown report. | Select the balance date. | yyyy-MM-dd | Required, valid date | REQ_IO_A6.13.4 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.13.2 | Supplier (Select Dialog) | Optional MD supplier picker (code · name) with Clear; default "All suppliers". A supplier no longer in the company returns a named message. | Narrow to one supplier. | Code · Name | Optional; MD VIEW for the list | REQ_IO_A6.13.4 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.13.3 | Include fully settled items (Checkbox) | Sends `includeZeroOpen=true` to also list items with zero open balance; default off. | Show history. | Checkbox | Default off | REQ_IO_A6.13.4 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.13.4 | Run report (Button) | Freezes a new FI set; an invalid date gives an inline reason and no request. | Request authorized report. | Button | AP.DETAIL.VIEW | REQ_IO_A6.13.1–3 | Developer | REQ_F4116.4.2, REQ_F4115.13.2 |
| REQ_IO_A6.13.5 | Summary (Description List) | As-of date, settled items included or not, data cutoff number, full-set rows and outstanding items, base-currency original / credited / settled / open totals. Empty set states its reason. | Reconcile the set. | Exact decimal text | Saved FI totals | REQ_IO_A6.13.4 | Developer | REQ_F4116.4.2, REQ_F4115.13.2 |
| REQ_IO_A6.13.6 | Rows (Table) | Date, supplier (saved label), document (supplier invoice number, on one line), source document (translated; an unknown source shown as sent), document currency, original, credited, settled, open (bold when outstanding), allocation count. Base-currency amounts as exact decimal text. 50 per page; Previous/Next with "Page x of y". | Trace each payable. | Table | Saved FI order | REQ_IO_A6.13.5 | Developer | REQ_F4116.4.2, REQ_F4115.13.2 |
| REQ_IO_A6.13.7 | Export CSV (Button) | Downloads `ap-detail-<asOf>.csv` of the viewed set only when data rows = X-Export-Row-Count + 10 scope / trailer rows. Disabled on an empty set; without AP.DETAIL.EXPORT disabled with a visible reason. | Export the viewed set. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.13.6 | Developer | REQ_F4116.4.2, REQ_F4115.13.2 |
| REQ_IO_A6.13.8 | Status messages (Alert) | 409 expired set and 400 rejected token hide the old page and offer "Run again"; 403; 404 supplier not found; 422 incomplete source / missing base currency / too many rows; 500 with trace ID; network. Export success names the row count. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.13.4, REQ_IO_A6.13.7 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.17.1 | From / Through (Date Picker) | Inclusive Posted business-date range; changing it clears the shown report. | Select period. | yyyy-MM-dd | Required, 1–366 days | REQ_IO_A6.17.3 | Developer | REQ_F4116.4.6 |
| REQ_IO_A6.17.2 | Type (Dropdown) | Income and expense (default), Other income (`OtherCollection`) or Other expense (`OtherPayment`). | Narrow by direction. | Option | Optional | REQ_IO_A6.17.3 | Developer | REQ_F4116.4.6 |
| REQ_IO_A6.17.3 | Run report (Button) | Freezes a new FI set; an invalid range gives an inline reason and no request. | Request authorized report. | Button | GL.OTHER_REPORT.VIEW | REQ_IO_A6.17.1–2 | Developer | REQ_F4116.4.6, REQ_F4115.13.3 |
| REQ_IO_A6.17.4 | Summary (Description List) | Period, data cutoff number, rows, income / expense row counts, base-currency income, expense and net. | Reconcile the set. | Exact decimal text | Saved FI totals | REQ_IO_A6.17.3 | Developer | REQ_F4116.4.6, REQ_F4115.13.3 |
| REQ_IO_A6.17.5 | Rows (Table) | Date, type (translated; an unknown kind shown as sent), document, saved category label, account code · name, journal, amount and signed amount (expense negative). 50 per page. | Trace each source. | Table | Saved FI order | REQ_IO_A6.17.4 | Developer | REQ_F4116.4.6, REQ_F4115.13.3 |
| REQ_IO_A6.17.6 | Export CSV (Button) | Downloads `other-income-expense-<from>-<through>.csv` of the viewed set only when data rows = X-Export-Row-Count + 7 scope / trailer rows; without GL.OTHER_REPORT.EXPORT disabled with a visible reason. | Export the viewed set. | CSV (UTF-8 BOM) | ≤ 10,000 rows | REQ_IO_A6.17.5 | Developer | REQ_F4116.4.7, REQ_F4115.13.3 |
| REQ_IO_A6.17.7 | Status messages (Alert) | As REQ_IO_A6.14.8; 422 range too long shows the date-range message. | Explain every non-normal outcome. | Alert | — | REQ_IO_A6.17.3, REQ_IO_A6.17.6 | Developer | REQ_F4116.4.6, REQ_F4116.4.7 |

Screenshots (first-phase sprint, English light／dark, mocked API): `tests/qa/BI/screenshots/7.19-{prompt,invalid,normal,exported,empty,409,422,500}-{light,dark}-en.png`, `7.18-normal-export-denied-*-en.png`, `7.22-{invalid,normal}-*-en.png`. zh-Hant／zh-Hans screenshots of the same states were added by WU-BI-001c-T, with `7.13`, `7.14` and `7.17-real-exported.png` from the real API.

Change record: 2026-12-18T19:10:45+08:00 WU-BI-001c allocates REQ_IO_A6.13, 6.14 and 7.22 and delivers the three pages.

Change record: 2026-12-25T17:43:17+08:00 WU-BI-001c-T: REQ_IO_A6.13.6 and 7.14.6 show the source document name instead of raw codes. A read refused with 403 hides the pages already shown; an export continues while pages are turned; the wide table scrolls inside itself.

Change record: 2026-12-19T10:28:05+08:00 WU-DOC-P1-FI-BOUNDARY-B adds the FI source requirements these delivered pages display (traceability only; no item, route or behavior changes): 6.15 → REQ_F4115.11.1/.11.3, 6.16 → REQ_F4115.11.2/.11.3 (both read the FI statement contract through the BI report API, ADR-260), 6.14 → REQ_F4115.13.1, 6.13 → REQ_F4115.13.2, 6.17 → REQ_F4115.13.3 (FI routes `/api/v1/fi/reports/*`, ADR-275). Only the run, summary, rows and export items carry the FI link; pickers, date inputs and status messages stay BI-only.

Change record: 2026-12-29T12:00:00+08:00 BI report readability: REQ_IO_A6.10.6, 6.12.6, 6.13.6, 6.14.6, 6.15.6 and 6.16.6 show source document numbers (translated document type when there is none) instead of internal IDs or module codes; REQ_IO_A6.2.6 and 6.6.6 keep the document number on one line; REQ_IO_A6.18 uses styled filters, currency precision and one cutoff per card unless the prior cutoff differs.

Change record: 2026-12-29T20:10:00+08:00 dashboard count cards: REQ_IO_A6.18.6 (approved sales orders, REQ_F4116.5.3) and REQ_IO_A6.18.7 (low stock items, REQ_F4116.5.4) are delivered on interface 6.18; REQ_IO_A6.18.1–3 now also drive them. Each card is captured from its own SD or INV committed source with its own cutoff and prior value, and is shown only to users with the owner view grant (ADR-306).
