# ADR-280 — Soft-delete filter audit for SD, FI, MD, INV and SYS queries

Date: 2026-12-19T01:21:45+08:00

Status: Accepted

## Context

ADR-226／ADR-227 found that `IgnoreQueryFilters()` (named or not) on any set in an EF Core query lifts that filter for every entity in the query, so a main entity can leak soft-deleted rows when a joined set or subquery lifts the filter. PUR was reviewed in ADR-227. WU-ARCH-SOFTDEL-AUDIT asked for the same review of SD, FI and MD (and any other module) before phase 1 closes.

## Review (2026-12-19, main @ 13714623)

Every non-seeding, non-migration `IgnoreQueryFilters` use outside PUR was read in context:

| Module | Site | Shape | Result |
|---|---|---|---|
| SD | `SalesDeliveryQueryService.DescribeAsync`, `SalesInvoiceQueryService.DescribeAsync` (order, deliveries), `SalesReturnQueryService.DescribeAsync` (order, deliveries) | Separate single-entity label read by id of a saved document's source | Intended: saved documents keep naming deleted sources. No main entity in the query. |
| SD | `SalesInvoiceIssuing.LoadSourcesAsync`, `SalesReturnDraftBuilder.LoadSourcesAsync` | `SalesDeliveryLine` join `SalesDelivery` with SoftDelete lifted | Main entity `SalesDeliveryLine` is a `BusinessEntity` (not `ISoftDeletable`); company filter stays on and `companyId` is explicit; `delivery.IsDeleted` is projected and rejected as ineligible. No leak. |
| SD | `SalesOrderConversionService`, `SalesQuotationVoidService` (`AnyAsync` over orders by source quotation) | Single entity, explicit `CompanyId` | Intended: any order (deleted included) proves the quotation was converted. |
| SD | `SalesReturnCreateService.ReplayAsync`, `SalesReturnSource` | Single entity; idempotency／owner source reads deleted rows on purpose and maps `IsDeleted` to 409／named state | Intended. |
| FI | `CollectionSettlementDocumentService`, `PurchasePaymentSettlementDraftService` (receipt／payment number) | Separate single-entity label read with explicit `CompanyId` | Intended. |
| FI | `FiOtherIncomeExpenseSource` (other collection／payment documents) | Separate dictionaries with explicit `CompanyId`; only Posted rows (never deletable) are used | No leak. |
| FI | `CollectionReceiptDocumentSource`, `CollectionSettlementDocumentSource`, `Other*PostingService`, `PurchasePayment*PostingService` | Single entity by id + `CompanyId`; deleted row answers named 422 | Intended. |
| FI | `CollectionSettlementQueryService` list | Deliberately does **not** lift filters in the receipt-number subquery (comment in code) | Correct pattern. |
| MD | `CustomerLabels.GetLabelsAsync` | Single entity, SoftDelete only (company stays) | Intended (ADR-077). |
| MD | Partner／item／currency／category／storage-location create and import duplicate checks | `AnyAsync`／code lists with explicit `CompanyId` | Intended: deleted codes stay reserved. |
| INV | `SafetyStockService` upsert | Single entity with explicit company／item／warehouse; deleted row is revived, live row is 409 | Intended. |
| SYS | Role／user／branch／department／company duplicate checks, username and role-name labels, `AuthorityGuard` role read, notification expiry delete | Single-entity reads; no main entity joined | No soft-delete leak. |

No query in SD, FI, MD, INV or SYS joins or subqueries a filter-lifted set under a soft-deletable main entity. No product code changes.

## Decision

1. Keep the ADR-227 rule repo-wide: a read query whose main entity is `ISoftDeletable` must not join or subquery a set with `IgnoreQueryFilters(...)` unless it also states `!IsDeleted` (and the company condition when the Company filter is lifted) for the main entity explicitly.
2. Prefer separate single-entity reads (as the SD Describe methods do) or leaving filters on inside projections (as `CollectionSettlementQueryService` does) over lifting filters in a joined query.
3. Phase 1 sprint mode adds no new tests, and nothing leaked, so no regression test is written. An architecture test flagging `IgnoreQueryFilters` inside multi-set LINQ queries is not scheduled; it becomes a backlog item only if a leak is found again.

## Consequences

WU-ARCH-SOFTDEL-AUDIT is closed without code changes. Future reviews only need to look at new `IgnoreQueryFilters` sites (`grep -rn IgnoreQueryFilters src/backend --include=*.cs`).
