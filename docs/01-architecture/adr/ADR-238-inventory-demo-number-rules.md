# ADR-238 — INV demo number rules through the SYS seed contract

Date: 2026-11-30T04:22:51+08:00

Status: Accepted

## Context

INV transfer, stocktake, assembly, disassembly, other receipt and other issue take a document number with
`INumberGenerator.NextAsync` in the create transaction (ADR-054／062). Without an active rule the create is refused with 422
`SYS.NUMBER_RULE.NOT_CONFIGURED`. WU-PUR-007e6a (ADR-232) found that PUR had no demo rules; reviewing the same gap showed
that only FI, SD and (after 007e6a) PUR implement `ISeedNumberRuleProvider` (ADR-135). On a seeded Development database
every INV document create therefore failed until an administrator configured six rules by hand. Integration tests use fake
number generators and mocked E2E fakes the API, so neither could see it.

## Decision

1. INV registers `InventoryNumberRuleSeeds` (Infrastructure／Seeding) as a singleton `ISeedNumberRuleProvider`; INV writes no
   SYS table, the SYS `NumberRuleDemoSeeder` validates and inserts.
2. Six rules, each prefix + year-month + 4 digits, reset monthly (seed contract defaults), names in Traditional Chinese like
   the other modules:

   | Document type | Name | Prefix |
   |---|---|---|
   | INV.TRANSFER | 調撥單 | TF |
   | INV.STOCKTAKE | 盤點單 | ST |
   | INV.ASSEMBLY | 組裝單 | AS |
   | INV.DISASSEMBLY | 拆卸單 | DA |
   | INV.OTHER_RECEIPT | 其他入庫 | OR |
   | INV.OTHER_ISSUE | 其他出庫 | OI |

   Prefixes do not collide with existing seeded prefixes (OP／RC／RS／SQ／SO／DN／SI／SR／PR／RFQ／PO／GR／PRT), so users can
   tell document origin from the number alone.
3. Document type strings come from the services' `DocumentType` constants so the seed cannot drift from what is requested.
4. Existing rules (user-edited or deactivated) are never changed; the seeder only adds missing ones (ADR-135).

## Consequences

- After `--seed`, INV documents can be created on Development without manual setup; the 12 rules (6 × TW01／HK01) were
  verified by SQL read-back on the local `myerp` database.
- Test INV-NRSEED-001 in `NumberRuleSeedTests` (red before registration, green after) covers rule values per company and
  number issuance; the shared "missing count" test now includes INV types.
- Remaining modules (PP, QM, PM, CRM, HR, PS, SCM) should declare their providers when their first numbered document lands
  (same contract). With INV, SD (005b3a) and PUR (007e6a) WU-SYS-NUMSEED-MODULES is fully covered and closed.
