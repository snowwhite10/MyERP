using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Reporting;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Reporting.Application;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// WU-BI-002c6a（REQ_F4117.1.2～4，BI-PUR-EXP-001～008，ADR-267）：BI 採購明細／依物料／依供應商凍結 CSV 匯出——
/// 只用畫面回傳的 PUR sourceSetToken 與相同篩選／每頁筆數，經 owner 逐頁（nextToken）讀完同一保存集合；
/// 每頁核對日期、合計、總數、來源集合與頁長，任何不符或超過上限都在寫出任何位元組前 422；文字跟隨請求語言、公式安全。
/// </summary>
public sealed class BiPurchaseReportExportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly From = new(2028, 2, 1);
    private static readonly DateOnly Through = new(2028, 2, 29);
    private static readonly DateTime Generated = new(2028, 3, 1, 9, 0, 0);

    private static readonly PurchaseMovementTotals Totals = new(2, 1, 0,
        [new PurchaseCurrencyTotal("TWD", 30m, 1.5m, 31.5m), new PurchaseCurrencyTotal("USD", 7.25m, 0m, 7.25m)]);

    private static PurchaseMovementQuery Query(string? sourceSet = "set", string? continuation = null,
        int pageSize = 2, int page = 1) => new()
    {
        From = From, Through = Through, SupplierId = 11, MaterialId = null, Page = page, PageSize = pageSize,
        SourceSetToken = sourceSet, ContinuationToken = continuation
    };

    private static PurchaseDetailRow Row(string type, long id, string? supplierName = "Supplier A",
        string status = "Approved", decimal? net = 10m) =>
        new(type, id, $"DOC-{id}", new DateOnly(2028, 2, 2), status, 100 + id, 1, 1, 1, null, 11, "S11",
            supplierName, "TWD", 31, "M31", "Bolt", 2.5m, 4m, net, net is null ? null : 0.5m,
            net is null ? null : net + 0.5m);

    private static PurchaseDetailReport DetailPage(int page, int pageSize, long total, string? next,
        params PurchaseDetailRow[] rows) =>
        new(From, Through, Generated, total, page, pageSize, Totals, rows, next, "set");

    private static ReportingPurchaseReportsController Controller(IPurchaseReportSource source,
        string? acceptLanguage = "en")
    {
        var controller = new ReportingPurchaseReportsController(source);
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
    public async Task BI_PUR_EXP_001_DetailExportReadsEveryPageOfTheViewedSourceSetInOrder()
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPurchaseDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, 3, "n1", Row("Order", 1, "=HYPERLINK(\"x\")"), Row("Order", 2, null)));
        source.Setup(x => x.ReadPurchaseDetailAsync(Query(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(2, 2, 3, null, Row("Receipt", 3, status: "Posted", net: null)));
        var controller = Controller(source.Object);

        await controller.PurchaseDetailExport(Query(), Ct);

        var rows = Rows(controller);
        Assert.Equal(6, rows.Length);
        Assert.Equal("Source type,Document no,Document ID,Business date,Status,Line no,Supplier code,Supplier name,"
            + "Material code,Material name,Quantity,Unit price,Currency,Original net,Original tax,Original gross",
            rows[0]);
        Assert.Equal("Purchase order,DOC-1,1,2028-02-02,Approved,1,S11,\"'=HYPERLINK(\"\"x\"\")\",M31,Bolt,2.5,4,"
            + "TWD,10,0.5,10.5", rows[1]);
        Assert.Equal("Purchase order,DOC-2,2,2028-02-02,Approved,1,S11,,M31,Bolt,2.5,4,TWD,10,0.5,10.5", rows[2]);
        Assert.Equal("Receipt,DOC-3,3,2028-02-02,Posted,1,S11,Supplier A,M31,Bolt,2.5,4,TWD,,,", rows[3]);
        Assert.Equal("Total,,,,,,,,,,,,TWD,30,1.5,31.5", rows[4]);
        Assert.Equal("Total,,,,,,,,,,,,USD,7.25,0,7.25", rows[5]);
        Assert.StartsWith("text/csv", controller.Response.ContentType);
        Assert.Equal("en", controller.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("purchase-detail-20280201-20280229.csv",
            controller.Response.Headers.ContentDisposition.ToString());
        Assert.Equal("3", controller.Response.Headers["X-Export-Row-Count"].ToString());
        source.VerifyAll();
        source.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BI_PUR_EXP_002_SummaryExportsFollowDefaultChineseAndCarryTotals()
    {
        var product = new PurchaseProductSummaryRow(31, "M31", "+Bolt", "TWD", 2, 1, 0, 5m, 2.5m, 0m, 30m, 1.5m,
            31.5m);
        var supplier = new PurchaseSupplierSummaryRow(11, "S11", "Supplier, A", "USD", 1, 0, 0, 7.25m, 0m, 7.25m);
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSummaryByProductAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PurchaseSummaryReport<PurchaseProductSummaryRow>(From, Through, Generated, 1, 1, 2,
                Totals, [product], null, "set"));
        source.Setup(x => x.ReadSummaryBySupplierAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PurchaseSummaryReport<PurchaseSupplierSummaryRow>(From, Through, Generated, 1, 1, 2,
                Totals, [supplier], null, "set"));

        var byProduct = Controller(source.Object, null);
        await byProduct.PurchaseByProductExport(Query(), Ct);
        var productRows = Rows(byProduct);
        Assert.Equal(["物料代碼,物料名稱,幣別,訂單行數,收貨行數,退貨行數,訂購數量,已過帳收貨數量,已過帳退貨數量,"
            + "訂購未稅金額,訂購稅額,訂購含稅金額",
            "M31,'+Bolt,TWD,2,1,0,5,2.5,0,30,1.5,31.5",
            "合計,,TWD,,,,,,,30,1.5,31.5",
            "合計,,USD,,,,,,,7.25,0,7.25"], productRows);
        Assert.Equal("zh-Hant", byProduct.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("purchase-by-product-20280201-20280229.csv",
            byProduct.Response.Headers.ContentDisposition.ToString());

        var bySupplier = Controller(source.Object, "zh-CN");
        await bySupplier.PurchaseBySupplierExport(Query(), Ct);
        Assert.Equal(["供应商代码,供应商名称,币别,订单行数,收货行数,退货行数,订购未税金额,订购税额,订购含税金额",
            "S11,\"Supplier, A\",USD,1,0,0,7.25,0,7.25",
            "合计,,TWD,,,,30,1.5,31.5",
            "合计,,USD,,,,7.25,0,7.25"], Rows(bySupplier));
        Assert.Equal("1", bySupplier.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Contains("purchase-by-supplier-20280201-20280229.csv",
            bySupplier.Response.Headers.ContentDisposition.ToString());
    }

    [Theory]
    [InlineData(null, null, 1, "sourceSetToken")]
    [InlineData("", null, 1, "sourceSetToken")]
    [InlineData("set", "cursor", 1, "continuationToken")]
    [InlineData("set", null, 2, "page")]
    public async Task BI_PUR_EXP_003_ExportRequiresOnlyTheViewedSourceSetBeforeAnyOwnerRead(string? sourceSet,
        string? continuation, int page, string field)
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        var query = Query(sourceSet, continuation, page: page);
        foreach (var export in new Func<ReportingPurchaseReportsController, Task>[]
                 {
                     c => c.PurchaseDetailExport(query, Ct), c => c.PurchaseByProductExport(query, Ct),
                     c => c.PurchaseBySupplierExport(query, Ct)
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
    public async Task BI_PUR_EXP_004_OversizedSetIsRejectedBeforeWritingOrReadingMorePages()
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPurchaseDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, FrozenReportExport.MaxRows + 1, "n1", Row("Order", 1), Row("Order", 2)));
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.PurchaseDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.EXPORT_TOO_LARGE", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
        Assert.Null(controller.Response.ContentType);
        source.Verify(x => x.ReadPurchaseDetailAsync(It.IsAny<PurchaseMovementQuery>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(1, 501, true)]
    [InlineData(20, 10_000, false)]
    [InlineData(19, 9_501, true)]
    public async Task BI_PUR_EXP_004_PageCountAboveLimitIsRejectedBeforeWriting(int pageSize, long total,
        bool rejected)
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        var query = Query(pageSize: pageSize);
        source.Setup(x => x.ReadPurchaseDetailAsync(query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, pageSize, total, null));
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => controller.PurchaseDetailExport(query, Ct));

        // Within the limit the (deliberately short) page fails consistency instead of the size rule.
        Assert.Equal(rejected ? "BI.REPORT.EXPORT_TOO_LARGE" : "BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
    }

    public static TheoryData<string, PurchaseDetailReport?> InconsistentSecondPages => new()
    {
        { "changed totals", new PurchaseDetailReport(From, Through, Generated, 3, 2, 2,
            Totals with { OrderLineCount = 3 }, [Row("Order", 3)], null, "set") },
        { "changed total count", DetailPage(2, 2, 4, null, Row("Order", 3)) },
        { "changed source set", new PurchaseDetailReport(From, Through, Generated, 3, 2, 2, Totals,
            [Row("Order", 3)], null, "other") },
        { "changed dates", new PurchaseDetailReport(From.AddDays(1), Through, Generated, 3, 2, 2, Totals,
            [Row("Order", 3)], null, "set") },
        { "wrong page number", DetailPage(1, 2, 3, null, Row("Order", 3)) },
        { "short page", DetailPage(2, 2, 3, null) },
        { "extra continuation", DetailPage(2, 2, 3, "n2", Row("Order", 3)) },
    };

    [Theory]
    [MemberData(nameof(InconsistentSecondPages))]
    public async Task BI_PUR_EXP_005_PagesThatAreNotOneUnchangedSetLeaveNoPartialFile(string _,
        PurchaseDetailReport? second)
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPurchaseDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, 3, "n1", Row("Order", 1), Row("Order", 2)));
        source.Setup(x => x.ReadPurchaseDetailAsync(Query(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(second!);
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.PurchaseDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
    }

    [Fact]
    public async Task BI_PUR_EXP_005_MissingContinuationBeforeTheLastRowIsInconsistent()
    {
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPurchaseDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DetailPage(1, 2, 3, null, Row("Order", 1), Row("Order", 2)));
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.PurchaseDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
    }

    [Theory]
    [InlineData(nameof(ReportingPurchaseReportsController.PurchaseDetailExport), "purchase-detail/export")]
    [InlineData(nameof(ReportingPurchaseReportsController.PurchaseByProductExport), "purchase-by-product/export")]
    [InlineData(nameof(ReportingPurchaseReportsController.PurchaseBySupplierExport), "purchase-by-supplier/export")]
    public void BI_PUR_EXP_006_EveryExportNeedsBiViewBiExportAndPurViewAndDocumentsErrors(string action,
        string route)
    {
        var method = typeof(ReportingPurchaseReportsController).GetMethod(action)!;
        Assert.Equal(route, Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), false)
            .Cast<HttpGetAttribute>()).Template);
        var permissions = method.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
            .Cast<RequirePermissionAttribute>().Select(x => x.Code).ToHashSet();
        Assert.Equal(["BI.PURCHASE_REPORT.EXPORT", "BI.PURCHASE_REPORT.VIEW", "PUR.REPORT.VIEW"],
            permissions.Order(StringComparer.Ordinal).ToArray());
        var statuses = method.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
            .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
        foreach (var status in new[] { 200, 400, 401, 403, 409, 422, 500 })
            Assert.Contains(status, statuses);
        Assert.Contains(ReportingPermissions.PurchaseReportExport,
            new ReportingPermissions().Permissions.Select(x => x.Code));
    }

    [Fact]
    public async Task BI_PUR_EXP_007_EmptySourceSetWritesHeaderOnly()
    {
        var empty = new PurchaseMovementTotals(0, 0, 0, []);
        var source = new Mock<IPurchaseReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSummaryBySupplierAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PurchaseSummaryReport<PurchaseSupplierSummaryRow>(From, Through, Generated, 0, 1, 2,
                empty, [], null, "set"));
        var controller = Controller(source.Object);

        await controller.PurchaseBySupplierExport(Query(), Ct);

        Assert.Single(Rows(controller));
        Assert.Equal("0", controller.Response.Headers["X-Export-Row-Count"].ToString());
    }

    [Theory]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hans")]
    [InlineData("en")]
    public void BI_PUR_EXP_008_EveryLanguageHasDistinctFormulaSafeHeadersAndKnownWording(string language)
    {
        foreach (var view in Enum.GetValues<PurchaseExportView>())
        {
            var headers = PurchaseReportCsv.Headers(view, language);
            Assert.Equal(headers.Count, headers.Distinct().Count());
            Assert.All(headers, h => Assert.Equal(h, MyERP.Shared.Export.CsvExportWriter.Cell(h)));
        }
        Assert.Equal(16, PurchaseReportCsv.Headers(PurchaseExportView.Detail, language).Count);
        Assert.Equal(12, PurchaseReportCsv.Headers(PurchaseExportView.ByProduct, language).Count);
        Assert.Equal(9, PurchaseReportCsv.Headers(PurchaseExportView.BySupplier, language).Count);
        string[] known =
        [
            PurchaseReportCsv.SourceTypeCell("Order", language), PurchaseReportCsv.SourceTypeCell("Receipt", language),
            PurchaseReportCsv.SourceTypeCell("Return", language), PurchaseReportCsv.StatusCell("Approved", language),
            PurchaseReportCsv.StatusCell("Posted", language), PurchaseReportCsv.TotalText(language)
        ];
        Assert.Equal(known.Length, known.Distinct().Count());
        Assert.Equal("'=Odd", PurchaseReportCsv.SourceTypeCell("=Odd", language));
        Assert.Equal("'@Odd", PurchaseReportCsv.StatusCell("@Odd", language));
    }
}
