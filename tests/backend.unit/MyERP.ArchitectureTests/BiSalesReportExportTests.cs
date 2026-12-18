using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MyERP.Modules.Reporting;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Reporting.Application;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// WU-BI-002c6b（REQ_F4117.2.2～4，BI-SD-EXP-001～008，ADR-268）：BI 銷售明細／依物料／依客戶凍結 CSV 匯出——
/// 沿用 ADR-267 的 FrozenReportExport：只用畫面回傳的 SD sourceSetToken 與相同篩選／每頁筆數逐頁讀完同一保存集合；
/// 任何不一致或超限在寫出前 422；四種來源類型與三種合計（訂購／退貨／發票）跟隨語言，按幣別取 SD 合計，不跨幣別相加。
/// </summary>
public sealed class BiSalesReportExportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly From = new(2028, 2, 1);
    private static readonly DateOnly Through = new(2028, 2, 29);
    private static readonly DateTime Generated = new(2028, 3, 1, 9, 0, 0);

    private static readonly SalesMovementTotals Totals = new(1, 1, 1, 1,
    [
        new SalesCurrencyTotal("TWD", 30m, 1.5m, 31.5m, 10m, 0.5m, 10.5m, 20m, 1m, 21m),
        new SalesCurrencyTotal("USD", 7.25m, 0m, 7.25m, 0m, 0m, 0m, 0m, 0m, 0m)
    ]);

    private static SalesMovementQuery Query(string? sourceSet = "set", string? continuation = null,
        int pageSize = 2, int page = 1) => new()
    {
        From = From, Through = Through, CustomerId = 21, ItemId = null, Page = page, PageSize = pageSize,
        SourceSetToken = sourceSet, ContinuationToken = continuation
    };

    private static SalesDetailRow Row(string type, long id, string customerName = "Client A", decimal? net = 10m) =>
        new(type, id, $"DOC-{id}", new DateOnly(2028, 2, 2), 100 + id, 1, 1, 1, null, 21, "C21", customerName,
            "TWD", 31, "M31", "Bolt", 2.5m, net, net is null ? null : 0.5m, net is null ? null : net + 0.5m);

    private static SalesDetailReport DetailPage(int page, int pageSize, long total, string? next,
        params SalesDetailRow[] rows) =>
        new(From, Through, Generated, total, page, pageSize, Totals, rows, next, "set");

    private static ReportingSalesReportsController Controller(ISalesReportSource source,
        string? acceptLanguage = "en")
    {
        var controller = new ReportingSalesReportsController(source);
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();
        if (acceptLanguage is not null) http.Request.Headers.AcceptLanguage = acceptLanguage;
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return controller;
    }

    private static string[] Rows(ControllerBase controller)
    {
        var text = Encoding.UTF8.GetString(((MemoryStream)controller.Response.Body).ToArray());
        Assert.StartsWith("﻿", text);
        return text.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public async Task BI_SD_EXP_001_DetailExportReadsEveryPageOfTheViewedSourceSetInOrder()
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSalesDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, 4, "n1", Row("Order", 1, "=HYPERLINK(\"x\")"), Row("Delivery", 2, net: null)));
        source.Setup(x => x.ReadSalesDetailAsync(Query(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(2, 2, 4, null, Row("Return", 3), Row("Invoice", 4, "")));
        var controller = Controller(source.Object);

        await controller.SalesDetailExport(Query(), Ct);

        var rows = Rows(controller);
        Assert.Equal(
        [
            "Source type,Document no,Document ID,Business date,Line no,Customer code,Customer name,Item code,"
            + "Item name,Quantity,Currency,Original net,Original tax,Original gross",
            "Sales order,DOC-1,1,2028-02-02,1,C21,\"'=HYPERLINK(\"\"x\"\")\",M31,Bolt,2.5,TWD,10,0.5,10.5",
            "Sales outbound,DOC-2,2,2028-02-02,1,C21,Client A,M31,Bolt,2.5,TWD,,,",
            "Sales return,DOC-3,3,2028-02-02,1,C21,Client A,M31,Bolt,2.5,TWD,10,0.5,10.5",
            "Sales invoice,DOC-4,4,2028-02-02,1,C21,,M31,Bolt,2.5,TWD,10,0.5,10.5",
            "Ordered total,,,,,,,,,,TWD,30,1.5,31.5",
            "Returned total,,,,,,,,,,TWD,10,0.5,10.5",
            "Invoiced total,,,,,,,,,,TWD,20,1,21",
            "Ordered total,,,,,,,,,,USD,7.25,0,7.25",
            "Returned total,,,,,,,,,,USD,0,0,0",
            "Invoiced total,,,,,,,,,,USD,0,0,0"
        ], rows);
        Assert.StartsWith("text/csv", controller.Response.ContentType);
        Assert.Equal("en", controller.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("sales-detail-20280201-20280229.csv", controller.Response.Headers.ContentDisposition.ToString());
        Assert.Equal("4", controller.Response.Headers["X-Export-Row-Count"].ToString());
        source.VerifyAll();
        source.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BI_SD_EXP_002_SummaryExportsFollowLanguageAndCarryOwnerTotalsPerCurrency()
    {
        var product = new SalesProductSummaryRow(31, "M31", "+Bolt", "TWD", 1, 1, 1, 1, 5m, 4m, 1m, 3m,
            30m, 1.5m, 31.5m, 10m, 0.5m, 10.5m, 20m, 1m, 21m);
        var client = new SalesClientSummaryRow(21, "C21", "Client, A", "USD", 1, 0, 0, 0,
            7.25m, 0m, 7.25m, 0m, 0m, 0m, 0m, 0m, 0m);
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSummaryByProductAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesSummaryReport<SalesProductSummaryRow>(From, Through, Generated, 1, 1, 2,
                Totals, [product], null, "set"));
        source.Setup(x => x.ReadSummaryByClientAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesSummaryReport<SalesClientSummaryRow>(From, Through, Generated, 1, 1, 2,
                Totals, [client], null, "set"));

        var byProduct = Controller(source.Object, null);
        await byProduct.SalesByProductExport(Query(), Ct);
        Assert.Equal(
        [
            "物料代碼,物料名稱,幣別,訂單行數,出庫行數,退貨行數,發票行數,訂購數量,已過帳出庫數量,已過帳退貨數量,"
            + "已過帳開票數量,訂購未稅金額,訂購稅額,訂購含稅金額,退貨未稅金額,退貨稅額,退貨含稅金額,"
            + "發票未稅金額,發票稅額,發票含稅金額",
            "M31,'+Bolt,TWD,1,1,1,1,5,4,1,3,30,1.5,31.5,10,0.5,10.5,20,1,21",
            "合計,,TWD,,,,,,,,,30,1.5,31.5,10,0.5,10.5,20,1,21",
            "合計,,USD,,,,,,,,,7.25,0,7.25,0,0,0,0,0,0"
        ], Rows(byProduct));
        Assert.Equal("zh-Hant", byProduct.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("sales-by-product-20280201-20280229.csv",
            byProduct.Response.Headers.ContentDisposition.ToString());

        var byClient = Controller(source.Object, "zh-CN");
        await byClient.SalesByClientExport(Query(), Ct);
        Assert.Equal(
        [
            "客户代码,客户名称,币别,订单行数,出库行数,退货行数,发票行数,订购未税金额,订购税额,订购含税金额,"
            + "退货未税金额,退货税额,退货含税金额,发票未税金额,发票税额,发票含税金额",
            "C21,\"Client, A\",USD,1,0,0,0,7.25,0,7.25,0,0,0,0,0,0",
            "合计,,TWD,,,,,30,1.5,31.5,10,0.5,10.5,20,1,21",
            "合计,,USD,,,,,7.25,0,7.25,0,0,0,0,0,0"
        ], Rows(byClient));
        Assert.Equal("1", byClient.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Contains("sales-by-client-20280201-20280229.csv",
            byClient.Response.Headers.ContentDisposition.ToString());
    }

    [Theory]
    [InlineData(null, null, 1, "sourceSetToken")]
    [InlineData(" ", null, 1, "sourceSetToken")]
    [InlineData("set", "cursor", 1, "continuationToken")]
    [InlineData("set", null, 3, "page")]
    public async Task BI_SD_EXP_003_ExportRequiresOnlyTheViewedSourceSetBeforeAnyOwnerRead(string? sourceSet,
        string? continuation, int page, string field)
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        var query = Query(sourceSet, continuation, page: page);
        foreach (var export in new Func<ReportingSalesReportsController, Task>[]
                 {
                     c => c.SalesDetailExport(query, Ct), c => c.SalesByProductExport(query, Ct),
                     c => c.SalesByClientExport(query, Ct)
                 })
        {
            var controller = Controller(source.Object);
            var error = await Assert.ThrowsAsync<RequestValidationException>(() => export(controller));
            Assert.Contains(field, error.Errors.Keys);
            Assert.Equal(0, controller.Response.Body.Length);
        }
        source.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BI_SD_EXP_004_OversizedSetIsRejectedBeforeWritingOrReadingMorePages()
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSalesDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, FrozenReportExport.MaxRows + 1, "n1", Row("Order", 1), Row("Order", 2)));
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => controller.SalesDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.EXPORT_TOO_LARGE", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
        Assert.Null(controller.Response.ContentType);
        source.Verify(x => x.ReadSalesDetailAsync(It.IsAny<SalesMovementQuery>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    public static TheoryData<string, SalesDetailReport?> InconsistentSecondPages => new()
    {
        { "changed invoiced total", new SalesDetailReport(From, Through, Generated, 3, 2, 2,
            Totals with { Currencies = [Totals.Currencies[0] with { InvoicedGross = 99m }, Totals.Currencies[1]] },
            [Row("Order", 3)], null, "set") },
        { "changed delivery count", new SalesDetailReport(From, Through, Generated, 3, 2, 2,
            Totals with { DeliveryLineCount = 2 }, [Row("Order", 3)], null, "set") },
        { "changed total count", DetailPage(2, 2, 4, null, Row("Order", 3)) },
        { "changed source set", new SalesDetailReport(From, Through, Generated, 3, 2, 2, Totals,
            [Row("Order", 3)], null, "other") },
        { "changed through", new SalesDetailReport(From, Through.AddDays(-1), Generated, 3, 2, 2, Totals,
            [Row("Order", 3)], null, "set") },
        { "wrong page number", DetailPage(1, 2, 3, null, Row("Order", 3)) },
        { "short page", DetailPage(2, 2, 3, null) },
        { "extra continuation", DetailPage(2, 2, 3, "n2", Row("Order", 3)) },
    };

    [Theory]
    [MemberData(nameof(InconsistentSecondPages))]
    public async Task BI_SD_EXP_005_PagesThatAreNotOneUnchangedSetLeaveNoPartialFile(string _,
        SalesDetailReport? second)
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSalesDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, 3, "n1", Row("Order", 1), Row("Order", 2)));
        source.Setup(x => x.ReadSalesDetailAsync(Query(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(second!);
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => controller.SalesDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
    }

    [Fact]
    public async Task BI_SD_EXP_005_SummaryPagesAreCheckedTheSameWay()
    {
        var row = new SalesClientSummaryRow(21, "C21", "Client", "TWD", 1, 0, 0, 0, 1m, 0m, 1m, 0m, 0m, 0m, 0m,
            0m, 0m);
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSummaryByClientAsync(Query("set", null, 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesSummaryReport<SalesClientSummaryRow>(From, Through, Generated, 2, 1, 1, Totals,
                [row], "n1", "set"));
        source.Setup(x => x.ReadSummaryByClientAsync(Query(null, "n1", 1, 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesSummaryReport<SalesClientSummaryRow>(From, Through, Generated, 2, 2, 1,
                Totals with { ReturnLineCount = 9 }, [row], null, "set"));
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.SalesByClientExport(Query("set", null, 1), Ct));

        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
    }

    [Theory]
    [InlineData(nameof(ReportingSalesReportsController.SalesDetailExport), "sales-detail/export")]
    [InlineData(nameof(ReportingSalesReportsController.SalesByProductExport), "sales-by-product/export")]
    [InlineData(nameof(ReportingSalesReportsController.SalesByClientExport), "sales-by-client/export")]
    public void BI_SD_EXP_006_EveryExportNeedsBiViewBiExportAndSalViewAndDocumentsErrors(string action, string route)
    {
        var method = typeof(ReportingSalesReportsController).GetMethod(action)!;
        Assert.Equal(route, Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), false)
            .Cast<HttpGetAttribute>()).Template);
        var permissions = method.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
            .Cast<RequirePermissionAttribute>().Select(x => x.Code).ToHashSet();
        Assert.Equal(["BI.SALES_REPORT.EXPORT", "BI.SALES_REPORT.VIEW", "SAL.REPORT.VIEW"],
            permissions.Order(StringComparer.Ordinal).ToArray());
        var statuses = method.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
            .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
        foreach (var status in new[] { 200, 400, 401, 403, 409, 422, 500 })
            Assert.Contains(status, statuses);
        Assert.Contains(ReportingPermissions.SalesReportExport,
            new ReportingPermissions().Permissions.Select(x => x.Code));
    }

    [Fact]
    public async Task BI_SD_EXP_007_EmptySourceSetWritesHeaderOnly()
    {
        var empty = new SalesMovementTotals(0, 0, 0, 0, []);
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSalesDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SalesDetailReport(From, Through, Generated, 0, 1, 2, empty, [], null, "set"));
        var controller = Controller(source.Object, "zh-TW");

        await controller.SalesDetailExport(Query(), Ct);

        Assert.Equal(["來源類型,單號,單據 ID,業務日期,行號,客戶代碼,客戶名稱,物料代碼,物料名稱,數量,幣別,未稅金額,稅額,含稅金額"],
            Rows(controller));
        Assert.Equal("0", controller.Response.Headers["X-Export-Row-Count"].ToString());
    }

    [Theory]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hans")]
    [InlineData("en")]
    public void BI_SD_EXP_008_EveryLanguageHasDistinctFormulaSafeHeadersAndKnownWording(string language)
    {
        foreach (var view in Enum.GetValues<SalesExportView>())
        {
            var headers = SalesReportCsv.Headers(view, language);
            Assert.Equal(headers.Count, headers.Distinct().Count());
            Assert.All(headers, h => Assert.Equal(h, MyERP.Shared.Export.CsvExportWriter.Cell(h)));
        }
        Assert.Equal(14, SalesReportCsv.Headers(SalesExportView.Detail, language).Count);
        Assert.Equal(20, SalesReportCsv.Headers(SalesExportView.ByProduct, language).Count);
        Assert.Equal(16, SalesReportCsv.Headers(SalesExportView.ByClient, language).Count);
        string[] known =
        [
            SalesReportCsv.SourceTypeCell("Order", language), SalesReportCsv.SourceTypeCell("Delivery", language),
            SalesReportCsv.SourceTypeCell("Return", language), SalesReportCsv.SourceTypeCell("Invoice", language),
            SalesReportCsv.TotalText(language), SalesReportCsv.OrderedTotalText(language),
            SalesReportCsv.ReturnedTotalText(language), SalesReportCsv.InvoicedTotalText(language)
        ];
        Assert.Equal(known.Length, known.Distinct().Count());
        Assert.Equal("'=Odd", SalesReportCsv.SourceTypeCell("=Odd", language));
    }
}
