# ADR-256 — Purchase payment screens: split of WU-FI-006c and payment account map page (WU-FI-006c1)

Date: 2026-12-10. Status: Accepted (WU-FI-006c1).

## Context

WU-FI-006c covers three things: the purchase payment screens, the payment write-off screens, and a real-API E2E check.
Together they are more than one 90-minute round. The payment account map API (ADR-254) has no screen yet. Users need one
before a payment can post.

## Decision

- **Split 006c** into three units:
  - 006c1: purchase payment list (6.7), inline Create (6.8) and Edit/Detail (6.9) with submit, withdraw and delete, plus the
    payment account map page (6.34).
  - 006c2: payment write-off View/Create screens (6.15/6.16). They use the `unappliedOnly` payment list and show the
    `lineErrors` reason on each line.
  - 006c3: real-API Playwright with SQL assertions for both.
- **Same layout as existing pages.** The list and inline editor follow other payments (6.10–6.12, URL state, `payment=<id>`
  deep link). The map page follows the collection map (6.25). Its route is `/gl/purchase-payment-account-map` and it uses
  `GL.PAYMENT_MAP.VIEW`/`EDIT`.
- **Supplier choice** uses the MD supplier list (`/api/v1/md/suppliers`). It offers only active, Approved suppliers, and the
  server checks again on save and on submit. The same pattern already applies to fund accounts on the other-payment screen.
- **Honest posting wording.** A zero-step Posted submit says the payment was posted as an *unapplied* payment and that AP
  does not change until a write-off is approved. The list shows the committed unapplied amount only for Posted rows; other
  rows say "Not posted". It never shows 0.
- **Map readiness on the list.** It is shown only to users with `GL.PAYMENT_MAP.VIEW`, as a warning: missing, unusable or
  unreadable. Users without that permission get no guess.

## Consequences

The payment detail API carries no unapplied amount or journal ID, so the detail panel shows neither. The list does. Adding
both to the detail is backlog P3 (WU-FI-006c4).
