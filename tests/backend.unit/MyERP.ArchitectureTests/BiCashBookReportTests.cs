using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Reporting.Application;
using MyERP.Shared.Auditing;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Infrastructure.Security;
using MyERP.Shared.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// REQ_F4116.4.1（介面 6.12，BR-BI-042，ADR-286／287，BI-CB-001～007）：現金銀行報表只轉送 FI 的凍結帳簿；
/// CSV 逐頁讀完同一凍結集合並核對合計，任何不符、超量或 FI 錯誤都在寫出位元組與稽核前失敗。
/// </summary>
public sealed class BiCashBookReportTests
{
    private const string UnreachableSql = "Server=127.0.0.1,1;Database=none;Connect Timeout=1;Encrypt=False";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly From = new(2028, 2, 1);
    private static readonly DateOnly Through = new(2028, 2, 29);
    private static readonly DateTimeOffset Expires = new(2028, 3, 1, 9, 10, 0, TimeSpan.FromHours(8));

    private sealed record Harness(ReportingCashBookController Controller, ReportingExportAudit Audit,
        List<SecurityAuditEvent> Events)
    {
        public HttpResponse Response => Controller.Response;

        public Task ExportAsync() => Controller.CashBookExport(7, From, Through, Audit, Ct);

        public string[] Lines()
        {
            var text = Encoding.UTF8.GetString(((MemoryStream)Response.Body).ToArray());
            Assert.StartsWith("\uFEFF", text);
            return text[1..].Split("\r\n")[..^1];
        }

        public void AssertNothingWritten()
        {
            Assert.Equal(0, Response.Body.Length);
            Assert.Null(Response.ContentType);
            Assert.Empty(Events);
        }
    }

    private static Harness Create(IFinanceCashBookSource source, string? acceptLanguage = "en")
    {
        var events = new List<SecurityAuditEvent>();
        var trail = new Mock<IAuditTrail>(MockBehavior.Strict);
        trail.Setup(x => x.AddSecurityEvent(It.IsAny<SecurityAuditEvent>())).Callback<SecurityAuditEvent>(events.Add);
        var user = Mock.Of<ICurrentUser>(x => x.UserId == 7 && x.IsAuthenticated);
        var company = Mock.Of<ICurrentCompany>(x => x.CompanyId == 5);
        // No entity is tracked, so SaveChanges completes without opening the unreachable connection.
        var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(UnreachableSql).Options,
            [], company);
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();
        if (acceptLanguage is not null) http.Request.Headers.AcceptLanguage = acceptLanguage;
        var controller = new ReportingCashBookController(source)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        return new Harness(controller, new ReportingExportAudit(db, trail.Object, user, company), events);
    }

    private static FinanceCashBookLine Line(long id, decimal debit, decimal credit, decimal balance,
        string type = "OtherCollection") =>
        new(id, 60 + id, new DateOnly(2028, 2, 29), new DateTime(2028, 2, 29, 23, 59, 58), "FI", type, 900 + id, "1102",
            debit, credit, balance);

    private static FinanceCashBookPage Page(int number, int total, string? next, decimal opening, decimal debits,
        decimal credits, decimal closing, params FinanceCashBookLine[] lines) =>
        new(5, 7, "=BANK01", "Operating Account", true, "MYR", From, Through, new DateOnly(2028, 1, 1), opening, debits,
            credits, closing, number, ReportingCashBookController.ExportPageSize, total, lines, next, Expires);

    private static Mock<IFinanceCashBookSource> Source(params FinanceCashBookPage[] pages)
    {
        var source = new Mock<IFinanceCashBookSource>(MockBehavior.Strict);
        string? token = null;
        foreach (var page in pages)
        {
            var query = new FinanceCashBookQuery(7, From, Through, ReportingCashBookController.ExportPageSize, token);
            source.Setup(x => x.ReadPageAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(page);
            token = page.NextToken;
        }
        return source;
    }

    /// <summary>201 movements of 1.0001 each, so the export needs a second FI page.</summary>
    private static FinanceCashBookPage[] TwoPages(Func<FinanceCashBookPage, FinanceCashBookPage>? second = null)
    {
        var lines = Enumerable.Range(1, 201).Select(i => Line(i, 1.0001m, 0m, 10m + i * 1.0001m)).ToArray();
        var closing = 10m + 201 * 1.0001m;
        var page2 = Page(2, 201, null, 10m, 201 * 1.0001m, 0m, closing, lines[200..]);
        return [Page(1, 201, "n2", 10m, 201 * 1.0001m, 0m, closing, lines[..200]), second is null ? page2 : second(page2)];
    }

    [Fact]
    public async Task BI_CB_001_PageForwardsTheExactRequestToFinance()
    {
        var page = Page(2, 3, null, 1m, 2m, 0m, 3m, Line(3, 2m, 0m, 3m));
        var source = new Mock<IFinanceCashBookSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPageAsync(new FinanceCashBookQuery(7, From, Through, 2, "n2"), Ct)).ReturnsAsync(page);

        Assert.Same(page, await Create(source.Object).Controller.CashBook(7, From, Through, 2, "n2", Ct));
        source.VerifyAll();
    }

    [Fact]
    public async Task BI_CB_002_ExportWritesOpeningMovementsAndClosingAndAuditsOnce()
    {
        var harness = Create(Source(Page(1, 2, null, 1000.25m, 250.1m, 300.0001m, 950.3499m,
            Line(1, 250.1m, 0m, 1250.35m), Line(2, 0m, 300.0001m, 950.3499m, "+Payment"))).Object);

        await harness.ExportAsync();

        Assert.Equal([
            "Row type,Date,Posted at,Journal,Source module,Source type,Source ID,Ledger account,Debit,Credit,Balance,Fund account,Base currency",
            "Opening balance,2028-02-01,,,,,,,,,1000.25,'=BANK01,MYR",
            "Movement,2028-02-29,2028-02-29T23:59:58,61,FI,OtherCollection,901,1102,250.1,0,1250.35,'=BANK01,MYR",
            "Movement,2028-02-29,2028-02-29T23:59:58,62,FI,'+Payment,902,1102,0,300.0001,950.3499,'=BANK01,MYR",
            "Closing balance,2028-02-29,,,,,,,250.1,300.0001,950.3499,'=BANK01,MYR"], harness.Lines());
        Assert.StartsWith("text/csv", harness.Response.ContentType);
        Assert.Equal("2", harness.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Equal("950.3499", harness.Response.Headers["X-Cash-Book-Closing"].ToString());
        Assert.Equal("attachment; filename=cash-book-7-20280201-20280229.csv",
            harness.Response.Headers.ContentDisposition.ToString());
        var audit = Assert.Single(harness.Events);
        Assert.Equal(AuditActions.Export, audit.Action);
        Assert.Equal(5, audit.CompanyId);
        Assert.Equal("cash-book", audit.Detail!["report"]);
        Assert.Equal(2, audit.Detail["rowCount"]);
        Assert.Equal("2028-02-29", audit.Detail["through"]);
    }

    [Fact]
    public async Task BI_CB_003_ExportFollowsEveryPageOfOneFrozenSetInOrder()
    {
        var source = Source(TwoPages());
        var harness = Create(source.Object);

        await harness.ExportAsync();

        var lines = harness.Lines();
        Assert.Equal(204, lines.Length);
        Assert.Equal(Enumerable.Range(1, 201).Select(i => $"{900 + i}"), lines[2..^1].Select(x => x.Split(',')[6]));
        source.VerifyAll();
        source.Verify(x => x.ReadPageAsync(It.IsAny<FinanceCashBookQuery>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Theory]
    [InlineData(null, "zh-Hant", "列類型", "期初餘額", "期末餘額")]
    [InlineData("zh-CN", "zh-Hans", "行类型", "期初余额", "期末余额")]
    public async Task BI_CB_004_EmptyPeriodExportsOpeningEqualToClosingInTheRequestLanguage(string? accept,
        string language, string header, string opening, string closing)
    {
        var harness = Create(Source(Page(1, 0, null, -5.5m, 0m, 0m, -5.5m)).Object, accept);

        await harness.ExportAsync();

        var lines = harness.Lines();
        Assert.Equal(3, lines.Length);
        Assert.StartsWith(header + ",", lines[0]);
        Assert.Equal($"{opening},2028-02-01,,,,,,,,,-5.5,'=BANK01,MYR", lines[1]);
        Assert.Equal($"{closing},2028-02-29,,,,,,,0,0,-5.5,'=BANK01,MYR", lines[2]);
        Assert.Equal(language, harness.Response.Headers.ContentLanguage.ToString());
        Assert.Equal("0", harness.Response.Headers["X-Export-Row-Count"].ToString());
    }

    [Theory]
    [InlineData("debits")]
    [InlineData("credits")]
    [InlineData("closing")]
    [InlineData("empty")]
    [InlineData("page2-closing")]
    [InlineData("page2-expiry")]
    [InlineData("page2-number")]
    public async Task BI_CB_005_PagesThatDoNotAddUpToOneBookWriteNothing(string defect)
    {
        var pages = defect switch
        {
            "debits" => [Page(1, 1, null, 0m, 2m, 0m, 1m, Line(1, 1m, 0m, 1m))],
            "credits" => [Page(1, 1, null, 0m, 1m, 1m, 1m, Line(1, 1m, 0m, 1m))],
            "closing" => [Page(1, 1, null, 0m, 1m, 0m, 2m, Line(1, 1m, 0m, 1m))],
            "empty" => [Page(1, 0, null, 1m, 0m, 0m, 2m)],
            "page2-closing" => TwoPages(p => p with { Closing = p.Closing + 1m }),
            "page2-expiry" => TwoPages(p => p with { ExpiresAt = p.ExpiresAt.AddMinutes(1) }),
            _ => TwoPages(p => p with { PageNumber = 1 })
        };
        var harness = Create(Source(pages).Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(harness.ExportAsync);

        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        harness.AssertNothingWritten();
    }

    [Fact]
    public async Task BI_CB_006_TooManyRowsOrAnyFinanceRefusalWritesNothing()
    {
        var large = Create(Source(Page(1, FrozenReportExport.MaxRows + 1, "n2", 0m, 1m, 0m, 1m, Line(1, 1m, 0m, 1m))).Object);
        Assert.Equal("BI.REPORT.EXPORT_TOO_LARGE",
            (await Assert.ThrowsAsync<BusinessRuleException>(large.ExportAsync)).ErrorCode);
        large.AssertNothingWritten();

        var source = new Mock<IFinanceCashBookSource>(MockBehavior.Strict);
        source.SetupSequence(x => x.ReadPageAsync(It.IsAny<FinanceCashBookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TwoPages()[0]).ThrowsAsync(new ConflictException("FI.CASH_BOOK.MANIFEST_EXPIRED", "expired"));
        var expired = Create(source.Object);
        await Assert.ThrowsAsync<ConflictException>(expired.ExportAsync);
        expired.AssertNothingWritten();
    }

    [Theory]
    [InlineData(nameof(ReportingCashBookController.CashBook), "BI.CASH_BOOK.VIEW", "CM.CASH_BOOK.VIEW")]
    [InlineData(nameof(ReportingCashBookController.CashBookExport), "BI.CASH_BOOK.EXPORT", "BI.CASH_BOOK.VIEW", "CM.CASH_BOOK.VIEW")]
    public void BI_CB_007_EachRouteRequiresItsBiGrantAndTheFinanceGrant(string action, params string[] expected)
    {
        var filters = typeof(ReportingCashBookController).GetMethod(action)!
            .GetCustomAttributesData().Where(x => x.AttributeType == typeof(RequirePermissionAttribute));
        Assert.Equal(expected, filters.SelectMany(x => x.ConstructorArguments)
            .SelectMany(a => a.Value is IEnumerable<CustomAttributeTypedArgument> many ? many.Select(v => (string)v.Value!) : [(string)a.Value!])
            .Order(StringComparer.Ordinal));
    }
}
