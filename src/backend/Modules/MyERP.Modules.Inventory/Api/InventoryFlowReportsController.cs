using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Inventory.Api;

/// <summary>
/// 庫存進出存三報表（REQ_F4117.4.1～3，ADR-263）：同一保存 Posted 流水集合（含期初）的明細、結存與匯總。
/// 首頁（無 token）保存新集合；<c>continuationToken</c> 續讀同一視圖，<c>sourceSetToken</c> 以同一集合開另一視圖。
/// 每頁重驗 <c>INV.REPORT.VIEW</c> 與公司資料範圍；集合 10 分鐘後過期。數量為基本單位，不代表金額。
/// </summary>
[ApiController]
[Route("api/v1/inv/reports")]
[Produces("application/json")]
[Tags("INV - Inventory Flow Reports")]
public sealed class InventoryFlowReportsController(IInventoryFlowReportSource reports) : ControllerBase
{
    /// <summary>期內每筆 Posted 異動一列（調撥兩腿各一列），按業務日期、異動 ID 排序。</summary>
    /// <response code="400">日期、篩選、頁碼、排序或 token 無效，或 token 與目前篩選不符。</response>
    /// <response code="403">缺少 INV.REPORT.VIEW、非公司資料範圍或不屬於該公司。</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED：保存集合已過期，請重新查詢。</response>
    /// <response code="422">INV.REPORT.SOURCE_LIMIT（超過 100,000 來源列）或 INV.REPORT.SOURCE_INCOMPLETE（保存集合不完整）。</response>
    [HttpGet("inventory-flow-detail")]
    [RequirePermission(InventoryPermissions.ReportView)]
    [ProducesResponseType<InventoryFlowReport<InventoryFlowDetailRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<InventoryFlowReport<InventoryFlowDetailRow>> Detail([FromQuery] InventoryFlowReportQuery query,
        CancellationToken token) => reports.ReadDetailAsync(query, token);

    /// <summary>物料＋倉庫＋儲位結存：期初＋期內入－期內出＝期末；含期內無異動但有期初的鍵。</summary>
    /// <response code="400">日期、篩選、頁碼、排序或 token 無效，或 token 與目前篩選不符。</response>
    /// <response code="403">缺少 INV.REPORT.VIEW、非公司資料範圍或不屬於該公司。</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED：保存集合已過期，請重新查詢。</response>
    /// <response code="422">INV.REPORT.SOURCE_LIMIT 或 INV.REPORT.SOURCE_INCOMPLETE。</response>
    [HttpGet("inventory-balance")]
    [RequirePermission(InventoryPermissions.ReportView)]
    [ProducesResponseType<InventoryFlowReport<InventoryBalanceRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<InventoryFlowReport<InventoryBalanceRow>> Balance([FromQuery] InventoryFlowReportQuery query,
        CancellationToken token) => reports.ReadBalanceAsync(query, token);

    /// <summary>同一期內明細按物料＋倉庫＋儲位＋方向分組的筆數與數量。</summary>
    /// <response code="400">日期、篩選、頁碼、排序或 token 無效，或 token 與目前篩選不符。</response>
    /// <response code="403">缺少 INV.REPORT.VIEW、非公司資料範圍或不屬於該公司。</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED：保存集合已過期，請重新查詢。</response>
    /// <response code="422">INV.REPORT.SOURCE_LIMIT 或 INV.REPORT.SOURCE_INCOMPLETE。</response>
    [HttpGet("inventory-flow-summary")]
    [RequirePermission(InventoryPermissions.ReportView)]
    [ProducesResponseType<InventoryFlowReport<InventoryFlowSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<InventoryFlowReport<InventoryFlowSummaryRow>> Summary([FromQuery] InventoryFlowReportQuery query,
        CancellationToken token) => reports.ReadSummaryAsync(query, token);
}
