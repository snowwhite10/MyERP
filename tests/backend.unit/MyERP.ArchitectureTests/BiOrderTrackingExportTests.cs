using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Reporting.Application;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Auditing;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// WU-BI-002c6d-T（REQ_F4117.1.5／REQ_F4117.2.5，BR-BI-040，ADR-281，BI-TRACK-EXP-002～004／008）：PUR／SD 訂單追蹤凍結 CSV。
/// 匯出只用畫面第一頁的 sourceSetToken 與相同篩選／每頁筆數，經 owner 逐頁讀完同一保存集合；
/// 任何頁不屬同一集合、超過 10,000 行／500 頁、owner 錯誤都在寫出位元組與稽核前失敗；成功時先寫 SECURITY/EXPORT 稽核。
/// </summary>
public sealed class BiOrderTrackingExportTests
{
    private const string UnreachableSql = "Server=127.0.0.1,1;Database=none;Connect Timeout=1;Encrypt=False";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly From = new(2028, 2, 1);
    private static readonly DateOnly Through = new(2028, 2, 29);
    private static readonly DateTime Generated = new(2028, 3, 1, 9, 0, 0);

    private sealed record Harness(ControllerContext Context, ReportingExportAudit Audit, List<SecurityAuditEvent> Events)
    {
        public HttpResponse Response => Context.HttpContext.Response;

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

    private static Harness Create(string? acceptLanguage = "en")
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
        return new Harness(new ControllerContext { HttpContext = http }, new ReportingExportAudit(db, trail.Object, user, company),
            events);
    }

    // ---------- purchase ----------

    private static PurchaseOrderTrackingQuery PQuery(string? set = "set", string? continuation = null, int pageSize = 2,
        int page = 1) => new()
    {
        From = From, Through = Through, SupplierId = 11, OpenOnly = true, Page = page, PageSize = pageSize,
        SourceSetToken = set, ContinuationToken = continuation
    };

    private static PurchaseOrderTrackingRow PRow(long id, string? supplierName = "Supplier A", string status = "Approved",
        decimal? gross = 20.5m) =>
        new(id, $"PO-{id}", new DateOnly(2028, 2, 29), status, 11, "S11", supplierName, "TWD", 100 + id, 1, 31, "M31",
            "Bolt", 10.250000m, 4m, 1.5m, 0.75m, status == "Cancelled" ? 0m : 6.25m, gross);

    private static readonly PurchaseOrderTrackingTotals PTotals = new(3, 2, 1);

    private static PurchaseOrderTrackingReport PPage(int page, long total, string? next, string? set = "set",
        PurchaseOrderTrackingTotals? totals = null, int pageSize = 2, params PurchaseOrderTrackingRow[] rows) =>
        new(From, Through, Generated, total, page, pageSize, totals ?? PTotals, rows, next, set);

    private static ReportingPurchaseReportsController Purchase(IPurchaseReportSource source, Harness h) =>
        new(source) { ControllerContext = h.Context };

    [Fact]
    public async Task BI_TRACK_EXP_001_PurchaseExportReadsEveryPageOfTheViewedSetAuditsAndWritesFormulaSafeRows()
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PPage(1, 3, "n1", rows: [PRow(1, "=HYPERLINK(\"x\")"), PRow(2, "Line\nbreak, Ltd")]));
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PPage(2, 3, null, rows: PRow(3, status: "Cancelled", gross: null)));
        var h = Create();

        await Purchase(source.Object, h).PurchaseOrderTrackingExport(PQuery(), h.Audit, Ct);

        var lines = h.Lines();
        Assert.Equal("Order no,Order ID,Date,Status,Line no,Supplier code,Supplier name,Material code,Material name,"
            + "Currency,Ordered,Posted received,Posted returned,Pending receipt,Open,Original gross", lines[0]);
        Assert.Equal("PO-1,1,2028-02-29,Approved,1,S11,\"'=HYPERLINK(\"\"x\"\")\",M31,Bolt,TWD,10.250000,4,1.5,0.75,6.25,20.5",
            lines[1]);
        Assert.Equal("PO-2,2,2028-02-29,Approved,1,S11,\"Line\nbreak, Ltd\",M31,Bolt,TWD,10.250000,4,1.5,0.75,6.25,20.5",
            lines[2]);
        Assert.Equal("PO-3,3,2028-02-29,Cancelled,1,S11,Supplier A,M31,Bolt,TWD,10.250000,4,1.5,0.75,0,", lines[3]);
        Assert.Equal(4, lines.Length);
        Assert.Equal("text/csv; charset=utf-8", h.Response.ContentType);
        Assert.Equal("en", h.Response.Headers.ContentLanguage.ToString());
        Assert.Equal("3", h.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Contains("purchase-order-tracking-20280201-20280229.csv", h.Response.Headers.ContentDisposition.ToString());
        var audit = Assert.Single(h.Events);
        Assert.Equal((AuditActions.Export, 7L, 5L), (audit.Action, audit.UserId!.Value, audit.CompanyId!.Value));
        Assert.Equal(new Dictionary<string, object?> { ["report"] = "purchase-order-tracking", ["rowCount"] = 3,
            ["from"] = "2028-02-01", ["through"] = "2028-02-29" }, audit.Detail);
        source.VerifyAll();
        source.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BI_TRACK_EXP_002_EmptyViewedSetExportsOnlyTheHeadingAndZeroCount()
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PPage(1, 0, null, totals: new(0, 0, 0)));
        var h = Create("zh-CN");

        await Purchase(source.Object, h).PurchaseOrderTrackingExport(PQuery(), h.Audit, Ct);

        Assert.Equal(["订单号,订单 ID,日期,状态,行号,供应商代码,供应商名称,物料代码,物料名称,币别,订购,已过账收货,已过账退货,待审收货,未结,原币含税金额"],
            h.Lines());
        Assert.Equal("0", h.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Equal(0, Assert.Single(h.Events).Detail!["rowCount"]);
    }

    [Theory]
    [InlineData(20, 10_000, false)]
    [InlineData(20, 10_001, true)]
    [InlineData(19, 9_500, false)]
    [InlineData(19, 9_501, true)]
    public async Task BI_TRACK_EXP_002_RowAndPageLimitsAreCheckedBeforeAnyByteOrAudit(int pageSize, int total, bool rejected)
    {
        var pages = (total + pageSize - 1) / pageSize;
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        var query = PQuery(pageSize: pageSize);
        var reads = 0;
        source.Setup(x => x.ReadOrderTrackingAsync(It.IsAny<PurchaseOrderTrackingQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PurchaseOrderTrackingQuery q, CancellationToken _) =>
            {
                reads++;
                var page = q.ContinuationToken is null ? 1 : int.Parse(q.ContinuationToken[1..], System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal(page == 1 ? query : query with { SourceSetToken = null, ContinuationToken = $"p{page}" }, q);
                var count = Math.Min(pageSize, total - (page - 1) * pageSize);
                return PPage(page, total, page < pages ? $"p{page + 1}" : null, pageSize: pageSize,
                    rows: Enumerable.Range((page - 1) * pageSize + 1, count).Select(i => PRow(i)).ToArray());
            });
        var h = Create();
        var controller = Purchase(source.Object, h);

        if (rejected)
        {
            var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
                controller.PurchaseOrderTrackingExport(query, h.Audit, Ct));
            Assert.Equal("BI.REPORT.EXPORT_TOO_LARGE", error.ErrorCode);
            Assert.Equal(1, reads);
            h.AssertNothingWritten();
            return;
        }

        await controller.PurchaseOrderTrackingExport(query, h.Audit, Ct);
        Assert.Equal(pages, reads);
        Assert.True(pages <= FrozenReportExport.MaxPages);
        Assert.Equal(total + 1, h.Lines().Length);
        Assert.Equal(total.ToString(System.Globalization.CultureInfo.InvariantCulture),
            h.Response.Headers["X-Export-Row-Count"].ToString());
    }

    [Theory]
    [InlineData(null, null, 1, "sourceSetToken")]
    [InlineData(" ", null, 1, "sourceSetToken")]
    [InlineData("set", "cursor", 1, "continuationToken")]
    [InlineData("set", null, 2, "page")]
    public async Task BI_TRACK_EXP_003_BothExportsAcceptOnlyTheViewedSourceSetFromPageOne(string? set, string? continuation,
        int page, string field)
    {
        var purchase = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        var sales = new Mock<ISalesReportSource>(MockBehavior.Strict);
        var hp = Create();
        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            Purchase(purchase.Object, hp).PurchaseOrderTrackingExport(PQuery(set, continuation, page: page), hp.Audit, Ct));
        Assert.Contains(field, error.Errors.Keys);
        hp.AssertNothingWritten();
        var hs = Create();
        error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            Sales(sales.Object, hs).SalesOrderTrackingExport(SQuery(set, continuation, page), hs.Audit, Ct));
        Assert.Contains(field, error.Errors.Keys);
        hs.AssertNothingWritten();
        purchase.VerifyNoOtherCalls();
        sales.VerifyNoOtherCalls();
    }

    public static TheoryData<string, PurchaseOrderTrackingReport> InconsistentSecondPages => new()
    {
        { "changed totals", PPage(2, 3, null, totals: PTotals with { OpenLineCount = 1 }, rows: PRow(3)) },
        { "changed row count", PPage(2, 4, null, rows: PRow(3)) },
        { "changed source set", PPage(2, 3, null, set: "other", rows: PRow(3)) },
        { "wrong page number", PPage(3, 3, null, rows: PRow(3)) },
        { "short last page", PPage(2, 3, null) },
        { "unexpected next token", PPage(2, 3, "n2", rows: PRow(3)) },
        { "changed period", PPage(2, 3, null, rows: PRow(3)) with { Through = Through.AddDays(-1) } },
    };

    [Theory]
    [MemberData(nameof(InconsistentSecondPages))]
    public async Task BI_TRACK_EXP_003_AnyPageOutsideTheSavedSetFailsWithoutFileOrAudit(string reason,
        PurchaseOrderTrackingReport second)
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PPage(1, 3, "n1", rows: [PRow(1), PRow(2)]));
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(null, "n1"), It.IsAny<CancellationToken>())).ReturnsAsync(second);
        var h = Create();

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Purchase(source.Object, h).PurchaseOrderTrackingExport(PQuery(), h.Audit, Ct));

        Assert.True(error.ErrorCode == "BI.REPORT.SOURCE_INCONSISTENT", reason);
        h.AssertNothingWritten();
    }

    [Fact]
    public async Task BI_TRACK_EXP_004_OwnerFailureOnALaterPageLeavesNoFileOrAudit()
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PPage(1, 3, "n1", rows: [PRow(1), PRow(2)]));
        source.Setup(x => x.ReadOrderTrackingAsync(PQuery(null, "n1"), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConflictException("PUR.REPORT.MANIFEST_EXPIRED", "expired"));
        var h = Create();

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Purchase(source.Object, h).PurchaseOrderTrackingExport(PQuery(), h.Audit, Ct));

        Assert.Equal("PUR.REPORT.MANIFEST_EXPIRED", error.ErrorCode);
        h.AssertNothingWritten();
    }

    // ---------- sales ----------

    private static SalesOrderTrackingQuery SQuery(string? set = "set", string? continuation = null, int page = 1) => new()
    {
        From = From, Through = Through, CustomerId = 21, ItemId = 31, Page = page, PageSize = 2,
        SourceSetToken = set, ContinuationToken = continuation
    };

    private static SalesOrderTrackingRow SRow(long id, string customer = "Harbor Retail", string status = "Approved") =>
        new(id, $"SO-{id}", new DateOnly(2028, 2, 29), status, 21, "C21", customer, "USD", 200 + id, 2, 31, "@I31",
            "Bolt", 5m, 2m, 0.5m, 1m, 1.25m, status == "Cancelled" ? 0m : 3m, 12.3400m);

    private static readonly SalesOrderTrackingTotals STotals = new(2, 1, 1);

    private static ReportingSalesReportsController Sales(ISalesReportSource source, Harness h) =>
        new(source) { ControllerContext = h.Context };

    [Theory]
    [InlineData("en", "Order no,Order ID,Date,Status,Line no,Customer code,Customer name,Item code,Item name,Currency,"
        + "Ordered,Posted delivered,Posted returned,Pending delivery,Posted invoiced,Open,Original gross", "Approved", "Cancelled")]
    [InlineData(null, "訂單號,訂單 ID,日期,狀態,行號,客戶代碼,客戶名稱,商品代碼,商品名稱,幣別,訂購,已過帳出貨,已過帳退貨,待審出貨,已過帳開票,未結,原幣含稅金額",
        "已核准", "已取消")]
    [InlineData("zh-Hans", "订单号,订单 ID,日期,状态,行号,客户代码,客户名称,商品代码,商品名称,币别,订购,已过账出货,已过账退货,待审出货,已过账开票,未结,原币含税金额",
        "已批准", "已取消")]
    public async Task BI_TRACK_EXP_008_SalesExportFollowsTheRequestLanguageAndKeepsExactDecimals(string? language,
        string heading, string approved, string cancelled)
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadOrderTrackingAsync(SQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesOrderTrackingReport(From, Through, Generated, 2, 1, 2, STotals,
                [SRow(1, "+Harbor"), SRow(2, status: "Cancelled")], null, "set"));
        var h = Create(language);

        await Sales(source.Object, h).SalesOrderTrackingExport(SQuery(), h.Audit, Ct);

        Assert.Equal([heading,
            $"SO-1,1,2028-02-29,{approved},2,C21,'+Harbor,'@I31,Bolt,USD,5,2,0.5,1,1.25,3,12.3400",
            $"SO-2,2,2028-02-29,{cancelled},2,C21,Harbor Retail,'@I31,Bolt,USD,5,2,0.5,1,1.25,0,12.3400"], h.Lines());
        Assert.Equal(language ?? "zh-Hant", h.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("sales-order-tracking-20280201-20280229.csv", h.Response.Headers.ContentDisposition.ToString());
        Assert.Equal("sales-order-tracking", Assert.Single(h.Events).Detail!["report"]);
    }

    [Fact]
    public async Task BI_TRACK_EXP_003_SalesChangedSecondPageOrTooLargeSetFailsBeforeWriting()
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadOrderTrackingAsync(SQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesOrderTrackingReport(From, Through, Generated, 3, 1, 2, STotals, [SRow(1), SRow(2)], "n1",
                "set"));
        source.Setup(x => x.ReadOrderTrackingAsync(SQuery(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesOrderTrackingReport(From, Through, Generated, 3, 2, 2, STotals with { LineCount = 3 },
                [SRow(3)], null, "set"));
        var h = Create();
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Sales(source.Object, h).SalesOrderTrackingExport(SQuery(), h.Audit, Ct));
        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        h.AssertNothingWritten();

        var large = new Mock<ISalesReportSource>(MockBehavior.Strict);
        large.Setup(x => x.ReadOrderTrackingAsync(SQuery(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesOrderTrackingReport(From, Through, Generated, FrozenReportExport.MaxRows + 1, 1, 2, STotals,
                [SRow(1), SRow(2)], "n1", "set"));
        h = Create();
        error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Sales(large.Object, h).SalesOrderTrackingExport(SQuery(), h.Audit, Ct));
        Assert.Equal("BI.REPORT.EXPORT_TOO_LARGE", error.ErrorCode);
        h.AssertNothingWritten();
        large.Verify(x => x.ReadOrderTrackingAsync(It.IsAny<SalesOrderTrackingQuery>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
