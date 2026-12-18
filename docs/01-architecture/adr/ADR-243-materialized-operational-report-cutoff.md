# ADR-243 — Materialized PUR tracking source set as the continuation boundary

Date: 2026-12-01T04:37:40+08:00. Status: Accepted (WU-BI-002a5b). This clarifies ADR-242 for a fully materialized owner manifest.

## Context

An order ID, line ID or wall-clock timestamp cannot identify the set of source transactions committed when a report began: a later transaction can commit an earlier dated or lower numbered row. PUR tracking now captures every eligible row under one SQL Snapshot transaction and persists those rows before it issues a continuation.

## Decision

- The durable manifest itself is the authoritative committed source set. Page reads use its verified saved rows and totals, without querying live order, receipt or return rows. A backdated later commit appears only in a fresh manifest.
- ADR-242's `CutoffSequence` token field is used as a manifest identity marker for this materialized mode. It equals the saved manifest ID and is checked on continuation. It does **not** claim to be a source commit sequence or establish commit ordering between different manifests. The manifest ID is never used as a maximum source ID or a filter over live rows.
- The first page saves all rows and their SHA-256 digest inside the Snapshot transaction, commits, then signs the token. The HMAC key is domain-separated from the configured JWT signing key. Every continuation checks current PUR permission, company, actor and effective authority digest, all filters, token signature, expiry and saved content before returning a page.
- Existing direct `page` requests retain their one-request Snapshot behavior for compatibility. Clients requiring a fixed multi-page result must follow `nextToken`. BI must expose that distinction when its page is implemented.

## Consequences

The saved full set gives stable cross-page membership without guessing source commit order. Full materialization consumes memory proportional to eligible rows; WU-BI-002a4p covers SQL-side aggregation and load testing. A later protocol version can replace the marker if an owner provides a genuine commit sequence.
