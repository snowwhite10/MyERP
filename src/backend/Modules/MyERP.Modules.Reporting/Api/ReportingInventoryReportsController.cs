using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>
/// BI 庫存進出存三報表（REQ_F4117.4.1～3，ADR-265）；只經 INV owner <see cref="IInventoryFlowReportSource"/> 讀取，
/// 不讀 inv_* 表、不重算數量。每頁同時要求 BI.INVENTORY_REPORT.VIEW 與 INV.REPORT.VIEW；INV 另重驗公司資料範圍。
/// </summary>
[ApiController]
[Route("api/v1/bi/reports")]
[Produces("application/json")]
public sealed class ReportingInventoryReportsController(IInventoryFlowReportSource source) : ControllerBase
{
    /// <summary>Inventory flow detail (REQ_F4117.4.2): every in-period Posted INV movement once, both transfer legs.</summary>
    /// <remarks>Requires BI.INVENTORY_REPORT.VIEW and INV.REPORT.VIEW (company data scope) on every page. Required
    /// inclusive from/through at most 366 days; optional positive itemId/warehouseId/locationId; pageSize 1–200;
    /// fixed sort (sort is rejected). The first page saves one INV source set (opening plus in-period Posted rows,
    /// 10-minute expiry); pass nextToken as continuationToken, or sourceSetToken to open another view of the same set
    /// with unchanged filters and page size. Quantities are base units, not amounts. Read-only.</remarks>
    /// <response code="400">Invalid dates, filters, paging, sort or token, or a token that does not match the request.</response>
    /// <response code="403">Missing either VIEW grant, non-company data scope, or not a member of the company.</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED: the saved set expired; run the report again.</response>
    /// <response code="422">INV.REPORT.SOURCE_LIMIT (over 100,000 source rows) or INV.REPORT.SOURCE_INCOMPLETE.</response>
    [HttpGet("inventory-flow-detail")]
    [RequirePermission(ReportingPermissions.InventoryReportView)]
    [RequirePermission("INV.REPORT.VIEW")]
    [ProducesResponseType<InventoryFlowReport<InventoryFlowDetailRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<InventoryFlowReport<InventoryFlowDetailRow>> InventoryFlowDetail(
        [FromQuery] InventoryFlowReportQuery query, CancellationToken token) => source.ReadDetailAsync(query, token);

    /// <summary>Inventory balance (REQ_F4117.4.1): opening + in − out = closing by item, warehouse and location.</summary>
    /// <remarks>Same filters, permissions and token protocol as inventory-flow-detail; keys with an opening but no
    /// in-period movement are included and negative closings are flagged.</remarks>
    /// <response code="400">Invalid dates, filters, paging, sort or token, or a token that does not match the request.</response>
    /// <response code="403">Missing either VIEW grant, non-company data scope, or not a member of the company.</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED: the saved set expired; run the report again.</response>
    /// <response code="422">INV.REPORT.SOURCE_LIMIT or INV.REPORT.SOURCE_INCOMPLETE.</response>
    [HttpGet("inventory-balance")]
    [RequirePermission(ReportingPermissions.InventoryReportView)]
    [RequirePermission("INV.REPORT.VIEW")]
    [ProducesResponseType<InventoryFlowReport<InventoryBalanceRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<InventoryFlowReport<InventoryBalanceRow>> InventoryBalance(
        [FromQuery] InventoryFlowReportQuery query, CancellationToken token) => source.ReadBalanceAsync(query, token);

    /// <summary>Inventory flow summary (REQ_F4117.4.3): the same detail set grouped by item, warehouse, location and direction.</summary>
    /// <remarks>Same filters, permissions and token protocol as inventory-flow-detail.</remarks>
    /// <response code="400">Invalid dates, filters, paging, sort or token, or a token that does not match the request.</response>
    /// <response code="403">Missing either VIEW grant, non-company data scope, or not a member of the company.</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED: the saved set expired; run the report again.</response>
    /// <response code="422">INV.REPORT.SOURCE_LIMIT or INV.REPORT.SOURCE_INCOMPLETE.</response>
    [HttpGet("inventory-flow-summary")]
    [RequirePermission(ReportingPermissions.InventoryReportView)]
    [RequirePermission("INV.REPORT.VIEW")]
    [ProducesResponseType<InventoryFlowReport<InventoryFlowSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<InventoryFlowReport<InventoryFlowSummaryRow>> InventoryFlowSummary(
        [FromQuery] InventoryFlowReportQuery query, CancellationToken token) => source.ReadSummaryAsync(query, token);
}

