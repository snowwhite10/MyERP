using Moq;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Reporting.Api;
using MyERP.Modules.Reporting.Application;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Security;

namespace MyERP.ArchitectureTests;

/// <summary>
/// BI-DOCNO-001～006：BI 報表列只保存來源類型＋ID 時，經擁有模組的 <see cref="IReportDocumentNumberSource"/>
/// 補上顯示用單號；BI 不讀其他模組資料表，金額、排序與合計不變，找不到單號的列保持原樣（畫面改顯示來源類型）。
/// </summary>
public sealed class BiReportDocumentNumberTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2026, 12, 8);
    private static readonly DateTimeOffset Captured = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(8));

    /// <summary>記錄收到的請求並回傳指定單號的假擁有模組。</summary>
    private sealed class FakeSource(string module, params (string Type, long Id, string Number)[] numbers)
        : IReportDocumentNumberSource
    {
        public List<(long CompanyId, ReportDocumentRef[] Documents)> Calls { get; } = [];
        public string SourceModule => module;

        public Task<IReadOnlyDictionary<ReportDocumentRef, string>> GetDocumentNumbersAsync(long companyId,
            IReadOnlyCollection<ReportDocumentRef> documents, CancellationToken cancellationToken = default)
        {
            Calls.Add((companyId, documents.ToArray()));
            IReadOnlyDictionary<ReportDocumentRef, string> result = numbers
                .Select(x => new ReportDocumentRef(module, x.Type, x.Id))
                .Where(documents.Contains)
                .ToDictionary(x => x, x => numbers.Single(n => n.Type == x.SourceType && n.Id == x.SourceId).Number);
            return Task.FromResult(result);
        }
    }

    private static ReportDocumentNumbers Numbers(long? companyId, params IReportDocumentNumberSource[] sources) =>
        new(sources, Mock.Of<ICurrentCompany>(x => x.CompanyId == companyId));

    [Fact]
    public async Task BI_DOCNO_001_ResolverAsksEachOwnerOnlyForItsOwnDistinctDocumentsInTheCurrentCompany()
    {
        var fi = new FakeSource("FI", ("OtherPayment", 1, "OP2026110001"));
        var sd = new FakeSource("SD", ("Invoice", 3, "SI2026110003"));
        var resolver = Numbers(5, fi, sd);

        var found = await resolver.ResolveAsync([
            new("FI", "OtherPayment", 1), new("FI", "OtherPayment", 1), new("SD", "Invoice", 3),
            new("SD", "Invoice", 4), new("PUR", "PurchaseInvoice", 9), new("FI", "CashOpening", 0)], Ct);

        Assert.Equal(2, found.Count);
        Assert.Equal("OP2026110001", found[new("FI", "OtherPayment", 1)]);
        Assert.Equal("SI2026110003", found[new("SD", "Invoice", 3)]);
        var fiCall = Assert.Single(fi.Calls);
        Assert.Equal(5, fiCall.CompanyId);
        Assert.Equal([new ReportDocumentRef("FI", "OtherPayment", 1)], fiCall.Documents);
        Assert.Equal([new ReportDocumentRef("SD", "Invoice", 3), new ReportDocumentRef("SD", "Invoice", 4)],
            Assert.Single(sd.Calls).Documents);
    }

    [Fact]
    public async Task BI_DOCNO_002_NoCompanyContextAsksNoOwner()
    {
        var fi = new FakeSource("FI", ("OtherPayment", 1, "OP1"));

        Assert.Empty(await Numbers(null, fi).ResolveAsync([new("FI", "OtherPayment", 1)], Ct));
        Assert.Empty(fi.Calls);
    }

    [Fact]
    public async Task BI_DOCNO_003_CashBookLinesGetOwnerNumbersAndKeepEveryFinanceFigure()
    {
        FinanceCashBookLine Line(long id, string module, string type, long source) =>
            new(id, 60 + id, Day, new DateTime(2026, 12, 24, 1, 25, 48), module, type, source, "1102", 10m, 0m, 10m * id);
        var page = new FinanceCashBookPage(5, 7, "BANK01", "Operating Account", true, "MYR", Day, Day, Day, 0m, 30m,
            0m, 30m, 1, 50, 3, [Line(1, "FI", "CashOpening", 1), Line(2, "FI", "OtherPayment", 1),
                Line(3, "FI", "SalesCollection", 6)], null, Captured);
        var source = new Mock<IFinanceCashBookSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPageAsync(It.IsAny<FinanceCashBookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);
        var fi = new FakeSource("FI", ("OtherPayment", 1, "OP2026110001"), ("SalesCollection", 6, "CR2026120006"));
        var controller = new ReportingCashBookController(source.Object, Numbers(5, fi));

        var result = await controller.CashBook(7, Day, Day, 50, null, Ct);

        Assert.Equal([null, "OP2026110001", "CR2026120006"], result.Lines.Select(x => x.DocumentNo));
        Assert.Equal(page.Lines.Select(x => x with { DocumentNo = null }), result.Lines.Select(x => x with { DocumentNo = null }));
        Assert.Equal(page with { Lines = result.Lines }, result);
    }

    [Fact]
    public async Task BI_DOCNO_004_StatementLinesMapMovementKindsToOwnerDocumentTypes()
    {
        FinanceCustomerStatementLine Customer(long id, string kind, string module, long source) =>
            new(id, Day, new DateTime(2026, 12, 8, 10, 0, 0), id, kind, module, source, 50 + id, 1m, id);
        var client = new FinanceCustomerStatementPage(31, Day, Day, "MYR", Captured, Captured.AddMinutes(10), 0m, 1m,
            1m, 1m, 0m, 3, 1, 50, [Customer(1, "Charge", "SD", 1), Customer(2, "Credit", "SD", 1),
                Customer(3, "Allocation", "FI", 1)]);
        var supplier = new FinanceSupplierStatementPage(41, Day, Day, "MYR", Captured, Captured.AddMinutes(10), 0m, 1m,
            1m, 0m, 2, 1, 50, [
                new(1, Day, new DateTime(2026, 12, 8), 1, "Charge", "PUR", 2, 61, 1m, 1m),
                new(2, Day, new DateTime(2026, 12, 9), 2, "Allocation", "FI", 1, 62, -1m, 0m)]);
        var customers = new Mock<IFinanceCustomerStatementSource>(MockBehavior.Strict);
        customers.Setup(x => x.ReadAsync(31, 7, Day, Day, 1, 50, It.IsAny<CancellationToken>())).ReturnsAsync(client);
        var suppliers = new Mock<IFinanceSupplierStatementSource>(MockBehavior.Strict);
        suppliers.Setup(x => x.ReadAsync(41, 8, Day, Day, 1, 50, It.IsAny<CancellationToken>())).ReturnsAsync(supplier);
        var sd = new FakeSource("SD", ("Invoice", 1, "SI2026110001"), ("Return", 1, "SR2026110001"));
        var fi = new FakeSource("FI", ("CollectionWriteOff", 1, "CS2026120001"), ("PaymentWriteOff", 1, "PS2026120001"));
        var pur = new FakeSource("PUR", ("PurchaseInvoice", 2, "INV-7781"));
        var controller = new ReportingStatementsController(customers.Object, suppliers.Object, Numbers(5, sd, fi, pur));

        var clientResult = await controller.ClientStatement(7, Day, Day, 31, 1, 50, Ct);
        var supplierResult = await controller.SupplierStatement(8, Day, Day, 41, 1, 50, Ct);

        Assert.Equal(["SI2026110001", "SR2026110001", "CS2026120001"], clientResult.Lines.Select(x => x.DocumentNo));
        Assert.Equal(["INV-7781", "PS2026120001"], supplierResult.Lines.Select(x => x.DocumentNo));
        Assert.Equal(client with { Lines = clientResult.Lines }, clientResult);
        Assert.Equal(client.Lines.Select(x => x with { DocumentNo = null }),
            clientResult.Lines.Select(x => x with { DocumentNo = null }));
    }

    [Fact]
    public async Task BI_DOCNO_005_InventoryMovementsAskPurSdOrInvByLedgerSourceType()
    {
        InventoryFlowDetailRow Row(long id, string type, long source) =>
            new(id, type, source, 1, "In", 3, 4, null, 1m, Day, new DateTime(2026, 12, 8));
        var page = new InventoryFlowReport<InventoryFlowDetailRow>(Day, Day, Captured, Captured.AddMinutes(10), 5, 1, 20,
            new InventoryFlowTotals(5, 1, 4, 3, 1, 2, 0), [Row(1, "OPENING_STOCK", 1), Row(2, "PURCHASE_INBOUND", 2),
                Row(3, "SALES_OUTBOUND", 3), Row(4, "TRANSFER", 4), Row(5, "PURCHASE_RETURN", 5)], "next", "set");
        var source = new Mock<IInventoryFlowReportSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadDetailAsync(It.IsAny<InventoryFlowReportQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);
        var inv = new FakeSource("INV", ("TRANSFER", 4, "TR2026120004"));
        var pur = new FakeSource("PUR", ("PURCHASE_INBOUND", 2, "GR2026120002"), ("PURCHASE_RETURN", 5, "PR2026120005"));
        var sd = new FakeSource("SD", ("SALES_OUTBOUND", 3, "DN2026120003"));
        var controller = new ReportingInventoryReportsController(source.Object, Numbers(5, inv, pur, sd));

        var result = await controller.InventoryFlowDetail(new InventoryFlowReportQuery { From = Day, Through = Day }, Ct);

        Assert.Equal([null, "GR2026120002", "DN2026120003", "TR2026120004", "PR2026120005"],
            result.Items.Select(x => x.DocumentNo));
        Assert.Equal(page with { Items = result.Items }, result);
        Assert.Equal([new ReportDocumentRef("INV", "OPENING_STOCK", 1), new ReportDocumentRef("INV", "TRANSFER", 4)],
            Assert.Single(inv.Calls).Documents);
    }

    [Fact]
    public async Task BI_DOCNO_006_WithoutAnyNumberThePageFromTheOwnerIsReturnedUnchanged()
    {
        var page = new FinanceCashBookPage(5, 7, "BANK01", "Operating Account", true, "MYR", Day, Day, Day, 0m, 0m,
            0m, 0m, 1, 50, 1, [new(1, 60, Day, new DateTime(2026, 12, 24), "FI", "CashOpening", 1, "1102", 0m, 0m, 0m)],
            null, Captured);
        var source = new Mock<IFinanceCashBookSource>(MockBehavior.Strict);
        source.Setup(x => x.ReadPageAsync(It.IsAny<FinanceCashBookQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);

        Assert.Same(page, await new ReportingCashBookController(source.Object, Numbers(5, new FakeSource("FI")))
            .CashBook(7, Day, Day, 50, null, Ct));
        Assert.Same(page, await new ReportingCashBookController(source.Object).CashBook(7, Day, Day, 50, null, Ct));
    }
}
