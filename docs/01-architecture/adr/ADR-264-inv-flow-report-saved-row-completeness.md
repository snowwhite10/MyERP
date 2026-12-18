# ADR-264 — INV flow report saved-row completeness and high-volume checks

Date: 2026-12-10T22:42:02+08:00  
Status: Accepted  
Work unit: WU-BI-002b3

## Context

ADR-263 rejects a saved inventory report source with 422 `INV.REPORT.SOURCE_INCOMPLETE` when its SHA, JSON, count or order is wrong. BI-INV-FREEZE-004/006 also need "malformed source rejects the whole request" and "missing original movement reference yields an incomplete result". The 002b3 error-injection tests rewrite `rows_json` **with a matching SHA** (for example a damaged backup restore, or an edit by someone with table access who also recomputes the hash). Such a set could:

- carry a row outside the saved item, warehouse or location filter, so a filtered report shows another item's quantities;
- lose its source reference (empty source type, source ID, line number, item or warehouse 0, location 0, undefined direction) while still adding to totals.

The loader accepted both.

## Decision

1. `InventoryMovementManifestSource.LoadAsync` checks every saved row before any view is built: positive movement ID and quantity, a business date set and no later than the end date, a non-empty source type, positive source ID and line number, positive item and warehouse IDs, a null or positive location ID, a defined direction, and the saved item, warehouse and location filters. If any row fails, the whole set is rejected (`InvalidDataException` → 422 `INV.REPORT.SOURCE_INCOMPLETE`). No partial pages are returned.
2. The loader does not re-join `inv_stock_movement` or MD. The frozen set is the evidence, and a re-join would make old pages depend on later master-data state. Inactive or soft-deleted MD items keep their historical IDs in both new and saved sets.
3. The 100,000-row bound counts only rows up to the inclusive end date across all three views. Movements after the end date never count. One more row in range rejects detail, balance and summary with 422 `INV.REPORT.SOURCE_LIMIT`, and no manifest is saved. Sets saved earlier keep paging unchanged.
4. For the high-volume tests, the test writes reference and movement rows straight into a dedicated test company with set-based SQL. It never touches the stock balance tables, and the report reads only movements. Rows past the end date and the row that goes over the limit go through the real posting service.

## Consequences

- No migration and no API shape change. The added row checks are O(n) over the deserialized set, which is small next to the JSON parse.
- A set whose rows were truncated consistently (count and SHA recomputed) still passes. Detecting that would need the live re-join from point 2 that we rejected. Normal protection comes from audit-table rules and database permissions.
- Continuation reads first load the manifest header without `rows_json`, and stream the large column (`SequentialAccess` + `TextReader`) only after the actor, digest, expiry and filter binding match. The 100,000-row capture plus the first page took about 4 s in the integration run, and two continuations about 2 s.
