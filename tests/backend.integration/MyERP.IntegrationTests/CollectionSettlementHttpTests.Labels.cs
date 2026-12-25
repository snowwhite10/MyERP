using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests;

/// <summary>WU-FI-SETTLE-PICKER-LABEL-T：1000 行收款核銷的發票單號（FI-SETLBL-002／003／005）。</summary>
public sealed partial class CollectionSettlementHttpTests
{
    [Fact]
    public async Task ThousandLinesKeepOrderAmountsAndLabelsWithOneInvoiceLookup()
    {
        // 1000 行一次查完單號（每張發票一次）；每 10 行缺一張發票，該行為 null 但行序與金額不變；選擇框每頁 200 筆同樣對應；
        // 過期版本仍 409 且明細不變；無 VIEW 時不查 SD。
        await factory.DisposeAsync();
        var recorder = new InvoiceNumberPortRecorder();
        factory = new ApiFactory(database, recorder);
        var setup = await SetupAsync();
        var expected = await SeedThousandReceivablesAsync(setup);
        var writer = await LoginAsync(setup.Company, Writer);
        var id = (await CreateAsync(writer, setup, [.. Enumerable.Reverse(expected).Select(x => (x.Receivable, 1m))]))
            .GetProperty("id").GetInt64();
        recorder.Take();

        async Task ExpectAsync()
        {
            var detail = await ReadAsync(writer, id);
            Assert.Equal((1, 1000m), (detail.GetProperty("version").GetInt32(), detail.GetProperty("totalAmount").GetDecimal()));
            Assert.Equal(expected.Select((x, i) => (i + 1, x.Receivable, 1m, x.Number)),
                detail.GetProperty("lines").EnumerateArray().Select(x => (x.GetProperty("lineNo").GetInt32(),
                    x.GetProperty("receivableId").GetInt64(), x.GetProperty("amount").GetDecimal(),
                    x.GetProperty("sourceDocumentNo").GetString())));
            Assert.Equal(1000, Assert.Single(recorder.Take()).Ids.Distinct().Count());
        }
        await ExpectAsync();
        await AssertProblemAsync(await writer.PutAsJsonAsync($"{Root}/{id}",
                Body(setup, [(expected[0].Receivable, 1m)], version: 9), Ct),
            HttpStatusCode.Conflict, "COMMON.CONCURRENCY.CONFLICT");
        recorder.Take();
        await ExpectAsync();

        // 預設按過帳日排序：先是 SetupAsync 的兩筆（11-02），再是這 1000 筆（11-05）；第 2 頁由第 199 筆開始。
        var page = await ListAsync(writer, $"/open-receivables?customerId={setup.Customer}&page=2&pageSize=200");
        Assert.Equal(1002, page.GetProperty("totalCount").GetInt64());
        Assert.Equal(expected.Skip(198).Take(200).Select(x => (x.Receivable, 1m, x.Number)),
            page.GetProperty("items").EnumerateArray().Select(x => (x.GetProperty("receivableId").GetInt64(),
                x.GetProperty("openAmount").GetDecimal(), x.GetProperty("sourceDocumentNo").GetString())));
        Assert.Equal(200, Assert.Single(recorder.Take()).Ids.Length);

        var noView = await LoginAsync(setup.Company, ["AR.SETTLEMENT.CREATE"]);
        await AssertDeniedAsync(await noView.GetAsync($"{Root}/{id}", Ct));
        Assert.Empty(recorder.Take());
    }

    private async Task<(long Receivable, string? Number)[]> SeedThousandReceivablesAsync(Setup setup)
    {
        var seeded = await SeedSalesInvoiceAsync(setup.Company, setup.Customer, "SI-BULK-0");
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new SalesInvoiceDbModel(), new SalesDeliveryDbModel(), new SalesOrderDbModel(), new SalesPriceRuleDbModel(),
                new CustomerCreditDbModel()], new FixedCompany(setup.Company));
        var orderId = await db.Set<SalesInvoice>().Where(x => x.Id == seeded).Select(x => x.OrderId).SingleAsync(Ct);
        var invoices = Enumerable.Range(1, 1000).Where(i => i % 10 != 0).ToDictionary(i => i, i => new SalesInvoice
        {
            CompanyId = setup.Company, DocumentNo = $"SI-BULK-{i}", RequestKey = $"SI-BULK-{i}",
            RequestFingerprint = "bulk", CustomerId = setup.Customer, OrderId = orderId,
            BusinessDate = new DateOnly(2026, 11, 2), CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m,
            OriginalNet = 1m, OriginalGross = 1m, BaseNet = 1m, BaseGross = 1m
        });
        db.AddRange(invoices.Values);
        await db.SaveChangesAsync(Ct);
        var missing = invoices.Values.Max(x => x.Id) + 1_000_000;
        var receivables = Enumerable.Range(1, 1000).Select(i => (Number: invoices.GetValueOrDefault(i)?.DocumentNo,
            Row: new PostedReceivable
            {
                CompanyId = setup.Company, CustomerId = setup.Customer, SourceType = "Invoice",
                SourceId = invoices.GetValueOrDefault(i)?.Id ?? missing + i, BaseCurrency = "TWD",
                OriginalBaseAmount = 1m, OpenBaseAmount = 1m, PostingDate = new DateOnly(2026, 11, 5)
            })).ToArray();
        db.AddRange(receivables.Select(x => x.Row));
        await db.SaveChangesAsync(Ct);
        return [.. receivables.Select(x => (x.Row.Id, x.Number)).OrderBy(x => x.Id)];
    }
}
