# ADR-262 — BI statement CSV follows the request language

Date: 2026-12-10T20:45:51+08:00  
Status: Accepted  
Work unit: WU-FI-009b4

## Context

ADR-261 made the client/supplier statement export write fixed English codes (`RowType,…`, `Opening`/`Line`/`Closing`, FI movement codes `Charge`/`Credit`/`Allocation`). MASTER_PROMPT 9.1 requires exports to follow the user's language, and the 009b2 review flagged it. Existing exports (for example `PurchaseInvoiceCsv`, ADR-202) resolve the language with `ErpProblemDetailsFactory.ResolveLanguage(Accept-Language)` and keep per-module static label tables rather than `.resx` resources; the frontend interceptor already sends `Accept-Language` for every API call.

## Decision

1. `StatementCsv` (Reporting module, `Application/`) holds zh-Hant / zh-Hans / en text for the eleven column titles, the three row types (opening balance / movement / closing balance) and movement kinds, using the statement pages' wording (`layout.statement.*`). Client: Charge 應收/应收/Charge, Credit 貸項/贷项/Credit, Allocation 收款核銷/收款核销/Collection applied. Supplier: Charge 應付/应付/Payable, Allocation 付款核銷/付款核销/Payment applied.
2. The controller resolves the language once per export (no header → zh-Hant, same as every other export) and echoes it in `Content-Language`.
3. Dates stay ISO (`yyyy-MM-dd`, `yyyy-MM-ddTHH:mm:ss`), numbers invariant, source module codes and IDs unchanged, so values are identical across languages and re-importable.
4. An FI movement kind BI does not know (for example a future kind, or `Credit` on a supplier statement) is written as its formula-safe code rather than failing the export or being hidden — matching the pages, which also show unknown kinds as sent.
5. Column count, row order, row-count header and manifest header are unchanged; the frontend's `checkStatementExport` counts rows only, so it is language-independent.

## Consequences

Files are readable by the user in their language; tools that parsed the English codes from ADR-261 must use column position instead (no such consumer exists). Adding a new FI movement kind needs a `StatementCsv` entry for translated output, otherwise it appears as its code.
