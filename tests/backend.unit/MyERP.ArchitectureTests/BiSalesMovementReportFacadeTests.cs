using Microsoft.AspNetCore.Mvc;
using Moq;
using MyERP.Modules.Reporting;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Sales.Contracts;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// WU-BI-002c5（REQ_F4117.2.2～4，BI-SD-FACADE-002，ADR-266）：BI 銷售明細／依產品／依客戶匯總只把完整查詢交給
/// SD owner <see cref="ISalesReportSource"/>，原樣回傳；每個動作同時要求 BI 與 SD 檢視權限並記錄錯誤狀態。
/// </summary>
public sealed class BiSalesMovementReportFacadeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly SalesMovementTotals Totals = new(1, 0, 0, 0,
        [new SalesCurrencyTotal("USD", 30m, 3m, 33m, 0m, 0m, 0m, 0m, 0m, 0m)]);

    [Fact]
    public async Task BI_SD_FACADE_002_EveryViewPassesTheWholeQueryToSdAndReturnsItUnchanged()
    {
        var query = new SalesMovementQuery
        {
            From = Day, Through = Day, CustomerId = 83, ItemId = 71, Page = 2, PageSize = 7,
            ContinuationToken = "cursor", SourceSetToken = null
        };
        var detail = new SalesDetailReport(Day, Day, new DateTime(2028, 3, 1), 1, 2, 7, Totals,
            [new SalesDetailRow("Order", 1, "SO-1", Day, 2, 1, 1, 2, null, 83, "C83", "Client", "USD", 71, "I71",
                "Item", 3m, 30m, 3m, 33m)], "next", "set");
        var product = new SalesSummaryReport<SalesProductSummaryRow>(Day, Day, new DateTime(2028, 3, 1), 1, 2, 7,
            Totals, [new SalesProductSummaryRow(71, "I71", "Item", "USD", 1, 0, 0, 0, 3m, 0m, 0m, 0m,
                30m, 3m, 33m, 0m, 0m, 0m, 0m, 0m, 0m)], "next", "set");
        var client = new SalesSummaryReport<SalesClientSummaryRow>(Day, Day, new DateTime(2028, 3, 1), 1, 2, 7,
            Totals, [new SalesClientSummaryRow(83, "C83", "Client", "USD", 1, 0, 0, 0,
                30m, 3m, 33m, 0m, 0m, 0m, 0m, 0m, 0m)], "next", "set");
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSalesDetailAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        source.Setup(x => x.ReadSummaryByProductAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        source.Setup(x => x.ReadSummaryByClientAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(client);
        var controller = new ReportingSalesReportsController(source.Object);

        Assert.Same(detail, await controller.SalesDetail(query, Ct));
        Assert.Same(product, await controller.SalesByProduct(query, Ct));
        Assert.Same(client, await controller.SalesByClient(query, Ct));
        source.Verify(x => x.ReadSalesDetailAsync(query, It.IsAny<CancellationToken>()), Times.Once);
        source.Verify(x => x.ReadSummaryByProductAsync(query, It.IsAny<CancellationToken>()), Times.Once);
        source.Verify(x => x.ReadSummaryByClientAsync(query, It.IsAny<CancellationToken>()), Times.Once);
        source.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BI_SD_FACADE_002_OwnerFailuresPropagateWithoutFallbackRows()
    {
        var source = new Mock<ISalesReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadSummaryByClientAsync(It.IsAny<SalesMovementQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("owner failed"));
        var controller = new ReportingSalesReportsController(source.Object);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.SalesByClient(new SalesMovementQuery { From = Day, Through = Day }, Ct));
        Assert.Equal("owner failed", error.Message);
    }

    [Theory]
    [InlineData(nameof(ReportingSalesReportsController.SalesOrderTracking), "sales-order-tracking")]
    [InlineData(nameof(ReportingSalesReportsController.SalesDetail), "sales-detail")]
    [InlineData(nameof(ReportingSalesReportsController.SalesByProduct), "sales-by-product")]
    [InlineData(nameof(ReportingSalesReportsController.SalesByClient), "sales-by-client")]
    public void BI_SD_FACADE_002_EveryActionRequiresBiAndSdViewAndDocumentsErrors(string action, string route)
    {
        var type = typeof(ReportingSalesReportsController);
        Assert.Equal("api/v1/bi/reports", Assert.Single(type.GetCustomAttributes(typeof(RouteAttribute), false)
            .Cast<RouteAttribute>()).Template);
        var method = type.GetMethod(action)!;
        Assert.Equal(route, Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), false)
            .Cast<HttpGetAttribute>()).Template);
        var permissions = method.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
            .Cast<RequirePermissionAttribute>().Select(x => x.Code).ToHashSet();
        Assert.Equal(new HashSet<string> { "BI.SALES_REPORT.VIEW", "SAL.REPORT.VIEW" }, permissions);
        var statuses = method.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
            .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
        foreach (var status in new[] { 200, 400, 401, 403, 409 })
            Assert.Contains(status, statuses);
        Assert.Contains("BI.SALES_REPORT.VIEW", new ReportingPermissions().Permissions.Select(x => x.Code));
    }
}
