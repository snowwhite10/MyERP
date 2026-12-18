using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Infrastructure.Web;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// FI-owned AR detail, AP detail and other income／expense reports (REQ_F4116.19.1～3, WU-BI-001b, ADR-275). Each
/// report has a first／continuation page GET and a frozen export GET over the same saved <c>ar_report_manifest</c>.
/// VIEW and EXPORT are separate grants; every request also rechecks the company-wide FI VIEW grant and the actor's
/// role digest inside FI, so a revoked role cannot reuse an old token.
/// </summary>
[ApiController]
[Route("api/v1/fi/reports")]
[Produces("application/json")]
[Tags("FI - Reports")]
public sealed class FinanceReportsController(FiArDetailReportService receivables, FiApDetailReportService payables,
    FiOtherIncomeExpenseReportService others, FiReportExportAudit audit) : ControllerBase
{
    public const string ArDetailExportPermission = "AR.DETAIL.EXPORT";
    public const string ApDetailExportPermission = "AP.DETAIL.EXPORT";
    public const string OtherReportExportPermission = "GL.OTHER_REPORT.EXPORT";
    private const int DefaultPageSize = 50;

    /// <summary>AR detail as of a date: Posted receivables with credit／settlement allocations on or before asOf.</summary>
    /// <remarks>
    /// Requires company-wide AR.DETAIL.VIEW. Omit continuationToken for a new first page: FI reads one committed
    /// snapshot, saves it for ten minutes and returns <c>nextToken</c> and <c>exportToken</c>. Repeat the same asOf,
    /// customerId, includeZeroOpen and pageSize (1–200) with <c>continuationToken = nextToken</c> to read the frozen
    /// set; later or backdated posts only enter a new first page. Totals are full-set base amounts on every page.
    /// </remarks>
    /// <response code="400">Bad filter or page size, or a changed／tampered／export token (field continuationToken).</response>
    /// <response code="403">Missing company-wide AR.DETAIL.VIEW or not a member of the company.</response>
    /// <response code="404">FI.AR_DETAIL.CUSTOMER_NOT_FOUND: the customer is not in this company.</response>
    /// <response code="409">The saved report expired or is gone; open the report again.</response>
    /// <response code="422">Named incomplete Posted／GL evidence, missing base currency or too many rows.</response>
    /// <response code="500">FI.REPORT.MANIFEST_INCONSISTENT: the saved set failed its integrity check.</response>
    [HttpGet("ar-details")]
    [RequirePermission(FiArApDetailSource.ReceivableViewPermission)]
    [ProducesResponseType<FiArDetailReportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FiArDetailReportResult> ArDetails([FromQuery] DateOnly asOf, [FromQuery] long? customerId,
        [FromQuery] bool includeZeroOpen = false, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default) =>
        receivables.ReadAsync(new(asOf, customerId, includeZeroOpen, pageSize, continuationToken), token);

    /// <summary>CSV of every row of the viewed AR detail set (UTF-8 with BOM), then the full-set trailer.</summary>
    /// <remarks>
    /// Requires AR.DETAIL.VIEW and AR.DETAIL.EXPORT. Send the first page's exportToken (or any continuationToken of
    /// the same set) as continuationToken with the same asOf, customerId, includeZeroOpen and pageSize. The file is
    /// built from the saved set before any byte is written, so a rejected export never returns a partial file. Header
    /// titles follow Accept-Language (zh-Hant default, zh-Hans, en); text cells are formula-safe, dates ISO, numbers
    /// invariant. One EXPORT security audit row is written per successful file (no token in the detail).
    /// </remarks>
    /// <response code="400">Missing token, changed filters／page size／roles, or a tampered token.</response>
    /// <response code="403">Missing AR.DETAIL.VIEW or AR.DETAIL.EXPORT, or not company-wide.</response>
    /// <response code="409">The saved report expired or is gone; open the report again.</response>
    /// <response code="422">More than 10,000 rows; narrow the filter.</response>
    /// <response code="500">The saved set failed its integrity check, or the audit row could not be written.</response>
    [HttpGet("ar-details/export")]
    [RequirePermission(FiArApDetailSource.ReceivableViewPermission)]
    [RequirePermission(ArDetailExportPermission)]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task ArDetailsExport([FromQuery] DateOnly asOf, [FromQuery] long? customerId,
        [FromQuery] bool includeZeroOpen = false, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default)
    {
        var language = Language();
        var file = await receivables.ExportAsync(new(asOf, customerId, includeZeroOpen, pageSize, continuationToken),
            FiReportCsvHeaders.ArAp(language), token);
        await audit.RecordAsync("FI.AR_DETAIL", file.RowCount, new Dictionary<string, object?>
        {
            ["asOf"] = asOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["customerId"] = customerId,
            ["includeZeroOpen"] = includeZeroOpen
        }, token);
        await WriteAsync(string.Create(CultureInfo.InvariantCulture, $"ar-detail-{asOf:yyyyMMdd}.csv"), language,
            file.Content, file.RowCount, token);
    }

    /// <summary>AP detail as of a date: Posted payables with payment／credit allocations on or before asOf.</summary>
    /// <remarks>
    /// Requires company-wide AP.DETAIL.VIEW. Same first／continuation protocol as ar-details, with supplierId as the
    /// optional partner filter.
    /// </remarks>
    /// <response code="400">Bad filter or page size, or a changed／tampered／export token (field continuationToken).</response>
    /// <response code="403">Missing company-wide AP.DETAIL.VIEW or not a member of the company.</response>
    /// <response code="404">FI.AP_DETAIL.SUPPLIER_NOT_FOUND: the supplier is not in this company.</response>
    /// <response code="409">The saved report expired or is gone; open the report again.</response>
    /// <response code="422">Named incomplete Posted／GL evidence, missing base currency or too many rows.</response>
    /// <response code="500">FI.REPORT.MANIFEST_INCONSISTENT: the saved set failed its integrity check.</response>
    [HttpGet("ap-details")]
    [RequirePermission(FiArApDetailSource.PayableViewPermission)]
    [ProducesResponseType<FiApDetailReportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FiApDetailReportResult> ApDetails([FromQuery] DateOnly asOf, [FromQuery] long? supplierId,
        [FromQuery] bool includeZeroOpen = false, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default) =>
        payables.ReadAsync(new(asOf, supplierId, includeZeroOpen, pageSize, continuationToken), token);

    /// <summary>CSV of every row of the viewed AP detail set (UTF-8 with BOM), then the full-set trailer.</summary>
    /// <remarks>Requires AP.DETAIL.VIEW and AP.DETAIL.EXPORT. Same token, language, file-safety and audit rules as
    /// ar-details/export.</remarks>
    /// <response code="400">Missing token, changed filters／page size／roles, or a tampered token.</response>
    /// <response code="403">Missing AP.DETAIL.VIEW or AP.DETAIL.EXPORT, or not company-wide.</response>
    /// <response code="409">The saved report expired or is gone; open the report again.</response>
    /// <response code="422">More than 10,000 rows; narrow the filter.</response>
    /// <response code="500">The saved set failed its integrity check, or the audit row could not be written.</response>
    [HttpGet("ap-details/export")]
    [RequirePermission(FiArApDetailSource.PayableViewPermission)]
    [RequirePermission(ApDetailExportPermission)]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task ApDetailsExport([FromQuery] DateOnly asOf, [FromQuery] long? supplierId,
        [FromQuery] bool includeZeroOpen = false, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default)
    {
        var language = Language();
        var file = await payables.ExportAsync(new(asOf, supplierId, includeZeroOpen, pageSize, continuationToken),
            FiReportCsvHeaders.ArAp(language), token);
        await audit.RecordAsync("FI.AP_DETAIL", file.RowCount, new Dictionary<string, object?>
        {
            ["asOf"] = asOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["supplierId"] = supplierId,
            ["includeZeroOpen"] = includeZeroOpen
        }, token);
        await WriteAsync(string.Create(CultureInfo.InvariantCulture, $"ap-detail-{asOf:yyyyMMdd}.csv"), language,
            file.Content, file.RowCount, token);
    }

    /// <summary>Other income／expense: Posted other collections (income) and other payments (expense) in a range.</summary>
    /// <remarks>
    /// Requires company-wide GL.OTHER_REPORT.VIEW. Inclusive from／through span at most 366 days; optional kind
    /// (OtherCollection or OtherPayment) is applied only after both families are verified. Same first／continuation
    /// protocol as ar-details. Rows show the original source ID; income, expense and net are full-set totals.
    /// </remarks>
    /// <response code="400">Bad dates, kind or page size, or a changed／tampered／export token.</response>
    /// <response code="403">Missing company-wide GL.OTHER_REPORT.VIEW or not a member of the company.</response>
    /// <response code="409">The saved report expired or is gone; open the report again.</response>
    /// <response code="422">FI.OTHER_REPORT.RANGE_TOO_LONG, SOURCE_INCOMPLETE, BASE_CURRENCY_MISSING or TOO_MANY_ROWS.</response>
    /// <response code="500">FI.REPORT.MANIFEST_INCONSISTENT: the saved set failed its integrity check.</response>
    [HttpGet("other-income-expenses")]
    [RequirePermission(FiOtherIncomeExpenseSource.ViewPermission)]
    [ProducesResponseType<FiOtherIncomeExpenseReportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FiOtherIncomeExpenseReportResult> OtherIncomeExpenses([FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromQuery] OtherIncomeExpenseKind? kind,
        [FromQuery] int pageSize = DefaultPageSize, [FromQuery] string? continuationToken = null,
        CancellationToken token = default) =>
        others.ReadAsync(new(from, through, kind, pageSize, continuationToken), token);

    /// <summary>CSV of every row of the viewed other income／expense set (UTF-8 with BOM), then income／expense／net.</summary>
    /// <remarks>Requires GL.OTHER_REPORT.VIEW and GL.OTHER_REPORT.EXPORT. Same token, language, file-safety and audit
    /// rules as ar-details/export, with the same from, through, kind and pageSize as the viewed set.</remarks>
    /// <response code="400">Missing token, changed filters／page size／roles, or a tampered token.</response>
    /// <response code="403">Missing GL.OTHER_REPORT.VIEW or GL.OTHER_REPORT.EXPORT, or not company-wide.</response>
    /// <response code="409">The saved report expired or is gone; open the report again.</response>
    /// <response code="422">More than 10,000 rows; narrow the range.</response>
    /// <response code="500">The saved set failed its integrity check, or the audit row could not be written.</response>
    [HttpGet("other-income-expenses/export")]
    [RequirePermission(FiOtherIncomeExpenseSource.ViewPermission)]
    [RequirePermission(OtherReportExportPermission)]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task OtherIncomeExpensesExport([FromQuery] DateOnly from, [FromQuery] DateOnly through,
        [FromQuery] OtherIncomeExpenseKind? kind, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default)
    {
        var language = Language();
        var file = await others.ExportAsync(new(from, through, kind, pageSize, continuationToken),
            FiReportCsvHeaders.OtherIncomeExpense(language), token);
        var inv = CultureInfo.InvariantCulture;
        await audit.RecordAsync("FI.OTHER_INCOME_EXPENSE", file.RowCount, new Dictionary<string, object?>
        {
            ["from"] = from.ToString("yyyy-MM-dd", inv),
            ["through"] = through.ToString("yyyy-MM-dd", inv),
            ["kind"] = kind?.ToString()
        }, token);
        await WriteAsync(string.Create(inv, $"other-income-expense-{from:yyyyMMdd}-{through:yyyyMMdd}.csv"),
            language, file.Content, file.RowCount, token);
    }

    private string Language() => ErpProblemDetailsFactory.ResolveLanguage(Request.Headers.AcceptLanguage);

    /// <summary>Content is complete before this point; only headers, BOM and the prepared text are written.</summary>
    private async Task WriteAsync(string fileName, string language, string content, int rowCount,
        CancellationToken token)
    {
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = "attachment; filename=" + fileName;
        Response.Headers.ContentLanguage = language;
        Response.Headers["X-Export-Row-Count"] = rowCount.ToString(CultureInfo.InvariantCulture);
        var bytes = Encoding.UTF8.GetPreamble().Concat(new UTF8Encoding(false).GetBytes(content + "\r\n")).ToArray();
        Response.ContentLength = bytes.Length;
        await Response.Body.WriteAsync(bytes, token);
    }
}
