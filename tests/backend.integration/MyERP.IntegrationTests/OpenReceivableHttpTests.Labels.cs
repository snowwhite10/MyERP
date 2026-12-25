using System.Net;
using Microsoft.EntityFrameworkCore;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests;

/// <summary>WU-FI-SETTLE-PICKER-LABEL-T：應收選擇框的 SD 發票單號（FI-SETLBL-001／002／004／005／007）。</summary>
public sealed partial class OpenReceivableHttpTests
{
    [Fact]
    public async Task PickerLabelsOnlyOwnCompanySalesInvoices()
    {
        // sourceDocumentNo 只來自本公司 SD 發票；他公司、不存在的發票與「其他來源類型但 ID 相同」都為 null，仍列出該行與金額；
        // 一頁只查一次且只送發票 ID；空頁與 403 不查 SD。
        await factory.DisposeAsync();
        var recorder = new InvoiceNumberPortRecorder();
        factory = new ApiFactory(database, recorder);
        var setup = await SetupAsync();
        var own = await SeedInvoiceAsync(setup.Company, "SI-PICK-OWN");
        var foreign = await SeedInvoiceAsync(TestCompanies.Next(), "SI-PICK-FOREIGN");
        const long labelled = 810_003;
        await using (var db = new MyErpDbContext(
                         new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
                         [new CustomerCreditDbModel()], new FixedCompany(setup.Company)))
        {
            db.Add(new CreditKey { CompanyId = setup.Company, CustomerId = labelled });
            foreach (var (type, id, amount) in new[]
                     {
                         ("Invoice", own, 100.0001m), ("Invoice", foreign, 60m), ("Invoice", foreign + 1_000_000, 40m),
                         ("Opening", own, 25m),
                     })
                db.Add(new PostedReceivable
                {
                    CompanyId = setup.Company, CustomerId = labelled, SourceType = type, SourceId = id,
                    BaseCurrency = "TWD", OriginalBaseAmount = amount, OpenBaseAmount = amount,
                    PostingDate = new DateOnly(2026, 11, 3)
                });
            await db.SaveChangesAsync(Ct);
        }
        var viewer = await LoginAsync(setup.Company, ["AR.SETTLEMENT.VIEW"]);
        recorder.Take();

        var page = await ListAsync(viewer, $"?customerId={labelled}&pageSize=200");
        Assert.Equal(4, page.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            new HashSet<(string?, long, decimal, string?)>
            {
                ("Invoice", own, 100.0001m, "SI-PICK-OWN"), ("Invoice", foreign, 60m, null),
                ("Invoice", foreign + 1_000_000, 40m, null), ("Opening", own, 25m, null),
            },
            page.GetProperty("items").EnumerateArray().Select(x => (x.GetProperty("sourceType").GetString(),
                x.GetProperty("sourceId").GetInt64(), x.GetProperty("openAmount").GetDecimal(),
                x.GetProperty("sourceDocumentNo").GetString())).ToHashSet());
        var call = Assert.Single(recorder.Take());
        Assert.Equal(setup.Company, call.Company);
        Assert.Equal(new[] { own, foreign, foreign + 1_000_000 }.Order(), call.Ids.Order());

        Assert.Empty(Ids(await ListAsync(viewer, "?customerId=999999")));
        var denied = await LoginAsync(setup.Company, ["AR.SETTLEMENT.CREATE"]);
        using var response = await denied.GetAsync($"{Root}?customerId={labelled}", Ct);
        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        Assert.Empty(recorder.Take());
    }

    /// <summary>SD 自有的訂單與發票表頭，只供單號標籤。</summary>
    private async Task<long> SeedInvoiceAsync(long companyId, string documentNo)
    {
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new SalesInvoiceDbModel(), new SalesDeliveryDbModel(), new SalesOrderDbModel(), new SalesPriceRuleDbModel()],
            new FixedCompany(companyId));
        var day = new DateOnly(2026, 11, 2);
        var order = new SalesOrder
        {
            CompanyId = companyId, OwnerUserId = 7, DocumentNo = "SO-" + documentNo, CustomerId = Customer,
            CustomerCode = "C1", CustomerName = "Customer", BusinessDate = day, CurrencyCode = "TWD",
            BaseCurrencyCode = "TWD", ExchangeRate = 1m, OriginalNet = 100m, OriginalGross = 100m, BaseNet = 100m,
            BaseGross = 100m
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var invoice = new SalesInvoice
        {
            CompanyId = companyId, DocumentNo = documentNo, RequestKey = documentNo, RequestFingerprint = documentNo,
            CustomerId = Customer, OrderId = order.Id, BusinessDate = day, CurrencyCode = "TWD",
            BaseCurrencyCode = "TWD", ExchangeRate = 1m, OriginalNet = 100m, OriginalGross = 100m, BaseNet = 100m,
            BaseGross = 100m
        };
        db.Add(invoice);
        await db.SaveChangesAsync(Ct);
        return invoice.Id;
    }
}
