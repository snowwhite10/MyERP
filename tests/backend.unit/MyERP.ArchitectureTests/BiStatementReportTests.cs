using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Reporting;
using MyERP.Modules.Reporting.Api;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

/// <summary>BI-STMT-001～007: BI statement facade only passes FI's saved statement through.</summary>
public sealed class BiStatementReportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly Through = new(2026, 12, 31);
    private static readonly DateTimeOffset Captured = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(8));

    private static FinanceCustomerStatementPage CustomerPage(long manifest, int total, int page, int pageSize,
        params FinanceCustomerStatementLine[] lines) =>
        new(manifest, From, Through, "TWD", Captured, Captured.AddMinutes(10), 10m, 5m, 2m, 1m, 12m,
            total, page, pageSize, lines);

    private static FinanceSupplierStatementPage SupplierPage(long manifest, int total, int page, int pageSize,
        params FinanceSupplierStatementLine[] lines) =>
        new(manifest, From, Through, "TWD", Captured, Captured.AddMinutes(10), 0m, 100m, 0m, 100m,
            total, page, pageSize, lines);

    private static FinanceCustomerStatementLine CustomerLine(long id, string kind = "Charge",
        string module = "SD", decimal amount = 1m, decimal running = 11m) =>
        new(id, new DateOnly(2026, 12, 2), new DateTime(2026, 12, 2, 10, 0, 0), id, kind, module, 900 + id,
            70 + id, amount, running);

    private static ReportingStatementsController Controller(IFinanceCustomerStatementSource? customers = null,
        IFinanceSupplierStatementSource? suppliers = null)
    {
        var controller = new ReportingStatementsController(customers ?? Mock.Of<IFinanceCustomerStatementSource>(),
            suppliers ?? Mock.Of<IFinanceSupplierStatementSource>());
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return controller;
    }

    private static string Body(ControllerBase controller)
    {
        var stream = (MemoryStream)controller.Response.Body;
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public async Task BI_STMT_001_ClientStatementCapturesFirstPageAndRereadsSavedManifest()
    {
        var first = CustomerPage(31, 1, 1, 50, CustomerLine(1));
        var source = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        source.Setup(x => x.CaptureAsync(7, From, Through, It.IsAny<CancellationToken>())).ReturnsAsync(first);
        source.Setup(x => x.ReadAsync(31, 7, From, Through, 1, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(first);
        var controller = Controller(source.Object);

        Assert.Same(first, await controller.ClientStatement(7, From, Through, null, 1, 50, Ct));
        Assert.Same(first, await controller.ClientStatement(7, From, Through, 31, 1, 50, Ct));
        source.Verify(x => x.CaptureAsync(7, From, Through, It.IsAny<CancellationToken>()), Times.Once);
        source.Verify(x => x.ReadAsync(31, 7, From, Through, 1, 50, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BI_STMT_002_SupplierStatementCapturesFirstPageAndRereadsSavedManifest()
    {
        var first = SupplierPage(41, 0, 1, 50);
        var source = new Mock<IFinanceSupplierStatementSource>(MockBehavior.Strict);
        source.Setup(x => x.CaptureAsync(8, From, Through, It.IsAny<CancellationToken>())).ReturnsAsync(first);
        source.Setup(x => x.ReadAsync(41, 8, From, Through, 1, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(first);
        var controller = Controller(suppliers: source.Object);

        Assert.Same(first, await controller.SupplierStatement(8, From, Through, null, 1, 50, Ct));
        Assert.Same(first, await controller.SupplierStatement(8, From, Through, 41, 1, 50, Ct));
        source.Verify(x => x.CaptureAsync(8, From, Through, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(2, 50)]
    [InlineData(1, 200)]
    public async Task BI_STMT_003_FirstRequestForOtherPageCapturesOnceThenReadsThatPage(int page, int pageSize)
    {
        var first = CustomerPage(32, 260, 1, 50);
        var requested = CustomerPage(32, 260, page, pageSize, CustomerLine(51));
        var source = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        source.Setup(x => x.CaptureAsync(7, From, Through, It.IsAny<CancellationToken>())).ReturnsAsync(first);
        source.Setup(x => x.ReadAsync(32, 7, From, Through, page, pageSize, It.IsAny<CancellationToken>()))
            .ReturnsAsync(requested);

        Assert.Same(requested, await Controller(source.Object)
            .ClientStatement(7, From, Through, null, page, pageSize, Ct));
        source.Verify(x => x.CaptureAsync(7, From, Through, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(0, 50, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 201, "pageSize")]
    public async Task BI_STMT_003_InvalidFirstPageRequestIsRejectedBeforeAnyCapture(int page, int pageSize,
        string field)
    {
        var customers = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        var suppliers = new Mock<IFinanceSupplierStatementSource>(MockBehavior.Strict);
        var controller = Controller(customers.Object, suppliers.Object);

        var client = await Assert.ThrowsAsync<RequestValidationException>(() =>
            controller.ClientStatement(7, From, Through, null, page, pageSize, Ct));
        var supplier = await Assert.ThrowsAsync<RequestValidationException>(() =>
            controller.SupplierStatement(8, From, Through, null, page, pageSize, Ct));
        Assert.Contains(field, client.Errors.Keys);
        Assert.Contains(field, supplier.Errors.Keys);
    }

    [Theory]
    [InlineData(nameof(ReportingStatementsController.ClientStatement), "BI.CLIENT_STATEMENT.VIEW", "AR.STATEMENT.VIEW", null)]
    [InlineData(nameof(ReportingStatementsController.ClientStatementExport), "BI.CLIENT_STATEMENT.VIEW", "AR.STATEMENT.VIEW", "BI.CLIENT_STATEMENT.EXPORT")]
    [InlineData(nameof(ReportingStatementsController.SupplierStatement), "BI.SUPPLIER_STATEMENT.VIEW", "AP.STATEMENT.VIEW", null)]
    [InlineData(nameof(ReportingStatementsController.SupplierStatementExport), "BI.SUPPLIER_STATEMENT.VIEW", "AP.STATEMENT.VIEW", "BI.SUPPLIER_STATEMENT.EXPORT")]
    public void BI_STMT_004_EveryActionRequiresBiAndFiGrantsAndDocumentsErrors(string action, string biView,
        string fiView, string? export)
    {
        var type = typeof(ReportingStatementsController);
        Assert.Equal("api/v1/bi/reports", Assert.Single(type.GetCustomAttributes(typeof(RouteAttribute), false)
            .Cast<RouteAttribute>()).Template);
        var method = type.GetMethod(action)!;
        var permissions = method.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
            .Cast<RequirePermissionAttribute>().Select(x => x.Code).ToHashSet();
        Assert.Contains(biView, permissions);
        Assert.Contains(fiView, permissions);
        Assert.Equal(export is null ? 2 : 3, permissions.Count);
        if (export is not null) Assert.Contains(export, permissions);
        var statuses = method.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
            .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
        foreach (var status in new[] { 200, 400, 401, 403, 404, 409, 422, 500 })
            Assert.Contains(status, statuses);
        var definitions = new ReportingPermissions().Permissions.Select(x => x.Code).ToHashSet();
        Assert.Contains(biView, definitions);
        if (export is not null) Assert.Contains(export, definitions);
    }

    [Fact]
    public async Task BI_STMT_006_ExportWritesOpeningEveryPageLineAndClosingFromOneManifest()
    {
        var firstLines = Enumerable.Range(1, 200).Select(i => CustomerLine(i)).ToArray();
        firstLines[0] = CustomerLine(1, "=Charge", "+SD, \"x\"", -3.5m, 6.5m);
        var source = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadAsync(33, 7, From, Through, 1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CustomerPage(33, 201, 1, 200, firstLines));
        source.Setup(x => x.ReadAsync(33, 7, From, Through, 2, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CustomerPage(33, 201, 2, 200, CustomerLine(201)));
        var controller = Controller(source.Object);

        await controller.ClientStatementExport(7, From, Through, 33, Ct);

        var text = Body(controller);
        Assert.StartsWith("﻿", text);
        var rows = text.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(204, rows.Length);
        Assert.Equal("RowType,BusinessDate,PostingTime,PostingSequence,MovementKind,SourceModule,SourceId,"
            + "JournalId,SignedAmount,RunningBalance,Currency", rows[0]);
        Assert.Equal("Opening,2026-12-01,,,,,,,,10,TWD", rows[1]);
        Assert.Equal("Line,2026-12-02,2026-12-02T10:00:00,1,'=Charge,\"'+SD, \"\"x\"\"\",901,71,-3.5,6.5,TWD",
            rows[2]);
        Assert.StartsWith("Line,2026-12-02,2026-12-02T10:00:00,201,Charge,SD,1101,271,", rows[202]);
        Assert.Equal("Closing,2026-12-31,,,,,,,,12,TWD", rows[203]);
        Assert.StartsWith("text/csv", controller.Response.ContentType);
        Assert.Contains("client-statement-33.csv", controller.Response.Headers.ContentDisposition.ToString());
        Assert.Equal("201", controller.Response.Headers["X-Export-Row-Count"].ToString());
        Assert.Equal("33", controller.Response.Headers["X-Statement-Manifest-Id"].ToString());
    }

    [Fact]
    public async Task BI_STMT_006_EmptySupplierExportHasOpeningAndClosingOnly()
    {
        var source = new Mock<IFinanceSupplierStatementSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadAsync(42, 8, From, Through, 1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SupplierPage(42, 0, 1, 200));
        var controller = Controller(suppliers: source.Object);

        await controller.SupplierStatementExport(8, From, Through, 42, Ct);

        var rows = Body(controller).TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["Opening,2026-12-01,,,,,,,,0,TWD", "Closing,2026-12-31,,,,,,,,100,TWD"], rows[1..]);
        Assert.Contains("supplier-statement-42.csv", controller.Response.Headers.ContentDisposition.ToString());
        Assert.Equal("0", controller.Response.Headers["X-Export-Row-Count"].ToString());
    }

    [Fact]
    public async Task BI_STMT_007_ExportRequiresManifestAndRejectsOversizedSetBeforeWriting()
    {
        var source = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadAsync(34, 7, From, Through, 1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CustomerPage(34, 10_001, 1, 200, CustomerLine(1)));
        var controller = Controller(source.Object);

        var missing = await Assert.ThrowsAsync<RequestValidationException>(() =>
            controller.ClientStatementExport(7, From, Through, 0, Ct));
        Assert.Contains("manifestId", missing.Errors.Keys);
        var tooLarge = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            controller.ClientStatementExport(7, From, Through, 34, Ct));
        Assert.Equal("BI.STATEMENT.EXPORT_TOO_LARGE", tooLarge.ErrorCode);
        Assert.Equal(0, controller.Response.Body.Length);
        Assert.Null(controller.Response.ContentType);
    }

    [Fact]
    public async Task BI_STMT_007_ExportRejectsChangedManifestOrShortPageWithoutPartialFile()
    {
        var lines = Enumerable.Range(1, 200).Select(i => CustomerLine(i)).ToArray();
        var changed = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        changed.Setup(x => x.ReadAsync(35, 7, From, Through, 1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CustomerPage(35, 201, 1, 200, lines));
        changed.Setup(x => x.ReadAsync(35, 7, From, Through, 2, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CustomerPage(36, 201, 2, 200, CustomerLine(201)));
        var shortPage = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        shortPage.Setup(x => x.ReadAsync(35, 7, From, Through, 1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CustomerPage(35, 201, 1, 200, lines[..199]));

        foreach (var source in new[] { changed, shortPage })
        {
            var controller = Controller(source.Object);
            var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
                controller.ClientStatementExport(7, From, Through, 35, Ct));
            Assert.Equal("BI.STATEMENT.SOURCE_INCONSISTENT", error.ErrorCode);
            Assert.Equal(0, controller.Response.Body.Length);
        }
    }
}
