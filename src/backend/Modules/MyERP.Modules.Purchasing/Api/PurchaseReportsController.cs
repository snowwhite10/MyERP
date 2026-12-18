using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Purchasing.Api;

/// <summary>PUR 擁有者報表讀取（WU-BI-002a1、ADR-240）：唯讀，BI 報表頁（WU-BI-002c）另以 BI 權限包裝。</summary>
[ApiController]
[Route("api/v1/pur/reports")]
public sealed class PurchaseReportsController(IPurchaseReportSource reports) : ControllerBase
{
    /// <summary>
    /// Purchase order tracking (REQ_F4117.1.1): one row per line of an Approved or Cancelled, non-deleted order whose
    /// business date is within the inclusive <c>from</c>..<c>through</c> range (both required, at most 366 days).
    /// Ordered, Posted received, Posted returned and pending-receipt quantities are separate; open = ordered − Posted
    /// received for Approved lines and 0 for Cancelled ones. Needs PUR.REPORT.VIEW; the role's data scope applies.
    /// </summary>
    /// <remarks>
    /// Filters: <c>supplierId</c>, <c>materialId</c>, <c>openOnly</c>; paging <c>page</c>／<c>pageSize</c> (1–200); fixed
    /// sort business date → order ID → line number (<c>sort</c> is rejected). Totals cover the full filtered set. Supplier
    /// and material code/name come from saved MD references (inactive still shown; deleted are null). The first page
    /// saves a complete SQL Snapshot source set when another page exists, then returns <c>nextToken</c>. Pass that
    /// token with the same filters and page size to read the frozen next page. A changed/tampered token returns 400;
    /// an expired or missing manifest returns 409. Every continuation rechecks PUR.REPORT.VIEW and data scope.
    /// </remarks>
    [HttpGet("order-tracking")]
    [RequirePermission(PurchasingPermissions.ReportView)]
    [ProducesResponseType<PurchaseOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseOrderTrackingReport> OrderTracking([FromQuery] PurchaseOrderTrackingQuery query,
        CancellationToken token) => reports.ReadOrderTrackingAsync(query, token);

    /// <summary>
    /// Purchase detail (REQ_F4117.1.2): one row per saved source line — Approved order line (order date), Posted receipt
    /// line (receipt date) and Posted return line (return date) — each counted once, filtered by its own business date
    /// within the inclusive <c>from</c>..<c>through</c> range (both required, at most 366 days). Needs PUR.REPORT.VIEW;
    /// the role's data scope applies to each document's owner/branch/department.
    /// </summary>
    /// <remarks>
    /// Filters: <c>supplierId</c>, <c>materialId</c>; paging <c>page</c>／<c>pageSize</c> (1–200); fixed sort business
    /// date → source type (Order, Receipt, Return) → document ID → line number (<c>sort</c> is rejected). Quantities are
    /// in the material's base unit. Saved original net/tax/gross exist only on order rows; receipt and return rows carry
    /// the order line's saved unit price and null amounts. Totals cover the full set: line counts per source type and
    /// ordered amounts per currency. Cancelled orders and Draft/PendingApproval/Rejected documents are excluded. Read-only.
    /// The first page saves the complete source rows under SQL Snapshot and returns nextToken when more pages exist.
    /// The continuation retains the same rows, links, saved names and full-set totals; expired manifests return 409.
    /// The returned sourceSetToken can start either summary from exactly these saved rows with unchanged filters/page size.
    /// </remarks>
    [HttpGet("purchase-detail")]
    [RequirePermission(PurchasingPermissions.ReportView)]
    [ProducesResponseType<PurchaseDetailReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseDetailReport> PurchaseDetail([FromQuery] PurchaseMovementQuery query,
        CancellationToken token) => reports.ReadPurchaseDetailAsync(query, token);

    /// <summary>
    /// Purchase summary by product (REQ_F4117.1.3): the purchase-detail set grouped by material and currency. Ordered,
    /// Posted received and Posted returned quantities are separate (a return does not net against receipts); ordered
    /// net/tax/gross are summed per currency. Needs PUR.REPORT.VIEW.
    /// </summary>
    /// <remarks>Same filters as purchase-detail; groups are paged in fixed order material ID → currency; <c>totalCount</c>
    /// is the number of groups and <c>totals</c> equals the purchase-detail totals for the same filters. Each summary
    /// derives from one saved complete detail-row set; nextToken retains those groups and totals across pages. Pass
    /// sourceSetToken from detail or either summary to start this view from the same saved rows. Do not combine tokens.</remarks>
    [HttpGet("summary-by-product")]
    [RequirePermission(PurchasingPermissions.ReportView)]
    [ProducesResponseType<PurchaseSummaryReport<PurchaseProductSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseSummaryReport<PurchaseProductSummaryRow>> SummaryByProduct(
        [FromQuery] PurchaseMovementQuery query, CancellationToken token) =>
        reports.ReadSummaryByProductAsync(query, token);

    /// <summary>
    /// Purchase summary by supplier (REQ_F4117.1.4): the purchase-detail set grouped by supplier and currency with line
    /// counts per source type and ordered net/tax/gross. Quantities are not summed across materials. Inactive suppliers
    /// keep their saved code/name. Needs PUR.REPORT.VIEW.
    /// </summary>
    /// <remarks>Same filters as purchase-detail; groups are paged in fixed order supplier ID → currency; <c>totals</c>
    /// equals the purchase-detail totals for the same filters. Each summary derives from one saved complete detail-row
    /// set; nextToken retains those groups and totals across pages. Pass sourceSetToken from detail or either summary
    /// to start this view from the same saved rows. Do not combine tokens. Read-only.</remarks>
    [HttpGet("summary-by-supplier")]
    [RequirePermission(PurchasingPermissions.ReportView)]
    [ProducesResponseType<PurchaseSummaryReport<PurchaseSupplierSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseSummaryReport<PurchaseSupplierSummaryRow>> SummaryBySupplier(
        [FromQuery] PurchaseMovementQuery query, CancellationToken token) =>
        reports.ReadSummaryBySupplierAsync(query, token);
}
