# ADR-265 — BI inventory flow report facade and WU-BI-002c split

Date: 2026-12-11T01:01:05+08:00  
Status: Accepted  
Work unit: WU-BI-002c4

## Context

WU-BI-002c ("operational report HTTP/Swagger, frozen export and three-language light/dark pages") covers PUR, SD and INV and would take well over 90 minutes. The PUR (002c1/c2) and SD tracking (002c3) BI facades already exist. INV has an owner contract, `IInventoryFlowReportSource` (ADR-263/264), but no BI route yet. The BI api.md design table proposed a single `IInventoryReportSource.ReadPostedFlowAsync`. The owner shipped three view reads instead.

On 2026-12-10, GHSA-jhxf-6qff-p2jg (CVE-2026-128145, .NET DoS) was published for `Microsoft.Bcl.Cryptography` 10.0.0–10.0.15. NuGet audit (NU1903, treated as an error) stopped every backend build. The package comes in transitively through `Microsoft.IdentityModel.Tokens` 8.19.2 (JWT bearer).

## Decision

1. Split 002c into these units:
   - **002c4**: BI INV facade (this ADR).
   - **002c5**: BI SD detail and summary facades (`sales-detail`, `sales-by-product`, `sales-by-client`) over the existing `ISalesReportSource` reads.
   - **002c6**: frozen CSV export for the purchase, sales and inventory views.
   - **002c7**: Angular report pages in three languages and light/dark, with Playwright QA.

   The parent 002c does not count as done until every child is done.
2. `GET /api/v1/bi/reports/inventory-flow-detail`, `/inventory-balance` and `/inventory-flow-summary` (`ReportingInventoryReportsController`):
   - Each route requires **both** `BI.INVENTORY_REPORT.VIEW` (new BI permission) and `INV.REPORT.VIEW`.
   - Each route passes the complete `InventoryFlowReportQuery` to the matching owner method and returns `InventoryFlowReport<T>` unchanged.
   - BI does not read `inv_*` tables, recompute quantities, or issue its own tokens. Continuation and `sourceSetToken` are INV's tokens, so a BI-issued source set can be opened through either the BI or the INV route.
3. A revoked BI grant fails the next BI page with 403. The role change also changes INV's actor digest, so the same cursor becomes 400 on the INV route as well. Saved rows are never replayed.
4. Pin `Microsoft.Bcl.Cryptography` 10.0.16 centrally. Reference it directly from `MyERP.Shared.Infrastructure`, as with the earlier `System.Security.Cryptography.Pkcs` pin, so that nearest-wins resolution moves every project to the patched version. Do not suppress NU1903.

## Consequences

- The BI design table row for inventory now names the real owner contract.
- Export (BI-INV-FREEZE-008) and the UI part of BI-INV-FREEZE-005/007 (E) remain open under 002c6/002c7.
- No migration. The new permission is registered through `ReportingPermissions` and seeded by the existing module/action rules.
