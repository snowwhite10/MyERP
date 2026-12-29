using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

public sealed class GlReadHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Periods = "/api/v1/gl/periods";
    private const string Journals = "/api/v1/gl/journals";
    private const string PurchaseSources = "/api/v1/ap/purchase-sources";
    private const string Password = "Strong pass 2026!";
    private readonly List<HttpClient> clients = [];
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }
    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients) client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task ReadRoutesRequireAuthenticationAndAppearInOpenApi()
    {
        using var client = factory.CreateClient();
        foreach (var path in new[] { Periods, Periods + "/1", Journals, Journals + "/1",
            "/api/v1/ar/sales-sources", "/api/v1/ar/sales-sources/1", "/api/v1/ar/sales-sources/by-key/Invoice/1",
            PurchaseSources, PurchaseSources + "/1", PurchaseSources + "/by-key/PurchaseInvoice/1" })
        {
            using var response = await client.GetAsync(path, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        using var swagger = await client.GetAsync("/openapi/v1.json", Ct);
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        foreach (var path in new[] { Periods, Periods + "/{id}", Journals, Journals + "/{id}" })
        {
            Assert.True(paths.TryGetProperty(path, out var route), path);
            Assert.True(route.TryGetProperty("get", out _), path);
            if (path.StartsWith(Journals, StringComparison.Ordinal))
            {
                Assert.False(route.TryGetProperty("post", out _), path);
                Assert.False(route.TryGetProperty("put", out _), path);
                Assert.False(route.TryGetProperty("delete", out _), path);
            }
        }
        foreach (var path in new[] { "/api/v1/ar/sales-sources", "/api/v1/ar/sales-sources/{id}",
            "/api/v1/ar/sales-sources/by-key/{sourceType}/{sourceId}", PurchaseSources, PurchaseSources + "/{id}",
            PurchaseSources + "/by-key/{sourceType}/{sourceId}" })
        {
            Assert.True(paths.TryGetProperty(path, out var route), path);
            Assert.True(route.TryGetProperty("get", out _), path);
            Assert.False(route.TryGetProperty("post", out _), path);
            Assert.False(route.TryGetProperty("put", out _), path);
            Assert.False(route.TryGetProperty("delete", out _), path);
        }
        Assert.True(paths.GetProperty(Periods).TryGetProperty("post", out _));
        Assert.True(paths.GetProperty(Periods + "/{id}").TryGetProperty("put", out _));
        Assert.True(paths.GetProperty(Periods + "/{id}").TryGetProperty("delete", out _));
        Assert.True(paths.GetProperty(Periods + "/{id}/close").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty(Periods + "/{id}/reopen").TryGetProperty("post", out _));
    }

    [Fact]
    public async Task PeriodWriteRoutesUseSeparatePermissionsAndPreservePostedDates()
    {
        var companyId = await CompanyAsync();
        var owner = await LoginAsync(companyId, ["GL.PERIOD.CREATE", "GL.PERIOD.EDIT", "GL.PERIOD.CLOSE", "GL.PERIOD.REOPEN", "GL.PERIOD.DELETE"]);
        using var created = await owner.PostAsJsonAsync(Periods,
            new { startDate = "2026-03-01", endDate = "2026-03-31" }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = body.GetProperty("period").GetProperty("id").GetInt64();
        Assert.True(body.GetProperty("changed").GetBoolean());
        var editor = await LoginAsync(companyId, ["GL.PERIOD.EDIT"]);
        using var invalidRange = await owner.PostAsJsonAsync(Periods,
            new { startDate = "2026-04-30", endDate = "2026-04-01" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRange.StatusCode);
        using var invalidVersion = await editor.PutAsJsonAsync($"{Periods}/{id}",
            new { version = 0, startDate = "2026-03-01", endDate = "2026-03-31" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalidVersion.StatusCode);
        using var deniedClose = await editor.PostAsJsonAsync($"{Periods}/{id}/close", new { version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, deniedClose.StatusCode);
        using var deniedState = await editor.PutAsJsonAsync($"{Periods}/{id}",
            new { version = 1, startDate = "2026-03-01", endDate = "2026-03-31", status = "Closed" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, deniedState.StatusCode);
        using var unchanged = await editor.PutAsJsonAsync($"{Periods}/{id}",
            new { version = 1, startDate = "2026-03-01", endDate = "2026-03-31" }, Ct);
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        Assert.False((await unchanged.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("changed").GetBoolean());
        using var closed = await owner.PostAsJsonAsync($"{Periods}/{id}/close", new { version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.True((await closed.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("changed").GetBoolean());
        using var closeAgain = await owner.PostAsJsonAsync($"{Periods}/{id}/close", new { version = 2 }, Ct);
        Assert.Equal(HttpStatusCode.OK, closeAgain.StatusCode);
        Assert.False((await closeAgain.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("changed").GetBoolean());
        using var stale = await owner.PostAsJsonAsync($"{Periods}/{id}/reopen", new { version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var reopened = await owner.PostAsJsonAsync($"{Periods}/{id}/reopen", new { version = 2 }, Ct);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        var foreign = await LoginAsync(await CompanyAsync(), ["GL.PERIOD.EDIT", "GL.PERIOD.DELETE"]);
        using var hidden = await foreign.DeleteAsync($"{Periods}/{id}?version=3", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var deleted = await owner.DeleteAsync($"{Periods}/{id}?version=3", Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task PeriodWriteHttpRejectsOverlapAndPostedHistoryWithoutMutation()
    {
        var companyId = await CompanyAsync();
        var (periodId, journalId) = await SeedAsync(companyId);
        var client = await LoginAsync(companyId, ["GL.PERIOD.CREATE", "GL.PERIOD.EDIT", "GL.PERIOD.DELETE", "GL.PERIOD.VIEW"]);
        using var overlap = await client.PostAsJsonAsync(Periods,
            new { startDate = "2026-01-31", endDate = "2026-02-01" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        using var move = await client.PutAsJsonAsync($"{Periods}/{periodId}",
            new { version = 1, startDate = "2026-02-01", endDate = "2026-02-28" }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, move.StatusCode);
        using var deletion = await client.DeleteAsync($"{Periods}/{periodId}?version=1", Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, deletion.StatusCode);
        using var unchanged = await client.GetAsync($"{Periods}/{periodId}", Ct);
        var saved = await unchanged.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(1, saved.GetProperty("version").GetInt32());
        Assert.Equal("2026-01-31", saved.GetProperty("endDate").GetString());
        using var journal = await client.GetAsync($"{Journals}/{journalId}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, journal.StatusCode);
    }

    [Fact]
    public async Task AuthorizedReadsReturnSavedRowsAndHideOtherCompany()
    {
        var owner = await CompanyAsync();
        var (periodId, journalId) = await SeedAsync(owner);
        var client = await LoginAsync(owner, ["GL.PERIOD.VIEW", "GL.JOURNAL.VIEW"]);
        using var periodPage = await client.GetAsync(Periods + "?status=Closed&from=2026-01-31&to=2026-01-31", Ct);
        Assert.Equal(HttpStatusCode.OK, periodPage.StatusCode);
        Assert.Equal(periodId, (await periodPage.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("items")[0].GetProperty("id").GetInt64());
        using var periodDetail = await client.GetAsync($"{Periods}/{periodId}", Ct);
        Assert.Equal("Closed", (await periodDetail.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("status").GetString());
        using var journalPage = await client.GetAsync(Journals + "?sourceModule=FI&sourceType=TEST&sourceId=9001&accountCode=1000", Ct);
        Assert.Equal(HttpStatusCode.OK, journalPage.StatusCode);
        Assert.Equal(journalId, (await journalPage.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("items")[0].GetProperty("id").GetInt64());
        using var journalDetail = await client.GetAsync($"{Journals}/{journalId}", Ct);
        Assert.Equal(HttpStatusCode.OK, journalDetail.StatusCode);
        var saved = await journalDetail.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(9001, saved.GetProperty("header").GetProperty("sourceId").GetInt64());
        Assert.Equal("Saved cash account", saved.GetProperty("lines")[0].GetProperty("accountName").GetString());
        Assert.Equal(2, saved.GetProperty("lines").GetArrayLength());
        using var empty = await client.GetAsync(Journals + "?accountCode=9999", Ct);
        Assert.Equal(0, (await empty.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        using var invalid = await client.GetAsync(Journals + "?from=2026-02-01&to=2026-01-01", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var other = await LoginAsync(await CompanyAsync(), ["GL.PERIOD.VIEW", "GL.JOURNAL.VIEW"]);
        using var hiddenPeriod = await other.GetAsync($"{Periods}/{periodId}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hiddenPeriod.StatusCode);
        using var hiddenJournal = await other.GetAsync($"{Journals}/{journalId}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hiddenJournal.StatusCode);
        var denied = await LoginAsync(owner, ["AR.CREDIT.VIEW"]);
        using var forbidden = await denied.GetAsync(Journals, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    /// <summary>FI-GL-JNL-READ-DOCNO（介面 5.17）：來源為 FI 單據的傳票帶出該單據單號；沒有單號的來源為 null，不以 ID 代替。</summary>
    [Fact]
    public async Task JournalSourceCarriesTheOwningDocumentNumberOrNull()
    {
        var companyId = await CompanyAsync();
        var (periodId, plainJournalId) = await SeedAsync(companyId);
        var documentNo = "OP" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        long paymentJournalId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new GlPeriodDbModel(), new GlJournalDbModel(), new OtherPaymentDocumentDbModel()], new FixedCompany(companyId)))
        {
            var stamp = new DateTime(2026, 1, 31);
            var payment = new OtherPaymentDocument { CompanyId = companyId, DocumentNo = documentNo, PayeeDescription = "Power",
                ExpenseCategoryId = 3, BankAccountId = 9, BankReference = "REF-" + documentNo, BusinessDate = new DateOnly(2026, 1, 31),
                Currency = "TWD", Amount = 25m, Status = OtherPaymentDocumentStatus.Posted, Version = 3, CreatedAt = stamp, CreatedBy = 7 };
            db.Add(payment);
            await db.SaveChangesAsync(Ct);
            var key = new GlSourceKey { CompanyId = companyId, SourceModule = "FI", SourceType = "OtherPayment",
                SourceId = payment.Id, SourceVersion = 3, Fingerprint = new string('C', 64), Version = 1, CreatedAt = stamp, CreatedBy = 7 };
            db.Add(key);
            await db.SaveChangesAsync(Ct);
            var journal = new GlJournal { CompanyId = companyId, PeriodId = periodId, SourceKeyId = key.Id,
                BusinessDate = new DateOnly(2026, 1, 31), BaseCurrency = "TWD", TotalDebit = 25m, TotalCredit = 25m,
                Version = 1, CreatedAt = stamp, CreatedBy = 7 };
            db.Add(journal);
            await db.SaveChangesAsync(Ct);
            paymentJournalId = journal.Id;
        }
        var client = await LoginAsync(companyId, ["GL.JOURNAL.VIEW"]);
        using var page = await client.GetAsync(Journals + "?pageSize=200", Ct);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var items = (await page.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(documentNo, items.Single(x => x.GetProperty("id").GetInt64() == paymentJournalId)
            .GetProperty("sourceDocumentNo").GetString());
        Assert.Equal(JsonValueKind.Null, items.Single(x => x.GetProperty("id").GetInt64() == plainJournalId)
            .GetProperty("sourceDocumentNo").ValueKind);
        using var detail = await client.GetAsync($"{Journals}/{paymentJournalId}", Ct);
        Assert.Equal(documentNo, (await detail.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("header").GetProperty("sourceDocumentNo").GetString());
    }

    [Fact]
    public async Task ReadQueriesValidateBoundsAndReturnStableEmptyPages()
    {
        var companyId = await CompanyAsync();
        var (periodId, journalId) = await SeedAsync(companyId);
        var client = await LoginAsync(companyId, ["GL.PERIOD.VIEW", "GL.JOURNAL.VIEW"]);
        foreach (var path in new[]
        {
            Periods + "?page=0", Periods + "?pageSize=201", Periods + "?from=2026-02-01&to=2026-01-01",
            Periods + "?sort=unknown", Journals + "?periodId=0", Journals + "?sourceId=0",
            Journals + "?sourceModule=" + new string('X', 21), Journals + "?sort=unknown"
        })
        {
            using var response = await client.GetAsync(path, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        foreach (var path in new[] { Periods + "/0", Journals + "/0" })
        {
            using var response = await client.GetAsync(path, Ct);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        using var periodPage = await client.GetAsync(Periods + "?page=2&pageSize=1", Ct);
        Assert.Equal(HttpStatusCode.OK, periodPage.StatusCode);
        var periodResult = await periodPage.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(0, periodResult.GetProperty("items").GetArrayLength());
        Assert.True(periodResult.GetProperty("totalCount").GetInt64() >= 1);
        using var journalPage = await client.GetAsync(Journals + "?page=1&pageSize=200&sort=id", Ct);
        Assert.Equal(HttpStatusCode.OK, journalPage.StatusCode);
        var journalResult = await journalPage.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Contains(journalResult.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetInt64() == journalId);
        Assert.True(periodId > 0);
    }

    [Fact]
    public async Task SalesSourceReadShowsCommittedInvoiceCreditAndCompanyBoundary()
    {
        var companyId = await CompanyAsync();
        var (periodId, journalId) = await SeedAsync(companyId);
        var (invoiceId, creditId, sourceId) = await SeedSalesSourcesAsync(companyId, periodId, journalId);
        var owner = await LoginAsync(companyId, ["AR.SALES_SOURCE.VIEW"]);
        using var list = await owner.GetAsync($"/api/v1/ar/sales-sources?customerId=77&sourceType=Invoice&from=2026-01-01&to=2026-01-31", Ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(1, page.GetProperty("totalCount").GetInt64());
        Assert.Equal(invoiceId, page.GetProperty("items")[0].GetProperty("id").GetInt64());
        Assert.Equal(70m, page.GetProperty("items")[0].GetProperty("openBaseAmount").GetDecimal());
        // 介面 5.26 顯示單號與客戶代碼・名稱；SD／MD 沒有這張發票與客戶時為 null，畫面不以 ID 代替。
        Assert.Equal(JsonValueKind.Null, page.GetProperty("items")[0].GetProperty("sourceDocumentNo").ValueKind);
        Assert.Equal(JsonValueKind.Null, page.GetProperty("items")[0].GetProperty("customerCode").ValueKind);
        using var detail = await owner.GetAsync($"/api/v1/ar/sales-sources/by-key/Invoice/{sourceId}", Ct);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var body = await detail.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(invoiceId, body.GetProperty("source").GetProperty("id").GetInt64());
        Assert.Equal(1, body.GetProperty("allocations").GetArrayLength());
        Assert.Equal(30m, body.GetProperty("allocations")[0].GetProperty("baseGrossAmount").GetDecimal());
        using var credit = await owner.GetAsync($"/api/v1/ar/sales-sources/{creditId}", Ct);
        Assert.Equal(HttpStatusCode.OK, credit.StatusCode);
        var creditBody = await credit.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Return", creditBody.GetProperty("source").GetProperty("sourceType").GetString());
        Assert.Equal(1, creditBody.GetProperty("allocations").GetArrayLength());
        Assert.Equal(sourceId, creditBody.GetProperty("allocations")[0].GetProperty("originalSourceId").GetInt64());
        using var missing = await owner.GetAsync($"/api/v1/ar/sales-sources/by-key/Invoice/{sourceId + 99}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var invalid = await owner.GetAsync("/api/v1/ar/sales-sources?customerId=0", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        foreach (var query in new[] { "page=0", "pageSize=201", "sort=unknown",
            "from=2026-02-01&to=2026-01-01", "sourceType=Unknown" })
        {
            using var bad = await owner.GetAsync("/api/v1/ar/sales-sources?" + query, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
        using var empty = await owner.GetAsync("/api/v1/ar/sales-sources?customerId=88", Ct);
        Assert.Equal(0, (await empty.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        var foreign = await LoginAsync(await CompanyAsync(), ["AR.SALES_SOURCE.VIEW"]);
        using var hidden = await foreign.GetAsync($"/api/v1/ar/sales-sources/{invoiceId}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var hiddenList = await foreign.GetAsync("/api/v1/ar/sales-sources", Ct);
        Assert.Equal(0, (await hiddenList.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        var selfScope = await LoginAsync(companyId, ["AR.SALES_SOURCE.VIEW"], DataScope.Self);
        using var scoped = await selfScope.GetAsync($"/api/v1/ar/sales-sources/{invoiceId}", Ct);
        Assert.Equal(HttpStatusCode.OK, scoped.StatusCode);
        var denied = await LoginAsync(companyId, ["AR.CREDIT.VIEW"]);
        using var forbidden = await denied.GetAsync("/api/v1/ar/sales-sources", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    private async Task<(long InvoiceId, long CreditId, long SourceId)> SeedSalesSourcesAsync(long companyId,
        long periodId, long journalId)
    {
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CustomerCreditDbModel(), new SalesSourceDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()],
            new FixedCompany(companyId));
        var stamp = new DateTime(2026, 1, 31);
        db.Add(new CreditKey { CompanyId = companyId, CustomerId = 77, CreatedAt = stamp, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(Ct);
        var glKey = new GlSourceKey { CompanyId = companyId, SourceModule = "FI", SourceType = "TEST",
            SourceId = 9002, SourceVersion = 1, Fingerprint = new string('B', 64),
            Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.Add(glKey);
        await db.SaveChangesAsync(Ct);
        var creditJournal = new GlJournal { CompanyId = companyId, PeriodId = periodId, SourceKeyId = glKey.Id,
            BusinessDate = new DateOnly(2026, 1, 31), BaseCurrency = "TWD", TotalDebit = 30m,
            TotalCredit = 30m, Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.Add(creditJournal);
        await db.SaveChangesAsync(Ct);
        var sourceId = Random.Shared.NextInt64(9000000, 10000000);
        var invoice = new SalesSource { CompanyId = companyId, CustomerId = 77, SourceType = SalesSourceType.Invoice,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = "test-invoice", GlJournalId = journalId,
            BusinessDate = new DateOnly(2026, 1, 31), Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m,
            NetAmount = 100m, GrossAmount = 100m, BaseNetAmount = 100m, BaseGrossAmount = 100m,
            Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        var credit = new SalesSource { CompanyId = companyId, CustomerId = 77, SourceType = SalesSourceType.Return,
            SourceId = sourceId + 1, SourceVersion = 1, Fingerprint = "test-credit", GlJournalId = creditJournal.Id,
            BusinessDate = new DateOnly(2026, 1, 31), Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m,
            NetAmount = 30m, GrossAmount = 30m, BaseNetAmount = 30m, BaseGrossAmount = 30m,
            Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.AddRange(invoice, credit);
        await db.SaveChangesAsync(Ct);
        var receivable = new PostedReceivable { CompanyId = companyId, CustomerId = 77, SourceType = "Invoice",
            SourceId = sourceId, BaseCurrency = "TWD", OriginalBaseAmount = 100m, OpenBaseAmount = 70m,
            PostingDate = new DateOnly(2026, 1, 31), Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.Add(receivable);
        await db.SaveChangesAsync(Ct);
        db.Add(new CreditAllocation { CompanyId = companyId, CreditSourceId = credit.Id, ReceivableId = receivable.Id,
            InvoiceLineId = sourceId + 10, Quantity = 1m, NetAmount = 30m, GrossAmount = 30m,
            BaseNetAmount = 30m, BaseGrossAmount = 30m, Version = 1, CreatedAt = stamp, CreatedBy = 7 });
        await db.SaveChangesAsync(Ct);
        return (invoice.Id, credit.Id, sourceId);
    }

    /// <summary>FI-PUR-READ-001（WU-FI-003c1，ADR-239）：篩選、排序、明細金額成分、永久來源鍵與應付未付。</summary>
    [Fact]
    public async Task PurchaseSourceReadShowsSavedComponentsPayableAndFilters()
    {
        var companyId = await CompanyAsync();
        var (periodId, journalId) = await SeedAsync(companyId);
        var seeded = await SeedPurchaseSourcesAsync(companyId, periodId, journalId);
        var owner = await LoginAsync(companyId, ["AP.PURCHASE_SOURCE.VIEW"]);

        var all = await PageAsync(owner, "");
        Assert.Equal(3, all.GetProperty("totalCount").GetInt64());
        Assert.Equal([seeded.Settled, seeded.Orphan, seeded.Open], Ids(all));
        Assert.Equal([seeded.Open, seeded.Orphan, seeded.Settled], Ids(await PageAsync(owner, "?sort=businessDate")));
        Assert.Equal([seeded.Orphan, seeded.Settled, seeded.Open], Ids(await PageAsync(owner, "?sort=-id")));
        Assert.Equal([seeded.Open], Ids(await PageAsync(owner, "?supplierId=55")));
        Assert.Equal([seeded.Open], Ids(await PageAsync(owner, $"?sourceId={seeded.OpenSourceId}")));
        Assert.Equal([seeded.Open], Ids(await PageAsync(owner, "?openOnly=true")));
        Assert.Equal([seeded.Settled, seeded.Orphan], Ids(await PageAsync(owner, "?from=2026-01-16&to=2026-01-31")));
        Assert.Empty(Ids(await PageAsync(owner, "?from=2026-02-01")));
        var paged = await PageAsync(owner, "?page=2&pageSize=2");
        Assert.Equal(3, paged.GetProperty("totalCount").GetInt64());
        Assert.Equal([seeded.Open], Ids(paged));

        var row = (await PageAsync(owner, "?supplierId=55")).GetProperty("items")[0];
        Assert.Equal("PurchaseInvoice", row.GetProperty("sourceType").GetString());
        Assert.Equal(seeded.OpenSourceId, row.GetProperty("sourceId").GetInt64());
        Assert.Equal("USD", row.GetProperty("currency").GetString());
        Assert.Equal(12.6m, row.GetProperty("grossAmount").GetDecimal());
        Assert.Equal(396.9m, row.GetProperty("baseGrossAmount").GetDecimal());
        Assert.Equal(journalId, row.GetProperty("glJournalId").GetInt64());
        Assert.Equal(5.6m, row.GetProperty("openAmount").GetDecimal());
        Assert.Equal(176.4m, row.GetProperty("openBaseAmount").GetDecimal());
        // 介面 5.28 顯示供應商代碼・名稱；MD 沒有此供應商時為 null，畫面顯示破折號而不是 ID。
        Assert.Equal(JsonValueKind.Null, row.GetProperty("supplierCode").ValueKind);
        var orphanRow = (await PageAsync(owner, "?supplierId=57")).GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, orphanRow.GetProperty("payableId").ValueKind);

        using var detail = await owner.GetAsync($"{PurchaseSources}/by-key/PurchaseInvoice/{seeded.OpenSourceId}", Ct);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var body = await detail.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(seeded.Open, body.GetProperty("source").GetProperty("id").GetInt64());
        Assert.Equal(12m, body.GetProperty("netAmount").GetDecimal());
        Assert.Equal(0.6m, body.GetProperty("taxAmount").GetDecimal());
        Assert.Equal(378m, body.GetProperty("baseNetAmount").GetDecimal());
        Assert.Equal(18.9m, body.GetProperty("baseTaxAmount").GetDecimal());
        Assert.Equal(31.5m, body.GetProperty("exchangeRate").GetDecimal());
        Assert.Equal(3, body.GetProperty("source").GetProperty("sourceVersion").GetInt32());
        var payable = body.GetProperty("payable");
        Assert.Equal(seeded.OpenPayable, payable.GetProperty("id").GetInt64());
        Assert.Equal("2026-01-15", payable.GetProperty("postingDate").GetString());
        Assert.Equal(12.6m, payable.GetProperty("originalAmount").GetDecimal());
        Assert.Equal(5.6m, payable.GetProperty("openAmount").GetDecimal());
        Assert.Equal(396.9m, payable.GetProperty("originalBaseAmount").GetDecimal());
        Assert.Equal(176.4m, payable.GetProperty("openBaseAmount").GetDecimal());

        using var settled = await owner.GetAsync($"{PurchaseSources}/{seeded.Settled}", Ct);
        Assert.Equal(HttpStatusCode.OK, settled.StatusCode);
        var settledBody = await settled.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(0m, settledBody.GetProperty("payable").GetProperty("openBaseAmount").GetDecimal());
        Assert.Equal(0m, settledBody.GetProperty("taxAmount").GetDecimal());

        using var orphan = await owner.GetAsync($"{PurchaseSources}/{seeded.Orphan}", Ct);
        Assert.Equal(HttpStatusCode.InternalServerError, orphan.StatusCode);
        var orphanBody = await orphan.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("FI.PURCHASE_SOURCE.INCONSISTENT_STATE", orphanBody.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrEmpty(orphanBody.GetProperty("traceId").GetString()));
    }

    /// <summary>FI-PUR-READ-002（WU-FI-003c1）：400 驗證、404 不存在／他公司、403 缺權限、自身資料範圍仍可讀全公司。</summary>
    [Fact]
    public async Task PurchaseSourceReadRejectsInvalidQueryAndEnforcesCompanyBoundary()
    {
        var companyId = await CompanyAsync();
        var (periodId, journalId) = await SeedAsync(companyId);
        var seeded = await SeedPurchaseSourcesAsync(companyId, periodId, journalId);
        var owner = await LoginAsync(companyId, ["AP.PURCHASE_SOURCE.VIEW"]);
        foreach (var query in new[] { "page=0", "pageSize=201", "sort=unknown", "sort=id,businessDate",
            "supplierId=0", "sourceId=-1", "from=2026-02-01&to=2026-01-01", "keyword=PI", "openOnly=maybe" })
        {
            using var bad = await owner.GetAsync($"{PurchaseSources}?{query}", Ct);
            Assert.True(HttpStatusCode.BadRequest == bad.StatusCode, query);
        }
        foreach (var path in new[] { "/by-key/Unknown/1", "/by-key/PurchaseInvoice/0" })
        {
            using var bad = await owner.GetAsync(PurchaseSources + path, Ct);
            Assert.True(HttpStatusCode.BadRequest == bad.StatusCode, path);
        }
        foreach (var path in new[] { $"/{seeded.Open + 1000}", $"/by-key/PurchaseInvoice/{seeded.OpenSourceId + 99}" })
        {
            using var missing = await owner.GetAsync(PurchaseSources + path, Ct);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal("FI.PURCHASE_SOURCE.NOT_FOUND",
                (await missing.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errorCode").GetString());
        }

        var foreign = await LoginAsync(await CompanyAsync(), ["AP.PURCHASE_SOURCE.VIEW"]);
        foreach (var path in new[] { $"/{seeded.Open}", $"/by-key/PurchaseInvoice/{seeded.OpenSourceId}" })
        {
            using var hidden = await foreign.GetAsync(PurchaseSources + path, Ct);
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        }
        Assert.Equal(0, (await PageAsync(foreign, "")).GetProperty("totalCount").GetInt64());

        var selfScope = await LoginAsync(companyId, ["AP.PURCHASE_SOURCE.VIEW"], DataScope.Self);
        using var scoped = await selfScope.GetAsync($"{PurchaseSources}/{seeded.Open}", Ct);
        Assert.Equal(HttpStatusCode.OK, scoped.StatusCode);

        var denied = await LoginAsync(companyId, ["AR.SALES_SOURCE.VIEW", "GL.JOURNAL.VIEW"]);
        foreach (var path in new[] { "", $"/{seeded.Open}", $"/by-key/PurchaseInvoice/{seeded.OpenSourceId}" })
        {
            using var forbidden = await denied.GetAsync(PurchaseSources + path, Ct);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
    }

    private static async Task<JsonElement> PageAsync(HttpClient client, string query)
    {
        using var response = await client.GetAsync(PurchaseSources + query, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static long[] Ids(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64())];

    private sealed record PurchaseSeed(long Open, long OpenSourceId, long OpenPayable, long Settled, long Orphan);

    /// <summary>三筆來源：供應商 55 USD 部分付款、56 TWD 已結清、57 缺應付（不一致狀態）。</summary>
    private async Task<PurchaseSeed> SeedPurchaseSourcesAsync(long companyId, long periodId, long journalId)
    {
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new PurchaseSourceDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(companyId));
        var stamp = new DateTime(2026, 1, 31);
        async Task<long> JournalAsync(int key, decimal total)
        {
            var glKey = new GlSourceKey { CompanyId = companyId, SourceModule = "FI", SourceType = "TEST",
                SourceId = key, SourceVersion = 1, Fingerprint = new string('C', 64),
                Version = 1, CreatedAt = stamp, CreatedBy = 7 };
            db.Add(glKey);
            await db.SaveChangesAsync(Ct);
            var journal = new GlJournal { CompanyId = companyId, PeriodId = periodId, SourceKeyId = glKey.Id,
                BusinessDate = new DateOnly(2026, 1, 31), BaseCurrency = "TWD", TotalDebit = total,
                TotalCredit = total, Version = 1, CreatedAt = stamp, CreatedBy = 7 };
            db.Add(journal);
            await db.SaveChangesAsync(Ct);
            return journal.Id;
        }
        var baseId = Random.Shared.NextInt64(9000000, 10000000);
        PurchaseSource Source(long supplier, long sourceId, long journal, DateOnly date, string currency,
            decimal rate, decimal net, decimal tax, decimal baseNet, decimal baseTax) =>
            new() { CompanyId = companyId, SupplierId = supplier, SourceType = PurchaseSourceType.PurchaseInvoice,
                SourceId = sourceId, SourceVersion = 3, Fingerprint = "test-purchase", GlJournalId = journal,
                BusinessDate = date, Currency = currency, BaseCurrency = "TWD", ExchangeRate = rate,
                NetAmount = net, TaxAmount = tax, GrossAmount = net + tax, BaseNetAmount = baseNet,
                BaseTaxAmount = baseTax, BaseGrossAmount = baseNet + baseTax,
                Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        var open = Source(55, baseId, journalId, new DateOnly(2026, 1, 15), "USD", 31.5m, 12m, 0.6m, 378m, 18.9m);
        var settled = Source(56, baseId + 1, await JournalAsync(9101, 50m), new DateOnly(2026, 1, 31), "TWD", 1m,
            50m, 0m, 50m, 0m);
        var orphan = Source(57, baseId + 2, await JournalAsync(9102, 20m), new DateOnly(2026, 1, 20), "TWD", 1m,
            20m, 0m, 20m, 0m);
        db.Add(open);
        await db.SaveChangesAsync(Ct);
        db.Add(settled);
        await db.SaveChangesAsync(Ct);
        db.Add(orphan);
        await db.SaveChangesAsync(Ct);
        var openPayable = new PostedPayable { CompanyId = companyId, SupplierId = 55, PurchaseSourceId = open.Id,
            PostingDate = open.BusinessDate, Currency = "USD", BaseCurrency = "TWD", OriginalAmount = 12.6m,
            OpenAmount = 5.6m, OriginalBaseAmount = 396.9m, OpenBaseAmount = 176.4m,
            Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.AddRange(openPayable, new PostedPayable { CompanyId = companyId, SupplierId = 56,
            PurchaseSourceId = settled.Id, PostingDate = settled.BusinessDate, Currency = "TWD", BaseCurrency = "TWD",
            OriginalAmount = 50m, OpenAmount = 0m, OriginalBaseAmount = 50m, OpenBaseAmount = 0m,
            Version = 1, CreatedAt = stamp, CreatedBy = 7 });
        await db.SaveChangesAsync(Ct);
        return new PurchaseSeed(open.Id, open.SourceId, openPayable.Id, settled.Id, orphan.Id);
    }

    private async Task<long> CompanyAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var company = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
            "GL" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "GL read test", Ct);
        return company.Id;
    }

    private async Task<(long, long)> SeedAsync(long companyId)
    {
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(companyId));
        var stamp = new DateTime(2026, 1, 31);
        var period = new GlPeriod { CompanyId = companyId, StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31), Status = GlPeriodStatus.Closed,
            Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.Add(period);
        await db.SaveChangesAsync(Ct);
        var source = new GlSourceKey { CompanyId = companyId, SourceModule = "FI", SourceType = "TEST",
            SourceId = 9001, SourceVersion = 1, Fingerprint = new string('A', 64),
            Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.Add(source);
        await db.SaveChangesAsync(Ct);
        var journal = new GlJournal { CompanyId = companyId, PeriodId = period.Id, SourceKeyId = source.Id,
            BusinessDate = new DateOnly(2026, 1, 31), BaseCurrency = "TWD", TotalDebit = 25m,
            TotalCredit = 25m, Version = 1, CreatedAt = stamp, CreatedBy = 7 };
        db.Add(journal);
        await db.SaveChangesAsync(Ct);
        db.AddRange(
            new GlJournalLine { CompanyId = companyId, JournalId = journal.Id, Sequence = 1,
                AccountId = 101, AccountCode = "1000", AccountName = "Saved cash account",
                AccountVersion = 1, MappingVersion = 1, Debit = 25m, Credit = 0,
                Version = 1, CreatedAt = stamp, CreatedBy = 7 },
            new GlJournalLine { CompanyId = companyId, JournalId = journal.Id, Sequence = 2,
                AccountId = 102, AccountCode = "2000", AccountName = "Saved payable account",
                AccountVersion = 1, MappingVersion = 1, Debit = 0, Credit = 25m,
                Version = 1, CreatedAt = stamp, CreatedBy = 7 });
        await db.SaveChangesAsync(Ct);
        return (period.Id, journal.Id);
    }

    private async Task<HttpClient> LoginAsync(long companyId, string[] permissions, DataScope dataScope = DataScope.Company)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var role = await services.GetRequiredService<RoleService>().CreateAsync(
            new RoleInput("G" + Guid.NewGuid().ToString("N")[..12], "GL role", null,
                dataScope, false, permissions), Ct);
        var username = "gl" + Guid.NewGuid().ToString("N")[..20];
        var user = await services.GetRequiredService<SystemUserService>().CreateAsync(username, Password, Ct);
        await services.GetRequiredService<RoleService>().AssignAsync(user.Id, companyId,
            new UserCompanyAssignment(null, null, true, true, [role.Id]), Ct);
        var challenge = await services.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var client = factory.CreateClient();
        clients.Add(client);
        using var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
        client.DefaultRequestHeaders.Add("X-Company-Id", companyId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return client;
    }

    private sealed class ApiFactory(TestDatabase database) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
        }
    }
}
