# ADR-276 — FI report reads validate saved amounts at storage scale, not current currency decimals

Date: 2026-12-18T18:51:42+08:00

Status: Accepted (build-verified; AP real HTTP smoke passed)

Work unit: WU-FI-AP-SCALE

## Context

The WU-BI-001b real HTTP smoke on `myerp` company 1 got 500 `FI.AP_DETAIL.SOURCE_INVALID` from `GET /api/v1/fi/reports/ap-details`. The log named `originalBase`／`amountBase` = `InvalidScale`. Five of 13 posted payables hold 8.4000 TWD, and three settlements hold x.2500 TWD. TWD has `md_currency.decimal_places = 0`.

What we found:

- The amounts are real posted history, not corrupt rows. PUR invoice 13 has net 8.0000 and tax 0.4000 (5 %). When the invoice currency equals the base currency, BR-PUR-043a keeps base = original with no rounding. GL journal 71 holds Dr 5111 8.0000, Dr 1151 0.4000 and Cr 2101 8.4000. `gl_journal_line` holds 62 lines with fractions in total.
- `FiArApDetailSource` (AR and AP) and `FiOtherIncomeExpenseSource` passed the base currency's **current** `DecimalPlaces` into the pure rules as the validation scale. So any saved amount finer than today's display decimals failed the whole report as an internal error. This would also happen if a currency's decimals were edited later (MD allows 0–4).
- The existing real-API E2E `real-api-purchase-invoice.spec.ts` asserts that a TWD invoice posts payable and GL at 8.4000. The pure-rule unit test `Amount_scale_and_sql_range_are_checked_against_base_decimals` asserts that the rule rejects values finer than the scale it is given.
- Posted vouchers must not be changed (MASTER_PROMPT §18). Rounding at posting time from now on would not make the existing ledger readable, and it would contradict the E2E above.

## Decision

1. **Single policy:** once posted, the saved FI／GL amount at `DECIMAL(19,4)` storage scale is authoritative. Saved-ledger report reads validate amounts against the storage scale (4). They never validate against the base currency's current `decimal_places`. Currency decimals control entry and display only; they never make immutable posted history unreadable.
2. `FiArApDetailSource` (receivable and payable) and `FiOtherIncomeExpenseSource` pass a private `SavedAmountDecimals` constant (= the rule's `MaxCurrencyDecimals`, 4) as the scope's decimals. The pure rules `ArApDetailAsOfRules` and `OtherIncomeExpenseRules` are unchanged. They still reject any amount finer than the scale the caller gives, and their unit tests are unchanged.
3. Totals and the CSV show saved values unchanged (for example 8.4000, 149.7500). Reconciliation with GL therefore stays exact.
4. Entry-side rounding is a separate question: whether a same-currency PUR invoice, or a TWD payment／settlement, should round tax and amounts to the currency's decimals before posting. It changes PUR and FI posting contracts and an existing E2E expectation. It is recorded as backlog item WU-FI-ENTRY-SCALE for phase 2 and is not done in this ADR.

## Consequences

- AP detail on `myerp` returns 200: 13 rows, open 1791.2500, which equals the SQL `ap_posted_payable.open_base_amount` sum. Continuation page and export also return 200, and the export writes a `SECURITY/EXPORT` audit row.
- An amount beyond 4 decimals still cannot be stored, so `InvalidScale` keeps guarding malformed in-memory input.
- Other source reads that later validate posted amounts (tax, FX) must follow the same rule when they get SQL sources.
