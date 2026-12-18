# ADR-278 — Phase 1 module tags wait for DocGen 0 Error; INV same-data and role walk-through move to phase 2

Date: 2026-12-18T20:52:07+08:00

Status: Accepted

Work unit: WU-INV-018 (retry)

## Context

The phase 1 sprint (MASTER_PROMPT §14 sprint box, backlog order 7) asks INV, PUR and SD to close with one run each of the real API E2E suite, the README default-port smoke, the role walk-through and DocGen with the database, then tag.

On 2026-12-18 the INV retry ran:

- SQL memory gate: PASS (11.700／11.702／11.704 GiB).
- Real API E2E (`Invoke-RealApiE2E.ps1`): 80/80 passed. The first launch was stopped by the agent tool's 10-minute limit after 37 passing tests, not by a test failure; the full suite was then run to the end once with `-NoBuild`.
- README default-port smoke (`tests/smoke`, `npm test`): 1/1 passed.

Still open:

1. DocGen with the database still has 33 Errors from the FI／BI ui-spec sources. Fixing them is backlog order 8–9 (WU-DOC-P1-MAP, WU-DOC-P1-SRS). A module tag needs DocGen 0 Error.
2. No real-API INV spec exists. `WU-INV-011c` (one record checked in the real browser, the API response and SQL) and a three-role (admin／warehouse／viewer) walk-through of all 25 INV screens need new tests or a long manual pass. The phase 1 sprint rule forbids new tests.

## Decision

- INV, PUR and SD do not get tags one by one in order 7. All three tags are created in one step after WU-DOC-P1-SRS reaches DocGen 0 Error (order 9), or in the 12/30–31 buffer. At that point only re-check that `main` is green. Do not rerun the real E2E or smoke unless code has changed since the last pass.
- Role coverage for phase 1 tags counts the existing evidence: mock E2E cases for read-only and no-permission users on INV screens, and the real API E2E run with the finance, purchase, sales, manager and viewer accounts.
- `WU-INV-011c` and the full three-role INV walk-through move to phase 2 (P2), when tests may be added again.

## Consequences

- WU-INV-018 stays BLOCKED only for the DocGen tag gate. It has no failing test.
- The next work unit is WU-SD-QA. WU-PUR-009 is blocked by the same DocGen gate, and its FI_STMT_024 blocker was fixed in order 6.
- If later code changes touch INV, PUR or SD before the tags, run the real E2E once more before tagging.
