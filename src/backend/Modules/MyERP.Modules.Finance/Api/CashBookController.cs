using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// Certified fund-account cash book (REQ_F4116.12.2, WU-FI-010a3b2b, ADR-285). A first page freezes one verified SQL
/// Snapshot for 10 minutes; continuations page only that frozen set.
/// </summary>
[ApiController]
[Route("api/v1/cm/cash-book")]
[Produces("application/json")]
[Tags("FI - Cash book")]
public sealed class CashBookController(FiCashBookReportService cashBook) : ControllerBase
{
    private const int DefaultPageSize = 50;

    /// <summary>Read one page of a current-company fund account's cash book.</summary>
    /// <remarks>
    /// Omit <c>continuationToken</c> for a fresh first page: FI verifies the Posted opening and every cash leg against
    /// its Posted GL line, then freezes the result. Pass the returned <c>nextToken</c> with the same
    /// <c>fundAccountId</c>, <c>from</c>, <c>through</c> and <c>pageSize</c> for the following page; later or
    /// backdated postings appear only in a new first page. Totals describe the whole range.
    /// 400: invalid account ID, date range (1–366 days), page size (1–200) or a malformed, tampered or mismatched
    /// token. 403: no company-scope <c>CM.CASH_BOOK.VIEW</c>. 404: account missing or in another company.
    /// 409: the frozen set expired — open the cash book again. 422: no Posted opening
    /// (<c>FI.CASH_BOOK.OPENING_MISSING</c>), range starts before it (<c>BEFORE_OPENING</c>), non-base currency,
    /// mismatched evidence (<c>SOURCE_INCOMPLETE</c>), overflow or too many rows. An unknown opening is never zero.
    /// </remarks>
    [HttpGet]
    [RequirePermission(FiCashBookSource.ViewPermission)]
    [ProducesResponseType<FinanceCashBookPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<FinanceCashBookPage> Get([FromQuery] long fundAccountId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly through, [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? continuationToken = null, CancellationToken token = default) =>
        cashBook.ReadPageAsync(new FinanceCashBookQuery(fundAccountId, from, through, pageSize, continuationToken),
            token);
}
