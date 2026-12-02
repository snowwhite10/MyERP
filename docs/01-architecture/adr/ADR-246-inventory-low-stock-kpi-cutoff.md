# ADR-246: INV low-stock KPI committed cutoff

- Date: 2026-12-02T21:44:26+08:00
- Status: Accepted
- Work unit: WU-BI-003a4

## Context

The stock ledger is append-only and has business dates, while safety thresholds can be edited or soft-deleted. A live query cannot reproduce a value after a backdated posting or threshold edit. Thresholds do not store historical effective dates or branch ownership.

## Decision

INV captures the current live positive thresholds and all relevant committed Posted movements with business date through `asOf` in one SQL Snapshot. The threshold value is the value committed at capture, not a claimed historical threshold on `asOf`. A separate capture is required for a prior comparison date. The complete rows and counts are saved in an immutable ten-minute manifest before the ID is returned. Reads reauthorise actor, company, role, scope and warehouse filter, then verify SHA-256 and counts. Company-wide `INV.SAFETY_STOCK.VIEW` is required; narrower scopes fail closed until an auditable ownership dimension exists.

## Consequences

Old captures remain stable after later backdated postings or threshold changes. BI receives an integer count through INV Contracts and cannot query INV tables. The manifest is capped at 100,000 relevant movement rows and 100,000 threshold rows; excess is an explicit source-limit error. This owner contract has no product HTTP route or UI; WU-BI-003b will add those and its separate BI permission.
