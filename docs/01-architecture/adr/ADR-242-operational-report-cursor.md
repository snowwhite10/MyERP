# ADR-242 — PUR／SD operational report continuation token

Date: 2026-11-30T23:42:03+08:00. Status: Accepted (WU-BI-002a5a).

## Context

PUR and SD owner report endpoints currently provide one-request SQL Snapshot reads. A second request can observe a newly committed backdated source and shift offset pages. BR-BI-017 requires an owner-persisted, committed source manifest and rechecked authority. The full PUR／SD integration exceeds one work unit, so the pure continuation protocol is delivered first.

## Decision

- `OperationalReportCursor` lives in Shared because PUR and SD must use the same versioned protocol without either module depending on the other's implementation. It grants no authority and stores no manifest.
- A token is canonical unpadded base64url UTF-8 payload plus HMAC-SHA256 over `MyERP.Operational.ReportCursor.v1\n` and the payload. The signing key comes from secure configuration in the owner implementation; it must contain at least 32 bytes. No production key is stored in the repository.
- The 13 payload fields are version, company ID, actor scope digest, report kind, inclusive from/through, optional partner/item IDs, open-only flag, page size, owner committed cutoff sequence, manifest ID and next page number. PUR and SD kinds are distinct. The actor digest must change whenever the current actor's report authority or data scope changes; each continuation still rechecks authorization.
- A request must match every bound field. Bad format, signature, filter or scope yields `Rejected` (future HTTP 400). A missing or expired manifest yields `Expired` (future HTTP 409). Key misconfiguration yields `Misconfigured` (future HTTP 500). Signature and binding checks precede expiry, so an invalid token cannot be disguised as an expired one. `now >= expiresAt` expires the token.
- The owner must persist the complete eligible committed set, stable order, cutoff, totals and expiry before issuing the first token. A maximum ID or wall clock alone does not prove commit order. A continuation must load that manifest and verify its content before returning any row; subsequent work units provide this SQL/HTTP behavior.

## Consequences

The protocol is testable without SQL and has no API response change yet. WU-BI-002a5b/5c/5d provide owner-persisted manifests and real SQL/authorized HTTP proof; BI pages remain WU-BI-002c. Changing token fields or digest rules requires a new protocol version.
