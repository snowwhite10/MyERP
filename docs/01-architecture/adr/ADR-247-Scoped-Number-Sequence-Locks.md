# ADR-247: Scope number sequence locks to the complete key

Date: 2026-12-03T16:04:55+08:00. Status: Accepted (WU-SYS-NUMSEQ-LOCK).

## Context

`NumberGenerator` used `MERGE sys_number_sequence WITH (HOLDLOCK)` for both existing and missing rows. A real two-connection test held company A's first allocation uncommitted; company B's first allocation of the same document type timed out with SQL 1222. The unique index on `(company_id, rule_id, period_key)` did not keep the missing-row range lock narrow enough. ADR-138 recorded the effect in sales delivery creation.

## Decision

Use SQL Server `sp_getapplock` with transaction ownership and a resource name containing company ID, rule ID and period key. Acquire it before an exact-key UPDATE, then INSERT only when the row is missing. The lock lasts through the caller's document transaction; a standalone allocation opens and commits its own short transaction. A finite session `LOCK_TIMEOUT` also bounds application-lock waiting; failure raises SQL 51050. Keep the unique index and foreign key as database backstops. No migration is needed.

## Consequences

Same-key allocations serialize and rollback returns the number. Different company first allocations no longer wait on the same missing-row range. Number generation now depends on `sp_getapplock`; `NumberGeneratorTests` and the sales order two-connection regression cover this SQL Server behavior. The number rule read remains before the application lock, while rule date format and reset period cannot change after a sequence is issued.
