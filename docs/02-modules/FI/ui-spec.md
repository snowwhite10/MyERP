# FI UI specification

WU-FI-004a3f (2026-11-05T16:45:51+08:00) only assembles an internal GL draft. It adds no interface field or user message; WU-FI-004c will render committed journal lines and transaction outcomes.

WU-FI-004a3g (2026-11-05T16:52:27+08:00) adds an internal snapshot conflict result, with no new screen. WU-FI-004c remains responsible for translated posting feedback after the SQL service exists.

WU-FI-004a3e (2026-11-05T16:40:20+08:00) adds an internal account preflight only. No new GL UI field or interface is allocated. WU-FI-004c remains responsible for displaying committed account snapshots and translated invalid-account/mapping outcomes after the transaction service exists.

## Credit Limit View / Create / Edit Interfaces (6.17–6.19, WU-FI-001c)

Route `/ar/credit-limits` (menu Finance → Customer credit limits, `AR.CREDIT.VIEW`). The BlueWhale Accounting interface numbers 4.4.1.6.1–16 stay reserved for their original collection and payment functions, so credit limits continue from 6.17. Create (6.18) and Edit (6.19) share one dialog layout but are distinct documented states. Edit locks the customer and explains why. Customer, both dates and amount display a required mark before input. Cancel on a changed dialog opens the shared discard confirmation; route leave and browser unload also warn, while a pristine dialog closes directly. The list shows saved values only. Success messages repeat the server-returned customer, period, exact amount, currency and version, and the list is then re-read. A deactivated row explains that it is history only. Errors: 400 marks the fields and focuses the first invalid one; 409 overlap stays in the dialog; a stale 409 or a 422 not-active closes the dialog, explains the reason above the list and reloads it; 5xx shows the trace ID; network loss offers a retry. Customer code/name come from the FI response via the MD batch label contract, including inactive and soft-deleted history; the picker cache is a fallback and a missing label displays a translated Customer #id (ADR-077). Screenshots: `tests/qa/FI/screenshots/6.17-*` (three languages, light/dark; WU-FI-001e adds `required-*` and `unsaved-*`).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.17 | Customer Credit Limit View Interface | REQ_F4116.7.1 |
| 6.18 | Customer Credit Limit Create Interface | REQ_F4116.7.1 |
| 6.19 | Customer Credit Limit Edit Interface | REQ_F4116.7.1 |
| 6.20 | Accounting Period View Interface | REQ_F4116.10.1 |
| 6.21 | Accounting Period Maintenance Interface | REQ_F4116.10.1 |
| 6.22 | Posted Journal View Interface | REQ_F4116.10.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.17.1 | Customer Filter (Select Client) | Opens the MD customer picker; the chosen code and name are shown with a clear action. | List the limits of one customer. | Picker | Current-company customers visible with MD.CUSTOMER.VIEW | REQ_IO_A6.17.5 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.17.2 | Status (Dropdown) | Filters by saved status. | Separate active limits from history. | Active, Deactivated | One status or All | REQ_IO_A6.17.5 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.17.3 | Period Covers From / To (Date Picker) | Lists periods sharing at least one inclusive date with the window. | Find the limit valid on a date or range. | yyyy-MM-dd | Valid dates; From not after To | REQ_IO_A6.17.5 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.17.4 | Search and Reset (Button) | Applies or clears filters and synchronises the URL. | Share and restore the list query. | Button | VIEW permission | REQ_IO_A6.17.1–3 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.17.5 | Credit Limit List (Table) | Server-paged customer, effective from/to, exact amount with base currency, status, version and actions; sortable by customer, dates and amount. | Review saved limits including history. | Table, 10/20/50/100/200 rows | Current company | REQ_IO_A6.18.1, REQ_IO_A6.19.1 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.17.6 | Deactivate (Button) | Confirms the consequence, then retires an active limit by version. | Stop using a limit without deleting it. | Button and confirmation | Active row, AR.CREDIT.DEACTIVATE | REQ_IO_A6.17.5 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.18.1 | Customer (Select Client) | Picks an MD customer for a new limit; a required mark appears before input. | Identify the credit key owner. | Picker | Required; approved active customer (server check) | REQ_IO_A6.18.4 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.18.2 | Effective From / To (Date Picker) | Inclusive validity period; each date shows a required mark before input. | Define when the limit applies. | yyyy-MM-dd | Required; To not before From; no overlap with another active period | REQ_IO_A6.18.4 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.18.3 | Limit Amount (Input) | Credit limit in the company base currency, sent as exact decimal text; shows a required mark before input. | Set the approved exposure ceiling. | Decimal text, max 4 decimals | Required; 0–999,999,999,999,999.9999 | REQ_IO_A6.18.4 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.18.4 | Save (Button) | Validates locally, creates the limit and reports the saved values; Cancel on changed input asks before discard. | Persist a new limit without silent loss of input. | Button | AR.CREDIT.CREATE | REQ_IO_A6.18.1–3 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.19.1 | Customer (Read-only) | Shows the saved customer with the reason it cannot change. | Prevent moving a limit to another customer. | Text | Saved customer | REQ_IO_A6.19.3 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.19.2 | Effective From / To and Amount (Input) | Prefilled from saved exact values; same rules as 6.18.2–3. | Replace the period or amount. | As 6.18.2–3 | Active row only | REQ_IO_A6.19.3 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.19.3 | Save (Button) | Sends the held version; a stale version closes the dialog and reloads. Cancel on changed input asks before discard. | Update without overwriting another user's change or silently losing input. | Button | AR.CREDIT.EDIT | REQ_IO_A6.19.1–2 | Developer | REQ_F4116.7.1 |
| REQ_IO_A6.20.1 | Status (Dropdown) | Filters by saved period state. | Find periods still open for posting. | Open, Closed | One status or All | REQ_IO_A6.20.4 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.21.1 | New Period / Change Dates (Dialog) | Start and end dates, both required and inclusive; impossible or reversed dates are rejected beside the field and focus moves to the first error without a request. Create states that a new period is always Open; date edit states the kept state and held version. Cancel on changed input asks before discard; leaving the route or page warns too. | Define or correct the company calendar. | yyyy-MM-dd | Real dates; end not before start | REQ_IO_A6.20.4 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.21.2 | Save (Button) | POST sends dates only; PUT sends version and dates, never a status. Success names saved dates and version; `changed=false` is a warning "No change was saved". Overlap (409), Posted-date exclusion (422) and 5xx (trace ID) keep the dialog and input; stale version (409) or missing period (404) closes it, names the period, explains and re-reads; a stale version says the list has already been reloaded (`errors.COMMON.CONCURRENCY.CONFLICT_RELOADED`, WU-FI-004c2a). One request while saving. | Save without overwriting another user's change or Posted history. | Button | GL.PERIOD.CREATE / GL.PERIOD.EDIT | REQ_IO_A6.21.1 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.21.3 | Close / Reopen (Row button) | Close only on Open rows, Reopen only on Closed rows; each confirms the consequence for the named dates, sends the held version and reports success or an unchanged warning from the saved state. Row buttons carry an aria-label with the period dates (`fi.glPeriod.*Aria`, WU-FI-004c2a). | Stop or resume posting to the dates. | Button and confirmation | GL.PERIOD.CLOSE / GL.PERIOD.REOPEN | REQ_IO_A6.20.4 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.21.4 | Delete (Row button) | Danger confirmation, then DELETE with the held version; a period with Posted journals is refused (422) with the reason and the row stays. | Remove a period created by mistake. | Button and confirmation | GL.PERIOD.DELETE | REQ_IO_A6.20.4 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.20.2 | Period Covers From / To (Date Picker) | Lists periods sharing at least one inclusive date with the window; invalid or reversed dates are rejected on screen without a request. | Find the period of a date or range. | yyyy-MM-dd | Valid dates; From not after To | REQ_IO_A6.20.4 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.20.3 | Search and Reset (Button) | Applies or clears filters and synchronises status, window, page, page size and sort with the URL. | Share and restore the list query. | Button | GL.PERIOD.VIEW | REQ_IO_A6.20.1–2 | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.20.4 | Accounting Period List (Table) | Server-paged start/end date, translated Open/Closed tag (Closed explains that posting is rejected), version and last change; sortable by start or end date, newest start first. Empty company, search-empty and load failure have separate messages; 5xx shows the trace ID; network loss offers retry. | Review the company periods before posting or closing. | Table, 10/20/50/100/200 rows | Current company; read only | REQ_IO_A6.21 (004c2) | Developer | REQ_F4116.10.1 |
| REQ_IO_A6.22.1 | Accounting Period (Dropdown) | Lists the company periods by dates (newest first); shown only with `GL.PERIOD.VIEW`. | Find the journals of one period. | Period dates | One period or All | REQ_IO_A6.22.6 | Developer | REQ_F4116.10.3 |
| REQ_IO_A6.22.2 | Business Date From / To (Date Picker) | Inclusive saved business dates; invalid or reversed dates are rejected on screen without a request. | Find journals of a date or range. | yyyy-MM-dd | Valid dates; From not after To | REQ_IO_A6.22.6 | Developer | REQ_F4116.10.3 |
| REQ_IO_A6.22.3 | Source Module / Type / ID, Account Code (Text) | Exact match on the saved source key and saved line account code; trimmed; source ID must be a positive whole number. | Trace a document or account to its journals. | Text; ID digits | ≤20 / ≤30 / positive / ≤50 | REQ_IO_A6.22.6 | Developer | REQ_F4116.10.3 |
| REQ_IO_A6.22.4 | Search and Reset (Button) | Applies or clears filters and synchronises them with page, page size and sort in the URL. | Share and restore the query. | Button | GL.JOURNAL.VIEW | REQ_IO_A6.22.1–3 | Developer | REQ_F4116.10.3 |
| REQ_IO_A6.22.5 | Journal Number (Link button) | Opens the detail dialog and writes `journal=<id>` to the URL; reload or a shared link reopens it. | Inspect one journal. | #id | Current company | REQ_IO_A6.22.7 | Developer | REQ_F4116.10.3 |
| REQ_IO_A6.22.6 | Posted Journal List (Table) | Server-paged journal number, business date, period dates (or `#id`), saved source `module / type #id vN`, total debit and credit as exact grouped decimal text with base currency, posted time; sortable by number or business date, newest date first. Empty company, search-empty and load failure have separate messages; 5xx shows the trace ID; network loss offers retry. | Review what was posted. | Table, 10/20/50/100/200 rows | Current company; Posted only; read only | — | Developer | REQ_F4116.10.3 |
| REQ_IO_A6.22.7 | Journal Detail (Dialog) | Posted tag and read-only hint; business date, period, base currency, saved source module/type/id/version, posted time and user ID (user 0, the system, shows "System"); ordered lines with saved account code, name and account/mapping versions, debit or credit (zero side blank) and saved totals. 404 explains that the journal is not in this company, without retry; other failures show the reason, trace ID for 5xx and retry. No write control. | Audit a journal against its source. | Dialog | GL.JOURNAL.VIEW | REQ_IO_A6.22.5 | Developer | REQ_F4116.10.3 |

## Accounting Period View Interface (6.20, WU-FI-004c1)

Route `/gl/periods` (menu Finance → Accounting periods, `GL.PERIOD.VIEW`; no permission hides the menu and the route shows 403 without a read). Write controls are interface 6.21 (WU-FI-004c2), below. A company switch drops filters and re-reads page 1 of the new company. A deep link past the last page re-reads page 1. Screenshots: `tests/qa/FI/screenshots/6.20-*` (normal in three languages and both themes; empty, search-empty, invalid window, server error, network error and no permission in zh-Hant).

## Accounting Period Maintenance Interface (6.21, WU-FI-004c2)

The header button "New period" needs `GL.PERIOD.CREATE`; each row action has its own permission (`GL.PERIOD.EDIT/CLOSE/REOPEN/DELETE`) and the Actions column is hidden for a view-only role. Feedback sits above the list in a polite live region: green only when the server reports `changed=true`, yellow warning for `changed=false`, red with the period dates for a refused row action. Row buttons are disabled while a row action runs. A company switch closes any dialog and clears feedback. Screenshots: `tests/qa/FI/screenshots/6.21-*` (validation, created, unchanged, close confirmation, close-only role in light zh-Hant; deleted, overlap, Posted exclusion/delete refusal, stale in dark zh-Hant; stale light; edit dark en; create dark zh-Hans).

## Posted Journal View Interface (6.22, WU-FI-004c3)

Route `/gl/journals` (menu Finance → Posted journals, `GL.JOURNAL.VIEW`; no permission hides the menu and the route shows 403 without a read). The page has no write control: Posted journals are immutable and corrections are posted from new source documents (BR-FI-024). Amounts are read from the response text before JSON parsing, so `decimal(19,4)` values keep every digit; they display with locale digit grouping and without trailing fraction zeros, as on the credit limit page. The period filter and period labels need `GL.PERIOD.VIEW`; without it periods show as `#id`, and a failed period read keeps the journal list with an explanation. A company switch drops filters and the open journal and re-reads page 1. Screenshots: `tests/qa/FI/screenshots/6.22-*` (normal in three languages and both themes; detail dark/light zh-Hant and dark en; empty, search-empty, invalid input, server error, network error, not found, no permission and journal-only in zh-Hant).
## Sales Invoice Account Map Interface (6.23, WU-FI-002a4c1)

Route `/gl/sales-invoice-account-map` (menu Finance → Sales invoice accounts, `GL.SALES_MAP.VIEW`; without it the menu is hidden and the route shows 403 without a read). One page, no list: the API is a singleton per company (ADR-110).

| Area | Content |
|---|---|
| Intro | Which side each account is posted to and that accounts must exist, be active and have no child accounts. |
| Unconfigured | Yellow alert "not set up — sales invoices cannot be posted"; description tells editors to fill the form and view-only users to ask finance. |
| Saved accounts | Receivable / Revenue / Output tax: code, MD name (or red "not found in master data"), red "Inactive" or yellow "Has child accounts" tag, posting-side hint; yellow alert when any saved account is unusable; "Version n · last changed yyyy-MM-dd HH:mm". |
| Form (`GL.SALES_MAP.EDIT` only) | Three required code inputs (≤30, trimmed, spellcheck off), Save (loading while saving), Undo changes (disabled with "Nothing to undo" tooltip when the form is clean). Title "Set up accounts" or "Change accounts". |
| Feedback | Polite live region: green only for `changed=true` (created / changed, with version); yellow for `changed=false`. Save errors in the form: 422 reason under each field and focus moves to the first; 409 re-reads and keeps the conflict message; 400 lists field details; 5xx shows trace ID. |
| Read errors | Error with trace ID (5xx) or network message, and Retry. |
| Company switch | Re-reads the new company's map; input and feedback are dropped; a save result arriving after the switch is ignored. |

Leaving with unsaved input asks for confirmation (route guard and browser unload). Screenshots: `tests/qa/FI/screenshots/6.23-*` (normal in three languages and both themes; unconfigured, validation, created, unusable, account-invalid, server error, network error, view-only and view-only-unconfigured in light zh-Hant; unchanged, account-invalid and stale in dark zh-Hant).

Interfaces 6.23–6.25 use one `AccountMapView` presentation component. Each page supplies its field order, translations, edit permission and test ID prefix; 6.25 additionally supplies the distinct-account validator and the receivable mismatch warning. Company-scoped reads, writes and error mapping remain with each page controller.

SRS interface and items (WU-DOC-P1-FI-BOUNDARY-A, 2026-12-19): restates the delivered behaviour above as DocGen rows; no screen or API changed. Tests FI-SALES-MAP-UI-001～FI-SALES-MAP-REAL-005.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.23 | Sales Invoice Account Map Interface | REQ_F4116.8.4, REQ_F4116.8.5, REQ_F4116.8.6 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.23.1 | Saved Accounts (Label) | Receivable, revenue and output tax code, MD name or "not found in master data", inactive / child-account tags, posting-side hint, version and last change; unconfigured ("sales invoices cannot be posted") and unusable warnings. | Show which accounts sales invoices post to. | Read-only | GL.SALES_MAP.VIEW | REQ_IO_A6.23.2 | Developer | REQ_F4116.8.4, REQ_F4116.8.5, REQ_F4116.8.6 |
| REQ_IO_A6.23.2 | Receivable / Revenue / Output Tax Account (Input) | Three required account codes, trimmed, ≤ 30, spellcheck off. | Debit receivable, credit revenue and output tax. | Text max 30 | MD postable account | REQ_IO_A6.23.3 | Developer | REQ_F4116.8.4, REQ_F4116.8.6 |
| REQ_IO_A6.23.3 | Save / Undo Changes (Button) | Version 0 creates, otherwise the saved version; changed=false is a warning; 409 re-reads; 422 reasons per field with focus on the first; 400 field details; 5xx trace ID; network message and Retry. Undo is disabled with "Nothing to undo". | Maintain the map honestly. | Button | GL.SALES_MAP.EDIT | REQ_IO_A6.23.2 | Developer | REQ_F4116.8.5, REQ_F4116.8.6 |
| REQ_IO_A6.23.4 | Company Switch / Leave Guard | Switching company re-reads the new map and drops input, feedback and late save results; leaving with unsaved input asks first (route guard and browser unload). | Never show or save another company's map. | Behaviour | Current company | REQ_IO_A6.23.1 | Developer | REQ_F4116.8.6 |


## Purchase Invoice Account Map Interface (6.24, WU-FI-003a2d)

Route `/gl/purchase-invoice-account-map` (menu Finance → Purchase invoice accounts, `GL.PURCHASE_MAP.VIEW`; without it the menu is hidden and the route shows 403 without a read). Same layout and behaviour as 6.23 (singleton per company, ADR-118) with purchase wording:

| Area | Content |
|---|---|
| Intro | Purchases or expense and input tax are debited, the payable is credited; accounts must exist, be active and have no child accounts. |
| Unconfigured | Yellow alert "not set up — purchase invoices cannot be posted"; editors fill the form, view-only users ask finance. |
| Saved accounts | Payable / Purchases or expense / Input tax: code, MD name (or "not found in master data"), "Inactive" / "Has child accounts" tags, posting-side hint ("an invoice without tax posts no tax line"); unusable warning; version and last change. |
| Form (`GL.PURCHASE_MAP.EDIT` only) | Three required codes (≤30, trimmed), Save, Undo changes (disabled with "Nothing to undo"). |
| Feedback / errors | As 6.23 with `FI.PURCHASE_MAP.VERSION_CONFLICT` (409 re-read) and `FI.PURCHASE_MAP.ACCOUNT_INVALID` (422 reason per field); 5xx trace ID; network message and Retry. |
| Company switch | Re-reads the new company's map; input, feedback and late save results are dropped. |

Long sidebar labels carry a `title` so a truncated English label stays readable on hover. Screenshots: `tests/qa/FI/screenshots/6.24-*` (normal in three languages and both themes; unconfigured, validation, created, unusable, account-invalid, server error, network error, view-only and view-only-unconfigured in light zh-Hant; unchanged, account-invalid and stale in dark zh-Hant; `6.24-real-*` against the real API).

SRS interface and items (WU-DOC-P1-FI-BOUNDARY-A, 2026-12-19): restates the delivered behaviour above as DocGen rows; no screen or API changed. Tests FI-PUR-MAP-UI-001～FI-PUR-MAP-REAL-004.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.24 | Purchase Invoice Account Map Interface | REQ_F4116.9.4, REQ_F4116.9.5, REQ_F4116.9.6 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.24.1 | Saved Accounts (Label) | Payable, purchases or expense and input tax code, MD name or "not found in master data", inactive / child-account tags, posting-side hint ("an invoice without tax posts no tax line"), version and last change; unconfigured ("purchase invoices cannot be posted") and unusable warnings. | Show which accounts purchase invoices post to. | Read-only | GL.PURCHASE_MAP.VIEW | REQ_IO_A6.24.2 | Developer | REQ_F4116.9.4, REQ_F4116.9.5, REQ_F4116.9.6 |
| REQ_IO_A6.24.2 | Payable / Purchases or Expense / Input Tax Account (Input) | Three required account codes, trimmed, ≤ 30. | Credit payable, debit purchases or expense and input tax. | Text max 30 | MD postable account | REQ_IO_A6.24.3 | Developer | REQ_F4116.9.4, REQ_F4116.9.6 |
| REQ_IO_A6.24.3 | Save / Undo Changes (Button) | Version 0 creates, otherwise the saved version; changed=false is a warning; 409 `FI.PURCHASE_MAP.VERSION_CONFLICT` re-reads; 422 `FI.PURCHASE_MAP.ACCOUNT_INVALID` reason per field; 5xx trace ID; network message and Retry. Undo is disabled with "Nothing to undo". | Maintain the map honestly. | Button | GL.PURCHASE_MAP.EDIT | REQ_IO_A6.24.2 | Developer | REQ_F4116.9.5, REQ_F4116.9.6 |
| REQ_IO_A6.24.4 | Company Switch / Leave Guard | Switching company re-reads the new map and drops input, feedback and late save results; leaving with unsaved input asks first. | Never show or save another company's map. | Behaviour | Current company | REQ_IO_A6.24.1 | Developer | REQ_F4116.9.6 |

## Sales Collection Account Map Interface (6.25, WU-FI-005a2f)

Route `/gl/sales-collection-account-map` (menu Finance → Collection accounts, `GL.COLLECTION_MAP.VIEW`; without it the menu is hidden and the route shows 403 without a read). Same layout and behaviour as 6.23 / 6.24 (singleton per company, ADR-123) with two accounts:

| Area | Content |
|---|---|
| Intro | A posted receipt debits the bank (ledger account of the MD fund account) and credits unapplied cash; applying it to invoices debits unapplied cash and credits the AR control account; accounts must exist, be active and have no child accounts. |
| Unconfigured | Yellow alert "not set up — collection receipts and their applications cannot be posted"; editors fill the form, view-only users ask finance. |
| Saved accounts | Unapplied cash / Receivable control: code, MD name (or "not found in master data"), "Inactive" / "Has child accounts" tags, posting-side hint; unusable warning; version and last change. |
| Sales map check | When the read carries `FI.COLLECTION_MAP.RECEIVABLE_DIFFERS_FROM_SALES_MAP`, a yellow alert names the AR control code and the Sales invoice accounts receivable code (allowed, ADR-120). |
| Form (`GL.COLLECTION_MAP.EDIT` only) | Two required codes (≤30, trimmed), the AR code must differ from the unapplied-cash code (trimmed, case-insensitive, refused on screen under the AR field without a request), Save, Undo changes (disabled with "Nothing to undo"). |
| Feedback / errors | As 6.23 with `FI.COLLECTION_MAP.VERSION_CONFLICT` (409 re-read) and `FI.COLLECTION_MAP.ACCOUNT_INVALID` (422 reason per field, including `FI.COLLECTION_MAP.SAME_ACCOUNT`); 5xx trace ID; network message and Retry. |
| Company switch | Re-reads the new company's map; input, feedback and late save results are dropped. |

SRS interface and items (WU-DOC-P1-FI-BOUNDARY-A, 2026-12-19T10:13:32+08:00): restates the delivered behaviour above as DocGen rows; no screen or API changed. Tests FI-COLL-MAP-UI-001～FI-COLL-MAP-REAL-005.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.25 | Sales Collection Account Map Interface | REQ_F4116.1.7, REQ_F4116.1.8, REQ_F4116.1.10 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.25.1 | Saved Accounts (Label) | Unapplied cash and receivable control code, MD name or "not found in master data", inactive / child-account tags, posting-side hint, version and last change; unconfigured and unusable warnings; a receivable code that differs from Sales invoice accounts is a yellow warning naming both codes. | Show which accounts collections post to. | Read-only | GL.COLLECTION_MAP.VIEW | REQ_IO_A6.25.2 | Developer | REQ_F4116.1.7, REQ_F4116.1.8, REQ_F4116.1.10 |
| REQ_IO_A6.25.2 | Unapplied Cash Account (Input) | Required account code, trimmed, ≤ 30. | Credit side of a posted collection receipt. | Text max 30 | MD postable account | REQ_IO_A6.25.4 | Developer | REQ_F4116.1.7, REQ_F4116.1.10 |
| REQ_IO_A6.25.3 | Receivable Control Account (Input) | Required account code, trimmed, ≤ 30, must differ from the unapplied cash account (trimmed, case-insensitive; refused on screen without a request and by the server). | Credit side of a collection write-off. | Text max 30 | MD postable account | REQ_IO_A6.25.4 | Developer | REQ_F4116.1.7, REQ_F4116.1.10 |
| REQ_IO_A6.25.4 | Save / Undo Changes (Button) | Version 0 creates, otherwise the saved version; changed=false is a warning; 409 re-reads; 422 reasons per field; 5xx trace ID; network message and Retry. Undo is disabled with "Nothing to undo". | Maintain the map honestly. | Button | GL.COLLECTION_MAP.EDIT | REQ_IO_A6.25.2–3 | Developer | REQ_F4116.1.8, REQ_F4116.1.10 |

Screenshots: `tests/qa/FI/screenshots/6.25-*` (normal in three languages and both themes; unconfigured, validation (same account), created, unusable, account-invalid, receivable-differs, server error, network error, view-only and view-only-unconfigured in light zh-Hant; unchanged, account-invalid and stale in dark zh-Hant; receivable-differs dark en; `6.25-real-*` against the real API).

## Sales Collection View / Create / Edit Interfaces (6.26–6.28, WU-FI-005c1)

These are the BlueWhale Sales Collection View/Create/Edit interfaces (4.4.1.6.1–3) reserved by WU-FI-005d. Routes: `/ar/sales-collections`, `/ar/sales-collections/new` and `/ar/sales-collections/:id/edit`. Menu: Finance → Sales collections. Permissions: `AR.COLLECTION.VIEW`, `CREATE` and `EDIT` respectively. Without permission the menu is hidden and the route shows 403 without reading data. ADR-131, REQ_F4116.1.13.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.26 | Sales Collection View Interface | REQ_F4116.1.1, REQ_F4116.1.4, REQ_F4116.1.5, REQ_F4116.1.6, REQ_F4116.1.11, REQ_F4116.1.12, REQ_F4116.1.13 |
| 6.27 | Sales Collection Create Interface | REQ_F4116.1.2, REQ_F4116.1.13 |
| 6.28 | Sales Collection Edit Interface | REQ_F4116.1.3, REQ_F4116.1.13 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.26.1 | Keyword (Text) | Searches document number or bank reference. | Find one collection. | Text | ≤50 characters | REQ_IO_A6.26.4 | Developer | REQ_F4116.1.13 |
| REQ_IO_A6.26.2 | Status (Dropdown) | Draft, Pending approval, Rejected, Posted or All. | Separate open work from posted cash. | Dropdown | One status or All | REQ_IO_A6.26.4 | Developer | REQ_F4116.1.13 |
| REQ_IO_A6.26.3 | From / To (Date Picker) | Inclusive collection-date range; a reversed range is refused on screen without a request. | Limit the period. | yyyy-MM-dd | From not after To | REQ_IO_A6.26.4 | Developer | REQ_F4116.1.13 |
| REQ_IO_A6.26.4 | Collection List (Table) | Server-paged number, date, customer, fund account, bank reference, exact amount with base currency, unapplied balance (— until Posted), status tag and state actions; sortable by number, date (default newest first) and amount. Empty, search-empty and load-failed (5xx or network; WU-FI-005c1-LOADFAIL) each show their own text. Customer and fund account columns each have a 15em minimum width so code and Chinese name remain easy to scan. Bank reference retains its 10em minimum width. Amount and unapplied cells never wrap inside a number and keep the amount and currency on one line; when the columns are wider than the page, the table scrolls sideways inside its own container (pagination stays at the left) and the page itself never scrolls sideways (WU-FI-005c1-AMTWRAP, WU-FI-COLL-626-COLUMN-WIDTH). | Review and act on collections. | Table, 10/20/50/100 rows | Current company, live rows | REQ_IO_A6.26.5 | Developer | REQ_F4116.1.13 |
| REQ_IO_A6.26.5 | Row Actions (Button) | Draft: Edit, Submit, Delete. Rejected: Edit, Delete. Pending: Withdraw. Posted: none. Each action needs its own permission, and Delete asks for confirmation first. The result notice names the document. A submit that posts at once states the unapplied cash and that no invoice has been settled. | Move a collection through approval. | Button | State and permission | REQ_IO_A6.26.6 | Developer | REQ_F4116.1.11 |
| REQ_IO_A6.26.6 | Collection Detail (Panel) | Customer, date, fund account, bank reference, amount, unapplied (or "Not posted yet"), journal link (when `GL.JOURNAL.VIEW`), remark, last change and a state hint explaining which actions are allowed. | Read one collection. | Panel | — | — | Developer | REQ_F4116.1.1 |
| REQ_IO_A6.27.1 | Customer (Picker) | MD customer picker; code · name shown. | Choose the payer. | Picker | Approved customer (server) | — | Developer | REQ_F4116.1.2 |
| REQ_IO_A6.27.2 | Collection Date (Date Picker) | Defaults to today on create. | Business date of the receipt. | yyyy-MM-dd | Required | — | Developer | REQ_F4116.1.2 |
| REQ_IO_A6.27.3 | Amount (Text) | Kept as typed text and sent exactly; thousands separators are allowed. | Cash received in base currency. | Decimal | >0, ≤15 integer and 4 decimal digits | — | Developer | REQ_F4116.1.2 |
| REQ_IO_A6.27.4 | Fund Account (Picker) | MD fund account picker (code · name · bank). | Account that received the money. | Picker | Active, base currency (server) | — | Developer | REQ_F4116.1.2 |
| REQ_IO_A6.27.5 | Bank Reference (Text) | Trimmed; unique among live and posted collections. | Identify the bank slip. | Text | 1–50 characters, no control characters | — | Developer | REQ_F4116.1.2 |
| REQ_IO_A6.27.6 | Remark (Text Area) | Optional; blank is saved as empty. | Note. | Text | ≤500 characters | — | Developer | REQ_F4116.1.2 |
| REQ_IO_A6.27.7 | Save Draft (Button) | Validates every field, then saves a Draft and returns to the list with the document number. Errors appear under the fields and focus moves to the first one. | Save without posting. | Button | CREATE / EDIT | REQ_IO_A6.26.4 | Developer | REQ_F4116.1.2, REQ_F4116.1.3 |
| REQ_IO_A6.28.1 | Edit State (Alert) | A Rejected collection shows that saving returns it to Draft. A Pending or Posted one opens read-only with the reason, and Save is disabled with that reason as tooltip. A 409 or status change offers "Reload the latest saved collection". | Prevent edits the API refuses. | Alert | — | REQ_IO_A6.27.7 | Developer | REQ_F4116.1.3 |

Errors: field 400 → reason under the field. 409 `FI.COLLECTION.BANK_REFERENCE_DUPLICATE` → under Bank reference. 422 fund account codes → under Fund account. `MD.CUSTOMER.NOT_FOUND|NOT_APPROVED` → under Customer. 422 `FI.COLLECTION_POSTING.*` on submit → error banner and the row stays Draft. `SYS.NUMBER_RULE.NOT_CONFIGURED` → "No document number rule…". 5xx → trace ID. Network → message; Search retries. On company switch the list reloads, and the form returns to the list.

Screenshots: `tests/qa/FI/screenshots/6.26-*`. The normal list is captured in three languages and both themes. Light zh-Hant captures cover validation, created, posted, duplicate, posting-refused, locked, empty, search-empty, server-error and view-only. Dark captures cover detail (zh-Hans), validation (zh-Hant), posted (en) and network-error (zh-Hant). `6.26-real-*` against the real API (draft, posted, pending; settlement form with no open receivable), WU-FI-005c3b1.

## Collection Settlement View Interface (6.29, WU-FI-005c2b1)

Route `/ar/collection-settlements`. Menu: Finance → Collection settlements. Permission: `AR.SETTLEMENT.VIEW`. Without it the menu is hidden and the route shows 403 without reading data. Row actions need `AR.SETTLEMENT.SUBMIT` (Submit, Withdraw) or `AR.SETTLEMENT.DELETE`; receipt permissions grant nothing. The Create / Edit interface (6.30) follows in WU-FI-005c2b2. ADR-130, ADR-133, REQ_F4116.5.10.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.29 | Collection Settlement View Interface | REQ_F4116.5.1, REQ_F4116.5.4, REQ_F4116.5.5, REQ_F4116.5.6, REQ_F4116.5.7, REQ_F4116.5.8, REQ_F4116.5.10 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.29.1 | Keyword (Text) | Searches the document number. | Find one settlement. | Text | ≤50 characters | REQ_IO_A6.29.4 | Developer | REQ_F4116.5.10 |
| REQ_IO_A6.29.2 | Status (Dropdown) | Draft, Pending approval, Rejected, Posted or All. | Separate open work from posted settlements. | Dropdown | One status or All | REQ_IO_A6.29.4 | Developer | REQ_F4116.5.10 |
| REQ_IO_A6.29.3 | From / To (Date Picker) | Inclusive settlement-date range. A reversed range is refused on screen without a request. | Limit the period. | yyyy-MM-dd | From not after To | REQ_IO_A6.29.4 | Developer | REQ_F4116.5.10 |
| REQ_IO_A6.29.4 | Settlement List (Table) | Server-paged number, date, customer, collection number (`#id` when missing), line count, exact amount applied with base currency, status tag and state actions. Sortable by number, date (newest first by default) and amount. Customer has a 15em minimum column width; amount and currency stay on one line. A wide table scrolls horizontally within the list while the page stays within the viewport. Empty, search-empty and load-failed each show their own text. | Review and act on settlements. | Table, 10/20/50/100 rows | Current company, live rows | REQ_IO_A6.29.5 | Developer | REQ_F4116.5.10 |
| REQ_IO_A6.29.5 | Row Actions (Button) | Draft: Submit, Delete. Pending: Withdraw. Rejected: Delete. Posted: none. Delete asks for confirmation first. The result notice names the document. A submit that posts at once states the amount applied, the receivable count and the collection's unapplied cash left. A submit that leaves it Pending shows an info notice; the next list or detail read that finds it decided replaces that notice: Posted names the journal, the amount applied and the collection's unapplied cash left; Rejected is a warning; withdrawn says it is a draft again (ADR-279). A refused submit lists "Line n (receivable #id): reason" for every bad line under the error banner. | Move a settlement through approval. | Button | State and permission | REQ_IO_A6.29.6 | Developer | REQ_F4116.5.10 |
| REQ_IO_A6.29.6 | Settlement Detail (Panel) | Customer, date, collection number, the collection's unapplied cash now (or "Collection not posted"), amount applied, remark, last change, a state hint, and the GL journal once Posted, an allocation-lines table (line, receivable shown by its sales invoice number — `#id` only when SD has no number —, amount applied, open now) with a note that the open amount is re-checked at posting. | Read one settlement. | Panel | — | — | Developer | REQ_F4116.5.1, REQ_F4116.5.4 |

Errors: 409 `COMMON.CONCURRENCY.CONFLICT` → banner, and the list is re-read. 422 `FI.COLLECTION.SETTLEMENT_INVALID_STATUS` → banner, and the current status is shown. 422 `FI.COLLECTION_WRITEOFF.*` → banner, plus line reasons when `lineErrors` is present; the row stays Draft. 404 `FI.COLLECTION.SETTLEMENT_NOT_FOUND` on detail → banner and list re-read. 5xx → trace ID, and the table says the list could not be loaded. Network → message; Search retries. A company switch reloads the list and closes the detail.

Screenshots: `tests/qa/FI/screenshots/6.29-*`. The normal list is captured in three languages and both themes. Light zh-Hant captures cover line errors, posted, conflict, empty, search-empty, server error and view-only. Dark captures cover detail (zh-Hans), line errors (zh-Hant), posted (en) and network error (zh-Hant).

From WU-FI-005c2b2 the list header has **New settlement** (`AR.SETTLEMENT.CREATE`) and Draft / Rejected rows have **Edit** (`AR.SETTLEMENT.EDIT`); the Draft and Rejected state hints say the settlement can be edited.

## Collection Settlement Create / Edit Interface (6.30, WU-FI-005c2b2)

Routes `/ar/collection-settlements/new` (`AR.SETTLEMENT.CREATE`) and `/ar/collection-settlements/:id/edit` (`AR.SETTLEMENT.EDIT`); without the permission the route shows 403. Leaving with unsaved changes asks first; a company switch returns to the list. ADR-134, BR-FI-163, REQ_F4116.5.11.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.30 | Collection Settlement Create / Edit Interface | REQ_F4116.5.2, REQ_F4116.5.3, REQ_F4116.5.8, REQ_F4116.5.9, REQ_F4116.5.11 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.30.1 | Collection (Select) | Opens a picker of posted collections (number, customer, date, unapplied cash). Shows the chosen number and its customer. Choosing another customer's collection removes the chosen lines. | Choose the cash to apply. | Picker | Posted collections of the current company | REQ_IO_A6.30.3, REQ_IO_A6.30.5 | Developer | REQ_F4116.5.11 |
| REQ_IO_A6.30.2 | Settlement Date (Date Picker) | Defaults to today, moved to the collection date if earlier. Receivables posted after it are not offered. | Set the date the settlement posts on. | yyyy-MM-dd | Not before the collection date | REQ_IO_A6.30.3 | Developer | REQ_F4116.5.11 |
| REQ_IO_A6.30.3 | Add Receivables (Button) | Multi-select picker of the customer's open receivables posted on or before the date (SD invoice number when available, otherwise receivable #; source, posted on, open amount). Disabled with a reason until a collection is chosen. | Choose what the cash pays. | Button | — | REQ_IO_A6.30.4 | Developer | REQ_F4116.5.9 |
| REQ_IO_A6.30.4 | Allocation Lines (Table) | SD invoice number when available, otherwise receivable #id and source type/ID; posted on, open now, amount applied (input, prefilled with the open amount capped by unapplied cash left), Remove. Saved lines retain their source and posting date when reopened. Each line and its accessible controls use the same document label; refusals show their reason (screen check, 400 or 422). | Type the amount per receivable. | Table, 1–1000 lines; amount Number, ≤15 integer digits, ≤4 decimals | > 0 and ≤ open amount | REQ_IO_A6.30.5 | Developer | REQ_F4116.5.11 |
| REQ_IO_A6.30.5 | Totals (Label) | Total to apply, collection unapplied now, unapplied left after posting (red when negative), exact to 4 decimals. | See that the total fits the cash. | Number | Total ≤ unapplied cash | — | Developer | REQ_F4116.5.11 |
| REQ_IO_A6.30.6 | Remark (Text Area) | Optional note. | Explain the settlement. | Text | ≤500 characters | — | Developer | REQ_F4116.5.11 |
| REQ_IO_A6.30.7 | Save Draft (Button) | Saves a Draft and returns to the list, which says the draft was saved with its amount and line count and that nothing is applied until it is approved and posted. Disabled with the reason for Pending / Posted settlements. | Keep the allocation for approval. | Button | Draft or Rejected | REQ_IO_A6.29.4 | Developer | REQ_F4116.5.11 |

Errors: screen checks stop the save without a request and focus the first problem. 400 → reasons on the fields / lines named. 422 `ALLOCATION_INVALID` → banner, reason on each refused line, and "Open now" re-read. 422 `RECEIPT_*` → banner and reason under the collection. 409 / `SETTLEMENT_INVALID_STATUS` / `SETTLEMENT_NOT_FOUND` → banner and a reload button. 5xx → trace ID. Pending and Posted open read-only with the reason; the draft-saving hint is hidden in read-only mode.

Screenshots: `tests/qa/FI/screenshots/6.30-*`: normal in three languages (light and dark for en and zh-Hans, light zh-Hant), validation in zh-Hant light and en light/dark, line issues (light and dark), server line errors (light and dark), server 500 in en light/dark, conflict, locked and created (list notice), zh-Hant.

## Planned interfaces

WU-FI-000d creates no page and allocates no REQ_IO_A ID. WU-FI-001c defined the actual Credit Limit View/Create/Edit interfaces, fields, three-language strings, disabled reasons, empty/error states and light/dark screenshots after the API is working. A preview must display its evaluation date and advisory status without a save-success message. The BlueWhale Accounting interface numbers 4.4.1.6.1–16 remain reserved for their original collection and payment functions.

WU-FI-002d adds no UI or REQ_IO_A ID. Its FI trace is interface 6.31 below; SD invoice/return screens remain SD-owned.

## Sales Receivable Source View Interface (6.31, WU-FI-002c2)

Route `/ar/sales-sources`; Finance menu; `AR.SALES_SOURCE.VIEW` for route and every read. Applied filters, page, page size, sort and `source=<FI source ID>` are shareable URL parameters; reload restores them, invalid values use defaults, and a page past the result returns to page 1. Company switch clears filters, page and detail. Data is read-only, so no success or posting message is shown. REQ_F4116.8.3.

URL restoration screenshots: `tests/qa/FI/screenshots/6.31-url-restored-light-zh-Hant.png` and `6.31-url-restored-dark-zh-Hant.png` (inspected 2026-12-03).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.31 | Sales Receivable Source View Interface | REQ_F4116.8.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.31.1 | Source Type (Dropdown) | All, invoice, return. | Limit history. | Dropdown | Invoice or Return | REQ_IO_A6.31.5 | Developer | REQ_F4116.8.3 |
| REQ_IO_A6.31.2 | Customer ID (Input) | Positive whole ID; blank means all. | Limit history to a customer. | Number | 1–JavaScript safe integer max | REQ_IO_A6.31.5 | Developer | REQ_F4116.8.3 |
| REQ_IO_A6.31.3 | From / To (Date Picker) | Inclusive business dates; reverse range is refused before a request. | Limit period. | yyyy-MM-dd | From ≤ To | REQ_IO_A6.31.5 | Developer | REQ_F4116.8.3 |
| REQ_IO_A6.31.4 | Source Key (Input, Button) | Type and positive SD source ID lookup; missing committed FI source is explicit. | Resolve a posting after timeout. | Positive integer | Invoice or Return, 1–JavaScript safe integer max | REQ_IO_A6.31.6 | Developer | REQ_F4116.8.3 |

## Purchase Payable Source View Interface (6.33, WU-FI-003c2)

Route `/ap/purchase-sources`; Finance menu item "Purchase payable sources" shown only with `AP.PURCHASE_SOURCE.VIEW`, which also guards the route and every read (FINANCE, MANAGER, VIEWER). Company switch clears filters, page, detail and lookup before reloading. Submitted filters, page, size, sort and opened FI `source` are kept in the URL; an invalid value falls back to the default, and an out-of-range page reloads page 1. The source ID is a link that supports a new tab. The page is read-only: no write, toast or posting action; PUR screen 4.19 owns MATCH/POST. Amounts are exact decimal text with grouping (en-US), original currency beside base currency; the exchange rate drops trailing zeros. REQ_F4116.9.3.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.33 | Purchase Payable Source View Interface | REQ_F4116.9.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.33.1 | Supplier ID (Input) | Positive whole ID; blank means all. Invalid input is refused before a request. | Limit history to a supplier. | Number | 1–JavaScript safe integer max | REQ_IO_A6.33.5 | Developer | REQ_F4116.9.3 |
| REQ_IO_A6.33.2 | Purchase Invoice ID (Input) | Positive whole PUR invoice ID (`sourceId`); blank means all. | Find one invoice's posting. | Number | 1–JavaScript safe integer max | REQ_IO_A6.33.5 | Developer | REQ_F4116.9.3 |
| REQ_IO_A6.33.3 | From / To (Date Picker), Open Payables Only (Checkbox) | Inclusive business dates (reverse range refused locally); checkbox sends `openOnly=true` to keep payables with an open base amount. | Limit period and unpaid items. | yyyy-MM-dd; boolean | From ≤ To | REQ_IO_A6.33.5 | Developer | REQ_F4116.9.3 |
| REQ_IO_A6.33.4 | Purchase Invoice Key (Input, Button) | Permanent key lookup `by-key/PurchaseInvoice/{id}` after a POST timeout; an unposted or other-company invoice says it may not be posted yet. | Recover a posting result. | Positive integer | 1–JavaScript safe integer max | REQ_IO_A6.33.6 | Developer | REQ_F4116.9.3 |
| REQ_IO_A6.33.5 | Committed Sources (Table) | Server paging (10/20/50/100) and FI ID / business date sort (default date descending); FI ID, PUR invoice ID, supplier, date, gross + currency, base gross, payable ID, base open and journal ID. Submitted filters and paging are shareable via URL; invalid values use defaults and a page past the result returns to page 1. A row without payable shows "Payable missing" and "—", never 0. Empty, no-match and failed loads have distinct text. | Browse and share committed history. | Table | Current company | REQ_IO_A6.33.6 | Developer | REQ_F4116.9.3 |
| REQ_IO_A6.33.6 | Source Detail (Panel) | Title "Purchase invoice #id", Unpaid / Fully paid tag (base open = 0), FI ID, version, supplier, date, net/tax/gross, rate, base net/tax/gross, GL journal; payable section with ID, posting date, original/open in document and base currency. Opening or closing updates the FI `source` URL parameter; a shared link restores that detail. 404, 500 `FI.PURCHASE_SOURCE.INCONSISTENT_STATE` (with trace ID), network and timeout give a translated reason and retry of the same read. | Trace and share what FI committed. | Panel | One committed source | — | Developer | REQ_F4116.9.3 |

Screenshots: `tests/qa/FI/screenshots/6.33-*` (33): normal in three languages and both themes, fully paid, empty, no results, invalid, missing key, payable missing/inconsistent, 500, offline, timeout, forbidden, real SQL/API detail and missing key, plus four URL-restored query/detail captures.
| REQ_IO_A6.31.5 | Committed Sources (Table) | Server paging and date/ID sort; type, SD source ID, FI ID, customer, date, original gross/base gross, open base and journal ID. Applied filters and page state are restored from the URL; invalid URL values use defaults, a page past the last result returns to page 1. Empty and failed loads have distinct text. | Browse and share committed history. | Table | Current company | REQ_IO_A6.31.6 | Developer | REQ_F4116.8.3 |
| REQ_IO_A6.31.6 | Source Detail (Panel) | Exact net/tax/gross, exchange rate, receivable/open, GL journal and invoice/return credit allocations with the original SD invoice source key and invoice line. Opening or closing a detail updates the `source` URL parameter; a shared link restores the same FI source. Missing/failed detail gives an error and retry. | Trace and share what FI committed. | Panel | One committed source | — | Developer | REQ_F4116.8.3 |

WU-FI-003d adds no UI or REQ_IO_A ID. A future Purchase Payable Source View Interface will display the immutable PUR invoice, supplier, saved original/base amount components, AP original/open balance and GL journal reference. It must distinguish missing, failed, committed and unchanged replay without a false success toast; access and empty/error states use three languages and light/dark themes. The actual interface is 6.33 above (WU-FI-003c2). The matching and POST screen remains PUR-owned.

WU-FI-004d adds no page or REQ_IO_A ID. The planned Journal View Interface shows immutable source, period, account snapshots, debit and credit totals, with company and permission scope. The planned Accounting Period View/Edit Interface shows inclusive dates, Open/Closed state, version and why a period cannot be changed. Three-language light/dark states must cover normal, empty, search-empty, denied, validation, success, unchanged replay, server error and timeout. Actual interface numbers, fields, translations and screenshots belong to WU-FI-004c after the SQL/HTTP contract is working; upstream SD/PUR screens own their posting actions.

WU-FI-005d reserves the baseline Sales Collection View/Create/Edit Interfaces (4.4.1.6.1–3) and Collection Write-off View/Create Interfaces (4.4.1.6.13–14); edit may share create layout but remains a distinct documented state. Receipt pages show company/customer, business date, bank reference, currency, original/allocated/unapplied amount, state and source/journal link. Settlement pages show one receipt, ordered invoice allocations, each open balance, remaining unapplied total and per-row validation reason. Approve is unavailable until SYS permits it; disabled actions explain state/permission. Three-language light/dark screens distinguish normal, empty, search-empty, validation, 403/404/409/422/500, timeout, committed success and unchanged replay. A receipt approval must say unapplied cash was posted; it must not claim an invoice was paid. Actual REQ_IO_A IDs, UI fields and screenshots belong to WU-FI-005c after working SQL/HTTP. This design unit adds no page.

WU-FI-006d reserves Purchase Payment View/Create/Edit Interfaces (4.4.1.6.7–9) and Payment Write-off View/Create Interfaces (4.4.1.6.15–16); edit is a distinct documented state. Payment pages show company/supplier, saved date, bank reference, base currency, original/allocated/unapplied amount, state and journal link. Settlement pages show one Posted payment, ordered FI payable allocations, each current open balance, remaining unapplied payment and row-specific rejection reason. A payment approval says unapplied payment was posted and does not claim AP was settled. A zero-change replay is a warning, while a committed settlement displays the actual decrease in open AP. Disabled actions explain state or permission. Three-language light/dark normal, empty, search-empty, validation, 403/404/409/422/500, timeout and partial-use states must match fresh saved data. REQ_IO_A IDs, actual fields and screenshots belong to WU-FI-006c after SQL/HTTP implementation. This design unit adds no page.

WU-FI-007d reserves Other Collection View/Create/Edit Interfaces (4.4.1.6.4–6). The planned list/detail shows income category, payer description, bank/reference, state, saved base amount and journal, with a visible “non-AR income” label. The form accepts only FI-owned Draft fields; it offers no invoice selector or client account override. Pending/Posted controls explain their disabled state. Successful final approval says income was posted; unchanged replay warns of zero change; timeout requests a fresh read before any claim of success. Empty, search-empty, denied, field validation, server error and traceId states require three languages and light/dark review. Actual field-level REQ_IO_A IDs, translations and screenshots belong to WU-FI-007c after SQL/HTTP implementation. No page is delivered here.

## Other Collection View Interface (6.4, WU-FI-007c1)

Route `/ar/other-collections` is guarded by `AR.OTHER_COLLECTION.VIEW`; the Finance menu entry appears only with that permission. The page is a company-scoped read-only list at this stage and mirrors the Other Payment View Interface (6.10). It calls `/api/v1/ar/other-collections` for saved rows and, only for a user with `GL.OTHER_COLLECTION_MAP.VIEW`, `/api/v1/gl/other-collection-account-map` for current income-account mapping state. It never calls a write endpoint. The hint states the row is non-AR income: no sales invoice is settled, no receivable is created and no unapplied amount remains. A missing mapping, inactive income category or unusable (non-Revenue) account names the reason; a user without mapping permission sees an access explanation, never a false missing-mapping claim; a failed map read says the setup is unavailable. Base amount is parsed as exact decimal text. Search has keyword, status and inclusive date range; reversed dates are rejected before an API call. WU-FI-007c5: the submitted keyword, status, from, to, page, page size and sort, the open saved collection (`collection=<id>`) and the open income account panel (`map=1`, only with map VIEW) live in the URL (replaceUrl, defaults omitted) and are restored on reload, Back and shared links; invalid values fall back silently, a link past the last page re-reads page 1, and a company switch clears filters, page, the editor and the panel (sort and page size stay). Normal, empty, filtered empty, invalid range, 500 with traceId and retry were captured in three languages and both themes (`tests/qa/FI/screenshots/6.4-*`). The payer column keeps at least 15em in the horizontally scrollable table, so a short English payer remains on one line while long user text can wrap with the full text in a tooltip; the page itself has no horizontal overflow. Create/Edit interfaces 6.5–6 were delivered in WU-FI-007c2 and map maintenance 6.35 in WU-FI-007c3; URL state and the deep link were delivered in WU-FI-007c5 (`6.4-url-restored-*`, `6.4-collection-open-*`).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.4 | Other Collection View Interface | REQ_F4116.2.1, REQ_F4116.2.7 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.4.1 | Keyword (Input) | Filters by saved document number, payer or deposit reference. | Find a collection. | Text, max 50 | Current company | REQ_IO_A6.4.5 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.4.2 | Status (Dropdown) | Filters Draft, Pending, Rejected or Posted. | Find a workflow state. | Enum | One or All | REQ_IO_A6.4.5 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.4.3 | From (Date Picker) | Inclusive business start date. | Bound the list. | yyyy-MM-dd | Valid date | REQ_IO_A6.4.5 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.4.4 | To (Date Picker) | Inclusive business end date; reversed range shows a field error without calling the API. | Bound the list. | yyyy-MM-dd | Valid date not before From | REQ_IO_A6.4.5 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.4.5 | Search / Reset (Button) | Submits filters or clears them; server paging and single-field sort (document no., business date, amount) remain active. Submitted filters, page, page size, sort and the map panel state are kept in the URL and restored (WU-FI-007c5). Changing company resets filters and page. | Read saved rows. | Action | VIEW permission | REQ_IO_A6.4.1–4 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.4.6 | Collection List (Table) | Shows document, date, payer, income category, fund account, deposit reference, exact base amount, saved state and journal. Explains horizontal scroll on narrow screens; pagination stays visible. The document number is a real link to `collection=<id>`: plain click opens the inline editor, modified or middle click uses browser navigation; the open saved collection survives reload and shared links (WU-FI-007c5). | Inspect company income without implying AR settlement. | Paged table | 1–100 per page | REQ_IO_A6.4.7 | Developer | REQ_F4116.2.1 |
| REQ_IO_A6.4.7 | Income Account Setup (Label) | Shows ready, missing, inactive category, unusable account, unavailable or inaccessible state from FI/MD contracts. | Explain posting readiness without guessing. | Text | Mapping VIEW permission | REQ_IO_A6.4.6 | Developer | REQ_F4116.2.7 |
| REQ_IO_A6.4.8 | Feedback (Label) | Distinguishes empty, filtered empty, invalid range and failed read; 500 shows traceId and retry. | Explain read result. | Text | Current query | REQ_IO_A6.4.5 | Developer | REQ_F4116.2.1 |

## Other Collection Create / Edit Interfaces (6.5 / 6.6, WU-FI-007c2)

Inline editor on `/ar/other-collections` (route also guarded by `unsavedChangesGuard`). "Add collection" needs `AR.OTHER_COLLECTION.CREATE`; the document number in each row opens the saved collection (a link to `collection=<id>` since WU-FI-007c5). Opening another row or Add with unsaved input asks first; a company switch closes the editor. Mirrors 6.11/6.12 with income wording; it never names a customer, invoice, receivable or unapplied amount (BR-FI-055).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.5 | Other Collection Create Interface | REQ_F4116.2.2 |
| 6.6 | Other Collection Edit Interface | REQ_F4116.2.3, REQ_F4116.2.4, REQ_F4116.2.6 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.5.1 | Add Collection (Button) | Opens a blank editor above the list. | Start a Draft. | Button | CREATE permission | REQ_IO_A6.4.6 | Developer | REQ_F4116.2.2 |
| REQ_IO_A6.5.2 | Payer / Income Category / Fund Account (Input, Dropdown) | Required payer (1–200, no control characters), active **Income** category (MD list filtered `direction=Income`) and active fund account; searchable, paged MD choices. | Identify income and receiving account. | Text and selectors | Active MD rows | REQ_IO_A6.5.5 | Developer | REQ_F4116.2.2 |
| REQ_IO_A6.5.3 | Deposit Reference / Business Date / Base Amount (Input, Date Picker) | Required reference (1–50, unique per fund account), real date and exact positive decimal(19,4) base amount sent as decimal text; invalid values show errors next to the field. | Prevent double entry and rounding. | Text, yyyy-MM-dd, decimal text | ≤ 999,999,999,999,999.9999 | REQ_IO_A6.5.5 | Developer | REQ_F4116.2.2 |
| REQ_IO_A6.5.4 | Remark (Input) | Optional, at most 500 characters. | Explain the income. | Text | 0–500 | REQ_IO_A6.5.5 | Developer | REQ_F4116.2.2 |
| REQ_IO_A6.5.5 | Save (Button) | Creates one Draft. Client preflight blocks the request and focuses the first bad field; 400 marks the named fields; 409 duplicate reference marks the reference field; 409/422/500 keep the input and show a translated reason (500 with traceId). On success re-reads the saved detail and the list. | Save without losing precision. | Button | — | REQ_IO_A6.6.1 | Developer | REQ_F4116.2.2 |
| REQ_IO_A6.6.1 | Detail / Status / Journal (Label) | Server-saved document number, status, exact amount, payer, category, fund account, reference, date, remark and Posted journal `#id`; Pending/Approved/Posted show a read-only hint. | Confirm committed state. | Read-only | — | — | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.6.2 | Edit / Save / Cancel (Button) | `AR.OTHER_COLLECTION.EDIT`, Draft/Rejected only, bound to the held version; cancel, close, reload and route leave warn before discarding input. Stale version 409 offers "Reload collection". | Revise without silent overwrite. | Button | Draft or Rejected | REQ_IO_A6.6.1 | Developer | REQ_F4116.2.3 |
| REQ_IO_A6.6.3 | Submit / Withdraw (Button) | `AR.OTHER_COLLECTION.SUBMIT`; submit Draft/Rejected, withdraw Pending. The notice follows the returned status: Pending says nothing is posted yet; Posted/Approved (zero-step workflow) says approved and posted. A 422 (e.g. missing income mapping) never shows success and keeps the status. | Move through SYS approval. | Button | State and permission | REQ_IO_A6.6.1 | Developer | REQ_F4116.2.4 |
| REQ_IO_A6.6.4 | Delete (Button) | `AR.OTHER_COLLECTION.DELETE`, Draft/Rejected only, after confirmation; the list then says the document number stays used and the deposit reference is free again. | Soft-delete an unposted collection. | Button | Draft or Rejected | REQ_IO_A6.4.6 | Developer | REQ_F4116.2.6 |

## Other Collection Income Account Maintenance Interface (6.35, WU-FI-007c3)

Panel on `/ar/other-collections`, opened by the header button "Income accounts" (`aria-expanded`), shown only with `GL.OTHER_COLLECTION_MAP.VIEW`; changes need `GL.OTHER_COLLECTION_MAP.EDIT` (without it the panel says it is view-only and shows no row action). It reuses the page's map read (`GET /api/v1/gl/other-collection-account-map`) and, after a committed save, a stale 409 or a deleted category 404, re-reads the list and the map so the 6.4 "Income account setup" column follows the saved account. A company switch closes the panel. Mirrors 6.32 with income wording and field-level reasons. Screenshots: `tests/qa/FI/screenshots/6.35-*` (17).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.35 | Other Collection Income Account Maintenance Interface | REQ_F4116.2.7 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.35.1 | Income Category Map List (Table) | One row per MD income category of the company (inactive and unconfigured included): category, mapped income account `code · name` or "—", readiness (ready, missing, inactive category, account unusable/not revenue). Loading, empty ("add income categories in master data") and failed read (with trace ID and retry) are distinct. | Find missing or invalid income setup. | Table | GL.OTHER_COLLECTION_MAP.VIEW | REQ_IO_A6.4.7 | Developer | REQ_F4116.2.7 |
| REQ_IO_A6.35.2 | Set Up / Edit (Button) | "Set up" for an unconfigured row, "Edit" otherwise; accessible name adds the category. Opens a one-row form below the table with the row version and focuses the code. | Choose one category to change. | Button | GL.OTHER_COLLECTION_MAP.EDIT | REQ_IO_A6.35.3 | Developer | REQ_F4116.2.7 |
| REQ_IO_A6.35.3 | Income Account Code (Input) | Trimmed, 1–30 characters (checked before the request). 400 on the code and 422 `ACCOUNT_INVALID` show the reason under the field (not found, inactive, has child accounts, not a revenue account, other) and keep the input; editing clears it. | Configure the posting credit account. | Text, max 30 | Lowest-level active Revenue account | REQ_IO_A6.35.4 | Developer | REQ_F4116.2.7 |
| REQ_IO_A6.35.4 | Save / Cancel / Result (Button, Label) | Save is disabled with a spinner while sending (one request). `changed=true` → success naming category and saved account code; `changed=false` → warning "No change: … already uses …" (version kept). 409 closes the form, says another user changed the mapping and re-reads; 404 category deleted likewise; 403/500/network keep the input with a translated reason (500 with trace ID). Posted collections keep their posted account. | Report the actual write result. | Button and status | One row per request | REQ_IO_A6.35.1–3 | Developer | REQ_F4116.2.7 |

WU-FI-008d reserved Other Payment View/Create/Edit Interfaces (4.4.1.6.10–12). WU-FI-008c1 delivered the list; WU-FI-008c2 delivered the inline create/edit/detail panel and 6.32 expense account mapping panel. The list/detail show expense category, payee description, bank/reference, state, exact base amount and journal with a clear non-AP expense label. The form has no purchase-invoice selector or client account override. Pending/Posted fields are read-only. Final approval and Posted journal are read from the server; the UI never claims AP settlement. An unchanged mapping uses warning feedback. Full true API/SQL assertion and module UX QA remain 008c3/008c4.

## Purchase Payment View / Create / Edit Interfaces (6.7–6.9, WU-FI-006c1)

Route `/ap/purchase-payments` (menu Finance → Purchase payments, `AP.PAYMENT.VIEW`; without it the menu is hidden and the route shows 403). The page reads `/api/v1/ap/purchase-payments`; a user with `GL.PAYMENT_MAP.VIEW` also reads `/api/v1/gl/purchase-payment-account-map` and sees a warning when the map is missing, unusable or unreadable (no guess without that permission). A fixed hint says posting records an unapplied payment and AP is reduced only when a payment write-off is approved. Amounts are exact decimal text. Create and Edit/Detail are inline under the list, like other payments (6.11/6.12). Screenshots: `tests/qa/FI/screenshots/6.7-*`, `6.8-*`, `6.9-*`.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.7 | Purchase Payment View Interface | REQ_F4116.3.1 |
| 6.8 | Purchase Payment Create Interface | REQ_F4116.3.2 |
| 6.9 | Purchase Payment Edit Interface | REQ_F4116.3.3, REQ_F4116.3.4, REQ_F4116.3.5, REQ_F4116.3.6 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.7.1 | Keyword / Status / From / To (Input, Dropdown, Date Picker) | Keyword matches document number or withdrawal reference; status Draft, Pending, Rejected or Posted; inclusive business dates, a reversed range is refused before a request. | Find a payment. | Text max 50, enum, yyyy-MM-dd | Current company | REQ_IO_A6.7.3 | Developer | REQ_F4116.3.1 |
| REQ_IO_A6.7.2 | Unapplied Only (Checkbox) | Lists only Posted payments with a committed unapplied amount above zero. | Find payments that can still be applied. | Boolean | On/off | REQ_IO_A6.7.3 | Developer | REQ_F4116.3.1 |
| REQ_IO_A6.7.3 | Search / Reset (Button) | Submits or clears filters; paging and single-field sort stay server-side. Applied filters, page, size, sort and the open payment are kept in the URL and restored on reload or a shared link; invalid values fall back to defaults; a company switch clears filters. | Read and share a query. | Action | VIEW permission | REQ_IO_A6.7.1–2 | Developer | REQ_F4116.3.1 |
| REQ_IO_A6.7.4 | Payment List (Table) | Document number (link to the inline detail), date, supplier, fund account, payment amount, unapplied amount (Posted only; otherwise "Not posted"), status, GL journal and withdrawal reference. At 1280px, keep supplier and fund account names readable and both amounts in the initial view; scroll within the table for later columns without widening the page. | Inspect payments without implying AP settlement. | Paged table | 1–100 per page | REQ_IO_A6.9.1 | Developer | REQ_F4116.3.1 |
| REQ_IO_A6.7.5 | Payment Account Warning (Label) | Yellow warning when the payment account map is not set up, has an unusable account or cannot be read; link to Payment accounts (6.34). | Explain why approval would fail to post. | Text | GL.PAYMENT_MAP.VIEW | REQ_IO_A6.34.1 | Developer | REQ_F4116.3.8 |
| REQ_IO_A6.7.6 | Feedback (Label) | Distinguishes empty, filtered empty, invalid range and failed read; 500 shows trace ID and Retry. | Explain the read result. | Text | Current query | REQ_IO_A6.7.3 | Developer | REQ_F4116.3.1 |
| REQ_IO_A6.8.1 | Add Payment (Button) | Opens a blank inline editor while the list stays visible. | Start a Draft. | Button | AP.PAYMENT.CREATE | REQ_IO_A6.7.4 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.8.2 | Supplier / Fund Account (Dropdown) | Searchable paged MD choices; only active Approved suppliers and active fund accounts are offered; the base-currency rule is stated above the form. | Identify payee and payment source. | Selectors | Current company | REQ_IO_A6.8.4 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.8.3 | Withdrawal Reference / Business Date / Amount / Remark (Input, Date Picker) | Reference 1–50 without control characters; real date; positive amount up to 15 integer and 4 decimal digits kept as exact text; remark ≤ 500. Errors are shown next to each field. | Prevent duplicate withdrawals and amount loss. | Text, yyyy-MM-dd, decimal text | As stated | REQ_IO_A6.8.4 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.8.4 | Save (Button) | Creates one Draft; 400 marks and focuses the field; 409 duplicate reference marks the reference; 422 supplier/fund/currency/number-rule reasons are named; input is kept. After success the saved detail and list are re-read. | Save a Draft. | Button | AP.PAYMENT.CREATE | REQ_IO_A6.8.2–3 | Developer | REQ_F4116.3.2 |
| REQ_IO_A6.9.1 | Saved Detail (Label) | Server-saved document number, status, amount, supplier, fund account, reference, date and remark; Pending/Posted say fields cannot be edited or deleted. | Confirm committed state. | Read-only | AP.PAYMENT.VIEW | REQ_IO_A6.7.4 | Developer | REQ_F4116.3.1 |
| REQ_IO_A6.9.2 | Edit / Save / Cancel (Button) | Version-bound replacement in Draft/Rejected only; warns before discarding changes and on route leave; 409 version conflict keeps input and offers Reload. | Revise without silent overwrite. | Button | AP.PAYMENT.EDIT | REQ_IO_A6.9.1 | Developer | REQ_F4116.3.3 |
| REQ_IO_A6.9.3 | Submit / Withdraw (Button) | Submit Draft/Rejected, withdraw Pending, with the held version. Pending says nothing is posted yet; a zero-step Posted result says it was posted as an unapplied payment and AP is unchanged until a write-off is approved; a posting rejection (missing map, account, period) names the reason and nothing is saved. | Control SYS approval. | Button | AP.PAYMENT.SUBMIT | REQ_IO_A6.9.1 | Developer | REQ_F4116.3.4, REQ_F4116.3.5 |
| REQ_IO_A6.9.4 | Delete (Button) | Draft/Rejected only, after a confirmation that the number stays used and the reference is released; the list then confirms the deleted number. | Soft-delete an unposted payment. | Button | AP.PAYMENT.DELETE | REQ_IO_A6.9.1 | Developer | REQ_F4116.3.6 |
| REQ_IO_A6.9.5 | Unapplied Amount / GL Journal (Label) | Detail shows the committed unapplied amount (Posted; otherwise "Not posted") and the payment posting journal (#ID; otherwise "—") from the same posting source as the list, refreshed after submit and after a write-off. (WU-FI-006c4) | Know how much of the payment is still available for write-off without returning to the list. | Read-only | AP.PAYMENT.VIEW | REQ_IO_A6.7.4 | Developer | REQ_F4116.3.1 |

## Purchase Payment Account Map Interface (6.34, WU-FI-006c1)

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.34 | Purchase Payment Account Map Interface | REQ_F4116.3.7, REQ_F4116.3.8 |

Route `/gl/purchase-payment-account-map` (menu Finance → Payment accounts, `GL.PAYMENT_MAP.VIEW`; the form needs `GL.PAYMENT_MAP.EDIT`). Same layout and behaviour as 6.25 (singleton per company, ADR-254) with the unapplied payment clearing account and the payable control account. An AP code that differs from Purchase invoice accounts is a yellow warning naming both codes (`FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP`). Errors: `FI.PAYMENT_MAP.VERSION_CONFLICT` (409, re-read), `FI.PAYMENT_MAP.ACCOUNT_INVALID` (422 reason per field, including `FI.PAYMENT_MAP.SAME_ACCOUNT`). Screenshots: `tests/qa/FI/screenshots/6.34-*`.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.34.1 | Saved Accounts (Label) | Code, MD name or "not found", inactive / child-account tags, posting-side hint, version and last change; unconfigured and unusable warnings. | Show which accounts payments post to. | Read-only | GL.PAYMENT_MAP.VIEW | REQ_IO_A6.34.2 | Developer | REQ_F4116.3.8 |
| REQ_IO_A6.34.2 | Unapplied Payment Account (Input) | Required account code, trimmed, ≤ 30. | Debit side of a posted payment. | Text max 30 | MD postable account | REQ_IO_A6.34.4 | Developer | REQ_F4116.3.8 |
| REQ_IO_A6.34.3 | Payable Control Account (Input) | Required account code, trimmed, ≤ 30, must differ from the unapplied payment account (checked on screen and by the server). | Debit side of a payment write-off. | Text max 30 | MD postable account | REQ_IO_A6.34.4 | Developer | REQ_F4116.3.8 |
| REQ_IO_A6.34.4 | Save / Undo Changes (Button) | Version 0 creates, otherwise the saved version; changed=false is a warning; 409 re-reads; 422 reasons per field; 5xx trace ID. Undo is disabled with "Nothing to undo". | Maintain the map honestly. | Button | GL.PAYMENT_MAP.EDIT | REQ_IO_A6.34.2–3 | Developer | REQ_F4116.3.8 |

## Payment Write-off View Interface (6.15, WU-FI-006c2)

Route `/ap/payment-settlements`. Menu: Finance → Payment write-offs. Permission `AP.SETTLEMENT.VIEW`; New needs `AP.SETTLEMENT.CREATE`, Edit `AP.SETTLEMENT.EDIT`, Submit/Withdraw `AP.SETTLEMENT.SUBMIT`, Delete `AP.SETTLEMENT.DELETE` (ADR-257). Same layout as 6.29.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.15 | Payment Write-off View Interface | REQ_F4116.6.1, REQ_F4116.6.2, REQ_F4116.6.4, REQ_F4116.6.5, REQ_F4116.6.6 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.15.1 | Keyword / Status / From / To (Input, Dropdown, Date Picker) | Keyword matches the write-off or payment number; status Draft, Pending approval, Rejected, Posted or All; inclusive dates, a reversed range is refused without a request. Applied filters, page, size, sort and the open write-off (`settlement`) are kept in the URL and restored on reload or a shared link (same rules as 6.7, WU-FI-006c5b); invalid values fall back to defaults; a company switch clears filters and the open detail. | Find a write-off. | Text max 50, enum, yyyy-MM-dd | Current company | REQ_IO_A6.15.2 | Developer | REQ_F4116.6.1 |
| REQ_IO_A6.15.2 | Write-off List (Table) | Server-paged number (a real link that opens the detail; headers do not wrap), date, supplier (at least 15em wide), payment number (`#id` when missing), line count, exact amount with base currency on one line, status tag, journal (`#id` when Posted, otherwise "Not posted yet") and actions; wide tables scroll inside the list without widening the page, while pagination remains reachable; empty, search-empty and failed read differ; 500 shows the trace ID. | Inspect write-offs without implying AP was reduced. | Paged table | 1–200 per page | REQ_IO_A6.15.3 | Developer | REQ_F4116.6.1 |
| REQ_IO_A6.15.3 | Row Actions (Button) | Draft/Rejected: Edit, Submit, Delete (confirmation first); Pending: Withdraw; Posted: none. Pending result says no payable is reduced yet; a zero-step posting names the journal, total, payment unapplied left and lists each payable's reduction and open amount after it; 422 `lineErrors` list every line's reason; 409/422 status re-read the list. | Control the SYS workflow honestly. | Button | AP.SETTLEMENT.* | REQ_IO_A6.15.4 | Developer | REQ_F4116.6.2, REQ_F4116.6.4, REQ_F4116.6.5, REQ_F4116.6.6 |
| REQ_IO_A6.15.4 | Write-off Detail (Panel) | Supplier, date, payment number, payment unapplied now (or "Payment not posted"), total, journal (from the list row; "—" for a Posted write-off opened by link that is not on the current page), remark, state hint and lines (line, PUR supplier invoice number when available or payable #id, amount, open now). Line refusals use the same label when detail is loaded. | Confirm the saved allocation. | Read-only | AP.SETTLEMENT.VIEW | REQ_IO_A6.15.2 | Developer | REQ_F4116.6.1 |

Screenshots: `tests/qa/FI/screenshots/6.15-*` (normal in three languages and both themes; line errors, posted with reductions, created, empty, server error).

## Payment Write-off Create Interface (6.16, WU-FI-006c2)

Routes `/ap/payment-settlements/new` (`AP.SETTLEMENT.CREATE`) and `/ap/payment-settlements/:id/edit` (`AP.SETTLEMENT.EDIT`). Leaving with unsaved changes asks first; a company switch returns to the list. Same layout as 6.30 (ADR-257).

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.16 | Payment Write-off Create Interface | REQ_F4116.6.2, REQ_F4116.6.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.16.1 | Payment (Select) | Picker of Posted payments with unapplied amount > 0 (`unappliedOnly`; number, supplier, date, unapplied). Choosing another supplier's payment removes the chosen lines. | Choose the money to apply. | Picker | Posted, unapplied > 0 | REQ_IO_A6.16.3 | Developer | REQ_F4116.6.2 |
| REQ_IO_A6.16.2 | Write-off Date (Date Picker) | Defaults to today, moved to the payment date if earlier; earlier than the payment date is refused on screen. | Set the posting date. | yyyy-MM-dd | ≥ payment date | REQ_IO_A6.16.3 | Developer | REQ_F4116.6.2 |
| REQ_IO_A6.16.3 | Add Payables (Button) | Multi-select picker of the supplier's open payables posted on or before the date (PUR supplier invoice number when available or payable #, posted on, open base amount), searchable by purchase invoice ID. Disabled with the reason until a payment is chosen or without `AP.PURCHASE_SOURCE.VIEW`. | Choose what the payment pays. | Picker | Same supplier | REQ_IO_A6.16.4 | Developer | REQ_F4116.6.2 |
| REQ_IO_A6.16.4 | Allocation Lines (Table) | PUR supplier invoice number when available or payable #id, posted on, open now, amount (prefilled with the open amount capped by the unapplied left), Remove. Accessible controls use the same label. Each line shows its own reason (screen, 400, 422); after a 422 "Open now" is re-read. Reopening a saved write-off shows each line's posting date and invoice label from the detail API. | Type exact amounts. | Decimal text | > 0, ≤ open, 15+4 digits, 1–1000 lines | REQ_IO_A6.16.5 | Developer | REQ_F4116.6.2, REQ_F4116.6.3 |
| REQ_IO_A6.16.5 | Totals / Remark / Save Draft | Total, payment unapplied now, unapplied left after posting (red when negative); remark ≤ 500; Save keeps a Draft (version-bound for edit; 409 offers Reload; Pending/Posted open read-only with the reason) and returns to the list with the saved number, total and line count. | Save without reserving anything. | Button | AP.SETTLEMENT.CREATE/EDIT | REQ_IO_A6.15.2 | Developer | REQ_F4116.6.2, REQ_F4116.6.3 |

Screenshots: `tests/qa/FI/screenshots/6.16-*` (validation, line issues light/dark, edit en light/dark, 409/422/500 save refusal en light/dark).

## Other Payment View Interface (6.10, WU-FI-008c1)

Route `/ap/other-payments` is guarded by `AP.OTHER_PAYMENT.VIEW`; Finance menu appears only with that permission. It calls `/api/v1/ap/other-payments` for saved rows and, only for a user with `GL.OTHER_PAYMENT_MAP.VIEW`, `/api/v1/gl/other-payment-account-map` for current mapping state. A missing or unusable mapping names the reason; a user without mapping permission sees a separate access explanation, never a false missing-mapping claim. Base amount is parsed as exact decimal text. Search has keyword, status and inclusive date range; reversed dates are rejected before an API call. Normal, empty, filtered empty, 500 with traceId and retry were captured in three languages and both themes (`tests/qa/FI/screenshots/6.10-*`). The payee column keeps at least 15em in the horizontally scrollable table, so a short English payee remains on one line while long user text can wrap; the page itself has no horizontal overflow. WU-FI-008c2 adds inline Create (6.11), Edit/Detail (6.12) and GL Mapping Maintenance (6.32) interfaces; the list refreshes after a committed change. True API/SQL screen assertions remain 008c3.

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 6.10 | Other Payment View Interface | REQ_F4116.4.1, REQ_F4116.4.7 |
| 6.11 | Other Payment Create Interface | REQ_F4116.4.2 |
| 6.12 | Other Payment Edit Interface | REQ_F4116.4.3 |
| 6.32 | Other Payment Expense Account Maintenance Interface | REQ_F4116.4.7 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A6.10.1 | Keyword (Input) | Filters by saved document number, payee or withdrawal reference. | Find a payment. | Text, max 50 | Current company | REQ_IO_A6.10.5 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.10.2 | Status (Dropdown) | Filters Draft, Pending, Rejected or Posted. | Find a workflow state. | Enum | One or All | REQ_IO_A6.10.5 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.10.3 | From (Date Picker) | Inclusive business start date. | Bound the list. | yyyy-MM-dd | Valid date | REQ_IO_A6.10.5 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.10.4 | To (Date Picker) | Inclusive business end date; reversed range shows a field error. | Bound the list. | yyyy-MM-dd | Valid date not before From | REQ_IO_A6.10.5 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.10.5 | Search / Reset (Button) | Submits filters or clears them; server paging and single-field sort remain active. Applied keyword, status, dates, page, page size and sort are written to the URL (replace, defaults omitted) and restored on reload, Back or a shared link; invalid, over-long or reversed URL values silently fall back to the default; a link past the last page re-reads page 1; a company switch clears filters and page. | Read saved rows; share and return to the same query. | Action | VIEW permission | REQ_IO_A6.10.1–4 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.10.6 | Payment List (Table) | Shows document, date, payee, category, fund account, withdrawal reference, exact base amount, saved state and journal. The document number is a real link to `payment=<id>`: plain click opens the inline detail, modified or middle click opens the browser destination; the active saved payment survives reload and a shared link. Opening another row or Add replaces the open editor with a fresh one that reads only the chosen payment; unsaved input asks first, and refusing keeps the editor, its input and the URL. Closing it or switching company removes the ID. Explains horizontal scroll on narrow screens. | Inspect and share a company payment without implying AP settlement. | Paged table | 1–100 per page; positive safe payment ID | REQ_IO_A6.10.7 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.10.7 | Expense Account Setup (Label) | Shows ready, missing, inactive category, unusable account, unavailable or inaccessible state from FI/MD contracts. | Explain posting readiness without guessing. | Text | Mapping VIEW permission | REQ_IO_A6.10.6 | Developer | REQ_F4116.4.7 |
| REQ_IO_A6.10.8 | Feedback (Label) | Distinguishes empty, filtered empty, invalid range and failed read; 500 shows traceId and retry. | Explain read result. | Text | Current query | REQ_IO_A6.10.5 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.11.1 | Add Payment (Button) | Opens a blank editor while the list remains visible. | Start a Draft. | Button | CREATE permission | REQ_IO_A6.10.6 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.11.2 | Payee / Category / Fund Account (Input, Dropdown) | Required payee (1–200), active Expense category and active fund account; searchable paged MD choices. | Identify expense and payment source. | Text and selectors | Current company, valid MD records | REQ_IO_A6.11.5 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.11.3 | Withdrawal Reference / Business Date / Base Amount (Input, Date Picker) | Required unique reference (1–50 per fund), real date and exact positive decimal(19,4) base amount; invalid values show adjacent errors. | Prevent duplicate withdrawal and amount loss. | Text, yyyy-MM-dd, decimal text | Up to 15 integer / 4 fractional digits | REQ_IO_A6.11.5 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.11.4 | Remark (Input) | Optional 500-character remark. | Explain the non-invoice expense. | Text | 0–500 characters | REQ_IO_A6.11.5 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.11.5 | Save (Button) | Creates one Draft; 400 focuses the first field, 409/422/500 retain input and show translated reason. Reads committed detail and list after success. | Save without losing decimal precision. | Button | CREATE permission | REQ_IO_A6.11.2–4 | Developer | REQ_F4116.4.2 |
| REQ_IO_A6.12.1 | Document Detail / Status / Journal (Label) | Shows server-saved document number, exact amount, status, category, fund, reference and Posted journal. | Confirm committed state without implying AP allocation. | Read-only | VIEW permission | REQ_IO_A6.10.6 | Developer | REQ_F4116.4.1 |
| REQ_IO_A6.12.2 | Save / Edit / Cancel (Button) | Version-bound replacement only in Draft/Rejected; warns before discarding changes and on route leave; 400/409/422/500 name reasons. | Revise without silent overwrite. | Button | EDIT permission; Draft or Rejected | REQ_IO_A6.12.1 | Developer | REQ_F4116.4.3 |
| REQ_IO_A6.12.3 | Submit / Withdraw (Button) | SUBMIT permission; submit Draft/Rejected and withdraw Pending with held version. Re-reads detail and list; a 422 never claims success. The notice follows the returned status: Pending says it waits for approval and nothing is posted; a zero-step Posted result says approved and posted (WU-FI-008c4). Delete confirms the document number on the list. | Control SYS approval lifecycle. | Button | Status and permission gated | REQ_IO_A6.12.1 | Developer | REQ_F4116.4.4 |
| REQ_IO_A6.12.4 | Delete (Button) | DELETE permission, Draft/Rejected only; confirms that the document number stays used while withdrawal reference is released. | Soft-delete an unposted expense. | Button | Draft or Rejected | REQ_IO_A6.12.1 | Developer | REQ_F4116.4.6 |
| REQ_IO_A6.32.1 | Expense Category Map List (Table) | Shows every Expense category, including inactive/unconfigured, current account and posting readiness. | Find missing or invalid GL setup. | Table | GL.OTHER_PAYMENT_MAP.VIEW | REQ_IO_A6.10.7 | Developer | REQ_F4116.4.7 |
| REQ_IO_A6.32.2 | Expense Account Code (Input) | Single category edit with saved version; accepts an active, postable Expense/Cost code, shows 400/409/422 reason. | Configure posting debit account. | Text, max 30 | GL.OTHER_PAYMENT_MAP.EDIT | REQ_IO_A6.32.3 | Developer | REQ_F4116.4.7 |
| REQ_IO_A6.32.3 | Save Mapping / Result (Button, Label) | `changed=true` refreshes list; `changed=false` is a warning with no false success. Posted snapshots remain unchanged. | Report the actual write result. | Button and status | One row per request | REQ_IO_A6.32.1–2 | Developer | REQ_F4116.4.7 |

WU-FI-009d adds no FI page or REQ_IO_A ID. BlueWhale Client/Supplier Statement Interfaces 4.4.1.7.20–21 remain BI-owned. They must show partner, company, base currency, inclusive date range, committed cutoff, opening, dated movement lines with immutable source link and running balance, closing and empty-period explanation. Page navigation, print and export retain the same cutoff; an expired cutoff asks for refresh, and a new backdated posting appears only after refresh. Three-language light/dark normal, empty, search-empty, denied, invalid range, 500 with traceId and timeout states belong to WU-FI-009b with BI interface IDs and screenshots. A read never shows a posting success message.

WU-FI-010d adds no FI page or REQ_IO_A ID. BlueWhale Cash & Bank Report Interface 4.4.1.7.17 remains BI-owned. The later page must label the selected MD cash/bank account, company base currency, date range, committed cutoff, opening, debit/credit movements, running and closing **book** balances, and immutable FI source/journal links. Export and page navigation retain the same cutoff. It must never label book balance as bank statement balance or imply that an unmatched external row has posted. Expired cutoff, empty period, hidden account, 400/409/422/500 with traceId and timeout have specific translated messages in three languages and both themes; a read shows no posting success. Actual interface IDs, screenshot QA and data assertions belong to WU-FI-010b. External matching UI belongs to later reconciliation work.

WU-FI-011d plans Bank Statement Import, Reconciliation Match and Reconciliation Review Interfaces under FI/CM; actual interface numbering and `REQ_IO_A` fields belong to WU-FI-011c after SQL/HTTP work. Import displays exact imported/skipped/rejected counts and row-specific causes; partial or zero-change result is a warning. Match view labels bank and **book** sides separately, with each side's date, signed amount, currency, identity, opening/closing and FI cutoff. Ambiguous candidates remain visible with reason. Reviewer sees importer/matcher, frozen evidence digest, dispositions and differences; Approve is disabled with a reason when arithmetic, cutoff, identity or reviewer separation fails. Approval says only that reconciliation was recorded, never that GL was adjusted. Three-language light/dark QA covers normal, empty, all-skipped, partial, all-rejected, malformed file, 403/404/409/422/500 with traceId, timeout and unknown commit; E2E compares displayed counts/amounts to fresh saved FI evidence and cash-book reads. This unit creates no page.
WU-FI-012d plans Fixed Asset View/Create/Edit, Depreciation Preview/Run and Disposal View/Create Interfaces. Card detail labels cost, committed depreciation and calculated net book value separately from linked Posted GL journals. Preview is explicitly unposted; a run shows exact posted/skipped/failed counts with each asset reason and warns for partial or zero change. Disposal preview shows proceeds, remaining book value and gain/loss before approval, and approval cannot imply a cash receipt unless its own source posted. Disabled actions explain Draft/Pending/Posted/Disposed, closed period or permission. Three-language light/dark QA covers normal, empty, search-empty, field errors, replay, partial results, 403/404/409/422/500 with traceId and unknown timeout; E2E compares screen figures and counts with saved FI sources and journals. Actual interface numbers, `REQ_IO_A` fields and screenshots belong to WU-FI-012e after SQL/HTTP implementation. No page is delivered here.

WU-FI-013d plans Tax Return View/Prepare, Reconciliation Review and Filing Evidence Interfaces. A draft visibly says Not Filed and shows company, regime, policy version, period, committed cutoff, output, eligible input, adjustments, net payable/credit and source count. Each difference shows source and Posted GL links, account/period, expected/actual and reason; an unexplained difference disables Approve with a reason. Internal approval cannot claim government filing. External reference/date remain distinct from reviewer approval. A backdated source prompts a new revision, never silently changes an approved one. Zero/partial/incomplete outcomes warn with exact counts and per-source reasons; timeout is unknown pending fresh read. Three-language light/dark QA covers normal, no sources, search-empty, denied, validation, 409/422/500 with traceId and network interruption. E2E compares screen amounts and counts to saved FI detail and Posted GL at the same cutoff. Actual interface IDs, REQ_IO_A fields and screenshots belong to WU-FI-013c. No page is delivered here.

WU-FI-014d plans FX Exposure, Settlement Difference and Period Valuation Interfaces. They show original/base currency, historical and settlement rate snapshots, original amount, historical/valued base, realised/unrealised difference, remaining exposure, period/cutoff and source/journal links. Preview and unposted draft are visibly distinct from Posted. Zero, partial, all-skipped and unchanged outcomes need exact counts and reasons with warning severity; timeout remains unresolved until committed-source lookup. Three-language light/dark QA covers normal, empty, search-empty, denied, stale rate/version, validation and 500 with traceId. E2E compares screen amounts, counts and status to saved FI sources and Posted GL at one cutoff. Actual interface IDs and REQ_IO_A fields belong to WU-FI-014c. No page is delivered here.

WU-FI-015d plans Accounting Period View/Close/Reopen, Fiscal Year View/Close/Reopen, and Adjustment View/Create Interfaces. The readiness panel labels its committed cutoff, policy, per-family complete/pending/blocked counts, GL/subledger differences, named blockers and waiver evidence. Close is disabled with the exact missing permission, stale revision or blocker reason; it never calls a preview “Closed.” Reopen shows the required reverse order, second reviewer, downstream report/tax dependency and compensation source. Year close shows retained-earnings calculation and next-year carry-forward separately from current-year Posted balances. Zero-change replay, empty period and incomplete or partial readiness use warning severity and exact counts. Three-language light/dark QA covers normal, empty, search-empty, validation, 403/404/409/422/500 with traceId, timeout and unknown commit. E2E compares screen status, counts and journal IDs to fresh FI reads at the same cutoff. Actual interface numbers, `REQ_IO_A` IDs, translations and screenshots belong to WU-FI-015c after real SQL/HTTP implementation. No page is delivered here.

WU-FI-004a3v (2026-11-06T09:02:10+08:00) fixes the posting error messages for every screen that triggers GL posting: map errors with `glPostingErrorKey` (`src/frontend/src/app/modules/fi/gl-posting-errors.ts`) to `errors.FI.GL_POSTING.*`. When `glPostingResultUncertain` is true (RESULT_UNKNOWN, INVALID_SAVED_RECEIPT, SOURCE_IDENTITY_MISMATCH, INVALID_COMMIT) the screen shows a warning (not an error that says nothing happened), reloads the source document and journal link before enabling Post again; 500 messages show the trace ID. Screenshot QA of these states belongs to WU-FI-004c.

WU-FI-010a3b1b1 (2026-12-19T14:31:26+08:00) exposes only the fund-account Draft/get/update API; no FI opening page or REQ_IO_A item is delivered. The continuation must provide a three-language light/dark opening editor and account lookup. It must label Draft/Rejected/Pending as unposted, show exact signed amount, base currency, date, version and account, suppress success on zero change, explain duplicate/history/currency/mapping/version errors, and show a 500 trace ID. Submit/withdraw controls must wait for atomic SYS final approval posting. BI cash-book interface 7.17 remains separate and cannot treat a Draft as verified opening.

WU-FI-010a3b1c (2026-12-19T14:47:05+08:00) adds the submit/withdraw API and SYS document type label `CM_CASH_OPENING` (三語) for the approval inbox; the opening page itself (account picker, offset equity account, signed amount, effective date, status/approval history, submit/withdraw, light/dark, three languages) is the next work unit.

## Fund Account Opening Interface (WU-FI-010a3b1d)

2026-12-19T14:59:07+08:00. Route `/cm/cash-openings` (lazy `CM_ROUTES`, `fi` i18n scope). Menu: Finance → Fund account openings (`layout-menu-fi-cash-openings`). Permission: `CM.CASH_OPENING.VIEW`; Edit/Save need `CREATE` (new) or `EDIT` (existing); Submit/Withdraw need `SUBMIT`; buttons without permission are hidden. The page uses the MD fund-account list and MD chart (Equity, active, postable) as option sources; without MD view rights the option error is shown in place. No REQ_IO_A number is allocated yet (opening is a FI extension of REQ_F4116.12, not a BlueWhale interface); the SRS chapter will assign one.

| Element | Behaviour |
|---|---|
| Fund account (search + select) | Choosing an account reads its permanent claim. 404 = no claim: with CREATE an empty Draft form opens, otherwise an empty-state message. Switching with unsaved edits asks to discard; route leave uses `unsavedChangesGuard`. |
| Effective date | Required date. |
| Opening amount | Signed text, ≤15 integer and ≤4 fraction digits, base currency; 0 is an explicit zero opening. Sent as JSON text (no double rounding). |
| Equity offset account | Required for nonzero; disabled with a hint for zero (sent as null). 422 `OFFSET_ACCOUNT_INVALID` shows under the field. |
| Summary | Account, status tag (Draft/Pending/Rejected/Posted), date, amount + currency, offset, GL journal (`#id`; zero Posted says no journal). Non-Posted states say “not yet an approved balance”. |
| Actions | Draft/Rejected: Edit, Submit. Pending: Withdraw (read-only hint). Posted: read-only hint, no actions. |
| Approval history | Every SYS round with steps, actor, time and comment. |
| Feedback | Save with no change sends nothing and shows a warning. Created/updated/submitted/withdrawn are success notices; submit says Pending, posted with journal number, or zero approved without journal according to the returned status. 400 field errors map to fields; FI.CASH_OPENING.* and FI.GL_POSTING.* show their three-language reason; 409 stale version reloads and says so; status changes and uncertain GL results reload; 5xx shows trace ID. |

Screenshots (en, first-phase rule): `tests/qa/FI/screenshots/cash-opening-{validation,error,posted}-{light,dark}-en.png`, `cash-opening-pending-light-en.png` (mocked API, temporary script not committed; FI-CASH-047～055 executable tests remain for phase 2).
