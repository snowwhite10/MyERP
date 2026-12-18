# ADR-251 — Purchase payment account map: one FI row per company for unapplied payment and AP control; bank account from MD (WU-FI-006a4a)

Date: 2026-12-09. Status: Accepted (WU-FI-006a4a).

## Context

WU-FI-006a4 (atomic payment and write-off posting) needs versioned accounts for two FI-owned GL source types: `FI/PurchasePayment` (payment approval: debit unapplied-payment clearing, credit bank, BR-FI-042) and `FI/PaymentWriteOff` (write-off approval: debit AP control, credit unapplied-payment clearing, BR-FI-046). No such map existed; the purchase invoice map (ADR-116) only names payable, purchase and input-tax accounts. The map, two posting services, lock order, replay, two-connection races and line rollback do not fit one 90-minute round, so 006a4 is split like 005a2 (ADR-120):

- **006a4a** — mapping table, migration, production sources and `FinanceAccountUsage` (this ADR).
- **006a4b** — payment posting service: supplier lock → payment source key → replay → saved Draft/Approved read → bank-reference key → GL; Dr unapplied / Cr fund-account ledger; `ap_payment_source` with `unapplied_amount = amount`; real SQL red first.
- **006a4c** — write-off posting service: supplier lock → payment → payable IDs ascending → settlement key; rerun `PurchasePaymentSettlementDraftService.CheckPayment/CheckLines` on committed balances; Dr AP / Cr unapplied; allocations, payment unapplied decrease; two-connection race and per-line rollback.
- **006a4d** — authorised maintenance API GET/PUT and Development demo row (same pattern as ADR-123), before 006b workflow.

## Decision

- New FI table `gl_purchase_payment_account_map` (REQ_DS43.241), same shape and guards as `gl_sales_collection_account_map`: one row per company, `varchar(30)` MD codes `unapplied_payment_account_code` and `payable_account_code`, audit columns, positive company/version, non-blank and distinct codes (trimmed, case-insensitive). Equal codes would make the write-off debit and credit one account so AP never decreases in GL.
- The bank credit account is the MD fund account ledger account (ADR-041), not a column here.
- AP control is separate from the purchase invoice map's payable code (normally equal); like ADR-120 the difference is not blocked in SQL, and the maintenance API should warn.
- One row, two GL source types, one version: `PurchasePaymentAccountMapStore` implements `IPurchasePaymentAccountMapSource` and the `FI/PurchasePayment` version source; `PaymentWriteOffMappingVersionSource` delegates for `FI/PaymentWriteOff`.
- Never delete, never rewind: trigger `tr_gl_purchase_payment_account_map_guard` raises SQL 51030 (shared with the other FI maps) on DELETE, company change or non-increasing version. Reads use the scoped context (joins the caller transaction), no cache; other/non-positive company or no row → null / 0 (fail closed).
- `FinanceAccountUsage` reports both mapped codes as in use, so MD cannot delete or re-type them.

## Consequences

- Architecture registration tests pin ten mapping-version sources and the new DB model.
- No row exists until 006a4d or SQL setup; payment posting fails closed (422) until then.
- Migration `Finance_PurchasePaymentAccountMap` is reversible (Down drops the trigger, then the table).
