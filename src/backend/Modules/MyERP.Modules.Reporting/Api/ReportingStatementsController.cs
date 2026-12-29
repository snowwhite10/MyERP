using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Reporting.Application;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Export;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;

namespace MyERP.Modules.Reporting.Api;

/// <summary>BI client and supplier statements (REQ_F4116.4.4–5, ADR-261). BI only calls FI's statement contracts;
/// each page's source document numbers come from the owning modules' number ports (display only).</summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingStatementsController(IFinanceCustomerStatementSource customers,
    IFinanceSupplierStatementSource suppliers, ReportDocumentNumbers? numbers = null) : ControllerBase
{
    /// <summary>FI's largest page; export reads the saved manifest in pages of this size.</summary>
    public const int ExportPageSize = 200;

    /// <summary>Export refuses larger saved sets before writing any byte.</summary>
    public const int MaxExportLines = 10_000;

    private const int FirstPageSize = 50;

    /// <summary>Client statement: opening, ordered Posted charges/credits/allocations and closing from FI.</summary>
    /// <remarks>Requires BI.CLIENT_STATEMENT.VIEW and FI AR.STATEMENT.VIEW (company-wide) on every request.
    /// Omit manifestId to capture a new committed FI set (inclusive range 1–366 days); pass the returned manifestId
    /// with unchanged customer and dates to read another page of the same set. pageSize 1–200. The manifest is
    /// bound to the actor and grant and expires after ten minutes (409). Read-only.</remarks>
    [HttpGet("client-statement")]
    [RequirePermission(ReportingPermissions.ClientStatementView)]
    [RequirePermission("AR.STATEMENT.VIEW")]
    [ProducesResponseType<FinanceCustomerStatementPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<FinanceCustomerStatementPage> ClientStatement([FromQuery] long customerId,
        [FromQuery] DateOnly from, [FromQuery] DateOnly through, [FromQuery] long? manifestId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = FirstPageSize, CancellationToken token = default)
    {
        if (manifestId is { } saved)
            return await NumberedAsync(await customers.ReadAsync(saved, customerId, from, through, page, pageSize, token),
                token);
        ValidatePaging(page, pageSize);
        var captured = await customers.CaptureAsync(customerId, from, through, token);
        return await NumberedAsync(captured.Page == page && captured.PageSize == pageSize
            ? captured
            : await customers.ReadAsync(captured.ManifestId, customerId, from, through, page, pageSize, token), token);
    }

    /// <summary>CSV of one saved client statement manifest: Opening, every line in FI order, Closing.</summary>
    /// <remarks>Requires BI.CLIENT_STATEMENT.VIEW, BI.CLIENT_STATEMENT.EXPORT and AR.STATEMENT.VIEW. manifestId is
    /// required so the file equals the viewed set. More than 10,000 lines or an inconsistent page returns 422
    /// before any byte is written. UTF-8 with BOM; text cells are formula-safe. Column titles, row types (opening /
    /// movement / closing) and movement kinds follow Accept-Language (zh-Hant default, zh-Hans, en); dates and
    /// amounts stay ISO / invariant. Content-Language echoes the language used.</remarks>
    [HttpGet("client-statement/export")]
    [RequirePermission(ReportingPermissions.ClientStatementView)]
    [RequirePermission(ReportingPermissions.ClientStatementExport)]
    [RequirePermission("AR.STATEMENT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task ClientStatementExport([FromQuery] long customerId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromQuery] long manifestId, CancellationToken token = default)
    {
        var statement = await CollectAsync(manifestId, async page =>
        {
            var p = await customers.ReadAsync(manifestId, customerId, from, through, page, ExportPageSize, token);
            return new SavedPage(p.ManifestId, p.From, p.Through, p.BaseCurrency, p.Opening, p.Closing,
                p.TotalLines, p.Lines.Select(l => new SavedLine(l.BusinessDate, l.PostingTime, l.PostingSequence,
                    l.MovementKind, l.SourceModule, l.SourceId, l.JournalId, l.SignedAmount, l.RunningBalance))
                    .ToArray());
        });
        await WriteCsvAsync(statement, StatementPartner.Client, "client-statement", token);
    }

    /// <summary>Supplier statement: opening, ordered Posted payables and payment allocations and closing from FI.</summary>
    /// <remarks>Requires BI.SUPPLIER_STATEMENT.VIEW and FI AP.STATEMENT.VIEW (company-wide) on every request.
    /// Omit manifestId to capture a new committed FI set (inclusive range 1–366 days); pass the returned manifestId
    /// with unchanged supplier and dates to read another page. pageSize 1–200. Expired or foreign manifests 409.</remarks>
    [HttpGet("supplier-statement")]
    [RequirePermission(ReportingPermissions.SupplierStatementView)]
    [RequirePermission("AP.STATEMENT.VIEW")]
    [ProducesResponseType<FinanceSupplierStatementPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<FinanceSupplierStatementPage> SupplierStatement([FromQuery] long supplierId,
        [FromQuery] DateOnly from, [FromQuery] DateOnly through, [FromQuery] long? manifestId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = FirstPageSize, CancellationToken token = default)
    {
        if (manifestId is { } saved)
            return await NumberedAsync(await suppliers.ReadAsync(saved, supplierId, from, through, page, pageSize, token),
                token);
        ValidatePaging(page, pageSize);
        var captured = await suppliers.CaptureAsync(supplierId, from, through, token);
        return await NumberedAsync(captured.Page == page && captured.PageSize == pageSize
            ? captured
            : await suppliers.ReadAsync(captured.ManifestId, supplierId, from, through, page, pageSize, token), token);
    }

    /// <summary>CSV of one saved supplier statement manifest: Opening, every line in FI order, Closing.</summary>
    /// <remarks>Requires BI.SUPPLIER_STATEMENT.VIEW, BI.SUPPLIER_STATEMENT.EXPORT and AP.STATEMENT.VIEW;
    /// same manifest, size, consistency and language rules as the client statement export (payable / payment
    /// applied wording).</remarks>
    [HttpGet("supplier-statement/export")]
    [RequirePermission(ReportingPermissions.SupplierStatementView)]
    [RequirePermission(ReportingPermissions.SupplierStatementExport)]
    [RequirePermission("AP.STATEMENT.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task SupplierStatementExport([FromQuery] long supplierId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromQuery] long manifestId, CancellationToken token = default)
    {
        var statement = await CollectAsync(manifestId, async page =>
        {
            var p = await suppliers.ReadAsync(manifestId, supplierId, from, through, page, ExportPageSize, token);
            return new SavedPage(p.ManifestId, p.From, p.Through, p.BaseCurrency, p.Opening, p.Closing,
                p.TotalLines, p.Lines.Select(l => new SavedLine(l.BusinessDate, l.PostingTime, l.PostingSequence,
                    l.MovementKind, l.SourceModule, l.SourceId, l.JournalId, l.SignedAmount, l.RunningBalance))
                    .ToArray());
        });
        await WriteCsvAsync(statement, StatementPartner.Supplier, "supplier-statement", token);
    }

    /// <summary>Rejects a bad page request before capture so it never leaves an unused FI manifest.
    /// Same bounds and fields as FI's saved read.</summary>
    /// <summary>補上本頁各列的來源單號（只供顯示）；沒有任何單號可補時原樣回傳 FI 的頁。</summary>
    private async Task<FinanceCustomerStatementPage> NumberedAsync(FinanceCustomerStatementPage page,
        CancellationToken token)
    {
        if (numbers is null || page.Lines.Count == 0) return page;
        static ReportDocumentRef? Ref(FinanceCustomerStatementLine l) =>
            ReportDocumentNumbers.CustomerStatementSourceType(l.SourceModule, l.MovementKind) is { } type
                ? new ReportDocumentRef(l.SourceModule, type, l.SourceId) : null;
        var found = await numbers.ResolveAsync(page.Lines.Select(Ref).OfType<ReportDocumentRef>(), token);
        return found.Count == 0 ? page : page with
        {
            Lines = page.Lines.Select(l => Ref(l) is { } key && found.TryGetValue(key, out var no)
                ? l with { DocumentNo = no } : l).ToArray()
        };
    }

    private async Task<FinanceSupplierStatementPage> NumberedAsync(FinanceSupplierStatementPage page,
        CancellationToken token)
    {
        if (numbers is null || page.Lines.Count == 0) return page;
        static ReportDocumentRef? Ref(FinanceSupplierStatementLine l) =>
            ReportDocumentNumbers.SupplierStatementSourceType(l.SourceModule, l.MovementKind) is { } type
                ? new ReportDocumentRef(l.SourceModule, type, l.SourceId) : null;
        var found = await numbers.ResolveAsync(page.Lines.Select(Ref).OfType<ReportDocumentRef>(), token);
        return found.Count == 0 ? page : page with
        {
            Lines = page.Lines.Select(l => Ref(l) is { } key && found.TryGetValue(key, out var no)
                ? l with { DocumentNo = no } : l).ToArray()
        };
    }

    private static void ValidatePaging(int page, int pageSize)
    {
        if (page < 1)
            throw new RequestValidationException("page", "Page must be positive.");
        if (pageSize is < 1 or > ExportPageSize)
            throw new RequestValidationException("pageSize", "Page size must be between 1 and 200.");
    }

    private sealed record SavedLine(DateOnly BusinessDate, DateTime PostingTime, long PostingSequence,
        string MovementKind, string SourceModule, long SourceId, long JournalId, decimal SignedAmount,
        decimal RunningBalance);

    private sealed record SavedPage(long ManifestId, DateOnly From, DateOnly Through, string BaseCurrency,
        decimal Opening, decimal Closing, int TotalLines, IReadOnlyList<SavedLine> Lines);

    /// <summary>Reads every page of one manifest into memory and checks it is one unchanged set.</summary>
    private static async Task<(SavedPage Head, List<SavedLine> Lines)> CollectAsync(long manifestId,
        Func<int, Task<SavedPage>> read)
    {
        if (manifestId <= 0)
            throw new RequestValidationException("manifestId", "Export requires the viewed statement manifest.");
        var head = await read(1);
        if (head.TotalLines > MaxExportLines)
            throw new BusinessRuleException("BI.STATEMENT.EXPORT_TOO_LARGE",
                $"Statement has more than {MaxExportLines} lines; narrow the date range.");
        var lines = new List<SavedLine>(head.TotalLines);
        var current = head;
        for (var page = 1; ; page++)
        {
            var expected = Math.Min(ExportPageSize, head.TotalLines - lines.Count);
            if (current.ManifestId != manifestId || current.TotalLines != head.TotalLines
                || current.Lines.Count != expected || current.Opening != head.Opening
                || current.Closing != head.Closing || current.BaseCurrency != head.BaseCurrency)
                throw new BusinessRuleException("BI.STATEMENT.SOURCE_INCONSISTENT",
                    "Statement pages do not belong to one unchanged saved set.");
            lines.AddRange(current.Lines);
            if (lines.Count >= head.TotalLines) break;
            current = await read(page + 1);
        }
        return (head, lines);
    }

    /// <summary>Titles, row types and movement kinds follow Accept-Language (zh-Hant / zh-Hans / en, ADR-262);
    /// dates, sequence numbers and amounts stay ISO / invariant.</summary>
    private async Task WriteCsvAsync((SavedPage Head, List<SavedLine> Lines) statement, StatementPartner partner,
        string name, CancellationToken token)
    {
        var (head, lines) = statement;
        var inv = CultureInfo.InvariantCulture;
        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        var currency = CsvExportWriter.Cell(head.BaseCurrency);
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename={name}-{head.ManifestId.ToString(inv)}.csv";
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = lines.Count.ToString(inv);
        Response.Headers["X-Statement-Manifest-Id"] = head.ManifestId.ToString(inv);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, StatementCsv.HeaderLine(language), token);
        await CsvExportWriter.WriteLineAsync(writer, string.Join(',', StatementCsv.OpeningText(language),
            head.From.ToString("yyyy-MM-dd", inv), ",,,,,,", head.Opening.ToString(inv), currency), token);
        var lineText = StatementCsv.LineText(language);
        foreach (var l in lines)
            await CsvExportWriter.WriteLineAsync(writer, string.Join(',', lineText,
                l.BusinessDate.ToString("yyyy-MM-dd", inv), l.PostingTime.ToString("yyyy-MM-ddTHH:mm:ss", inv),
                l.PostingSequence.ToString(inv), StatementCsv.MovementCell(partner, l.MovementKind, language),
                CsvExportWriter.Cell(l.SourceModule), l.SourceId.ToString(inv), l.JournalId.ToString(inv),
                l.SignedAmount.ToString(inv), l.RunningBalance.ToString(inv), currency), token);
        await CsvExportWriter.WriteLineAsync(writer, string.Join(',', StatementCsv.ClosingText(language),
            head.Through.ToString("yyyy-MM-dd", inv), ",,,,,,", head.Closing.ToString(inv), currency), token);
        await writer.FlushAsync(token);
    }
}
