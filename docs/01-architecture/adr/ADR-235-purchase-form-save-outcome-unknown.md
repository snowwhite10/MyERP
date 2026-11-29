# ADR-235 — Receipt／return form: a lost connection or 5xx on save reports "result unknown", never "nothing changed"

Date: 2026-11-29T11:46:48+08:00

Status: Accepted

## Context

WU-PUR-007e6b (state-by-state screenshots of screens 4.4～4.6, 4.16～4.18) found that the receipt (4.5／4.6) and return
(4.17／4.18) forms appended "The purchase receipt／return was not saved; nothing changed." to every save failure, including a
timeout, a dropped connection (HTTP status 0) and a 5xx. In those cases the request may have committed before the failure
(the response was lost or the error came after the commit), so the sentence can be false (MASTER_PROMPT 20.1 — feedback must
reflect the real result). SD forms already treat timeout／0／5xx as "uncertain" (sd.orderCreate.serverUncertain).

## Decision

1. For an `HttpErrorResponse` with status 0 or ≥ 500, the forms show the shared error message (network／system error with
   traceId) plus `pur.receipt.form.saveUnknown`／`pur.return.form.saveUnknown`: "Could not confirm whether the purchase
   receipt／return was saved. Check the purchase receipt／return list before saving again." (three languages).
2. 400／404／409／422 keep "not saved; nothing changed" — the server refused before any change.
3. The input is kept and no automatic retry is made (a create POST is not idempotent; the user checks the list first).

## Consequences

- Wording only; no API change. Covered by unit tests PUR-RECV-UI-023／PUR-RET-UI-021 and E2E PUR-RECV-UI-E12／PUR-RET-UI-E12
  (form) and the strengthened E10 500 assertions.
- Purchase order form (4.2) has the same pattern ("採購單未儲存，資料未變更"); reviewed separately as backlog WU-PUR-SAVE-UNKNOWN-PO (P2).
