# ADR-271 — FI report manifest store and AR detail first／continuation／export

Date: 2026-12-11T06:59:45+08:00  
Status: Accepted  
Work unit: WU-BI-001a14

## Context

ADR-093～102 define pure rules for FI report cursor tokens, manifests, actor scope digests, problem mapping and the
first／continue／export coordinators (`FiReportContinuationRules.ReadArAp／ExportArAp`). ADR-270 added the real SQL AR
detail read (`FiArApDetailSource.ReadReceivablesAsOfAsync`). Nothing yet stored a manifest, so no page after the first
could be served.

## Decision

1. **Table `ar_report_manifest`** (REQ_DS43.244, migration `Finance_ReportManifest`). One table serves all three FI
   detail reports through `report_kind` (ArDetail／ApDetail／OtherIncomeExpense). The `ar_` prefix follows the
   `ar_statement_manifest` precedent (ADR-260), which already holds supplier captures; no new prefix is introduced.
   It stores the ADR-093 binding columns, cutoff, content digest, member count, expiry, `manifest_json` (ordered member
   IDs and full-set totals) and `report_json` (the complete report rows), with `payload_sha256` over both payloads.
   CHECK constraints bound page size (1–200) and member count (0–10,000); a trigger rejects UPDATE and DELETE.
2. **Re-read = saved rows.** A continuation or export never queries FI sources again. The `reread` callback
   deserialises `report_json` from the same row that `loadManifest` returned; ADR-094 then re-checks members, digest
   and totals against the manifest. A payload that fails the SHA-256 or JSON shape check is a 500
   `FI.REPORT.MANIFEST_INCONSISTENT`, never a page. A late or backdated post therefore enters only a new manifest.
3. **`FiArDetailReportService`** (FI Application, scoped) wires the rules:
   - every call first requires `AR.DETAIL.VIEW` with company scope and at least one role (else 403), so a revoked
     permission denies the next page and the export before anything is loaded;
   - actor scope = (user, all role IDs, all partners). Any role change makes old tokens a 400 binding mismatch;
   - base currency comes from MD on every call and is bound as the report currency;
   - first page (null token): page size 1–200 is checked before I/O (400 `pageSize`), then the ADR-270 read, then
     `FirstArAp` saves the manifest (even for a single or empty page) and returns the first page, a next-page token
     when more rows follow, and the export token;
   - continuation (any non-null token, blank included → 400): `ContinueArAp` loads by manifest ID **within the
     caller's company only**, so another company's ID reads as gone;
   - export requires a token (missing → 400 `continuationToken`); headers come from the caller (001b localises them).
   - Problems map to exceptions: 400 → `RequestValidationException` (token errors under `continuationToken`,
     `partnerId` renamed `customerId`), 409 `FI.REPORT.MANIFEST_EXPIRED`, 422 `FI.REPORT.TOO_LARGE`, 500 internal.
4. **TTL 10 minutes**, from `IClock` (same as the statement manifest).
5. **Signing key** = HMAC-SHA256(`IOperationalReportCursorKey.Key`, `"MyERP.FI.ReportCursor.Key.v1"`). The operational
   key is derived from the configured JWT secret (SYS), so no key is in the repo and FI tokens differ from PUR／SD／INV
   report tokens.
6. **Synchronous callbacks.** ADR-098 callbacks are synchronous. The save (`SaveChanges`) and load
   (`SingleOrDefault` by primary key and company) callbacks therefore use synchronous EF calls, once per request on one
   row. The SQL source read itself stays asynchronous and runs before the coordinator.
7. `IncludeZeroOpen` is not part of the ADR-093 binding. A continuation returns the saved set and echoes the saved
   option, so changing it between pages cannot mix two sets.

## Consequences

- No HTTP route yet: 001b adds the endpoint, `AR.DETAIL.VIEW` permission definition and role grant, Swagger and the
  audit row for export. 001a15 (AP) and 001a16 (other income／expense) reuse the same table and codec
  (`FiReportManifestCodec` already stores either totals shape; a `ReadOther` reader is added with 001a16).
- Expired rows are kept (append-only); a cleanup job may delete by `(company_id, expires_at)` after disabling the
  trigger in a later operational work unit.
