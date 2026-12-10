# ADR-270 — FI AR detail as-of SQL source (first real-SQL slice of WU-BI-001a)

Date: 2026-12-11T06:32:30+08:00  
Status: Accepted  
Work unit: WU-BI-001a13

## Context

WU-BI-001a0–a12 built offline rules for AR/AP detail, other income/expense, manifest, cursor token, problem mapping, actor digest and first/continue/export coordinators (ADR-091–102). WU-BI-001a was too large for one round, so it is split. This first slice reads committed FI facts from SQL for the **receivable** direction only. FI already owns the evidence. Posted SD invoice and SD return sources come from `fi_sales_source` and `ar_posted_receivable`, plus credit allocations. FI collection write-off settlements come with collection allocations. Each fact has a GL source key and a GL journal. `FinanceOpenArSource` (BI-003b1) and the customer statement reader already verify the same chain.

## Decision

1. `FiArApDetailSource.ReadReceivablesAsOfAsync(asOf, customerId?, includeZeroOpen)` is an FI Application service (scoped DI). It is not an HTTP route yet. It requires `AR.DETAIL.VIEW` (BR-FI-124) with company data scope. FI receivables have no branch, department or owner dimension, so a narrower scope returns 403, as open AR does. Other checks: missing permission or another company returns 403. `asOf` default or `customerId` ≤ 0 returns 400 field errors. A specified customer that MD does not label in the current company returns 404 `FI.AR_DETAIL.CUSTOMER_NOT_FOUND`.
2. **Cutoff = one SQL Snapshot transaction.** All GL keys, journals, sources, receivables, credits, settlements, receipts and allocations are read inside it, so later and backdated commits appear only in a fresh read. The pure rules need a commit sequence. Each fact is marked with constant `SnapshotCutoffSequence = 1`, following the open-AR precedent. The durable cutoff identity is the saved manifest ID from the next slice (ADR-094 store).
3. Verification covers **all customers** dated on or before `asOf`. The partner filter is applied afterwards, so a gap for another customer still fails the read. A gap means any of the following. A GL key has no single journal. An eligible journal is not Posted or is in another base currency. A source, receivable or settlement has no matching key. A source's version, fingerprint, date or currency differs from its key or journal. A credit or settlement total differs from its lines. An allocation points to a principal of another customer or to a principal not yet Posted at `asOf`. A customer has no MD label. Any gap returns 422 `FI.AR_DETAIL.SOURCE_INCOMPLETE`, which lists up to 20 FI source IDs (plus a count of the rest). `ArApDetailAsOfRules` incompleteness also returns this 422, with its reason names (for example `NegativeOpen`). A rules input error means FI evidence violated its own invariants and returns 500 `FI.AR_DETAIL.SOURCE_INVALID`.
4. Row provenance. `SourceModule/Type` is `SD/Invoice`. `DocumentReference` is `SD/Invoice/{sourceId}`, because FI saves no SD document number. A later slice may add one through an SD contract. `PostingTime` is the GL journal `created_at` in the clock offset. `DocumentCurrency` is the saved source currency. The partner label is the current MD `code name`, cut to 200 characters. MD keeps labels for inactive and deleted customers (ADR-077), so history stays readable.
5. **Allocation key.** Credit and settlement allocations live in different tables, so their identity values can be equal. The pure rules reject duplicate allocation IDs. The report allocation key is therefore `2·id` for a credit and `2·id + 1` for a settlement. `DecodeAllocationKey` recovers the kind and the immutable FI row ID. The manifest digest and the DTO carry the key.
6. Later-dated facts are removed by the SQL date predicates before the rules run. For this source, `ExcludedAfterAsOfCount` and `ExcludedAllocationCount` are therefore 0, and non-Posted states do not exist in FI's saved AR tables.

## Consequences

- No migration and no route. `AR.DETAIL.VIEW` is a constant only. It gets a `PermissionDefinition` and a role grant together with the HTTP slice (001b), so this slice adds no seed churn.
- The evidence chain duplicates part of `FinanceOpenArSource`. A shared reader is logged in the FI optimization log as a follow-up. It was not extracted here, so the tested open-AR capture is unchanged.
- Remaining WU-BI-001a slices: 001a14 manifest store (save/load/expire, the 10,000-member limit) and first/continue/export over AR through `FiReportContinuationRules`; 001a15 AP direction (PUR invoice / return credit / payment settlement); 001a16 other income/expense SQL source.
