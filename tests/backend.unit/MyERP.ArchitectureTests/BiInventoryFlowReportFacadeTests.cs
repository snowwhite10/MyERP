using Microsoft.AspNetCore.Mvc;
using Moq;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Reporting;
using MyERP.Modules.Reporting.Api;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// WU-BI-002c4（REQ_F4117.4.1～3，BI-INV-FREEZE-005，ADR-265）：BI 庫存三報表只把完整查詢交給 INV owner
/// <see cref="IInventoryFlowReportSource"/>，原樣回傳；每個動作同時要求 BI 與 INV 檢視權限並記錄錯誤狀態。
/// </summary>
public sealed class BiInventoryFlowReportFacadeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly InventoryFlowTotals Totals = new(4, 1, 3, 2, 1, 3, 0);

    private static InventoryFlowReport<T> Report<T>(params T[] rows) =>
        new(Day, Day, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(10), rows.Length, 1, 20,
            Totals, rows, "next", "set");

    [Fact]
    public async Task BI_INV_FREEZE_005_EveryViewPassesTheWholeQueryToInvAndReturnsItUnchanged()
    {
        var query = new InventoryFlowReportQuery
        {
            From = Day, Through = Day, ItemId = 3, WarehouseId = 4, LocationId = 5, Page = 2, PageSize = 7,
            ContinuationToken = "cursor", SourceSetToken = null
        };
        var detail = Report(new InventoryFlowDetailRow(1, "S", 2, 1, "In", 3, 4, 5, 1.5m, Day, new DateTime(2028, 3, 1)));
        var balance = Report(new InventoryBalanceRow(3, 4, 5, 1m, 2m, 0.5m, 2.5m, false));
        var summary = Report(new InventoryFlowSummaryRow(3, 4, 5, "Out", 1, 0.5m));
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        source.Setup(x => x.ReadBalanceAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(balance);
        source.Setup(x => x.ReadSummaryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(summary);
        var controller = new ReportingInventoryReportsController(source.Object);

        Assert.Same(detail, await controller.InventoryFlowDetail(query, Ct));
        Assert.Same(balance, await controller.InventoryBalance(query, Ct));
        Assert.Same(summary, await controller.InventoryFlowSummary(query, Ct));
        source.Verify(x => x.ReadDetailAsync(query, It.IsAny<CancellationToken>()), Times.Once);
        source.Verify(x => x.ReadBalanceAsync(query, It.IsAny<CancellationToken>()), Times.Once);
        source.Verify(x => x.ReadSummaryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BI_INV_FREEZE_007_OwnerFailuresPropagateWithoutFallbackRows()
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(It.IsAny<InventoryFlowReportQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("owner failed"));
        var controller = new ReportingInventoryReportsController(source.Object);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.InventoryFlowDetail(new InventoryFlowReportQuery { From = Day, Through = Day }, Ct));
        Assert.Equal("owner failed", error.Message);
    }

    [Theory]
    [InlineData(nameof(ReportingInventoryReportsController.InventoryFlowDetail), "inventory-flow-detail")]
    [InlineData(nameof(ReportingInventoryReportsController.InventoryBalance), "inventory-balance")]
    [InlineData(nameof(ReportingInventoryReportsController.InventoryFlowSummary), "inventory-flow-summary")]
    public void BI_INV_FREEZE_005_EveryActionRequiresBiAndInvViewAndDocumentsErrors(string action, string route)
    {
        var type = typeof(ReportingInventoryReportsController);
        Assert.Equal("api/v1/bi/reports", Assert.Single(type.GetCustomAttributes(typeof(RouteAttribute), false)
            .Cast<RouteAttribute>()).Template);
        var method = type.GetMethod(action)!;
        Assert.Equal(route, Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), false)
            .Cast<HttpGetAttribute>()).Template);
        var permissions = method.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
            .Cast<RequirePermissionAttribute>().Select(x => x.Code).ToHashSet();
        Assert.Equal(new HashSet<string> { "BI.INVENTORY_REPORT.VIEW", "INV.REPORT.VIEW" }, permissions);
        var statuses = method.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
            .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
        foreach (var status in new[] { 200, 400, 401, 403, 409, 422, 500 })
            Assert.Contains(status, statuses);
        Assert.Contains("BI.INVENTORY_REPORT.VIEW", new ReportingPermissions().Permissions.Select(x => x.Code));
    }
}
