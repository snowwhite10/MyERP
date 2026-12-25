# ADR-279 — Collection settlement labels receivables by SD invoice number and replaces the pending notice once decided

Date: 2026-12-19T00:24:20+08:00

Status: Accepted

Work unit: WU-FI-SETTLE-BANNER

## Context

The real-API E2E screenshot `6.26-real-settlement-posted` (interface 6.24, collection settlements) showed two problems (MASTER_PROMPT §20.1):

1. After **Submit**, the settlement went to Pending and the list showed the green notice "submitted, waiting for approval; no receivable reduced". The manager then approved it in SYS, and FI posted it. When the user searched again, the row said **Posted**, but the notice still said it was waiting for approval.
2. The detail's allocation lines showed the internal receivable ID (`#15`). Users know the receivable by its sales invoice number.

FI stores only the SD invoice ID on `ar_posted_receivable` (`SourceType = Invoice`, `SourceId`). FI must not read `sal_` tables (MASTER_PROMPT §18).

## Decision

- **FI-owned display port.** `MyERP.Modules.Finance.Contracts.IFinanceSalesInvoiceNumberSource.GetInvoiceNumbersAsync(companyId, invoiceIds)` returns `invoiceId → documentNo`. SD implements it over its own `sal_invoice` rows for the current company only (`SalesInvoiceNumberSource`). This follows the same direction as `IFinanceSalesInvoiceSource` (ADR-107/176). FI injects `IEnumerable<…>` so that hosts without SD (or with two registrations) still work and show `#id`.
- **Detail fields (additive, backward compatible).** `CollectionSettlementDocumentDetail.lines[].sourceDocumentNo` (string, nullable) and `journalId` (nullable; the GL journal of the posted settlement, read from `ar_collection_settlement` where `source_id` is the document ID). These are display fields only; posting never uses them.
- **Screen.** The receivable column shows the invoice number, or `#receivableId` when there is none. Posted details show the journal. When a submit leaves the settlement Pending, the page remembers it. The next list or detail read that shows it is no longer Pending replaces the notice:
  - Posted → `notice.postedLater`: the journal, the amount applied and the collection's unapplied cash left (re-read from the detail).
  - Rejected → warning `notice.rejectedLater`.
  - Draft → `notice.withdrawn`.
  A company switch, or any other action on the page, stops the tracking. The Pending notice itself now uses the `info` type: nothing was reduced yet.
- No push or polling is added. The user sees the decided state the next time the page reads the server (Search, paging, opening the detail), which is when the row changes too.

## Consequences

- The banner and the row can no longer disagree after a read.
- The open-receivable picker and the line-error messages still show `#receivableId`. Labelling those by invoice number uses the same port and is left to phase 2 (P3 backlog `WU-FI-SETTLE-PICKER-LABEL`).
- First-phase sprint rule: no new tests. Phase 2 must add tests for the port (company isolation, missing IDs) and the notice transitions (`WU-FI-SETTLE-BANNER-T`).
- Update 2026-12-25T15:27:02+08:00 (WU-FI-SETTLE-BANNER-T): the tests exist (FI-SETBNR-001 to 014). The settlement now stays awaited until its posting details are read, so a failed read or a new search no longer loses the posted notice.
- Update 2026-12-25T15:41:45+08:00 (WU-FI-SETTLE-PICKER-LABEL-T): the pickers and line-error messages use the invoice numbers since WU-FI-SETTLE-PICKER-LABEL; their tests are FI-SETLBL-001 to 008.
