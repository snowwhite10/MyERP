# ADR-232 — Receipt／return QA split (007e6a real API, 007e6b mocked states) and PUR demo number rules

Date: 2026-11-29T07:26:59+08:00

Status: Accepted

## Context

WU-PUR-007e6 asks for a state-by-state Playwright and real-API UX QA of screens 4.4～4.6 (receipt) and 4.16～4.18 (return):
receipt create → submit → approve／post → return create → submit → approve／issue. A real-API chain with SQL read-back plus
mocked screenshots of every remaining state (empty, no permission, timeout, disabled buttons) in three languages and two themes
exceeds one 90-minute unit.

The first real-API run failed before any screen: `POST /api/v1/pur/purchase-orders` returned 422
`SYS.NUMBER_RULE.NOT_CONFIGURED` for `PUR.ORDER`. No module registered PUR demo number rules (only SD and FI implement
`ISeedNumberRuleProvider`, ADR-135／166), so on a seeded Development database every requisition, RFQ, order, receipt and return
save was refused. Mocked E2E and integration tests (which create their own rules in throw-away companies) could not see it.

Reviewing the real screenshots showed that the 4.4／4.16 list and detail display supplier, item, warehouse and order-line
**IDs** (for example 「供應商 ID 1」「物料 ID 28」「倉庫 ID 20」) because the list／detail APIs return IDs only; the forms show
code · name. With mocked data this looked acceptable; with real data the user cannot tell what was received.

## Decision

1. Split 007e6 into **007e6a** (real-API spec `tests/e2e/specs/real-api-purchase-receipt-return.spec.ts`, PUR-RCV-REAL-001～007)
   and **007e6b** (mocked per-state screenshots: empty／no result, 403, timeout／500 with traceId, disabled buttons, zh-Hans／en,
   dark). Parent not counted.
2. The real-API spec sets up its own lot-tracked item, warehouse and 5 % input tax through MD APIs, an Approved order through the
   PUR API (no active PUR.ORDER flow is asserted), and one-step manager flows for PUR.RECEIPT／PUR.RETURN; afterAll restores an
   existing flow exactly or deactivates the flow it created. purchase works through the forms, manager approves in the SYS
   inbox (`/sys/approvals`), viewer reads only. Every step is checked against SQL: document status／version, PO line
   `pending_receipt_reserved`／`posted_received`, receipt line `pending_return_reserved`／`posted_returned`, SYS instance status,
   INV movements with lot. INV outbound movements store no unit cost by design (all existing `Out` rows are NULL); the original
   receipt cost is asserted on `pur_purchase_return_line.original_unit_cost`.
3. Add `PurchasingNumberRuleSeeds` (PUR registers through the SYS seed contract; PUR writes no SYS table): `PUR.REQUISITION` PR,
   `PUR.RFQ` RFQ, `PUR.ORDER` PO, `PUR.RECEIPT` GR, `PUR.RETURN` PRT, each year-month + 4 digits, monthly reset. Existing rules
   are never changed. Covered by `NumberRuleSeedTests` PUR-NRSEED-001 (red before the rules were added).
4. INV documents (transfer, stocktake, assembly／disassembly, other receipt／issue) have the same gap; recorded as backlog
   **WU-INV-NRSEED** rather than fixed here (outside PUR and this unit).
5. The ID-instead-of-name display is a P2 by the UX checklist. It needs list／detail API contract changes (names through MD／INV
   contracts, as the option endpoints already do) plus both screens and their tests, so it becomes **WU-PUR-007e7** (P1 in the
   backlog, must be done before the PUR tag) instead of being patched in this QA unit. The PUR QA report must show it closed.

## Consequences

- A seeded Development database can now save PUR documents; the real-API spec runs end to end (7/7).
- The skill rule "P1／P2 fixed in the same unit" is deferred once for a cross-layer change; tracked by WU-PUR-007e7.
