# ADR-245 — FI open AR KPI scope

Date: 2026-12-02T21:05:19+08:00
Status: Accepted
Work unit: WU-BI-003a3c

## Context

FI's Posted receivable, credit allocation and collection settlement rows preserve customer and source identities but no branch, department or owner user at posting time. Today's MD customer assignment cannot safely reconstruct historical document ownership. BI needs a company total and may not widen a narrower SYS data scope.

## Decision

`AR.OPEN_REPORT.VIEW` authorises the FI owner contract only when its effective scope is Company. A narrower effective scope returns 403 before any value or manifest is read or captured. The manifest binds actor, company, roles and scope; each read reauthorises. A future scoped KPI requires an FI-owned persisted posting-time ownership dimension, migration and real SQL tests. BI's own permission remains an additional gate.

## Consequences

Company-scoped and full-access users can obtain complete company open AR. Users with Self, Department or Branch scope receive a denied card rather than a misleading company total. No cross-module table read or current customer assignment is used.
