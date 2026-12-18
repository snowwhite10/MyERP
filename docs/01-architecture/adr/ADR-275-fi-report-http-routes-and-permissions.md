# ADR-275 — FI report HTTP routes, separate VIEW／EXPORT grants and export audit

Date: 2026-12-18T18:40:02+08:00

Status: Accepted (build-verified; AR real HTTP smoke passed; AP and Other blocked by named data findings)

Work unit: WU-BI-001b

## Context

WU-BI-001a14～a17 delivered `FiArDetailReportService`, `FiApDetailReportService` and `FiOtherIncomeExpenseReportService`. Each one serves first／continuation pages and a frozen export over a saved `ar_report_manifest`. None of them had an HTTP route. BI `api.md` proposed `/api/v1/bi/reports/{ar-details,ap-details,other-income-expenses}` with `BI.*` grants. However, the page, row and kind types (`ArApDetailPage`, `OtherIncomeExpensePage`, `OtherIncomeExpenseKind`) are FI Domain records. The BI module may reference only `*.Contracts`, and moving those records into Contracts would mean a large refactor of tested code during the first-phase sprint.

Two more problems came up:

- `FI.OTHER_REPORT.VIEW` (WU-BI-001a16) used a prefix that the FI module does not own. FI owns `GL/AR/AP/FA/CM/TAX` (`ErpModuleCatalog`), so `PermissionCatalog` threw at start-up. Architecture test `RequiredPermissionsAreDeclaredByModules` failed.
- `AR.DETAIL.VIEW` and `AP.DETAIL.VIEW` were constants only, so no role could hold them.

## Decision

1. FI owns the routes: `FinanceReportsController` (Swagger tag "FI - Reports") at `/api/v1/fi/reports/`:
   - `ar-details` and `ar-details/export`
   - `ap-details` and `ap-details/export`
   - `other-income-expenses` and `other-income-expenses/export`

   All six are GET. The query string carries the service query fields. Omitting `continuationToken` starts a new first page. The BI page (WU-BI-001c) calls these FI routes, as BI already does for FI statement sources.
2. Grants: `AR.DETAIL.VIEW/EXPORT`, `AP.DETAIL.VIEW/EXPORT` and `GL.OTHER_REPORT.VIEW/EXPORT` are declared in `FinancePermissions`. The other-report codes were renamed from `FI.OTHER_REPORT.*` to the GL prefix because the report is about GL income／expense accounts. Error codes keep `FI.OTHER_REPORT.*`. The seed gives FINANCE all six grants and MANAGER／VIEWER the three VIEW grants. An export route requires both VIEW and EXPORT. The services still recheck company-wide VIEW and the role digest on every call.
3. Export: the service builds the full CSV from the saved set before any byte is written. The controller then writes one `SECURITY/EXPORT` audit row through `FiReportExportAudit`. The row holds the report code, the filters and the row count, and never the token. The controller then sends the UTF-8 BOM plus content, with `Content-Disposition`, `Content-Language` and `X-Export-Row-Count`. If the audit write fails, the response is 500 and no file is sent. Header titles follow Accept-Language (zh-Hant default, zh-Hans, en) through `FiReportCsvHeaders`.
4. Status mapping reuses the services' ErpException mapping:
   - 401: anonymous
   - 403: missing grant or non-company scope
   - 404: unknown customer or supplier
   - 409: expired or gone manifest
   - 422: incomplete evidence, range too long or too many rows
   - 400: bad filter or changed／tampered token on `continuationToken`
   - 500: manifest integrity failure or invalid source evidence
5. The log-only message of `FI.AR_DETAIL／AP_DETAIL.SOURCE_INVALID` now lists the rule field errors. The 500 body is unchanged.

## Consequences

- BI `api.md` proposed BI routes are superseded by FI routes. No `BI.*_DETAIL` grants exist.
- Real HTTP smoke on the development database (`myerp`), run once: AR returned 401, 200 first and next, 400 for changed filter, tampered token, export token used as next, page size 0 and export without token, 404 for unknown customer, 403 for viewer export, and 200 CSV with BOM, zh-Hant headers and 13 rows. One audit row was written. OpenAPI lists all six operations with the documented responses.
- AP returned 500 `FI.AP_DETAIL.SOURCE_INVALID`. 5 of 13 posted payables and 3 allocations store 8.4000 TWD while TWD has 0 decimal places (`InvalidScale`). This is a posting／report scale-policy mismatch that predates this unit. It is tracked as WU-FI-AP-SCALE.
- Other returned 422 `FI.OTHER_REPORT.SOURCE_INCOMPLETE` (`MissingCategorySnapshot`). Posted documents from before the 001a16 snapshot migration have no category snapshot. Backfill is tracked as WU-FI-OTHER-SNAPSHOT-BACKFILL.
- Under first-phase §14, this unit adds no new automated tests. The existing FI architecture permission lists were extended to the new exact set. Before this change, `FinanceModuleTests` would have failed on `FI.OTHER_REPORT.VIEW`, and the architecture suite is now 2678/2678. BI-FIN-021～031 remain TODO.
