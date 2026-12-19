using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Reporting.Api;

/// <summary>
/// BI Cash &amp; Bank Report (interface 4.4.1.7.17, REQ_F4117.5.1, WU-FI-010b1, ADR-286). BI only calls FI's
/// <see cref="IFinanceCashBookSource"/>; it never reads FI, GL or MD tables and never computes a balance itself.
/// </summary>
[ApiController]
[Route("api/v1/bi/reports")]
public sealed class ReportingCashBookController(IFinanceCashBookSource cashBook) : ControllerBase
{
    private const int DefaultPageSize = 50;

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
    public Task<FinanceCashBookPage> CashBook([FromQuery] long fundAccountId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default) =>
        cashBook.ReadPageAsync(new FinanceCashBookQuery(fundAccountId, from, through, pageSize, continuationToken),
            token);
}
