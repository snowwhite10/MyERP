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

/// <summary>
/// BI Cash &amp; Bank Report (interface 4.4.1.6.12, REQ_F4116.4.1, WU-FI-010b1, ADR-286). BI only calls FI's
/// <see cref="IFinanceCashBookSource"/>; it never reads FI, GL or MD tables and never computes a balance itself.
/// </summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingCashBookController(IFinanceCashBookSource cashBook, ReportDocumentNumbers? numbers = null)
    : ControllerBase
{
    private const int DefaultPageSize = 50;

    /// <summary>FI's largest page; export opens its own frozen set with this size and follows nextToken.</summary>
    public const int ExportPageSize = 200;

    /// <summary>One page of a fund account's book: opening, Posted cash movements with running balance, closing.</summary>
    /// <remarks>Requires BI.CASH_BOOK.VIEW and FI CM.CASH_BOOK.VIEW (company-wide); FI re-checks its grant and MD
    /// account visibility on every page. Omit continuationToken for a fresh first page (FI freezes one verified
    /// cutoff for 10 minutes); pass the returned nextToken with the same fundAccountId, from, through and pageSize
    /// for the next page. Inclusive range 1–366 days; pageSize 1–200. Totals always describe the whole range.
    /// 400 invalid input or token; 403 missing grant; 404 account not in the current company; 409 frozen set
    /// expired (open again); 422 named FI reason (FI.CASH_BOOK.OPENING_MISSING, BEFORE_OPENING,
    /// UNSUPPORTED_CURRENCY, BASE_CURRENCY_MISSING, SOURCE_INCOMPLETE, OVERFLOW, TOO_MANY_ROWS) — an unknown
    /// opening is never shown as zero. The book balance is FI's ledger balance, not a bank statement balance.
    /// Read-only.</remarks>
    [HttpGet("cash-book")]
    [RequirePermission(ReportingPermissions.CashBookView)]
    [RequirePermission("CM.CASH_BOOK.VIEW")]
    [ProducesResponseType<FinanceCashBookPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<FinanceCashBookPage> CashBook([FromQuery] long fundAccountId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default) =>
        await NumberedAsync(await cashBook.ReadPageAsync(
            new FinanceCashBookQuery(fundAccountId, from, through, pageSize, continuationToken), token), token);

    /// <summary>補上本頁各列的來源單號（只供顯示，不參與餘額）；沒有任何單號可補時原樣回傳 FI 的頁。</summary>
    private async Task<FinanceCashBookPage> NumberedAsync(FinanceCashBookPage page, CancellationToken token)
    {
        if (numbers is null || page.Lines.Count == 0) return page;
        static ReportDocumentRef Ref(FinanceCashBookLine l) => new(l.SourceModule, l.SourceType, l.SourceId);
        var found = await numbers.ResolveAsync(page.Lines.Select(Ref), token);
        return found.Count == 0 ? page : page with
        {
            Lines = page.Lines.Select(l => found.TryGetValue(Ref(l), out var no) ? l with { DocumentNo = no } : l)
                .ToArray()
        };
    }

    /// <summary>CSV of the whole fund-account book: Opening, every Posted cash movement in FI order, Closing.</summary>
    /// <remarks>Requires BI.CASH_BOOK.VIEW, BI.CASH_BOOK.EXPORT and FI CM.CASH_BOOK.VIEW. Opens a new FI frozen
    /// cutoff (same rules as a fresh first page, pageSize 200) and follows FI's nextToken to the last page; every page
    /// must carry identical totals and row count, and the rows must add up to FI's debit / credit totals and closing,
    /// otherwise 422 BI.REPORT.SOURCE_INCONSISTENT. More than 10,000 rows returns 422 BI.REPORT.EXPORT_TOO_LARGE (FI may
    /// answer FI.CASH_BOOK.TOO_MANY_ROWS first). Every refusal happens before any byte is written. UTF-8 with BOM;
    /// text cells are formula-safe; titles and row types follow Accept-Language (zh-Hant default, zh-Hans, en), dates
    /// and amounts stay ISO / invariant. X-Export-Row-Count is the movement count (the file has two more data rows:
    /// Opening and Closing); X-Cash-Book-Closing lets the page tell whether the file used the figures on screen.
    /// Audited as an Export security event (report, row count, range). Read-only.</remarks>
    [HttpGet("cash-book/export")]
    [RequirePermission(ReportingPermissions.CashBookView)]
    [RequirePermission(ReportingPermissions.CashBookExport)]
    [RequirePermission("CM.CASH_BOOK.VIEW")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task CashBookExport([FromQuery] long fundAccountId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromServices] ReportingExportAudit audit, CancellationToken token = default)
    {
        var inv = CultureInfo.InvariantCulture;
        FinanceCashBookPage? book = null;
        var (_, rows) = await FrozenReportExport.CollectAsync(ExportPageSize, async next =>
        {
            var page = await cashBook.ReadPageAsync(
                new FinanceCashBookQuery(fundAccountId, from, through, ExportPageSize, next), token);
            book ??= page;
            return new FrozenExportPage<FinanceCashBookLine>(page.PageNumber, page.TotalRows, Fingerprint(page),
                null, page.NextToken, page.Lines);
        });
        EnsureAddsUp(book!, rows);

        var language = ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);
        await audit.RecordAsync("cash-book", rows.Count, book!.From, book.Through, token);
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition =
            $"attachment; filename=cash-book-{book.FundAccountId.ToString(inv)}-{book.From:yyyyMMdd}-{book.Through:yyyyMMdd}.csv";
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rows.Count.ToString(inv);
        Response.Headers["X-Cash-Book-Closing"] = book.Closing.ToString(inv);
        await using var writer = await CsvExportWriter.OpenAsync(Response.Body, token);
        await CsvExportWriter.WriteLineAsync(writer, CashBookCsv.HeaderLine(language), token);
        await CsvExportWriter.WriteLineAsync(writer, CashBookCsv.OpeningLine(book, language), token);
        foreach (var row in rows)
            await CsvExportWriter.WriteLineAsync(writer, CashBookCsv.MovementLine(book, row, language), token);
        await CsvExportWriter.WriteLineAsync(writer, CashBookCsv.ClosingLine(book, language), token);
        await writer.FlushAsync(token);
    }

    /// <summary>Everything that must stay identical on every page of one frozen cash book.</summary>
    private static string Fingerprint(FinanceCashBookPage p)
    {
        var inv = CultureInfo.InvariantCulture;
        return string.Join('|', p.CompanyId.ToString(inv), p.FundAccountId.ToString(inv), p.FundAccountCode,
            p.BaseCurrency, p.From.ToString("yyyy-MM-dd", inv), p.Through.ToString("yyyy-MM-dd", inv),
            p.OpeningEffectiveDate.ToString("yyyy-MM-dd", inv), p.Opening.ToString(inv), p.Debits.ToString(inv),
            p.Credits.ToString(inv), p.Closing.ToString(inv), p.ExpiresAt.ToString("O", inv));
    }

    /// <summary>The collected rows must reproduce FI's totals: Σdebit, Σcredit, and the last running balance equals
    /// closing (opening when empty). A mismatch is refused rather than written as a misleading file.</summary>
    private static void EnsureAddsUp(FinanceCashBookPage book, List<FinanceCashBookLine> rows)
    {
        var debits = 0m;
        var credits = 0m;
        foreach (var row in rows)
        {
            debits += row.Debit;
            credits += row.Credit;
        }
        var last = rows.Count == 0 ? book.Opening : rows[^1].RunningBalance;
        if (debits != book.Debits || credits != book.Credits || last != book.Closing)
            throw new BusinessRuleException("BI.REPORT.SOURCE_INCONSISTENT",
                "Cash book pages do not add up to FI's totals; run the report again.");
    }
}
