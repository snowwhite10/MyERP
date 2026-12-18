# ADR-274 — FI other income／expense report manifest and kind-keyed member IDs

Date: 2026-12-18T18:15:09+08:00

Status: Accepted (build-verified; real SQL acceptance pending)

Work unit: WU-BI-001a17

## Context

WU-BI-001a16 delivered `FiOtherIncomeExpenseSource`. It reads one SQL Snapshot of Posted other collections and payments, but it has no durable cutoff. ADR-271 already stores AR／AP manifests in `ar_report_manifest`, and the table accepts `OtherIncomeExpense` with a from／through range and a kind filter. `FiReportContinuationRules.ReadOtherIncomeExpense／ExportOtherIncomeExpense` (ADR-093～102) already exist as pure coordinators.

Collection sources (`ar_other_collection_source`) and payment sources (`ap_other_payment_source`) have separate identity columns, so the same numeric ID can easily appear in both. `OtherIncomeExpenseRules.Read` already keys sources by (kind, ID). However, the ADR-094 manifest requires unique member IDs (`OtherContentErrors`, `ManifestErrors`), so a company with an ID in both families would get a 500 on the first page. Existing tests fix that manifest members equal row source IDs, so the domain rule stays as it is.

## Decision

1. `FiReportManifestCodec.CreateOther／ReadOther` serialize the Other manifest and rows into the same record shape and payload hash as AR／AP. A record of another kind, a hash mismatch, JSON error, or a row count that differs from `MemberCount` reads as null, and the service turns that into a 500 `FI.REPORT.MANIFEST_INCONSISTENT`.
2. `FiOtherIncomeExpenseReportService` follows the AP service. It checks `FI.OTHER_REPORT.VIEW` at company scope on every call, uses an `All` partner scope digest of user and roles, the same signing-key domain and a 10-minute TTL. It loads manifests only within the caller's company. Continuation and export re-read only the saved rows, so a later or backdated post appears only in a new manifest.
3. Before it creates the manifest, the service keys each row by kind: collection `2·id`, payment `2·id+1` (checked arithmetic). Order within each kind is kept, and the saved digest, members and totals all use these keys. Page rows are decoded back to the original source ID before they are returned. Export first lets `ExportOtherIncomeExpense` verify the whole saved set against the manifest, then renders the file with `OtherIncomeExpenseRules.Export` from the decoded rows, so the CSV shows original IDs. If a key's parity does not match its kind, or the row counts differ, the result is a 500.

## Consequences

- No schema, migration, route, permission or UI change. BI HTTP, Swagger, EXPORT permission and audit remain WU-BI-001b; the page remains WU-BI-001c.
- AR, AP and Other report services repeat the same wiring. A shared coordinator is a second-phase optimization (FI optimization-log).
- First-phase §14 adds no tests. The cross-kind same-ID case is FI-RPT-SQL-016, and manifest continuation／export are BI-FIN-021～031. Both stay TODO for real SQL／HTTP acceptance.
