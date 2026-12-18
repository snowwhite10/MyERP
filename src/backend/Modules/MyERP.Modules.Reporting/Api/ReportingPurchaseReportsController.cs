using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Reporting.Application;
using MyERP.Shared.Export;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;

namespace MyERP.Modules.Reporting.Api;

/// <summary>BI 採購報表；只經 PUR 已驗證的來源契約讀取。</summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingPurchaseReportsController(IPurchaseReportSource source) : ControllerBase
{
    /// <summary>
    /// Purchase order tracking (REQ_F4117.1.1): return PUR's current-company, scoped, committed order-line report.
    /// Requires both BI.PURCHASE_REPORT.VIEW and PUR.REPORT.VIEW. BI never reads PUR tables.
    /// </summary>
    /// <remarks>
    /// Required inclusive from/through span at most 366 days. Optional positive supplierId/materialId and openOnly;
    /// pageSize 1–200, fixed sort. Each row separates ordered, Posted received, Posted returned, pending receipt and
    /// open quantity. Totals cover all eligible rows. Pass nextToken as continuationToken with unchanged filters/page
    /// size to read the same saved source set; every request rechecks both permissions and PUR's current SYS scope.
    /// Invalid or changed tokens return 400; expired/corrupt saved sets return 409. Read-only.
    /// </remarks>
    [HttpGet("purchase-order-tracking")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseOrderTrackingReport> PurchaseOrderTracking([FromQuery] PurchaseOrderTrackingQuery query,
        CancellationToken token) => source.ReadOrderTrackingAsync(query, token);

    /// <summary>Export the viewed, saved purchase order tracking set as a complete CSV.</summary>
    /// <remarks>Requires BI VIEW/EXPORT and PUR VIEW. Pass the first page's sourceSetToken with unchanged filters
    /// and pageSize; page must be 1 and continuationToken absent. The entire set is checked before writing.
    /// Limits: 10,000 rows and 500 pages. UTF-8 BOM, formula-safe cells, Accept-Language headings.</remarks>
    [HttpGet("purchase-order-tracking/export")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission(ReportingPermissions.PurchaseReportExport)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task PurchaseOrderTrackingExport([FromQuery] PurchaseOrderTrackingQuery query,
        [FromServices] ReportingExportAudit audit, CancellationToken token)
    {
        FrozenReportExport.ValidateRequest(query.SourceSetToken, query.ContinuationToken, query.Page);
        PurchaseOrderTrackingReport? first = null;
        var (_, rows) = await FrozenReportExport.CollectAsync(query.PageSize, async next =>
        {
            var page = await source.ReadOrderTrackingAsync(next is null ? query : query with
                { SourceSetToken = null, ContinuationToken = next }, token);
            first ??= page;
            var totals = page.Totals;
            return new FrozenExportPage<PurchaseOrderTrackingRow>(page.Page, page.TotalCount,
                $"{page.From:yyyy-MM-dd}|{page.Through:yyyy-MM-dd}|{totals.LineCount}|{totals.OpenLineCount}|{totals.CancelledLineCount}",
                page.SourceSetToken, page.NextToken, page.Items);
        });
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        await audit.RecordAsync("purchase-order-tracking", rows.Count, first!.From, first.Through, token);
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename=purchase-order-tracking-{first!.From:yyyyMMdd}-{first.Through:yyyyMMdd}.csv";
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rows.Count.ToString(CultureInfo.InvariantCulture);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, TrackingReportCsv.Header(false, language), token);
        foreach (var row in rows)
            await CsvExportWriter.WriteLineAsync(writer, TrackingReportCsv.Purchase(row, language), token);
        await writer.FlushAsync(token);
    }

    /// <summary>Purchase detail (REQ_F4117.1.2): Approved order and Posted receipt/return lines from PUR.</summary>
    /// <remarks>Both BI.PURCHASE_REPORT.VIEW and PUR.REPORT.VIEW are checked on every page. Required inclusive
    /// from/through span at most 366 days; optional positive supplierId/materialId; pageSize 1–200 and fixed sort.
    /// Pass nextToken as continuationToken, or share sourceSetToken with either summary using unchanged filters and
    /// page size. Invalid, changed or cross-view tokens return 400; expired/corrupt saved sets return 409.</remarks>
    [HttpGet("purchase-detail")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseDetailReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseDetailReport> PurchaseDetail([FromQuery] PurchaseMovementQuery query,
        CancellationToken token) => source.ReadPurchaseDetailAsync(query, token);

    /// <summary>Purchase summary by product and currency (REQ_F4117.1.3), from PUR's saved detail set.</summary>
    /// <remarks>Uses the purchase-detail filters and sourceSetToken protocol. Both BI and PUR VIEW permissions
    /// are checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("purchase-by-product")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseSummaryReport<PurchaseProductSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseSummaryReport<PurchaseProductSummaryRow>> PurchaseByProduct(
        [FromQuery] PurchaseMovementQuery query, CancellationToken token) =>
        source.ReadSummaryByProductAsync(query, token);

    /// <summary>Purchase summary by supplier and currency (REQ_F4117.1.4), from PUR's saved detail set.</summary>
    /// <remarks>Uses the purchase-detail filters and sourceSetToken protocol. Both BI and PUR VIEW permissions
    /// are checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("purchase-by-supplier")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [ProducesResponseType<PurchaseSummaryReport<PurchaseSupplierSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PurchaseSummaryReport<PurchaseSupplierSummaryRow>> PurchaseBySupplier(
        [FromQuery] PurchaseMovementQuery query, CancellationToken token) =>
        source.ReadSummaryBySupplierAsync(query, token);

    /// <summary>CSV of the viewed purchase-detail source set: every saved order/receipt/return row, then per-currency totals.</summary>
    /// <remarks>Requires BI.PURCHASE_REPORT.VIEW, BI.PURCHASE_REPORT.EXPORT and PUR.REPORT.VIEW. Send the viewed
    /// sourceSetToken with the same filters and pageSize (page 1, no continuationToken); BI follows PUR's nextToken
    /// to the last page so the file equals the viewed set, not a new capture. More than 10,000 rows
    /// (BI.REPORT.EXPORT_TOO_LARGE) or pages that are not one unchanged set (BI.REPORT.SOURCE_INCONSISTENT) return 422
    /// before any byte is written. UTF-8 with BOM, formula-safe text; titles, source types and statuses follow
    /// Accept-Language (zh-Hant default, zh-Hans, en), dates ISO, numbers invariant; Content-Language echoes it.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token PUR rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">PUR.REPORT.MANIFEST_EXPIRED / MANIFEST_CORRUPT: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE or BI.REPORT.SOURCE_INCONSISTENT; no file is written.</response>
    [HttpGet("purchase-detail/export")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission(ReportingPermissions.PurchaseReportExport)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task PurchaseDetailExport([FromQuery] PurchaseMovementQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, async q =>
        {
            var p = await source.ReadPurchaseDetailAsync(q, token);
            return (p.From, p.Through, p.Totals, new FrozenExportPage<PurchaseDetailRow>(p.Page, p.TotalCount,
                Fingerprint(p.From, p.Through, p.Totals), p.SourceSetToken, p.NextToken, p.Items));
        });
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(PurchaseExportView.Detail, "purchase-detail", head, rows, (r, language) => string.Join(',',
            PurchaseReportCsv.SourceTypeCell(r.SourceType, language), CsvExportWriter.Cell(r.DocumentNo),
            r.DocumentId.ToString(inv), r.BusinessDate.ToString("yyyy-MM-dd", inv),
            PurchaseReportCsv.StatusCell(r.Status, language), r.LineNo.ToString(inv),
            CsvExportWriter.Cell(r.SupplierCode), CsvExportWriter.Cell(r.SupplierName),
            CsvExportWriter.Cell(r.MaterialCode), CsvExportWriter.Cell(r.MaterialName), r.Quantity.ToString(inv),
            r.UnitPrice.ToString(inv), CsvExportWriter.Cell(r.Currency), Amount(r.OriginalNet),
            Amount(r.OriginalTax), Amount(r.OriginalGross)), 12, token);
    }

    /// <summary>CSV of the viewed purchase-by-product source set, then per-currency totals.</summary>
    /// <remarks>Same grants, sourceSetToken protocol, limits, consistency and language rules as purchase-detail/export.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token PUR rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">PUR.REPORT.MANIFEST_EXPIRED / MANIFEST_CORRUPT: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE or BI.REPORT.SOURCE_INCONSISTENT; no file is written.</response>
    [HttpGet("purchase-by-product/export")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission(ReportingPermissions.PurchaseReportExport)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task PurchaseByProductExport([FromQuery] PurchaseMovementQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, async q =>
        {
            var p = await source.ReadSummaryByProductAsync(q, token);
            return (p.From, p.Through, p.Totals, new FrozenExportPage<PurchaseProductSummaryRow>(p.Page,
                p.TotalCount, Fingerprint(p.From, p.Through, p.Totals), p.SourceSetToken, p.NextToken, p.Items));
        });
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(PurchaseExportView.ByProduct, "purchase-by-product", head, rows, (r, _) => string.Join(',',
            CsvExportWriter.Cell(r.MaterialCode), CsvExportWriter.Cell(r.MaterialName),
            CsvExportWriter.Cell(r.Currency), r.OrderLineCount.ToString(inv), r.ReceiptLineCount.ToString(inv),
            r.ReturnLineCount.ToString(inv), r.OrderedQuantity.ToString(inv), r.PostedReceivedQuantity.ToString(inv),
            r.PostedReturnedQuantity.ToString(inv), r.OrderedNet.ToString(inv), r.OrderedTax.ToString(inv),
            r.OrderedGross.ToString(inv)), 2, token);
    }

    /// <summary>CSV of the viewed purchase-by-supplier source set, then per-currency totals.</summary>
    /// <remarks>Same grants, sourceSetToken protocol, limits, consistency and language rules as purchase-detail/export.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token PUR rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">PUR.REPORT.MANIFEST_EXPIRED / MANIFEST_CORRUPT: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE or BI.REPORT.SOURCE_INCONSISTENT; no file is written.</response>
    [HttpGet("purchase-by-supplier/export")]
    [RequirePermission(ReportingPermissions.PurchaseReportView)]
    [RequirePermission(ReportingPermissions.PurchaseReportExport)]
    [RequirePermission("PUR.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task PurchaseBySupplierExport([FromQuery] PurchaseMovementQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, async q =>
        {
            var p = await source.ReadSummaryBySupplierAsync(q, token);
            return (p.From, p.Through, p.Totals, new FrozenExportPage<PurchaseSupplierSummaryRow>(p.Page,
                p.TotalCount, Fingerprint(p.From, p.Through, p.Totals), p.SourceSetToken, p.NextToken, p.Items));
        });
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(PurchaseExportView.BySupplier, "purchase-by-supplier", head, rows, (r, _) => string.Join(',',
            CsvExportWriter.Cell(r.SupplierCode), CsvExportWriter.Cell(r.SupplierName),
            CsvExportWriter.Cell(r.Currency), r.OrderLineCount.ToString(inv), r.ReceiptLineCount.ToString(inv),
            r.ReturnLineCount.ToString(inv), r.OrderedNet.ToString(inv), r.OrderedTax.ToString(inv),
            r.OrderedGross.ToString(inv)), 2, token);
    }

    private sealed record ExportHead(DateOnly From, DateOnly Through, PurchaseMovementTotals Totals);

    /// <summary>Reopens the viewed set (sourceSetToken, page 1), then follows each nextToken with the same filters.</summary>
    private static async Task<(ExportHead Head, List<TRow> Rows)> CollectAsync<TRow>(PurchaseMovementQuery query,
        Func<PurchaseMovementQuery, Task<(DateOnly From, DateOnly Through, PurchaseMovementTotals Totals,
            FrozenExportPage<TRow> Page)>> read)
    {
        FrozenReportExport.ValidateRequest(query.SourceSetToken, query.ContinuationToken, query.Page);
        ExportHead? head = null;
        var (_, rows) = await FrozenReportExport.CollectAsync(query.PageSize, async next =>
        {
            var page = await read(next is null ? query : query with { SourceSetToken = null, ContinuationToken = next });
            head ??= new ExportHead(page.From, page.Through, page.Totals);
            return page.Page;
        });
        return (head!, rows);
    }

    /// <summary>Canonical text of the full-set facts every page of one saved PUR set repeats.</summary>
    private static string Fingerprint(DateOnly from, DateOnly through, PurchaseMovementTotals totals)
    {
        var inv = CultureInfo.InvariantCulture;
        return string.Join('|', new[]
        {
            from.ToString("yyyy-MM-dd", inv), through.ToString("yyyy-MM-dd", inv),
            totals.OrderLineCount.ToString(inv), totals.ReceiptLineCount.ToString(inv),
            totals.ReturnLineCount.ToString(inv)
        }.Concat(totals.Currencies.Select(c => string.Join(';', c.Currency, c.OrderedNet.ToString(inv),
            c.OrderedTax.ToString(inv), c.OrderedGross.ToString(inv)))));
    }

    private static string Amount(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    /// <summary>Writes header, rows and one total row per currency: label first, currency at
    /// <paramref name="currencyIndex"/>, ordered net/tax/gross in the last three columns, other cells empty.</summary>
    private async Task WriteAsync<TRow>(PurchaseExportView view, string name, ExportHead head, List<TRow> rows,
        Func<TRow, string, string> line, int currencyIndex, CancellationToken token)
    {
        var inv = CultureInfo.InvariantCulture;
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        var width = PurchaseReportCsv.Headers(view, language).Count;
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = string.Create(inv,
            $"attachment; filename={name}-{head.From:yyyyMMdd}-{head.Through:yyyyMMdd}.csv");
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rows.Count.ToString(inv);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, PurchaseReportCsv.HeaderLine(view, language), token);
        foreach (var row in rows)
            await CsvExportWriter.WriteLineAsync(writer, line(row, language), token);
        foreach (var c in head.Totals.Currencies)
        {
            var cells = new string[width];
            Array.Fill(cells, "");
            cells[0] = PurchaseReportCsv.TotalText(language);
            cells[currencyIndex] = CsvExportWriter.Cell(c.Currency);
            cells[width - 3] = c.OrderedNet.ToString(inv);
            cells[width - 2] = c.OrderedTax.ToString(inv);
            cells[width - 1] = c.OrderedGross.ToString(inv);
            await CsvExportWriter.WriteLineAsync(writer, string.Join(',', cells), token);
        }
        await writer.FlushAsync(token);
    }
}
