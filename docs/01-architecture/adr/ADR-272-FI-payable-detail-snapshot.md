# ADR-272 — FI payable detail over committed invoice and payment evidence

Date: 2026-12-14T19:17:13+08:00

Status: Accepted for the implemented source slice

Work unit: WU-BI-001a15 (checkpoint)

## Context

ADR-270 and ADR-271 provide the AR detail SQL read and immutable report manifest. AP has Posted purchase invoices (`ap_purchase_source`, `ap_posted_payable`) and Posted payment write-offs (`ap_payment_settlement`, `ap_payment_allocation`). `FiSupplierStatementSourceReader` already verifies their GL keys, journals, source identities, amounts, supplier and allocation links inside a Snapshot transaction. A newly Posted but unapplied payment is separate from the write-off and must not reduce AP.

BR-FI-022 forbids returning invoiced receipt quantity through PUR's stock return. Such a return needs a separately specified FI purchase credit note. No Posted FI purchase credit source or allocation exists today, so a report cannot honestly claim to display those credits.

## Decision

1. `FiArApDetailSource.ReadPayablesAsOfAsync` requires `AP.DETAIL.VIEW` at company scope, validates `asOf` and optional supplier, and returns 404 for a supplier outside the current company's saved MD suppliers. It reads every supplier's committed AP evidence in one Snapshot, verifies all before applying the supplier filter, and uses saved FI base amounts, not mutable open balances or today's rate.
2. The supplier statement reader now offers `ReadAllVerifiedAsync` using its existing GL/source/settlement checks. The AP owner joins each verified charge to its Posted payable and purchase invoice; each verified allocation to its payable. It then delegates ordering, as-of arithmetic, zero-open history and full-set totals to `ArApDetailAsOfRules`. Allocation IDs use ADR-270's `2·id+1` settlement key. Unapplied payment sources have no report allocation. A wrong saved base currency or evidence gap returns named 422; known GL source IDs are included in the error.
3. `FiApDetailReportService` uses `FiReportKind.ApDetail`, the same immutable `ar_report_manifest` table, token rules, signing-key domain, 10-minute TTL and saved-row-only continuation/export as AR. Every call rechecks `AP.DETAIL.VIEW`; another direction's token cannot open this set.
4. The credit amount is zero because no valid Posted AP credit source can currently be created. FI purchase credit posting and the corresponding report allocation remain an explicit dependency of the remainder of WU-BI-001a15. This is not inferred from PUR inventory returns.

## Consequences

- No schema or public route is added. Permission definition/grant, BI HTTP and audit remain WU-BI-001b.
- AP and AR report service wiring currently duplicates about one service class. A shared internal coordinator is a later optimization, after both directions' SQL behavior is stable.
- The implemented slice is checkpointed on the feature branch. WU-BI-001a15 stays in progress until the credit dependency is resolved and its real-SQL tests pass.
