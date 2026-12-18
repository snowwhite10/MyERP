using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Reporting.Application;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Export;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;

namespace MyERP.Modules.Reporting.Api;

/// <summary>BI sales report; reads only SD's authorised source contract.</summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingSalesReportsController(ISalesReportSource source) : ControllerBase
{
    /// <summary>Sales order tracking (REQ_F4117.2.1) from SD's committed source set.</summary>
    /// <remarks>Requires both BI.SALES_REPORT.VIEW and SAL.REPORT.VIEW. Required inclusive from/through span
    /// at most 366 days, optional positive customerId/itemId and openOnly, page size 1–200, fixed sort.
    /// Pass nextToken as continuationToken with unchanged filters. SD rechecks current actor, company and SYS
    /// scope on each page; invalid or changed token returns 400, expired/corrupt saved set returns 409.</remarks>
    [HttpGet("sales-order-tracking")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesOrderTrackingReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesOrderTrackingReport> SalesOrderTracking([FromQuery] SalesOrderTrackingQuery query,
        CancellationToken token) => source.ReadOrderTrackingAsync(query, token);

    /// <summary>Export the viewed, saved sales order tracking set as a complete CSV.</summary>
    /// <remarks>Requires BI VIEW/EXPORT and SAL VIEW. Pass the first page's sourceSetToken with unchanged filters
    /// and pageSize; page must be 1 and continuationToken absent. The entire set is checked before writing.
    /// Limits: 10,000 rows and 500 pages. UTF-8 BOM, formula-safe cells, Accept-Language headings.</remarks>
    [HttpGet("sales-order-tracking/export")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission(ReportingPermissions.SalesReportExport)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task SalesOrderTrackingExport([FromQuery] SalesOrderTrackingQuery query,
        [FromServices] ReportingExportAudit audit, CancellationToken token)
    {
        FrozenReportExport.ValidateRequest(query.SourceSetToken, query.ContinuationToken, query.Page);
        SalesOrderTrackingReport? first = null;
        var (_, rows) = await FrozenReportExport.CollectAsync(query.PageSize, async next =>
        {
            var page = await source.ReadOrderTrackingAsync(next is null ? query : query with
                { SourceSetToken = null, ContinuationToken = next }, token);
            first ??= page;
            var totals = page.Totals;
            return new FrozenExportPage<SalesOrderTrackingRow>(page.Page, page.TotalCount,
                $"{page.From:yyyy-MM-dd}|{page.Through:yyyy-MM-dd}|{totals.LineCount}|{totals.OpenLineCount}|{totals.CancelledLineCount}",
                page.SourceSetToken, page.NextToken, page.Items);
        });
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        await audit.RecordAsync("sales-order-tracking", rows.Count, first!.From, first.Through, token);
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename=sales-order-tracking-{first!.From:yyyyMMdd}-{first.Through:yyyyMMdd}.csv";
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rows.Count.ToString(CultureInfo.InvariantCulture);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, TrackingReportCsv.Header(true, language), token);
        foreach (var row in rows)
            await CsvExportWriter.WriteLineAsync(writer, TrackingReportCsv.Sales(row, language), token);
        await writer.FlushAsync(token);
    }

    /// <summary>Sales detail (REQ_F4117.2.2): SD's saved Approved order and Posted delivery, return and invoice lines.</summary>
    /// <remarks>Requires both BI.SALES_REPORT.VIEW and SAL.REPORT.VIEW on every page. Required inclusive from/through
    /// span at most 366 days; optional positive customerId/itemId; pageSize 1–200 and fixed sort (sort is rejected).
    /// Amounts are saved original currency; delivery has no commercial amount. Pass nextToken as continuationToken, or
    /// share sourceSetToken with either summary using unchanged filters and page size. SD rechecks actor, company and
    /// SYS scope; invalid, changed or cross-view tokens return 400, expired/corrupt saved sets 409. Read-only.</remarks>
    [HttpGet("sales-detail")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesDetailReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesDetailReport> SalesDetail([FromQuery] SalesMovementQuery query, CancellationToken token) =>
        source.ReadSalesDetailAsync(query, token);

    /// <summary>Sales summary by product and currency (REQ_F4117.2.3), from SD's saved detail set.</summary>
    /// <remarks>Uses the sales-detail filters and sourceSetToken protocol. Both BI and SD VIEW permissions are
    /// checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("sales-by-product")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesSummaryReport<SalesProductSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesSummaryReport<SalesProductSummaryRow>> SalesByProduct(
        [FromQuery] SalesMovementQuery query, CancellationToken token) =>
        source.ReadSummaryByProductAsync(query, token);

    /// <summary>Sales summary by client and currency (REQ_F4117.2.4), from SD's saved detail set.</summary>
    /// <remarks>Uses the sales-detail filters and sourceSetToken protocol. Both BI and SD VIEW permissions are
    /// checked on every request; continuationToken is specific to this view.</remarks>
    [HttpGet("sales-by-client")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [ProducesResponseType<SalesSummaryReport<SalesClientSummaryRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SalesSummaryReport<SalesClientSummaryRow>> SalesByClient(
        [FromQuery] SalesMovementQuery query, CancellationToken token) =>
        source.ReadSummaryByClientAsync(query, token);

    /// <summary>CSV of the viewed sales-detail source set: every saved order/outbound/return/invoice line, then
    /// ordered, returned and invoiced totals per currency.</summary>
    /// <remarks>Requires BI.SALES_REPORT.VIEW, BI.SALES_REPORT.EXPORT and SAL.REPORT.VIEW. Send the viewed
    /// sourceSetToken with the same filters and pageSize (page 1, no continuationToken); BI follows SD's nextToken
    /// to the last page so the file equals the viewed set, not a new capture. More than 10,000 rows or 500 reads
    /// (BI.REPORT.EXPORT_TOO_LARGE) or pages that are not one unchanged set (BI.REPORT.SOURCE_INCONSISTENT) return 422
    /// before any byte is written. UTF-8 with BOM, formula-safe text; titles, source types and total labels follow
    /// Accept-Language (zh-Hant default, zh-Hans, en), dates ISO, numbers invariant; Content-Language echoes it.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token SD rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">SAL.REPORT.MANIFEST_EXPIRED / MANIFEST_CORRUPT: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE or BI.REPORT.SOURCE_INCONSISTENT; no file is written.</response>
    [HttpGet("sales-detail/export")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission(ReportingPermissions.SalesReportExport)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task SalesDetailExport([FromQuery] SalesMovementQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, async q =>
        {
            var p = await source.ReadSalesDetailAsync(q, token);
            return (p.From, p.Through, p.Totals, new FrozenExportPage<SalesDetailRow>(p.Page, p.TotalCount,
                Fingerprint(p.From, p.Through, p.Totals), p.SourceSetToken, p.NextToken, p.Items));
        });
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(SalesExportView.Detail, "sales-detail", head, rows, (r, language) => string.Join(',',
            SalesReportCsv.SourceTypeCell(r.SourceType, language), CsvExportWriter.Cell(r.DocumentNo),
            r.DocumentId.ToString(inv), r.BusinessDate.ToString("yyyy-MM-dd", inv), r.LineNo.ToString(inv),
            CsvExportWriter.Cell(r.CustomerCode), CsvExportWriter.Cell(r.CustomerName),
            CsvExportWriter.Cell(r.ItemCode), CsvExportWriter.Cell(r.ItemName), r.Quantity.ToString(inv),
            CsvExportWriter.Cell(r.Currency), Amount(r.OriginalNet), Amount(r.OriginalTax),
            Amount(r.OriginalGross)), token);
    }

    /// <summary>CSV of the viewed sales-by-product source set, then one total row per currency.</summary>
    /// <remarks>Same grants, sourceSetToken protocol, limits, consistency and language rules as sales-detail/export.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token SD rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">SAL.REPORT.MANIFEST_EXPIRED / MANIFEST_CORRUPT: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE or BI.REPORT.SOURCE_INCONSISTENT; no file is written.</response>
    [HttpGet("sales-by-product/export")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission(ReportingPermissions.SalesReportExport)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task SalesByProductExport([FromQuery] SalesMovementQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, async q =>
        {
            var p = await source.ReadSummaryByProductAsync(q, token);
            return (p.From, p.Through, p.Totals, new FrozenExportPage<SalesProductSummaryRow>(p.Page, p.TotalCount,
                Fingerprint(p.From, p.Through, p.Totals), p.SourceSetToken, p.NextToken, p.Items));
        });
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(SalesExportView.ByProduct, "sales-by-product", head, rows, (r, _) => string.Join(',',
            new[]
            {
                CsvExportWriter.Cell(r.ItemCode), CsvExportWriter.Cell(r.ItemName), CsvExportWriter.Cell(r.Currency),
                r.OrderLineCount.ToString(inv), r.DeliveryLineCount.ToString(inv), r.ReturnLineCount.ToString(inv),
                r.InvoiceLineCount.ToString(inv), r.OrderedQuantity.ToString(inv), r.DeliveredQuantity.ToString(inv),
                r.ReturnedQuantity.ToString(inv), r.InvoicedQuantity.ToString(inv)
            }.Concat(Amounts(r.OrderedNet, r.OrderedTax, r.OrderedGross, r.ReturnedNet, r.ReturnedTax,
                r.ReturnedGross, r.InvoicedNet, r.InvoicedTax, r.InvoicedGross))), token);
    }

    /// <summary>CSV of the viewed sales-by-client source set, then one total row per currency.</summary>
    /// <remarks>Same grants, sourceSetToken protocol, limits, consistency and language rules as sales-detail/export.</remarks>
    /// <response code="400">Missing sourceSetToken, a continuationToken or page other than 1, or a token SD rejects.</response>
    /// <response code="403">Missing any of the three grants, non-company scope, or not a member of the company.</response>
    /// <response code="409">SAL.REPORT.MANIFEST_EXPIRED / MANIFEST_CORRUPT: run the report again.</response>
    /// <response code="422">BI.REPORT.EXPORT_TOO_LARGE or BI.REPORT.SOURCE_INCONSISTENT; no file is written.</response>
    [HttpGet("sales-by-client/export")]
    [RequirePermission(ReportingPermissions.SalesReportView)]
    [RequirePermission(ReportingPermissions.SalesReportExport)]
    [RequirePermission("SAL.REPORT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task SalesByClientExport([FromQuery] SalesMovementQuery query, CancellationToken token)
    {
        var (head, rows) = await CollectAsync(query, async q =>
        {
            var p = await source.ReadSummaryByClientAsync(q, token);
            return (p.From, p.Through, p.Totals, new FrozenExportPage<SalesClientSummaryRow>(p.Page, p.TotalCount,
                Fingerprint(p.From, p.Through, p.Totals), p.SourceSetToken, p.NextToken, p.Items));
        });
        var inv = CultureInfo.InvariantCulture;
        await WriteAsync(SalesExportView.ByClient, "sales-by-client", head, rows, (r, _) => string.Join(',',
            new[]
            {
                CsvExportWriter.Cell(r.CustomerCode), CsvExportWriter.Cell(r.CustomerName),
                CsvExportWriter.Cell(r.Currency), r.OrderLineCount.ToString(inv), r.DeliveryLineCount.ToString(inv),
                r.ReturnLineCount.ToString(inv), r.InvoiceLineCount.ToString(inv)
            }.Concat(Amounts(r.OrderedNet, r.OrderedTax, r.OrderedGross, r.ReturnedNet, r.ReturnedTax,
                r.ReturnedGross, r.InvoicedNet, r.InvoicedTax, r.InvoicedGross))), token);
    }

    private sealed record ExportHead(DateOnly From, DateOnly Through, SalesMovementTotals Totals);

    /// <summary>Reopens the viewed set (sourceSetToken, page 1), then follows each nextToken with the same filters.</summary>
    private static async Task<(ExportHead Head, List<TRow> Rows)> CollectAsync<TRow>(SalesMovementQuery query,
        Func<SalesMovementQuery, Task<(DateOnly From, DateOnly Through, SalesMovementTotals Totals,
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

    /// <summary>Canonical text of the full-set facts every page of one saved SD set repeats.</summary>
    private static string Fingerprint(DateOnly from, DateOnly through, SalesMovementTotals totals)
    {
        var inv = CultureInfo.InvariantCulture;
        return string.Join('|', new[]
        {
            from.ToString("yyyy-MM-dd", inv), through.ToString("yyyy-MM-dd", inv),
            totals.OrderLineCount.ToString(inv), totals.DeliveryLineCount.ToString(inv),
            totals.ReturnLineCount.ToString(inv), totals.InvoiceLineCount.ToString(inv)
        }.Concat(totals.Currencies.Select(c => string.Join(';', CurrencyAmounts(c).Prepend(c.Currency)))));
    }

    /// <summary>Ordered, returned and invoiced net/tax/gross of one currency, in column order.</summary>
    private static string[] CurrencyAmounts(SalesCurrencyTotal c) => Amounts(c.OrderedNet, c.OrderedTax,
        c.OrderedGross, c.ReturnedNet, c.ReturnedTax, c.ReturnedGross, c.InvoicedNet, c.InvoicedTax, c.InvoicedGross);

    private static string[] Amounts(params decimal[] values) =>
        values.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray();

    private static string Amount(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    /// <summary>Writes header, rows and the owner's per-currency totals; BI adds nothing. Summaries get one row per
    /// currency with the nine ordered/returned/invoiced amounts in the last nine columns. Detail has one amount
    /// triple, so each currency gets an ordered, a returned and an invoiced total row in its last three columns.</summary>
    private async Task WriteAsync<TRow>(SalesExportView view, string name, ExportHead head, List<TRow> rows,
        Func<TRow, string, string> line, CancellationToken token)
    {
        var inv = CultureInfo.InvariantCulture;
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        var width = SalesReportCsv.Headers(view, language).Count;
        var detail = view == SalesExportView.Detail;
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = string.Create(inv,
            $"attachment; filename={name}-{head.From:yyyyMMdd}-{head.Through:yyyyMMdd}.csv");
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rows.Count.ToString(inv);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, SalesReportCsv.HeaderLine(view, language), token);
        foreach (var row in rows)
            await CsvExportWriter.WriteLineAsync(writer, line(row, language), token);
        foreach (var c in head.Totals.Currencies)
        {
            var amounts = CurrencyAmounts(c);
            (string Label, string[] Values)[] totals = detail
                ?
                [
                    (SalesReportCsv.OrderedTotalText(language), amounts[..3]),
                    (SalesReportCsv.ReturnedTotalText(language), amounts[3..6]),
                    (SalesReportCsv.InvoicedTotalText(language), amounts[6..])
                ]
                : [(SalesReportCsv.TotalText(language), amounts)];
            foreach (var (label, values) in totals)
            {
                var cells = new string[width];
                Array.Fill(cells, "");
                cells[0] = label;
                cells[detail ? width - 4 : 2] = CsvExportWriter.Cell(c.Currency);
                values.CopyTo(cells, width - values.Length);
                await CsvExportWriter.WriteLineAsync(writer, string.Join(',', cells), token);
            }
        }
        await writer.FlushAsync(token);
    }
}
