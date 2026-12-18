# ADR-273: FI purchase credit allocation boundary

Date: 2026-12-14T19:41:42+08:00
Status: Accepted for WU-FI-003e1; persistence and posting pending

## Context

BR-FI-022 refuses PUR stock returns against already invoiced receipt quantity. FI AP detail already has Posted invoice principals and payment allocations but no Posted purchase credit. Treating a PUR return as a credit would invent accounting evidence and conflict with the return quantity rule.

## Decision

FI will own a separate purchase-credit document against one or more FI Posted payables. The first credit scope is a base-currency gross adjustment only. It does not change stock quantity, input tax, the original invoice or an existing journal. A later unit must define tax and quantity effects explicitly before either is accepted.

The preflight receives FI-owned payable snapshots reread under supplier then ascending payable locks in the caller's posting transaction. It validates one supplier/company/base currency, dates, distinct target IDs, positive DECIMAL(19,4) allocations, current open bounds and exact total. It returns no plan when any line fails. The preflight itself has no authority to post or reserve money.

WU-FI-003e2 will establish Draft persistence and permissions. WU-FI-003e3 will create one immutable committed credit source and allocation set with joined GL posting, replay and rollback. WU-BI-001a15c will read only that committed evidence for AP as-of reporting.

## Consequences

The current AP report credit total stays zero until a real Posted source exists. A credit cannot be inferred from PUR returns. Concurrent credits need SQL locks and constraints in addition to this pure rule.
