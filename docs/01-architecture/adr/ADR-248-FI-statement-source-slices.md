# ADR-248: Slice FI statement source by verified arithmetic and owner snapshots

- Date: 2026-12-04
- Status: Accepted
- Work unit: WU-FI-009a

## Context

Customer and supplier statements need dated FI movement lines, a stable committed source set and a durable cutoff shared by every page. The existing open AR KPI returns one aggregate and cannot supply statement line order or running balances. Supplier payment Draft and settlement posting in WU-FI-006a2–006a4 are pending, so a complete supplier SQL source cannot yet be verified. Building both sources and BI paging in one work unit exceeds the 90-minute boundary.

## Decision

Split WU-FI-009a into:

1. WU-FI-009a1: pure four-place ledger arithmetic, deterministic line order and fail-closed evidence checks. It accepts only a source set already verified by FI. No public read route or balance claim is exposed.
2. WU-FI-009a2: real SQL red tests, FI-owned customer Posted invoice, credit and collection-allocation source, immutable committed manifest and two-connection cutoff/paging proof. The SQL owner must validate GL/source identity and use the pure rule. This slice includes company/partner/scope authorisation and expiration.
3. WU-FI-009a3: supplier Posted payable/payment-allocation source using the same immutable contract and two-connection proof, after WU-FI-006a2–006a4. It excludes Draft/Pending/unapplied and other-payment sources.

WU-FI-009a remains a parent and closes only after both SQL sources and the common contract pass full verification. BI HTTP, export and UI remain WU-FI-009b.

## Consequences

The pure rule can be tested offline without implying a historical SQL cutoff. SQL tests must precede the FI owner implementation and prove that out-of-order commit and backdated posting cannot enter an existing page. A missing payment-allocation source cannot be represented as a zero supplier balance.
