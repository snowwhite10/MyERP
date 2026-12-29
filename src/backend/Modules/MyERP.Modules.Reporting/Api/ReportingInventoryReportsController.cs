using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Reporting.Application;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Export;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;

namespace MyERP.Modules.Reporting.Api;

/// <summary>
/// BI 庫存進出存三報表（REQ_F4116.3.1～3，ADR-265）；只經 INV owner <see cref="IInventoryFlowReportSource"/> 讀取，
/// 不讀 inv_* 表、不重算數量。每頁同時要求 BI.INVENTORY_REPORT.VIEW 與 INV.REPORT.VIEW；INV 另重驗公司資料範圍。
/// </summary>
[ApiController]
[Route("api/v1/bi/reports")]
[Produces("application/json")]
public sealed class ReportingInventoryReportsController(IInventoryFlowReportSource source,
    ReportDocumentNumbers? numbers = null) : ControllerBase
{
    /// <summary>Inventory flow detail (REQ_F4116.3.2): every in-period Posted INV movement once, both transfer legs.</summary>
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
    public async Task<InventoryFlowReport<InventoryFlowDetailRow>> InventoryFlowDetail(
        [FromQuery] InventoryFlowReportQuery query, CancellationToken token) =>
        await NumberedAsync(await source.ReadDetailAsync(query, token), token);

    /// <summary>補上本頁各異動的來源單號（INV／PUR／SD 各自回答，只供顯示）；沒有任何單號可補時原樣回傳 INV 的頁。</summary>
    private async Task<InventoryFlowReport<InventoryFlowDetailRow>> NumberedAsync(
        InventoryFlowReport<InventoryFlowDetailRow> page, CancellationToken token)
    {
        if (numbers is null || page.Items.Count == 0) return page;
        static ReportDocumentRef Ref(InventoryFlowDetailRow r) =>
            new(ReportDocumentNumbers.InventorySourceModule(r.SourceType), r.SourceType, r.SourceId);
        var found = await numbers.ResolveAsync(page.Items.Select(Ref), token);
        return found.Count == 0 ? page : page with
        {
            Items = page.Items.Select(r => found.TryGetValue(Ref(r), out var no) ? r with { DocumentNo = no } : r)
                .ToArray()
        };
    }

    /// <summary>Inventory balance (REQ_F4116.3.1): opening + in − out = closing by item, warehouse and location.</summary>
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

    /// <summary>Inventory flow summary (REQ_F4116.3.3): the same detail set grouped by item, warehouse, location and direction.</summary>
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

    /// <summary>CSV of the viewed inventory-flow-detail source set: every saved in-period Posted movement once.</summary>
    /// <remarks>Requires BI.INVENTORY_REPORT.VIEW, BI.INVENTORY_REPORT.EXPORT and INV.REPORT.VIEW. Send the viewed
    /// sourceSetToken with the same filters and pageSize (page 1, no continuationToken); BI follows INV's nextToken to
    /// the last page so the file equals the viewed set, not a new capture. More than 10,000 rows or 500 reads
    /// (BI.REPORT.EXPORT_TOO_LARGE) or pages that are not one unchanged set (BI.REPORT.SOURCE_INCONSISTENT) return 422
    /// before any byte is written. Quantities are base units; INV gives no quantity totals across items, so the file
    /// has no total row. UTF-8 with BOM, formula-safe text; titles, source types and directions follow Accept-Language
    /// (zh-Hant default, zh-Hans, en), dates ISO, numbers invariant; Content-Language echoes it.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token INV rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE, BI.REPORT.SOURCE_INCONSISTENT or INV.REPORT.SOURCE_INCOMPLETE; no file is written.</response>
    [HttpGet("inventory-flow-detail/export")]
    [RequirePermission(ReportingPermissions.InventoryReportView)]
    [RequirePermission(ReportingPermissions.InventoryReportExport)]
    [RequirePermission("INV.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task InventoryFlowDetailExport([FromQuery] InventoryFlowReportQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, q => source.ReadDetailAsync(q, token));
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(InventoryExportView.Detail, "inventory-flow-detail", head, rows, (r, language) =>
            string.Join(',', InventoryReportCsv.SourceTypeCell(r.SourceType, language), r.MovementId.ToString(inv),
                r.SourceId.ToString(inv), r.SourceLineNo.ToString(inv),
                InventoryReportCsv.DirectionCell(r.Direction, language), r.ItemId.ToString(inv),
                r.WarehouseId.ToString(inv), Id(r.LocationId), r.Quantity.ToString(inv),
                r.BusinessDate.ToString("yyyy-MM-dd", inv), r.PostedAt.ToString("yyyy-MM-dd HH:mm:ss", inv)), token);
    }

    /// <summary>CSV of the viewed inventory-balance source set (opening + in − out = closing per key).</summary>
    /// <remarks>Same grants, sourceSetToken protocol, limits, consistency and language rules as
    /// inventory-flow-detail/export; the negative-closing flag is translated.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token INV rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE, BI.REPORT.SOURCE_INCONSISTENT or INV.REPORT.SOURCE_INCOMPLETE; no file is written.</response>
    [HttpGet("inventory-balance/export")]
    [RequirePermission(ReportingPermissions.InventoryReportView)]
    [RequirePermission(ReportingPermissions.InventoryReportExport)]
    [RequirePermission("INV.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task InventoryBalanceExport([FromQuery] InventoryFlowReportQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, q => source.ReadBalanceAsync(q, token));
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(InventoryExportView.Balance, "inventory-balance", head, rows, (r, language) =>
            string.Join(',', r.ItemId.ToString(inv), r.WarehouseId.ToString(inv), Id(r.LocationId),
                r.OpeningQuantity.ToString(inv), r.InboundQuantity.ToString(inv), r.OutboundQuantity.ToString(inv),
                r.ClosingQuantity.ToString(inv), InventoryReportCsv.YesNo(r.NegativeClosing, language)), token);
    }

    /// <summary>CSV of the viewed inventory-flow-summary source set (item, warehouse, location and direction).</summary>
    /// <remarks>Same grants, sourceSetToken protocol, limits, consistency and language rules as
    /// inventory-flow-detail/export.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token INV rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">INV.REPORT.MANIFEST_EXPIRED: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE, BI.REPORT.SOURCE_INCONSISTENT or INV.REPORT.SOURCE_INCOMPLETE; no file is written.</response>
    [HttpGet("inventory-flow-summary/export")]
    [RequirePermission(ReportingPermissions.InventoryReportView)]
    [RequirePermission(ReportingPermissions.InventoryReportExport)]
    [RequirePermission("INV.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task InventoryFlowSummaryExport([FromQuery] InventoryFlowReportQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, q => source.ReadSummaryAsync(q, token));
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(InventoryExportView.Summary, "inventory-flow-summary", head, rows, (r, language) =>
            string.Join(',', r.ItemId.ToString(inv), r.WarehouseId.ToString(inv), Id(r.LocationId),
                InventoryReportCsv.DirectionCell(r.Direction, language), r.MovementCount.ToString(inv),
                r.Quantity.ToString(inv)), token);
    }

    /// <summary>Reopens the viewed set (sourceSetToken, page 1), then follows each nextToken with the same filters.</summary>
    private static async Task<(InventoryFlowReport<TRow> Head, List<TRow> Rows)> CollectAsync<TRow>(
        InventoryFlowReportQuery query, Func<InventoryFlowReportQuery, Task<InventoryFlowReport<TRow>>> read)
    {
        FrozenReportExport.ValidateRequest(query.SourceSetToken, query.ContinuationToken, query.Page);
        InventoryFlowReport<TRow>? head = null;
        var (_, rows) = await FrozenReportExport.CollectAsync(query.PageSize, async next =>
        {
            var page = await read(next is null ? query : query with { SourceSetToken = null, ContinuationToken = next });
            head ??= page;
            return new FrozenExportPage<TRow>(page.Page, page.TotalCount, Fingerprint(page), page.SourceSetToken,
                page.NextToken, page.Items);
        });
        return (head!, rows);
    }

    /// <summary>Canonical text of the full-set facts every page of one saved INV set repeats (dates and all counts).</summary>
    private static string Fingerprint<TRow>(InventoryFlowReport<TRow> page)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = page.Totals;
        return string.Join('|', page.From.ToString("yyyy-MM-dd", inv), page.Through.ToString("yyyy-MM-dd", inv),
            t.SourceRowCount.ToString(inv), t.OpeningRowCount.ToString(inv), t.MovementCount.ToString(inv),
            t.InboundCount.ToString(inv), t.OutboundCount.ToString(inv), t.BalanceRowCount.ToString(inv),
            t.NegativeClosingCount.ToString(inv));
    }

    private static string Id(long? id) => id?.ToString(CultureInfo.InvariantCulture) ?? "";

    /// <summary>Writes header and rows only: INV full-set totals are counts across items with different base units,
    /// so BI adds no total row (the row count is in X-Export-Row-Count).</summary>
    private async Task WriteAsync<TRow>(InventoryExportView view, string name, InventoryFlowReport<TRow> head,
        List<TRow> rows, Func<TRow, string, string> line, CancellationToken token)
    {
        var inv = CultureInfo.InvariantCulture;
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = string.Create(inv,
            $"attachment; filename={name}-{head.From:yyyyMMdd}-{head.Through:yyyyMMdd}.csv");
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rows.Count.ToString(inv);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, InventoryReportCsv.HeaderLine(view, language), token);
        foreach (var row in rows)
            await CsvExportWriter.WriteLineAsync(writer, line(row, language), token);
        await writer.FlushAsync(token);
    }
}

