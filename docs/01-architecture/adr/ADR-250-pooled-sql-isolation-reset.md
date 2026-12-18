# ADR-250 — Reset pooled SQL isolation before ordinary EF reads

Date: 2026-12-07T17:57:39+08:00
Status: Accepted
Work unit: WU-SYS-AUTH-ISOLATION

## Context

The 2026-12-04 deadlock graph shows a SYS role grant SELECT with no active transaction but session isolation `Serializable (4)`. It held a range lock while a role grant MERGE waited, and then waited on the role key held by that writer. Sales and purchasing code explicitly open Serializable transactions. A one-connection-pool SQL test demonstrated that committing such a transaction leaves isolation 4 on the next pooled connection; the ordinary read expected 2.

## Decision

The shared EF SQL Server configuration resets the connection to `READ COMMITTED` immediately after an ordinary physical or pooled open, before EF can issue its first query. It skips this reset when an ambient `TransactionScope` exists; callers that explicitly begin a Serializable transaction retain that isolation. The reset runs on both synchronous and asynchronous opens. It is a session setting only and does not change business data or add a retry that might repeat writes.

## Consequences

Each EF connection open adds one small SQL command. Pooled connections used outside EF remain the caller's responsibility. The deterministic integration test checks the role grant table on a reused connection, confirms ordinary isolation 2, and confirms an explicit Serializable transaction remains 4. Existing authorization outcomes remain governed by the same permission checks.
