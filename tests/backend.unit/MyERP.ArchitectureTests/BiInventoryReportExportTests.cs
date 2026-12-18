using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Reporting;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Reporting.Application;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// WU-BI-002c6c（REQ_F4117.4.1～3，BI-INV-EXP-001～008，BI-INV-FREEZE-008，ADR-269）：BI 庫存明細／結存／匯總凍結 CSV
/// 匯出——沿用 ADR-267 的 FrozenReportExport：只用畫面回傳的 INV sourceSetToken 與相同篩選／每頁筆數逐頁讀完同一保存集合；
/// 任何不一致或超限在寫出前 422。數量為基本單位；INV 全集合計只有筆數、沒有數量合計，故檔尾不寫合計列。
/// </summary>
public sealed class BiInventoryReportExportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly From = new(2028, 2, 1);
    private static readonly DateOnly Through = new(2028, 2, 29);
    private static readonly DateTimeOffset Queried = new(2028, 3, 1, 9, 0, 0, TimeSpan.FromHours(8));
    private static readonly InventoryFlowTotals Totals = new(5, 1, 4, 3, 1, 2, 1);

    private static InventoryFlowReportQuery Query(string? sourceSet = "set", string? continuation = null,
        int pageSize = 2, int page = 1) => new()
    {
        From = From, Through = Through, ItemId = 31, WarehouseId = null, LocationId = null, Page = page,
        PageSize = pageSize, SourceSetToken = sourceSet, ContinuationToken = continuation
    };

    private static InventoryFlowDetailRow Row(string type, long id, string direction = "In", long? location = 51) =>
        new(id, type, 100 + id, 1, direction, 31, 41, location, 2.5m, new DateOnly(2028, 2, 2),
            new DateTime(2028, 2, 2, 13, 5, 9));

    private static InventoryFlowReport<T> Page<T>(int page, int pageSize, int total, string? next,
        InventoryFlowTotals? totals = null, DateOnly? through = null, string set = "set", params T[] rows) =>
        new(From, through ?? Through, Queried, Queried.AddMinutes(10), total, page, pageSize, totals ?? Totals, rows,
            next, set);

    private static ReportingInventoryReportsController Controller(IInventoryFlowReportSource source,
        string? acceptLanguage = "en")
    {
        var controller = new ReportingInventoryReportsController(source);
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
    public async Task BI_INV_EXP_001_DetailExportReadsEveryPageOfTheViewedSourceSetInOrder()
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 2, 4, "n1", rows: [Row("PURCHASE_INBOUND", 1), Row("TRANSFER", 2, "Out", null)]));
        source.Setup(x => x.ReadDetailAsync(Query(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(2, 2, 4, null, rows: [Row("TRANSFER", 3), Row("=CMD", 4, "Out")]));
        var controller = Controller(source.Object);

        await controller.InventoryFlowDetailExport(Query(), Ct);

        Assert.Equal(
        [
            "Source type,Movement ID,Source ID,Source line no,Direction,Item ID,Warehouse ID,Location ID,Quantity,"
            + "Business date,Posted at",
            "Purchase receipt,1,101,1,In,31,41,51,2.5,2028-02-02,2028-02-02 13:05:09",
            "Stock transfer,2,102,1,Out,31,41,,2.5,2028-02-02,2028-02-02 13:05:09",
            "Stock transfer,3,103,1,In,31,41,51,2.5,2028-02-02,2028-02-02 13:05:09",
            "'=CMD,4,104,1,Out,31,41,51,2.5,2028-02-02,2028-02-02 13:05:09"
        ], Rows(controller));
        Assert.StartsWith("text/csv", controller.Response.ContentType);
        Assert.Equal("en", controller.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("inventory-flow-detail-20280201-20280229.csv",
            controller.Response.Headers.ContentDisposition.ToString());
        Assert.Equal("4", controller.Response.Headers["X-Export-Row-Count"].ToString());
        source.VerifyAll();
        source.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BI_INV_EXP_002_BalanceAndSummaryFollowLanguageWithBaseUnitQuantitiesAndNoTotalRow()
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadBalanceAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 2, 2, null, rows:
            [
                new InventoryBalanceRow(31, 41, 51, 5m, 1.25m, 2m, 4.25m, false),
                new InventoryBalanceRow(31, 41, null, 0m, 0m, 3.5m, -3.5m, true)
            ]));
        source.Setup(x => x.ReadSummaryAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 2, 2, null, rows:
            [
                new InventoryFlowSummaryRow(31, 41, 51, "In", 3, 3.25m),
                new InventoryFlowSummaryRow(31, 41, null, "Out", 1, 0.000001m)
            ]));

        var balance = Controller(source.Object, null);
        await balance.InventoryBalanceExport(Query(), Ct);
        Assert.Equal(
        [
            "物料 ID,倉庫 ID,儲位 ID,期初數量,入庫數量,出庫數量,期末數量,負結存",
            "31,41,51,5,1.25,2,4.25,否",
            "31,41,,0,0,3.5,-3.5,是"
        ], Rows(balance));
        Assert.Equal("zh-Hant", balance.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("inventory-balance-20280201-20280229.csv", balance.Response.Headers.ContentDisposition.ToString());

        var summary = Controller(source.Object, "zh-CN");
        await summary.InventoryFlowSummaryExport(Query(), Ct);
        Assert.Equal(
        [
            "物料 ID,仓库 ID,储位 ID,方向,异动笔数,数量",
            "31,41,51,入库,3,3.25",
            "31,41,,出库,1,0.000001"
        ], Rows(summary));
        Assert.Equal("2", summary.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Contains("inventory-flow-summary-20280201-20280229.csv",
            summary.Response.Headers.ContentDisposition.ToString());
    }

    [Theory]
    [InlineData(null, null, 1, "sourceSetToken")]
    [InlineData(" ", null, 1, "sourceSetToken")]
    [InlineData("set", "cursor", 1, "continuationToken")]
    [InlineData("set", null, 3, "page")]
    public async Task BI_INV_EXP_003_ExportRequiresOnlyTheViewedSourceSetBeforeAnyOwnerRead(string? sourceSet,
        string? continuation, int page, string field)
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        var query = Query(sourceSet, continuation, page: page);
        foreach (var export in new Func<ReportingInventoryReportsController, Task>[]
                 {
                     c => c.InventoryFlowDetailExport(query, Ct), c => c.InventoryBalanceExport(query, Ct),
                     c => c.InventoryFlowSummaryExport(query, Ct)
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
    public async Task BI_INV_EXP_004_OversizedSetIsRejectedBeforeWritingOrReadingMorePages()
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 2, FrozenReportExport.MaxRows + 1, "n1", rows: [Row("TRANSFER", 1), Row("TRANSFER", 2)]));
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.InventoryFlowDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.EXPORT_TOO_LARGE", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
        Assert.Null(controller.Response.ContentType);
        source.Verify(x => x.ReadDetailAsync(It.IsAny<InventoryFlowReportQuery>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    public static TheoryData<string, InventoryFlowReport<InventoryFlowDetailRow>> InconsistentSecondPages => new()
    {
        { "changed source row count", Page(2, 2, 3, null, Totals with { SourceRowCount = 6 }, rows: [Row("TRANSFER", 3)]) },
        { "changed opening count", Page(2, 2, 3, null, Totals with { OpeningRowCount = 2 }, rows: [Row("TRANSFER", 3)]) },
        { "changed inbound count", Page(2, 2, 3, null, Totals with { InboundCount = 4 }, rows: [Row("TRANSFER", 3)]) },
        { "changed negative count", Page(2, 2, 3, null, Totals with { NegativeClosingCount = 0 },
            rows: [Row("TRANSFER", 3)]) },
        { "changed total count", Page(2, 2, 4, null, rows: [Row("TRANSFER", 3)]) },
        { "changed source set", Page(2, 2, 3, null, set: "other", rows: [Row("TRANSFER", 3)]) },
        { "changed through", Page(2, 2, 3, null, through: Through.AddDays(-1), rows: [Row("TRANSFER", 3)]) },
        { "wrong page number", Page(1, 2, 3, null, rows: [Row("TRANSFER", 3)]) },
        { "short page", Page<InventoryFlowDetailRow>(2, 2, 3, null) },
        { "extra continuation", Page(2, 2, 3, "n2", rows: [Row("TRANSFER", 3)]) },
    };

    [Theory]
    [MemberData(nameof(InconsistentSecondPages))]
    public async Task BI_INV_EXP_005_PagesThatAreNotOneUnchangedSetLeaveNoPartialFile(string _,
        InventoryFlowReport<InventoryFlowDetailRow> second)
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 2, 3, "n1", rows: [Row("TRANSFER", 1), Row("TRANSFER", 2)]));
        source.Setup(x => x.ReadDetailAsync(Query(null, "n1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(second);
        var controller = Controller(source.Object);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.InventoryFlowDetailExport(Query(), Ct));

        Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
    }

    [Fact]
    public async Task BI_INV_EXP_005_BalanceAndSummaryPagesAreCheckedTheSameWay()
    {
        var balanceRow = new InventoryBalanceRow(31, 41, 51, 1m, 0m, 0m, 1m, false);
        var summaryRow = new InventoryFlowSummaryRow(31, 41, 51, "In", 1, 1m);
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadBalanceAsync(Query("set", null, 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 1, 2, "n1", rows: [balanceRow]));
        source.Setup(x => x.ReadBalanceAsync(Query(null, "n1", 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(2, 1, 2, null, Totals with { BalanceRowCount = 9 }, rows: [balanceRow]));
        source.Setup(x => x.ReadSummaryAsync(Query("set", null, 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(1, 1, 2, "n1", rows: [summaryRow]));
        source.Setup(x => x.ReadSummaryAsync(Query(null, "n1", 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page(2, 1, 2, null, Totals with { OutboundCount = 9 }, rows: [summaryRow]));

        foreach (var export in new Func<ReportingInventoryReportsController, Task>[]
                 {
                     c => c.InventoryBalanceExport(Query("set", null, 1), Ct),
                     c => c.InventoryFlowSummaryExport(Query("set", null, 1), Ct)
                 })
        {
            var controller = Controller(source.Object);
            var error = await Assert.ThrowsAsync<BusinessRuleException>(() => export(controller));
            Assert.Equal("BI.REPORT.SOURCE_INCONSISTENT", error.ErrorCode);
            Assert.Equal(0, controller.Response.Body.Length);
        }
    }

    [Theory]
    [InlineData(nameof(ReportingInventoryReportsController.InventoryFlowDetailExport), "inventory-flow-detail/export")]
    [InlineData(nameof(ReportingInventoryReportsController.InventoryBalanceExport), "inventory-balance/export")]
    [InlineData(nameof(ReportingInventoryReportsController.InventoryFlowSummaryExport), "inventory-flow-summary/export")]
    public void BI_INV_EXP_006_EveryExportNeedsBiViewBiExportAndInvViewAndDocumentsErrors(string action, string route)
    {
        var method = typeof(ReportingInventoryReportsController).GetMethod(action)!;
        Assert.Equal(route, Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), false)
            .Cast<HttpGetAttribute>()).Template);
        var permissions = method.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
            .Cast<RequirePermissionAttribute>().Select(x => x.Code).ToHashSet();
        Assert.Equal(["BI.INVENTORY_REPORT.EXPORT", "BI.INVENTORY_REPORT.VIEW", "INV.REPORT.VIEW"],
            permissions.Order(StringComparer.Ordinal).ToArray());
        var statuses = method.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
            .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
        foreach (var status in new[] { 200, 400, 401, 403, 409, 422, 500 })
            Assert.Contains(status, statuses);
        Assert.Contains(ReportingPermissions.InventoryReportExport,
            new ReportingPermissions().Permissions.Select(x => x.Code));
    }

    [Fact]
    public async Task BI_INV_EXP_007_EmptySourceSetWritesHeaderOnly()
    {
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(Query(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Page<InventoryFlowDetailRow>(1, 2, 0, null, new InventoryFlowTotals(0, 0, 0, 0, 0, 0, 0)));
        var controller = Controller(source.Object, "zh-TW");

        await controller.InventoryFlowDetailExport(Query(), Ct);

        Assert.Equal(["來源類型,異動 ID,來源單據 ID,來源行號,方向,物料 ID,倉庫 ID,儲位 ID,數量,業務日期,過帳時間"],
            Rows(controller));
        Assert.Equal("0", controller.Response.Headers["X-Export-Row-Count"].ToString());
    }

    [Theory]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hans")]
    [InlineData("en")]
    public void BI_INV_EXP_008_EveryLanguageHasDistinctFormulaSafeHeadersAndKnownWording(string language)
    {
        foreach (var view in Enum.GetValues<InventoryExportView>())
        {
            var headers = InventoryReportCsv.Headers(view, language);
            Assert.Equal(headers.Count, headers.Distinct().Count());
            Assert.All(headers, h => Assert.Equal(h, MyERP.Shared.Export.CsvExportWriter.Cell(h)));
        }
        Assert.Equal(11, InventoryReportCsv.Headers(InventoryExportView.Detail, language).Count);
        Assert.Equal(8, InventoryReportCsv.Headers(InventoryExportView.Balance, language).Count);
        Assert.Equal(6, InventoryReportCsv.Headers(InventoryExportView.Summary, language).Count);
        string[] types =
        [
            "PURCHASE_INBOUND", "PURCHASE_RETURN", "SALES_OUTBOUND", "SALES_RETURN", "OPENING_STOCK", "OTHER_RECEIPT",
            "OTHER_ISSUE", "TRANSFER", "STOCKTAKE", "ASSEMBLY", "DISASSEMBLY"
        ];
        var known = types.Select(t => InventoryReportCsv.SourceTypeCell(t, language)).ToArray();
        Assert.Equal(known.Length, known.Distinct().Count());
        Assert.DoesNotContain(known, k => types.Contains(k));
        Assert.Equal("'=Odd", InventoryReportCsv.SourceTypeCell("=Odd", language));
        Assert.NotEqual(InventoryReportCsv.DirectionCell("In", language), InventoryReportCsv.DirectionCell("Out", language));
        Assert.Equal("'-Odd", InventoryReportCsv.DirectionCell("-Odd", language));
        Assert.NotEqual(InventoryReportCsv.YesNo(true, language), InventoryReportCsv.YesNo(false, language));
    }
}
