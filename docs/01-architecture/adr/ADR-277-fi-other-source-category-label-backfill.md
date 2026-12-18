# ADR-277 — Backfill FI other-source category labels only when provably unchanged

Date: 2026-12-18T19:00:15+08:00

Status: Accepted (migration applied to `myerp` Up／Down／Up; real HTTP smoke passed)

Work unit: WU-FI-OTHER-SNAPSHOT-BACKFILL

## Context

WU-BI-001a16 added nullable `ar_other_collection_source.income_category_label` and `ap_other_payment_source.expense_category_label`. The posting services write MD `IncomeExpenseCategory.Name` into the label at posting time. Sources posted before that migration kept NULL. The other income／expense report rejects a NULL label as `MissingCategorySnapshot`, and the whole report then fails. So `GET /api/v1/fi/reports/other-income-expenses` returned 422 `FI.OTHER_REPORT.SOURCE_INCOMPLETE` on `myerp` company 1: 6 collection and 8 payment sources had NULL labels.

What we found:

- Of the snapshot fields, only the label is missing. Category ID, account ID, mapping version, journal and fingerprint are NOT NULL and were saved at posting. Account code／name come from immutable `gl_journal_line` rows. The fingerprint does not cover the label.
- Neither the GL journal nor the mapping version records the category name. The only source of the name is MD `md_income_expense_category.name`.
- MD rows carry the SaveChanges-interceptor `version` (starts at 1 and goes up on every update, including rename, deactivation and soft delete) and `updated_at`. If `version = 1`, `updated_at IS NULL` and `created_at <= source.created_at`, the name has not changed since the source was posted. Today's name is then exactly the name the posting service saved. All 7 categories that `myerp` sources use match this rule.
- `sys_audit_log` has no reliable old-name history for MD categories, so we cannot rebuild the name of an edited category.
- Both source tables have `tr_*_source_immutable` triggers that reject every UPDATE.

## Decision

1. A data-only migration `Finance_OtherSourceCategoryBackfill` fills a NULL label from the MD category name only when all of these hold: the category is in the same company with the same ID; its direction matches (`Income` for collection, `Expense` for payment); `version = 1` and `updated_at IS NULL`; `created_at <= source.created_at`; and the name is not blank. Any other NULL row stays NULL, so the report still returns 422 for it. We never guess a name.
2. The migration writes only the label column. Posted documents, GL journals and lines, source keys, fingerprints and the other source columns stay unchanged (MASTER_PROMPT §18: posted vouchers are not modified). Each immutability trigger is disabled for one UPDATE statement only and is re-enabled straight after. This all runs inside the EF migration transaction, so a failure rolls back the trigger state as well.
3. Reading `md_*` in a migration is a one-time schema／data step in the shared Migrations assembly. It is not runtime cross-module access: it reads MD and writes FI-owned columns only. Runtime code still gets category names through the MD contract.
4. Down changes no data. A backfilled label is the same as a label a posting writes, so the two cannot be told apart. Clearing labels would also wipe labels from real postings after 001a16 and bring back the 422. 001a16's Down still drops the column. Up only fills NULLs, so Up／Down／Up is idempotent.

This replaces the 001a16 note "pre-migration rows ... never filled from mutable MD data" for rows whose MD category is proven unchanged. For all other rows, the note still applies.

## Consequences

- On `myerp`, all 14 sources got labels. The report returns 200 for the first page (14 rows; income 120628.0000, expense 158568.0000, net −37940.0000, the same as the SQL sums of the sources), 200 for the continuation page, and 200 for the CSV export with a `SECURITY/EXPORT` audit row (rowCount 14). After the migration, the triggers still reject UPDATE (51073).
- On another database, a source whose category was edited before this migration still returns 422. Fixing it needs a human-confirmed label, which is a separate data-correction request. No automatic fix is defined.
