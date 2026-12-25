using System.Globalization;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Application;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Modules.System.Infrastructure;
using MyERP.Shared.Infrastructure.Auditing;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.IntegrationTests;

public sealed class SalesOrderTrackingReportHttpTests(TestDatabase database) : IAsyncLifetime
{
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Route = "/api/v1/sal/reports/order-tracking";
    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }
    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task BI_SD_FACADE_001_RequiresBothPermissionsAndPreservesOwnerContinuation()
    {
        const string biRoute = "/api/v1/bi/reports/sales-order-tracking";
        var company = await NewCompanyAsync();
        var foreign = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (bothId, bothToken) = await CreateUserAsync(http);
        var (biId, biToken) = await CreateUserAsync(http);
        var (ownerId, ownerToken) = await CreateUserAsync(http);
        await GrantAsync(bothId, company, DataScope.Company, "BI.SALES_REPORT.VIEW", "SAL.REPORT.VIEW");
        await GrantAsync(biId, company, DataScope.Company, "BI.SALES_REPORT.VIEW");
        await GrantAsync(ownerId, company, DataScope.Company, "SAL.REPORT.VIEW");

        async Task<long> AddAsync()
        {
            await using var db = Context(company);
            var order = new SalesOrder { CompanyId = company,
                DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16], CustomerId = 1,
                CustomerCode = "C1", CustomerName = "Customer", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, OwnerUserId = bothId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            var line = new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1,
                ItemId = 1, ItemCode = "SKU1", ItemName = "Widget", Quantity = 2m,
                TaxRateId = 1, UnitPrice = 1m, OriginalNet = 2m, OriginalGross = 2m,
                BaseNet = 2m, BaseGross = 2m };
            db.Add(line);
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            return line.Id;
        }
        var firstId = await AddAsync();
        var secondId = await AddAsync();
        var query = "?from=2028-02-29&through=2028-02-29&pageSize=1";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(biRoute + query, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, biRoute + query, biToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, biRoute + query, ownerToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, biRoute + query, bothToken, foreign)).StatusCode);

        var first = await (await SendAsync(http, biRoute + query, bothToken, company))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, first.GetProperty("totalCount").GetInt64());
        Assert.Equal(firstId, Assert.Single(first.GetProperty("items").EnumerateArray())
            .GetProperty("lineId").GetInt64());
        var cursor = first.GetProperty("nextToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(cursor));
        await AddAsync();
        var page2 = await (await SendAsync(http, biRoute + query + "&continuationToken=" +
            Uri.EscapeDataString(cursor), bothToken, company)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, page2.GetProperty("totalCount").GetInt64());
        Assert.Equal(secondId, Assert.Single(page2.GetProperty("items").EnumerateArray())
            .GetProperty("lineId").GetInt64());
        Assert.Equal(3, (await (await SendAsync(http, biRoute + query, bothToken, company))
            .Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, biRoute + query +
            "&itemId=2&continuationToken=" + Uri.EscapeDataString(cursor), bothToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, biRoute + query +
            "&sort=orderId", bothToken, company)).StatusCode);
        await GrantAsync(bothId, company, DataScope.Self, "BI.SALES_REPORT.VIEW", "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, biRoute + query +
            "&continuationToken=" + Uri.EscapeDataString(cursor), bothToken, company)).StatusCode);
    }

    /// <summary>
    /// WU-BI-002c5（ADR-266）：BI 銷售明細／依產品／依客戶三路由要求 BI.SALES_REPORT.VIEW＋SAL.REPORT.VIEW，
    /// 只委派 SD owner；明細按 SD 保存集合分頁與續頁。匯總受次序 6 既有 currency GROUP BY 缺陷影響，
    /// 這裏只斷言 BI 與 SD 直連回應狀態一致（委派而非自行計算），修正後由 BI_SD_MOVE_001 驗證內容。
    /// </summary>
    [Fact]
    public async Task BI_SD_FACADE_002_MovementViewsRequireBothPermissionsAndDelegateToSd()
    {
        var company = await NewCompanyAsync();
        var foreign = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (bothId, bothToken) = await CreateUserAsync(http);
        var (biId, biToken) = await CreateUserAsync(http);
        var (ownerId, ownerToken) = await CreateUserAsync(http);
        await GrantAsync(bothId, company, DataScope.Company, "BI.SALES_REPORT.VIEW", "SAL.REPORT.VIEW");
        await GrantAsync(biId, company, DataScope.Company, "BI.SALES_REPORT.VIEW");
        await GrantAsync(ownerId, company, DataScope.Company, "SAL.REPORT.VIEW");
        var lineIds = new List<long>();
        await using (var db = Context(company))
        {
            for (var i = 0; i < 2; i++)
            {
                var order = new SalesOrder { CompanyId = company,
                    DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16], CustomerId = 83,
                    CustomerCode = "C83", CustomerName = "Saved client", BusinessDate = new DateOnly(2028, 2, 29),
                    CurrencyCode = "USD", BaseCurrencyCode = "TWD", ExchangeRate = 31m, OwnerUserId = bothId };
                db.Add(order);
                await db.SaveChangesAsync(Ct);
                var line = new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1, ItemId = 71,
                    ItemCode = "I71", ItemName = "Saved item", Quantity = 3m, UnitPrice = 10m, TaxRateId = 1,
                    OriginalNet = 30m, OriginalTax = 3m, OriginalGross = 33m,
                    BaseNet = 930m, BaseTax = 93m, BaseGross = 1023m };
                db.Add(line);
                await db.SaveChangesAsync(Ct);
                order.Status = SalesOrderStatus.Approved;
                await db.SaveChangesAsync(Ct);
                lineIds.Add(line.Id);
            }
        }
        const string query = "?from=2028-02-29&through=2028-02-29&pageSize=1";
        var routes = new Dictionary<string, string>
        {
            ["sales-detail"] = "sales-detail", ["sales-by-product"] = "summary-by-product",
            ["sales-by-client"] = "summary-by-client"
        };
        foreach (var (biRoute, sdRoute) in routes)
        {
            var path = $"/api/v1/bi/reports/{biRoute}{query}";
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, biToken, company)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, ownerToken, company)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, bothToken, foreign)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await SendAsync(http, path + "&sort=itemId", bothToken, company)).StatusCode);
            var sd = await SendAsync(http, $"/api/v1/sal/reports/{sdRoute}{query}", bothToken, company);
            var bi = await SendAsync(http, path, bothToken, company);
            Assert.Equal(sd.StatusCode, bi.StatusCode);
        }

        var detailPath = "/api/v1/bi/reports/sales-detail" + query;
        var first = await SendAsync(http, detailPath, bothToken, company);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var page1 = await first.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, page1.GetProperty("totalCount").GetInt64());
        var row = Assert.Single(page1.GetProperty("items").EnumerateArray());
        Assert.Equal(lineIds[0], row.GetProperty("lineId").GetInt64());
        Assert.Equal(33m, row.GetProperty("originalGross").GetDecimal());
        Assert.Equal(66m, Assert.Single(page1.GetProperty("totals").GetProperty("currencies").EnumerateArray())
            .GetProperty("orderedGross").GetDecimal());
        var cursor = page1.GetProperty("nextToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(cursor));
        var page2 = await (await SendAsync(http, detailPath + "&continuationToken=" + Uri.EscapeDataString(cursor),
            bothToken, company)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(lineIds[1], Assert.Single(page2.GetProperty("items").EnumerateArray())
            .GetProperty("lineId").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, detailPath + "&itemId=2&continuationToken=" +
            Uri.EscapeDataString(cursor), bothToken, company)).StatusCode);
    }

    /// <summary>
    /// BI-SD-EXP-009（WU-BI-002c6b，ADR-268）：銷售明細匯出以畫面 sourceSetToken 逐頁讀完同一 SD 保存集合，
    /// 檢視後才提交的訂單不入檔；需 BI EXPORT。BI-SD-EXP-012 驗依商品／客戶匯總真實 SQL 與 CSV。
    /// </summary>
    [Fact]
    public async Task BI_SD_EXP_009_DetailExportWritesTheViewedSourceSetWithBiExportGrant()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (fullId, fullToken) = await CreateUserAsync(http);
        var (viewId, viewToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        foreach (var (user, extra) in new[] { (fullId, true), (viewId, false), (otherId, true) })
            await GrantAsync(user, company, DataScope.Company,
                extra ? ["SAL.REPORT.VIEW", "BI.SALES_REPORT.VIEW", "BI.SALES_REPORT.EXPORT"]
                    : ["SAL.REPORT.VIEW", "BI.SALES_REPORT.VIEW"]);
        var day = new DateOnly(2028, 2, 29);
        async Task<long> OrderAsync(string currency, decimal net)
        {
            await using var db = Context(company);
            var order = new SalesOrder { CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 83, CustomerCode = "C83", CustomerName = "=Saved client", BusinessDate = day,
                CurrencyCode = currency, BaseCurrencyCode = "TWD", ExchangeRate = 31m, OwnerUserId = fullId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            db.Add(new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1, ItemId = 71,
                ItemCode = "I71", ItemName = "Saved item", Quantity = 3m, UnitPrice = net / 3m, TaxRateId = 1,
                OriginalNet = net, OriginalTax = net / 10m, OriginalGross = net * 1.1m,
                BaseNet = net * 31m, BaseTax = net * 3.1m, BaseGross = net * 34.1m });
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            return order.Id;
        }
        var usdOrder = await OrderAsync("USD", 30m);
        await OrderAsync("EUR", 40m);
        const string range = "from=2028-02-29&through=2028-02-29&pageSize=1";
        var viewed = await SendAsync(http, $"/api/v1/bi/reports/sales-detail?{range}", fullToken, company);
        Assert.Equal(HttpStatusCode.OK, viewed.StatusCode);
        var set = Uri.EscapeDataString((await viewed.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("sourceSetToken").GetString()!);
        await OrderAsync("USD", 50m);
        var before = await SavedVersionsAsync(company, usdOrder);

        var export = $"/api/v1/bi/reports/sales-detail/export?{range}&sourceSetToken={set}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(export, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, export, viewToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"/api/v1/bi/reports/sales-detail/export?{range}", fullToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, export, otherToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"/api/v1/bi/reports/sales-detail/export?from=2028-02-29&through=2028-02-29&pageSize=2&sourceSetToken={set}",
            fullToken, company)).StatusCode);

        var request = new HttpRequestMessage(HttpMethod.Get, export);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", fullToken);
        request.Headers.Add("X-Company-Id", company.ToString(CultureInfo.InvariantCulture));
        request.Headers.AcceptLanguage.ParseAdd("en");
        var response = await http.SendAsync(request, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("en", Assert.Single(response.Content.Headers.ContentLanguage));
        Assert.Equal("2", Assert.Single(response.Headers.GetValues("X-Export-Row-Count")));
        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = System.Text.Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        // header + the two viewed order lines (the later order is absent) + ordered/returned/invoiced per currency
        Assert.Equal(1 + 2 + 2 * 3, lines.Length);
        Assert.All(lines[1..3], l => Assert.StartsWith("Sales order,", l));
        Assert.All(lines[1..3], l => Assert.Contains(",'=Saved client,", l));
        var usdOrdered = lines[3..].Select(l => l.Split(',')).Single(c => c[0] == "Ordered total" && c[10] == "USD");
        Assert.Equal(33m, decimal.Parse(usdOrdered[13], CultureInfo.InvariantCulture));
        var eurOrdered = lines[3..].Select(l => l.Split(',')).Single(c => c[0] == "Ordered total" && c[10] == "EUR");
        Assert.Equal(44m, decimal.Parse(eurOrdered[13], CultureInfo.InvariantCulture));
        var chinese = await (await SendAsync(http, export, fullToken, company)).Content.ReadAsStringAsync(Ct);
        Assert.StartsWith("來源類型,", chinese.TrimStart('﻿'));
        Assert.Contains("訂購合計", chinese);
        Assert.Equal(before, await SavedVersionsAsync(company, usdOrder));

        // BI-SD-EXP-012: both summaries must export the original frozen two-currency set.
        foreach (var (biRoute, sdRoute) in new[] { ("sales-by-product", "summary-by-product"),
                     ("sales-by-client", "summary-by-client") })
        {
            var sd = await SendAsync(http, $"/api/v1/sal/reports/{sdRoute}?{range}&sourceSetToken={set}", fullToken,
                company);
            var bi = await SendAsync(http, $"/api/v1/bi/reports/{biRoute}/export?{range}&sourceSetToken={set}",
                fullToken, company);
            Assert.Equal(HttpStatusCode.OK, sd.StatusCode);
            Assert.Equal(HttpStatusCode.OK, bi.StatusCode);
            Assert.Equal("2", Assert.Single(bi.Headers.GetValues("X-Export-Row-Count")));
            var summary = System.Text.Encoding.UTF8.GetString((await bi.Content.ReadAsByteArrayAsync(Ct))[3..])
                .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(5, summary.Length); // header, two groups, two currency totals
            var data = summary[1..3].Select(line => line.Split(',')).ToArray();
            Assert.Equal("EUR,USD", string.Join(',', data.Select(columns => columns[2])));
            Assert.Equal(44m, decimal.Parse(data[0][^7], CultureInfo.InvariantCulture));
            Assert.Equal(33m, decimal.Parse(data[1][^7], CultureInfo.InvariantCulture));
            Assert.DoesNotContain(summary, line => line.Contains("55", StringComparison.Ordinal));
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http,
                $"/api/v1/bi/reports/{biRoute}/export?{range}&sourceSetToken={set}", viewToken, company)).StatusCode);
        }
    }

    [Fact]
    public async Task BI_SD_FREEZE_008_ContinuationKeepsSnapshotAndRejectsChangedBinding()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (actor, bearer) = await CreateUserAsync(http);
        await GrantAsync(actor, company, DataScope.Company, "SAL.REPORT.VIEW");
        async Task<long> AddAsync(string code)
        {
            await using var db = Context(company);
            var order = new SalesOrder { CompanyId = company, DocumentNo = code,
                CustomerId = 1, CustomerCode = "C1", CustomerName = "Customer",
                BusinessDate = new DateOnly(2028, 2, 29), CurrencyCode = "TWD",
                BaseCurrencyCode = "TWD", ExchangeRate = 1m, OwnerUserId = actor };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            var line = new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1,
                ItemId = 1, ItemCode = "SKU1", ItemName = "Widget", Quantity = 2m,
                TaxRateId = 1, UnitPrice = 1m, OriginalNet = 2m, OriginalGross = 2m,
                BaseNet = 2m, BaseGross = 2m };
            db.Add(line);
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            return line.Id;
        }
        var firstId = await AddAsync("SO-" + Guid.NewGuid().ToString("N")[..16]);
        var secondId = await AddAsync("SO-" + Guid.NewGuid().ToString("N")[..16]);
        var path = Route + "?from=2028-02-29&through=2028-02-29&pageSize=1";
        var first = await (await SendAsync(http, path, bearer, company)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, first.GetProperty("totalCount").GetInt64());
        Assert.Equal(firstId, Assert.Single(first.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        var cursor = first.GetProperty("nextToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(cursor));
        var (otherActor, otherBearer) = await CreateUserAsync(http);
        await GrantAsync(otherActor, company, DataScope.Company, "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            path + "&continuationToken=" + Uri.EscapeDataString(cursor!), otherBearer, company)).StatusCode);
        await AddAsync("SO-" + Guid.NewGuid().ToString("N")[..16]);
        var continued = await (await SendAsync(http, path + "&continuationToken=" + Uri.EscapeDataString(cursor!),
            bearer, company)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, continued.GetProperty("totalCount").GetInt64());
        Assert.Equal(secondId, Assert.Single(continued.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        Assert.Equal(JsonValueKind.Null, continued.GetProperty("nextToken").ValueKind);
        await GrantAsync(actor, company, DataScope.Self, "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            path + "&continuationToken=" + Uri.EscapeDataString(cursor!), bearer, company)).StatusCode);
        var fresh = await (await SendAsync(http, path, bearer, company)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(3, fresh.GetProperty("totalCount").GetInt64());
        var freshCursor = fresh.GetProperty("nextToken").GetString()!;
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            path + "&itemId=1&continuationToken=" + Uri.EscapeDataString(cursor!), bearer, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            path + "&continuationToken=" + Uri.EscapeDataString(cursor![..^1] + (cursor[^1] == 'A' ? 'B' : 'A')),
            bearer, company)).StatusCode);
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.sal_report_manifest SET expires_at = '2020-01-01' WHERE company_id = {company}", Ct);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(http,
            path + "&continuationToken=" + Uri.EscapeDataString(freshCursor), bearer, company)).StatusCode);
    }

    [Fact]
    public async Task BI_SD_FREEZE_014_DetailAndSummariesShareCommittedSourceSet()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (actor, bearer) = await CreateUserAsync(http);
        await GrantAsync(actor, company, DataScope.Company, "SAL.REPORT.VIEW");
        async Task<long> AddAsync(string currency, long item)
        {
            await using var db = Context(company);
            var order = new SalesOrder { CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 1, CustomerCode = "C1", CustomerName = "Customer", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = currency, BaseCurrencyCode = currency, ExchangeRate = 1m, OwnerUserId = actor };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            var line = new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1,
                ItemId = item, ItemCode = "SKU" + item, ItemName = "Widget", Quantity = 2m,
                TaxRateId = 1, UnitPrice = 1m, OriginalNet = 2m, OriginalGross = 2m,
                BaseNet = 2m, BaseGross = 2m };
            db.Add(line);
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            return line.Id;
        }
        var firstId = await AddAsync("TWD", 1);
        var secondId = await AddAsync("USD", 2);
        var path = "?from=2028-02-29&through=2028-02-29&pageSize=1";
        async Task<JsonElement> ReadAsync(string route, string suffix = "")
        {
            var response = await SendAsync(http, "/api/v1/sal/reports/" + route + path + suffix, bearer, company);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        }
        var detail = await ReadAsync("sales-detail");
        Assert.Equal(2, detail.GetProperty("totalCount").GetInt64());
        Assert.Equal(firstId, Assert.Single(detail.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        var source = detail.GetProperty("sourceSetToken").GetString()!;
        var next = detail.GetProperty("nextToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(source));
        Assert.False(string.IsNullOrWhiteSpace(next));
        var foreignCompany = await NewCompanyAsync();
        await GrantAsync(actor, foreignCompany, DataScope.Company, "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(next),
            bearer, foreignCompany)).StatusCode);
        await AddAsync("EUR", 3);
        var second = await ReadAsync("sales-detail", "&continuationToken=" + Uri.EscapeDataString(next));
        Assert.Equal(2, second.GetProperty("totalCount").GetInt64());
        Assert.Equal(secondId, Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        foreach (var route in new[] { "summary-by-product", "summary-by-client" })
        {
            var summary = await ReadAsync(route, "&sourceSetToken=" + Uri.EscapeDataString(source));
            Assert.Equal(2, summary.GetProperty("totalCount").GetInt64());
            Assert.Equal(2, summary.GetProperty("totals").GetProperty("orderLineCount").GetInt32());
            Assert.Equal(2, summary.GetProperty("totals").GetProperty("currencies").GetArrayLength());
            Assert.NotNull(summary.GetProperty("nextToken").GetString());
            var page2 = await ReadAsync(route, "&continuationToken=" +
                Uri.EscapeDataString(summary.GetProperty("nextToken").GetString()!));
            Assert.Equal(2, page2.GetProperty("totalCount").GetInt64());
            Assert.Equal(1, page2.GetProperty("items").GetArrayLength());
        }
        var productFirst = await ReadAsync("summary-by-product");
        var detailFromProduct = await ReadAsync("sales-detail", "&sourceSetToken=" +
            Uri.EscapeDataString(productFirst.GetProperty("sourceSetToken").GetString()!));
        Assert.Equal(3, detailFromProduct.GetProperty("totalCount").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&sourceSetToken=" + Uri.EscapeDataString(source)
            + "&continuationToken=" + Uri.EscapeDataString(next), bearer, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/summary-by-product" + path + "&sourceSetToken=" +
            Uri.EscapeDataString(source[..^1] + (source[^1] == 'A' ? 'B' : 'A')), bearer, company)).StatusCode);
        var (otherActor, otherBearer) = await CreateUserAsync(http);
        await GrantAsync(otherActor, company, DataScope.Company, "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(next),
            otherBearer, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&itemId=1&continuationToken=" +
            Uri.EscapeDataString(next), bearer, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/summary-by-product" + path + "&continuationToken=" +
            Uri.EscapeDataString(next), bearer, company)).StatusCode);
        await GrantAsync(actor, company, DataScope.Self, "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(next),
            bearer, company)).StatusCode);
        var fresh = await ReadAsync("sales-detail");
        var freshToken = fresh.GetProperty("nextToken").GetString()!;
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.sal_report_manifest SET expires_at = '2020-01-01' WHERE company_id = {company} AND report_kind = 'SalesDetail'", Ct);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(freshToken),
            bearer, company)).StatusCode);
        var intact = await ReadAsync("sales-detail");
        var intactToken = intact.GetProperty("nextToken").GetString()!;
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.sal_report_manifest SET rows_sha256 = REPLICATE('0', 64) WHERE company_id = {company} AND report_kind = 'SalesDetail' AND expires_at > '2020-01-02'", Ct);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(intactToken),
            bearer, company)).StatusCode);
        var afterCorruption = await ReadAsync("sales-detail");
        var roleToken = afterCorruption.GetProperty("nextToken").GetString()!;
        await GrantAsync(actor, company, DataScope.Self, "SAL.ORDER.VIEW");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(roleToken),
            bearer, company)).StatusCode);
        await GrantAsync(actor, company, DataScope.Self, "SAL.REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            "/api/v1/sal/reports/sales-detail" + path + "&continuationToken=" + Uri.EscapeDataString(roleToken),
            bearer, company)).StatusCode);
    }

    [Fact]
    public async Task BI_SD_PERF_022_HundredThousandSavedRowsReconcileThroughAuthorisedHttp()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (actor, bearer) = await CreateUserAsync(http);
        await GrantAsync(actor, company, DataScope.Company, "BI.SALES_REPORT.VIEW", "SAL.REPORT.VIEW");
        const string path = "?from=2028-02-29&through=2028-02-29&pageSize=200";
        var initial = await SendAsync(http, "/api/v1/sal/reports/sales-detail" + path, bearer, company);
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);
        SalesReportManifestRecord seed;
        await using (var db = Context(company))
            seed = await db.Set<SalesReportManifestRecord>().AsNoTracking()
                .Where(x => x.CompanyId == company && x.CreatedBy == actor)
                .OrderByDescending(x => x.Id).FirstAsync(Ct);
        var binding = new OperationalReportBinding(company, seed.ActorScopeDigest,
            OperationalReportKind.SalesDetail, new DateOnly(2028, 2, 29), new DateOnly(2028, 2, 29),
            null, null, false, 200);
        const int count = 100_000;
        long id;
        await using (var db = Context(company))
        {
            var now = factory.Services.GetRequiredService<IClock>().Now;
            id = await new SalesMovementManifestStore(db).SaveBoundedAsync(binding, Generate(), actor,
                now, now.AddMinutes(10), Ct);
        }
        var key = factory.Services.GetRequiredService<IOperationalReportCursorKey>().Key;
        var source = OperationalReportCursor.Issue(binding, new OperationalReportPosition(id, id, 2), key).Token!;
        var suffix = "&sourceSetToken=" + Uri.EscapeDataString(source);
        var before = GC.GetTotalMemory(true);
        var timer = Stopwatch.StartNew();
        foreach (var route in new[] { "sales-detail", "summary-by-product", "summary-by-client" })
        {
            var response = await SendAsync(http, "/api/v1/sal/reports/" + route + path + suffix,
                bearer, company);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(source, page.GetProperty("sourceSetToken").GetString());
            Assert.Equal(count, page.GetProperty("totals").GetProperty("orderLineCount").GetInt32());
            Assert.Equal(1_000_000m, page.GetProperty("totals").GetProperty("currencies")[0]
                .GetProperty("orderedNet").GetDecimal());
            Assert.Equal(route == "sales-detail" ? count : 1, page.GetProperty("totalCount").GetInt64());
            Assert.Equal(route == "sales-detail" ? 200 : 1, page.GetProperty("items").GetArrayLength());
        }
        timer.Stop();
        var retained = GC.GetTotalMemory(true) - before;
        Assert.True(timer.Elapsed < TimeSpan.FromMinutes(2), $"Three HTTP views took {timer.Elapsed}.");
        Assert.True(retained < 64L * 1024 * 1024, $"HTTP views retained {retained} bytes.");
        TestContext.Current.AddAttachment("BI_SD_PERF_022.txt",
            $"rows={count}; threeHttpViews={timer.Elapsed}; retainedBytes={retained}");

        static async IAsyncEnumerable<SalesDetailRow> Generate()
        {
            for (var i = 1; i <= count; i++)
            {
                yield return new SalesDetailRow("Order", i, $"SO-{i}", new DateOnly(2028, 2, 29),
                    i, i, i, i, null, 1, "C", "Client", "TWD", 1, "I", "Item", 1m, 10m, 1m, 11m);
                if (i % 200 == 0) await Task.Yield();
            }
        }
    }

    [Fact]
    public async Task BI_SD_TRACK_001_SeparatesPostedAndPendingAndRequiresReportScope()
    {
        Assert.NotNull(typeof(ISalesReportSource).GetMethod("ReadOrderTrackingAsync"));
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (ownerId, ownerToken) = await CreateUserAsync(http);
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(ownerId, company, DataScope.Self, "SAL.REPORT.VIEW");
        await GrantAsync(viewerId, company, DataScope.Company, "SAL.ORDER.VIEW");
        long orderId, lineId;
        await using (var db = Context(company))
        {
            var order = new SalesOrder {
                CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 1, CustomerCode = "C1", CustomerName = "Customer",
                BusinessDate = new DateOnly(2028, 2, 29), CurrencyCode = "TWD", BaseCurrencyCode = "TWD",
                ExchangeRate = 1m, Status = SalesOrderStatus.Draft, OwnerUserId = ownerId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            var line = new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1,
                ItemId = 1, ItemCode = "SKU1", ItemName = "Widget", Quantity = 10m,
                TaxRateId = 1, UnitPrice = 2m, OriginalNet = 20m, OriginalGross = 20m,
                BaseNet = 20m, BaseGross = 20m };
            db.Add(line);
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            (orderId, lineId) = (order.Id, line.Id);
            foreach (var (status, quantity) in new[] { (SalesDeliveryStatus.Posted, 6m),
                         (SalesDeliveryStatus.Pending, 2m), (SalesDeliveryStatus.Draft, 1m) })
            {
                var delivery = new SalesDelivery { CompanyId = company,
                    DocumentNo = "DN-" + Guid.NewGuid().ToString("N")[..16], OrderId = orderId,
                    BusinessDate = new DateOnly(2028, 2, 29), Status = status,
                    PostedAt = status == SalesDeliveryStatus.Posted ? new DateTime(2028, 2, 29) : null };
                db.Add(delivery);
                await db.SaveChangesAsync(Ct);
                db.Add(new SalesDeliveryLine { CompanyId = company, DeliveryId = delivery.Id,
                    LineNo = 1, OrderLineId = lineId, ItemId = 1, WarehouseId = 1,
                    Quantity = quantity, InvMovementId = status == SalesDeliveryStatus.Posted ? 100000 + delivery.Id : null });
                await db.SaveChangesAsync(Ct);
            }
        }
        var path = $"{Route}?from=2028-02-29&through=2028-02-29";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, viewerToken, company)).StatusCode);
        var response = await SendAsync(http, path, ownerToken, company);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(1, report.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, report.GetProperty("totals").GetProperty("openLineCount").GetInt32());
        var row = Assert.Single(report.GetProperty("items").EnumerateArray());
        Assert.Equal(orderId, row.GetProperty("orderId").GetInt64());
        Assert.Equal((10m, 6m, 2m, 4m), (row.GetProperty("orderedQuantity").GetDecimal(),
            row.GetProperty("postedDelivered").GetDecimal(), row.GetProperty("pendingDelivery").GetDecimal(),
            row.GetProperty("openQuantity").GetDecimal()));
        Assert.Equal(0m, row.GetProperty("postedReturned").GetDecimal());
        Assert.Equal(0m, row.GetProperty("postedInvoiced").GetDecimal());
        var empty = await SendAsync(http, $"{Route}?from=2028-03-01&through=2028-03-01", ownerToken, company);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        var emptyReport = await empty.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(0, emptyReport.GetProperty("totalCount").GetInt64());
        Assert.Empty(emptyReport.GetProperty("items").EnumerateArray());
        var pageTwo = await SendAsync(http, $"{path}&page=2&pageSize=1", ownerToken, company);
        Assert.Equal(HttpStatusCode.OK, pageTwo.StatusCode);
        var pageTwoReport = await pageTwo.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(1, pageTwoReport.GetProperty("totalCount").GetInt64());
        Assert.Empty(pageTwoReport.GetProperty("items").EnumerateArray());
        var filtered = await SendAsync(http, $"{path}&customerId=2", ownerToken, company);
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        Assert.Equal(0, (await filtered.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        var bad = await SendAsync(http, $"{path}&sort=documentNo", ownerToken, company);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.True((await bad.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors").TryGetProperty("sort", out _));
        foreach (var (invalid, field) in new[] {
            ("through=2028-02-29", "from"), ("from=2028-02-29", "through"),
            ("from=2028-03-01&through=2028-02-29", "through"),
            ("from=2027-02-28&through=2028-02-29", "through"),
            ("from=2028-02-29&through=2028-02-29&itemId=0", "itemId"),
            ("from=2028-02-29&through=2028-02-29&pageSize=201", "pageSize") })
        {
            var invalidResponse = await SendAsync(http, $"{Route}?{invalid}", ownerToken, company);
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
            Assert.True((await invalidResponse.Content.ReadFromJsonAsync<JsonElement>(Ct))
                .GetProperty("errors").TryGetProperty(field, out _));
        }
        await using var check = Context(company);
        Assert.Equal(1, await check.Set<SalesOrder>().CountAsync(x => x.Id == orderId, Ct));
        Assert.Equal(3, await check.Set<SalesDelivery>().CountAsync(x => x.OrderId == orderId, Ct));
    }

    [Fact]
    public async Task BI_SD_TRACK_002_ReturnsPostedSourcesAndCancelledWithoutChangingSavedVersions()
    {
        var company = await NewCompanyAsync();
        var otherCompany = await NewCompanyAsync();
        var (branchId, departmentId) = await NewOrganizationAsync(company);
        var (otherBranchId, otherDepartmentId) = await NewOrganizationAsync(company);
        using var http = factory.CreateClient();
        var (ownerId, token) = await CreateUserAsync(http);
        var (selfId, selfToken) = await CreateUserAsync(http);
        var (branchUserId, branchToken) = await CreateUserAsync(http);
        var (departmentUserId, departmentToken) = await CreateUserAsync(http);
        await GrantAsync(ownerId, company, DataScope.Self, "SAL.REPORT.VIEW");
        await GrantAsync(selfId, company, DataScope.Self, "SAL.REPORT.VIEW");
        await GrantScopedAsync(branchUserId, company, DataScope.Branch, branchId, null);
        await GrantScopedAsync(departmentUserId, company, DataScope.Department, null, departmentId);
        long orderId, lineId, cancelledId, otherOrderId;
        await using (var db = Context(company))
        {
            var order = new SalesOrder { CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 1, CustomerCode = "C1", CustomerName = "Customer", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m,
                Status = SalesOrderStatus.Draft, OwnerUserId = ownerId, BranchId = branchId, DepartmentId = departmentId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            var line = new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1, ItemId = 1,
                ItemCode = "SKU1", ItemName = "Widget", Quantity = 10m, TaxRateId = 1,
                UnitPrice = 2m, OriginalNet = 20m, OriginalGross = 20m, BaseNet = 20m, BaseGross = 20m };
            db.Add(line);
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            (orderId, lineId) = (order.Id, line.Id);
            var cancelled = new SalesOrder { CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 1, CustomerCode = "C1", CustomerName = "Customer", BusinessDate = order.BusinessDate,
                CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m,
                Status = SalesOrderStatus.Draft, OwnerUserId = ownerId, BranchId = otherBranchId, DepartmentId = otherDepartmentId };
            db.Add(cancelled);
            await db.SaveChangesAsync(Ct);
            db.Add(new SalesOrderLine { CompanyId = company, OrderId = cancelled.Id, LineNo = 1, ItemId = 2,
                ItemCode = "SKU2", ItemName = "Other", Quantity = 4m, TaxRateId = 1,
                UnitPrice = 2m, OriginalNet = 8m, OriginalGross = 8m, BaseNet = 8m, BaseGross = 8m });
            await db.SaveChangesAsync(Ct);
            cancelled.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            cancelled.Status = SalesOrderStatus.Cancelled;
            await db.SaveChangesAsync(Ct);
            cancelledId = cancelled.Id;
            var delivery = new SalesDelivery { CompanyId = company, DocumentNo = "DN-" + Guid.NewGuid().ToString("N")[..16],
                OrderId = orderId, BusinessDate = order.BusinessDate, Status = SalesDeliveryStatus.Posted,
                PostedAt = new DateTime(2028, 2, 29) };
            db.Add(delivery);
            await db.SaveChangesAsync(Ct);
            var deliveryLine = new SalesDeliveryLine { CompanyId = company, DeliveryId = delivery.Id, LineNo = 1,
                OrderLineId = lineId, ItemId = 1, WarehouseId = 1, Quantity = 6m, InvMovementId = 100000 + delivery.Id };
            db.Add(deliveryLine);
            await db.SaveChangesAsync(Ct);
            foreach (var status in new[] { SalesReturnStatus.Draft, SalesReturnStatus.Pending, SalesReturnStatus.Posted })
            {
                var returnQuantity = status == SalesReturnStatus.Pending ? 3m : 1m;
                var returned = new SalesReturn { CompanyId = company, DocumentNo = "SR-" + Guid.NewGuid().ToString("N")[..16],
                    RequestKey = Guid.NewGuid().ToString("N"), RequestFingerprint = Guid.NewGuid().ToString("N"),
                    CustomerId = 1, OrderId = orderId, BusinessDate = order.BusinessDate, CurrencyCode = "TWD",
                    BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = SalesReturnStatus.Draft,
                    OriginalNet = 2m, OriginalGross = 2m, BaseNet = 2m, BaseGross = 2m };
                returned.Lines.Add(new SalesReturnLine { CompanyId = company, LineNo = 1, DeliveryId = delivery.Id,
                    DeliveryLineId = deliveryLine.Id, OrderLineId = lineId, ItemId = 1, WarehouseId = 1,
                    OriginalOutboundMovementId = deliveryLine.InvMovementId!.Value, Quantity = returnQuantity,
                    UnbilledQuantity = returnQuantity,
                    OriginalNet = 2m, OriginalGross = 2m, BaseNet = 2m, BaseGross = 2m });
                db.Add(returned);
                await db.SaveChangesAsync(Ct);
                if (status != SalesReturnStatus.Draft)
                {
                    returned.Status = SalesReturnStatus.Pending;
                    await db.SaveChangesAsync(Ct);
                    if (status == SalesReturnStatus.Posted)
                    {
                        returned.Lines[0].InvMovementId = 200000 + delivery.Id;
                        await db.SaveChangesAsync(Ct);
                        returned.Status = SalesReturnStatus.Posted;
                        returned.PostedAt = new DateTime(2028, 2, 29);
                        await db.SaveChangesAsync(Ct);
                    }
                }
            }
            foreach (var status in new[] { SalesInvoiceStatus.Issuing, SalesInvoiceStatus.Posted })
            {
                var invoice = new SalesInvoice { CompanyId = company, DocumentNo = "SI-" + Guid.NewGuid().ToString("N")[..16],
                    RequestKey = Guid.NewGuid().ToString("N"), RequestFingerprint = Guid.NewGuid().ToString("N"),
                    CustomerId = 1, OrderId = orderId, BusinessDate = order.BusinessDate, CurrencyCode = "TWD",
                    BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = SalesInvoiceStatus.Issuing,
                    OriginalNet = 4m, OriginalGross = 4m, BaseNet = 4m, BaseGross = 4m };
                invoice.Lines.Add(new SalesInvoiceLine { CompanyId = company, LineNo = 1, DeliveryId = delivery.Id,
                    DeliveryLineId = deliveryLine.Id, OrderLineId = lineId, ItemId = 1, TaxRateId = 1,
                    Quantity = 2m, OriginalNet = 4m, OriginalGross = 4m, BaseNet = 4m, BaseGross = 4m });
                db.Add(invoice);
                await db.SaveChangesAsync(Ct);
                if (status == SalesInvoiceStatus.Posted)
                {
                    invoice.Status = SalesInvoiceStatus.Posted;
                    invoice.PostedAt = new DateTime(2028, 2, 29);
                    invoice.FiSalesSourceId = 100000 + invoice.Id;
                    invoice.FiReceivableId = 200000 + invoice.Id;
                    invoice.FiJournalId = 300000 + invoice.Id;
                    await db.SaveChangesAsync(Ct);
                }
            }
        }
        await using (var other = Context(otherCompany))
        {
            var order = new SalesOrder { CompanyId = otherCompany, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 1, CustomerCode = "C1", CustomerName = "Customer", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m,
                Status = SalesOrderStatus.Draft, OwnerUserId = ownerId };
            other.Add(order);
            await other.SaveChangesAsync(Ct);
            otherOrderId = order.Id;
            other.Add(new SalesOrderLine { CompanyId = otherCompany, OrderId = order.Id, LineNo = 1, ItemId = 1,
                ItemCode = "SKU1", ItemName = "Widget", Quantity = 8m, TaxRateId = 1,
                UnitPrice = 2m, OriginalNet = 16m, OriginalGross = 16m, BaseNet = 16m, BaseGross = 16m });
            await other.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await other.SaveChangesAsync(Ct);
        }
        var path = $"{Route}?from=2028-02-29&through=2028-02-29";
        var before = await SavedVersionsAsync(company, orderId);
        var response = await SendAsync(http, path, token, company);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, report.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, report.GetProperty("totals").GetProperty("cancelledLineCount").GetInt32());
        var rows = report.GetProperty("items").EnumerateArray().ToArray();
        var active = Assert.Single(rows, x => x.GetProperty("orderId").GetInt64() == orderId);
        Assert.Equal((6m, 1m, 2m, 4m), (active.GetProperty("postedDelivered").GetDecimal(),
            active.GetProperty("postedReturned").GetDecimal(), active.GetProperty("postedInvoiced").GetDecimal(),
            active.GetProperty("openQuantity").GetDecimal()));
        Assert.Equal(0m, Assert.Single(rows, x => x.GetProperty("orderId").GetInt64() == cancelledId)
            .GetProperty("openQuantity").GetDecimal());
        Assert.DoesNotContain(rows, x => x.GetProperty("orderId").GetInt64() == otherOrderId);
        var open = await SendAsync(http, path + "&openOnly=true&itemId=1", token, company);
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal(orderId, Assert.Single((await open.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("items").EnumerateArray()).GetProperty("orderId").GetInt64());
        Assert.Equal(before, await SavedVersionsAsync(company, orderId));
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, token, otherCompany)).StatusCode);
        Assert.Equal(0, (await (await SendAsync(http, path, selfToken, company)).Content
            .ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        foreach (var scopedToken in new[] { branchToken, departmentToken })
        {
            var scoped = await SendAsync(http, path, scopedToken, company);
            Assert.Equal(HttpStatusCode.OK, scoped.StatusCode);
            var scopedReport = await scoped.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(1, scopedReport.GetProperty("totalCount").GetInt64());
            Assert.Equal(orderId, Assert.Single(scopedReport.GetProperty("items").EnumerateArray())
                .GetProperty("orderId").GetInt64());
        }
    }

    [Fact]
    public async Task BI_SD_MOVE_001_DetailAndSummariesUseSavedOrderAmountsAndOwnerAuthority()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (ownerId, ownerToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(ownerId, company, DataScope.Self, "SAL.REPORT.VIEW");
        await GrantAsync(otherId, company, DataScope.Self, "SAL.REPORT.VIEW");
        await using (var db = Context(company))
        {
            var order = new SalesOrder { CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 83, CustomerCode = "C83", CustomerName = "Saved client", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = "USD", BaseCurrencyCode = "TWD", ExchangeRate = 31m,
                Status = SalesOrderStatus.Draft, OwnerUserId = ownerId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            db.Add(new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1, ItemId = 71,
                ItemCode = "I71", ItemName = "Saved item", Quantity = 3m, UnitPrice = 10m,
                TaxRateId = 1, OriginalNet = 30m, OriginalTax = 3m, OriginalGross = 33m,
                BaseNet = 930m, BaseTax = 93m, BaseGross = 1023m });
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            var euroOrder = new SalesOrder { CompanyId = company,
                DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16], CustomerId = 83,
                CustomerCode = "C83", CustomerName = "Saved client", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = "EUR", BaseCurrencyCode = "TWD", ExchangeRate = 34m,
                Status = SalesOrderStatus.Draft, OwnerUserId = ownerId };
            db.Add(euroOrder);
            await db.SaveChangesAsync(Ct);
            db.Add(new SalesOrderLine { CompanyId = company, OrderId = euroOrder.Id, LineNo = 1, ItemId = 71,
                ItemCode = "I71", ItemName = "Saved item", Quantity = 4m, UnitPrice = 10m,
                TaxRateId = 1, OriginalNet = 40m, OriginalTax = 4m, OriginalGross = 44m,
                BaseNet = 1360m, BaseTax = 136m, BaseGross = 1496m });
            await db.SaveChangesAsync(Ct);
            euroOrder.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
        }
        const string query = "?from=2028-02-29&through=2028-02-29";
        foreach (var route in new[] { "sales-detail", "summary-by-product", "summary-by-client" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await http.GetAsync($"/api/v1/sal/reports/{route}{query}", Ct)).StatusCode);
            var response = await SendAsync(http, $"/api/v1/sal/reports/{route}{query}", ownerToken, company);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var report = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(2, report.GetProperty("totalCount").GetInt64());
            var currencies = report.GetProperty("totals").GetProperty("currencies").EnumerateArray().ToArray();
            Assert.Equal(2, currencies.Length);
            Assert.Equal(44m, Assert.Single(currencies, x => x.GetProperty("currency").GetString() == "EUR")
                .GetProperty("orderedGross").GetDecimal());
            Assert.Equal(33m, Assert.Single(currencies, x => x.GetProperty("currency").GetString() == "USD")
                .GetProperty("orderedGross").GetDecimal());
            Assert.Equal(2, report.GetProperty("items").GetArrayLength());
            var excluded = await SendAsync(http, $"/api/v1/sal/reports/{route}{query}", otherToken, company);
            Assert.Equal(0, (await excluded.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64());
        }
    }

    [Fact]
    public async Task BI_SD_MOVE_002_KeepsPostedDeliveryReturnAndInvoiceDistinctByTheirOwnDates()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (ownerId, ownerToken) = await CreateUserAsync(http);
        await GrantAsync(ownerId, company, DataScope.Self, "SAL.REPORT.VIEW");
        long orderId;
        await using (var db = Context(company))
        {
            var order = new SalesOrder { CompanyId = company, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 11, CustomerCode = "C11", CustomerName = "Client", BusinessDate = new DateOnly(2028, 2, 28),
                CurrencyCode = "USD", BaseCurrencyCode = "TWD", ExchangeRate = 31m,
                Status = SalesOrderStatus.Draft, OwnerUserId = ownerId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            orderId = order.Id;
            var line = new SalesOrderLine { CompanyId = company, OrderId = orderId, LineNo = 1, ItemId = 9,
                ItemCode = "I9", ItemName = "Item", Quantity = 2m, UnitPrice = 10m, TaxRateId = 1,
                OriginalNet = 20m, OriginalTax = 2m, OriginalGross = 22m,
                BaseNet = 620m, BaseTax = 62m, BaseGross = 682m };
            db.Add(line);
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
            var delivery = new SalesDelivery { CompanyId = company, DocumentNo = "DN-" + Guid.NewGuid().ToString("N")[..16],
                OrderId = orderId, BusinessDate = new DateOnly(2028, 2, 29), Status = SalesDeliveryStatus.Posted,
                PostedAt = new DateTime(2028, 2, 29) };
            db.Add(delivery);
            await db.SaveChangesAsync(Ct);
            var deliveryLine = new SalesDeliveryLine { CompanyId = company, DeliveryId = delivery.Id, LineNo = 1,
                OrderLineId = line.Id, ItemId = 9, WarehouseId = 1, Quantity = 2m,
                InvMovementId = 100000 + delivery.Id };
            db.Add(deliveryLine);
            await db.SaveChangesAsync(Ct);
            var draft = new SalesDelivery { CompanyId = company, DocumentNo = "DN-" + Guid.NewGuid().ToString("N")[..16],
                OrderId = orderId, BusinessDate = new DateOnly(2028, 2, 29), Status = SalesDeliveryStatus.Draft };
            draft.Lines.Add(new SalesDeliveryLine { CompanyId = company, LineNo = 1, OrderLineId = line.Id,
                ItemId = 9, WarehouseId = 1, Quantity = 5m });
            db.Add(draft);
            await db.SaveChangesAsync(Ct);
            var returned = new SalesReturn { CompanyId = company, DocumentNo = "SR-" + Guid.NewGuid().ToString("N")[..16],
                RequestKey = Guid.NewGuid().ToString("N"), RequestFingerprint = Guid.NewGuid().ToString("N"),
                CustomerId = 11, OrderId = orderId, BusinessDate = new DateOnly(2028, 3, 1),
                CurrencyCode = "USD", BaseCurrencyCode = "TWD", ExchangeRate = 31m,
                OriginalNet = 10m, OriginalTax = 1m, OriginalGross = 11m,
                BaseNet = 310m, BaseTax = 31m, BaseGross = 341m };
            returned.Lines.Add(new SalesReturnLine { CompanyId = company, LineNo = 1, DeliveryId = delivery.Id,
                DeliveryLineId = deliveryLine.Id, OrderLineId = line.Id, ItemId = 9, WarehouseId = 1,
                OriginalOutboundMovementId = deliveryLine.InvMovementId!.Value, Quantity = 1m,
                UnbilledQuantity = 1m, OriginalNet = 10m, OriginalTax = 1m, OriginalGross = 11m,
                BaseNet = 310m, BaseTax = 31m, BaseGross = 341m });
            db.Add(returned);
            await db.SaveChangesAsync(Ct);
            returned.Status = SalesReturnStatus.Pending;
            await db.SaveChangesAsync(Ct);
            returned.Lines[0].InvMovementId = 200000 + returned.Id;
            await db.SaveChangesAsync(Ct);
            returned.Status = SalesReturnStatus.Posted;
            returned.PostedAt = new DateTime(2028, 3, 1);
            await db.SaveChangesAsync(Ct);
            var invoice = new SalesInvoice { CompanyId = company, DocumentNo = "SI-" + Guid.NewGuid().ToString("N")[..16],
                RequestKey = Guid.NewGuid().ToString("N"), RequestFingerprint = Guid.NewGuid().ToString("N"),
                CustomerId = 11, OrderId = orderId, BusinessDate = new DateOnly(2028, 3, 2),
                CurrencyCode = "USD", BaseCurrencyCode = "TWD", ExchangeRate = 31m,
                OriginalNet = 10m, OriginalTax = 1m, OriginalGross = 11m,
                BaseNet = 310m, BaseTax = 31m, BaseGross = 341m };
            invoice.Lines.Add(new SalesInvoiceLine { CompanyId = company, LineNo = 1, DeliveryId = delivery.Id,
                DeliveryLineId = deliveryLine.Id, OrderLineId = line.Id, ItemId = 9, TaxRateId = 1,
                Quantity = 1m, OriginalNet = 10m, OriginalTax = 1m, OriginalGross = 11m,
                BaseNet = 310m, BaseTax = 31m, BaseGross = 341m });
            db.Add(invoice);
            await db.SaveChangesAsync(Ct);
            invoice.Status = SalesInvoiceStatus.Posted;
            invoice.PostedAt = new DateTime(2028, 3, 2);
            invoice.FiSalesSourceId = 100000 + invoice.Id;
            invoice.FiReceivableId = 200000 + invoice.Id;
            invoice.FiJournalId = 300000 + invoice.Id;
            await db.SaveChangesAsync(Ct);
        }
        var path = "/api/v1/sal/reports/sales-detail?from=2028-02-28&through=2028-03-02";
        var before = await SavedVersionsAsync(company, orderId);
        var response = await SendAsync(http, path, ownerToken, company);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(4, report.GetProperty("totalCount").GetInt64());
        var sharedSource = report.GetProperty("sourceSetToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(sharedSource));
        await using (var saved = Context(company))
        {
            var manifest = await saved.Set<SalesReportManifestRecord>().AsNoTracking()
                .Where(x => x.CompanyId == company && x.ReportKind == "SalesDetail")
                .OrderByDescending(x => x.Id).FirstAsync(Ct);
            Assert.StartsWith("{\"storage\":\"rows-v1\"", manifest.RowsJson);
            Assert.Equal(4, await saved.Set<SalesReportMovementRowRecord>()
                .CountAsync(x => x.CompanyId == company && x.ManifestId == manifest.Id, Ct));
        }
        var rows = report.GetProperty("items").EnumerateArray().ToArray();
        string[] expectedKinds = ["Order", "Delivery", "Return", "Invoice"];
        Assert.Equal(expectedKinds,
            rows.Select(x => x.GetProperty("sourceType").GetString()).ToArray());
        string[] expectedDates = ["2028-02-28", "2028-02-29", "2028-03-01", "2028-03-02"];
        Assert.Equal(expectedDates,
            rows.Select(x => x.GetProperty("businessDate").GetString()).ToArray());
        Assert.All(rows, row =>
        {
            Assert.Equal(orderId, row.GetProperty("orderId").GetInt64());
            Assert.True(row.GetProperty("orderLineId").GetInt64() > 0);
            Assert.True(row.GetProperty("lineId").GetInt64() > 0);
        });
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("originalGross").ValueKind);
        Assert.Equal(11m, rows[2].GetProperty("originalGross").GetDecimal());
        Assert.Equal(11m, rows[3].GetProperty("originalGross").GetDecimal());
        Assert.Equal(22m, Assert.Single(report.GetProperty("totals").GetProperty("currencies").EnumerateArray())
            .GetProperty("orderedGross").GetDecimal());
        Assert.Equal(11m, Assert.Single(report.GetProperty("totals").GetProperty("currencies").EnumerateArray())
            .GetProperty("invoicedGross").GetDecimal());
        Assert.Equal(11m, Assert.Single(report.GetProperty("totals").GetProperty("currencies").EnumerateArray())
            .GetProperty("returnedGross").GetDecimal());
        foreach (var route in new[] { "summary-by-product", "summary-by-client" })
        {
            var grouped = await SendAsync(http, path.Replace("sales-detail", route, StringComparison.Ordinal)
                + "&sourceSetToken=" + Uri.EscapeDataString(sharedSource!), ownerToken, company);
            Assert.Equal(HttpStatusCode.OK, grouped.StatusCode);
            var summary = await grouped.Content.ReadFromJsonAsync<JsonElement>(Ct);
            var group = Assert.Single(summary.GetProperty("items").EnumerateArray());
            Assert.Equal(22m, group.GetProperty("orderedGross").GetDecimal());
            Assert.Equal(11m, group.GetProperty("returnedGross").GetDecimal());
            Assert.Equal(11m, group.GetProperty("invoicedGross").GetDecimal());
            Assert.Equal(1, group.GetProperty("deliveryLineCount").GetInt32());
        }
        var february = await SendAsync(http, "/api/v1/sal/reports/sales-detail?from=2028-02-29&through=2028-02-29",
            ownerToken, company);
        var februaryRows = (await february.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items");
        Assert.Equal("Delivery", Assert.Single(februaryRows.EnumerateArray()).GetProperty("sourceType").GetString());
        Assert.Equal(before, await SavedVersionsAsync(company, orderId));
    }

    [Fact]
    public async Task BI_SD_PERF_020_FailedCaptureReturnsNoTokenOrPartialManifest()
    {
        var company = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (actor, bearer) = await CreateUserAsync(http);
        await GrantAsync(actor, company, DataScope.Company, "SAL.REPORT.VIEW");
        await using (var db = Context(company))
        {
            var order = new SalesOrder { CompanyId = company,
                DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16], CustomerId = 1,
                CustomerCode = "C1", CustomerName = "Customer", BusinessDate = new DateOnly(2028, 2, 29),
                CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, OwnerUserId = actor };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            db.Add(new SalesOrderLine { CompanyId = company, OrderId = order.Id, LineNo = 1,
                ItemId = 1, ItemCode = "SKU1", ItemName = "Widget", Quantity = 1m,
                TaxRateId = 1, UnitPrice = 1m, OriginalNet = 1m, OriginalGross = 1m,
                BaseNet = 1m, BaseGross = 1m });
            await db.SaveChangesAsync(Ct);
            order.Status = SalesOrderStatus.Approved;
            await db.SaveChangesAsync(Ct);
        }
        var trigger = "tr_bi_sd_fault_" + Guid.NewGuid().ToString("N");
        await using var admin = Context(company);
        // DDL identifiers cannot be SQL parameters. The name is generated solely from a GUID;
        // company is a positive database-generated bigint, never user-supplied SQL text.
#pragma warning disable EF1002, EF1003
        await admin.Database.ExecuteSqlRawAsync($"CREATE TRIGGER dbo.[{trigger}] ON dbo.sal_report_movement_row " +
            $"AFTER INSERT AS BEGIN IF EXISTS (SELECT 1 FROM inserted WHERE company_id = {company}) " +
            "THROW 51001, 'Injected SD manifest row failure', 1; END", Ct);
        try
        {
            var response = await SendAsync(http,
                "/api/v1/sal/reports/sales-detail?from=2028-02-29&through=2028-02-29&pageSize=1",
                bearer, company);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("nextToken", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("sourceSetToken", body, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await admin.Set<SalesReportManifestRecord>()
                .CountAsync(x => x.CompanyId == company && x.CreatedBy == actor, Ct));
            Assert.Equal(0, await admin.Set<SalesReportMovementRowRecord>()
                .CountAsync(x => x.CompanyId == company && x.CreatedBy == actor, Ct));
        }
        finally
        {
            await admin.Database.ExecuteSqlRawAsync($"DROP TRIGGER dbo.[{trigger}]", CancellationToken.None);
        }
#pragma warning restore EF1002, EF1003
    }

    /// <summary>
    /// WU-BI-002c6d-T（REQ_F4117.2.5，BR-BI-040，BI-TRACK-EXP-001／002／003／005／006／008）：BI 銷售訂單追蹤 CSV 經真實 HTTP＋SQL
    /// 匯出畫面第一頁 sourceSetToken 指向的 SD 保存集合——之後新增的已核准訂單不進入檔案；只有 Approved／Cancelled；
    /// 公式安全（含引號內逗號與換行）、UTF-8 BOM 與列數標頭一致；缺 BI VIEW／BI EXPORT／SD VIEW 403、匿名 401、
    /// 跨公司 403、其他 actor／改篩選／縮窄 scope 400、過期 409，都不寫檔也不寫稽核；成功只寫 SECURITY/EXPORT 稽核。
    /// </summary>
    [Fact]
    public async Task BI_TRACK_EXP_SalesExportWritesTheViewedFrozenSetOnlyWithPermissionsAndAudit()
    {
        const string biRoute = "/api/v1/bi/reports/sales-order-tracking";
        var company = await NewCompanyAsync();
        var foreign = await NewCompanyAsync();
        using var http = factory.CreateClient();
        var (fullId, fullToken) = await CreateUserAsync(http);
        var (noExportId, noExportToken) = await CreateUserAsync(http);
        var (noBiId, noBiToken) = await CreateUserAsync(http);
        var (noOwnerId, noOwnerToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        string[] all = ["SAL.REPORT.VIEW", "BI.SALES_REPORT.VIEW", "BI.SALES_REPORT.EXPORT"];
        await GrantAsync(fullId, company, DataScope.Company, all);
        await GrantAsync(otherId, company, DataScope.Company, all);
        await GrantAsync(noExportId, company, DataScope.Company, "SAL.REPORT.VIEW", "BI.SALES_REPORT.VIEW");
        await GrantAsync(noBiId, company, DataScope.Company, "SAL.REPORT.VIEW", "BI.SALES_REPORT.EXPORT");
        await GrantAsync(noOwnerId, company, DataScope.Company, "BI.SALES_REPORT.VIEW", "BI.SALES_REPORT.EXPORT");

        async Task<(long Order, string DocumentNo)> AddAsync(long companyId, SalesOrderStatus status, DateOnly date,
            bool deleted = false)
        {
            await using var db = Context(companyId);
            var order = new SalesOrder { CompanyId = companyId, DocumentNo = "SO-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = 41, CustomerCode = "C41", CustomerName = "@Harbor, Retail", BusinessDate = date,
                CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, OwnerUserId = fullId };
            db.Add(order);
            await db.SaveChangesAsync(Ct);
            db.Add(new SalesOrderLine { CompanyId = companyId, OrderId = order.Id, LineNo = 1, ItemId = 51,
                ItemCode = "-SKU51", ItemName = "Widget\nlarge", Quantity = 2.5m, TaxRateId = 1, UnitPrice = 1m,
                OriginalNet = 2.5m, OriginalGross = 2.625m, BaseNet = 2.5m, BaseGross = 2.625m });
            await db.SaveChangesAsync(Ct);
            // Owner trigger only accepts real transitions: Draft → Pending → Rejected, Draft → Approved → Cancelled.
            SalesOrderStatus[] path = status switch
            {
                SalesOrderStatus.Pending => [SalesOrderStatus.Pending],
                SalesOrderStatus.Rejected => [SalesOrderStatus.Pending, SalesOrderStatus.Rejected],
                SalesOrderStatus.Approved => [SalesOrderStatus.Approved],
                SalesOrderStatus.Cancelled => [SalesOrderStatus.Approved, SalesOrderStatus.Cancelled],
                _ => []
            };
            foreach (var next in path)
            {
                order.Status = next;
                await db.SaveChangesAsync(Ct);
            }
            if (deleted)
            {
                order.IsDeleted = true;
                order.DeletedAt = new DateTime(2028, 3, 1);
                await db.SaveChangesAsync(Ct);
            }
            return (order.Id, order.DocumentNo!);
        }

        var day = new DateOnly(2028, 2, 29);
        var approved = await AddAsync(company, SalesOrderStatus.Approved, day.AddDays(-1));
        var cancelled = await AddAsync(company, SalesOrderStatus.Cancelled, day);
        foreach (var status in new[] { SalesOrderStatus.Draft, SalesOrderStatus.Pending, SalesOrderStatus.Rejected })
            await AddAsync(company, status, day);
        await AddAsync(company, SalesOrderStatus.Draft, day, deleted: true); // SD deletes drafts only (ck_sal_order_deleted)
        await AddAsync(foreign, SalesOrderStatus.Approved, day);

        var filters = "?from=2027-03-01&through=2028-02-29&customerId=41&pageSize=1";
        var page1 = await (await SendAsync(http, biRoute + filters, fullToken, company)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, page1.GetProperty("totalCount").GetInt64());
        var set = page1.GetProperty("sourceSetToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(set));
        var exportPath = $"{biRoute}/export{filters}&sourceSetToken={Uri.EscapeDataString(set)}";
        await AddAsync(company, SalesOrderStatus.Approved, day.AddDays(-2));
        var versions = await SavedVersionsAsync(company, approved.Order);
        var auditBefore = await ExportAuditsAsync(company);

        var response = await SendAsync(http, exportPath, fullToken, company, "en");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("sales-order-tracking-20270301-20280229.csv", response.Content.Headers.ContentDisposition!.FileName?.Trim('"'));
        Assert.Equal("2", Assert.Single(response.Headers.GetValues("X-Export-Row-Count")));
        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var text = System.Text.Encoding.UTF8.GetString(bytes[3..]);
        var lines = text.Split("\r\n")[..^1];
        Assert.Equal(3, lines.Length); // the item name's quoted line break is \n, inside one record
        Assert.Equal("Order no,Order ID,Date,Status,Line no,Customer code,Customer name,Item code,Item name,Currency,"
            + "Ordered,Posted delivered,Posted returned,Pending delivery,Posted invoiced,Open,Original gross", lines[0]);
        const string names = ",C41,\"'@Harbor, Retail\",'-SKU51,\"Widget\nlarge\",TWD,";
        AssertCsvLine(lines[1], $"{approved.DocumentNo},{approved.Order},2028-02-28,Approved,1{names}", 2.5m, 0m, 0m, 0m, 0m, 2.5m, 2.625m);
        AssertCsvLine(lines[2], $"{cancelled.DocumentNo},{cancelled.Order},2028-02-29,Cancelled,1{names}", 2.5m, 0m, 0m, 0m, 0m, 0m, 2.625m);
        Assert.Equal(bytes, await (await SendAsync(http, exportPath, fullToken, company, "en")).Content.ReadAsByteArrayAsync(Ct));
        var zh = System.Text.Encoding.UTF8.GetString(await (await SendAsync(http, exportPath, fullToken, company, "zh-CN"))
            .Content.ReadAsByteArrayAsync(Ct));
        Assert.StartsWith("\uFEFF订单号,订单 ID,日期,状态", zh);
        Assert.Contains(",已批准,", zh);
        var audits = (await ExportAuditsAsync(company)).Except(auditBefore).ToArray();
        Assert.Equal(3, audits.Length);
        Assert.All(audits, a => Assert.Contains("sales-order-tracking", a));
        Assert.All(audits, a => Assert.Contains("\"rowCount\":2", a));

        auditBefore = await ExportAuditsAsync(company);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(exportPath, Ct)).StatusCode);
        foreach (var token in new[] { noExportToken, noBiToken, noOwnerToken })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, exportPath, token, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, exportPath, fullToken, foreign)).StatusCode);
        var encoded = Uri.EscapeDataString(set);
        foreach (var invalid in new[]
                 {
                     $"{biRoute}/export{filters}",
                     $"{biRoute}/export?from=2027-03-01&through=2028-02-29&customerId=99&pageSize=1&sourceSetToken={encoded}",
                     $"{biRoute}/export?from=2027-03-01&through=2028-02-29&customerId=41&pageSize=2&sourceSetToken={encoded}",
                     $"{exportPath}&continuationToken={Uri.EscapeDataString(page1.GetProperty("nextToken").GetString()!)}",
                     $"{exportPath}&page=2",
                     $"{biRoute}/export{filters}&sourceSetToken={Uri.EscapeDataString(set[..^1] + (set[^1] == 'A' ? 'B' : 'A'))}",
                     $"{biRoute}/export?from=2027-02-28&through=2028-02-29&pageSize=1&sourceSetToken={encoded}",
                 })
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, invalid, fullToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, exportPath, otherToken, company)).StatusCode);
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.sal_report_manifest SET expires_at = '2020-01-01' WHERE company_id = {company}", Ct);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(http, exportPath, fullToken, company)).StatusCode);
        await GrantAsync(fullId, company, DataScope.Self, all);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, exportPath, fullToken, company)).StatusCode);
        Assert.Equal(auditBefore, await ExportAuditsAsync(company));
        Assert.Equal(versions, await SavedVersionsAsync(company, approved.Order));
    }

    private static void AssertCsvLine(string line, string prefix, params decimal[] numbers)
    {
        Assert.StartsWith(prefix, line);
        Assert.Equal(numbers, line[prefix.Length..].Split(',').Select(x => decimal.Parse(x, CultureInfo.InvariantCulture)));
    }

    private async Task<string[]> ExportAuditsAsync(long company)
    {
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options, [new AuditLogDbModel()], new FixedCompany(company));
        return await db.Set<AuditLogEntry>().Where(x => x.CompanyId == company && x.Action == "EXPORT")
            .OrderBy(x => x.Id).Select(x => x.Id + ":" + x.Category + ":" + x.Changes).ToArrayAsync(Ct);
    }

    private async Task<string> SavedVersionsAsync(long company, long orderId)
    {
        await using var db = Context(company);
        var order = await db.Set<SalesOrder>().AsNoTracking().SingleAsync(x => x.Id == orderId, Ct);
        var deliveries = await db.Set<SalesDelivery>().AsNoTracking().Where(x => x.OrderId == orderId)
            .OrderBy(x => x.Id).Select(x => x.Version).ToArrayAsync(Ct);
        var returns = await db.Set<SalesReturn>().AsNoTracking().Where(x => x.OrderId == orderId)
            .OrderBy(x => x.Id).Select(x => x.Version).ToArrayAsync(Ct);
        var invoices = await db.Set<SalesInvoice>().AsNoTracking().Where(x => x.OrderId == orderId)
            .OrderBy(x => x.Id).Select(x => x.Version).ToArrayAsync(Ct);
        return JsonSerializer.Serialize(new { order.Version, deliveries, returns, invoices });
    }

    private async Task<long> NewCompanyAsync() {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateCompanyAsync("T" + Guid.NewGuid().ToString("N")[..12], "Tracking company", Ct)).Id;
    }
    private async Task<(long BranchId, long DepartmentId)> NewOrganizationAsync(long companyId)
    {
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
            [new SystemOrganizationDbModel()], new FixedCompany(companyId));
        var organization = new OrganizationService(db);
        var branch = await organization.CreateBranchAsync("B" + Guid.NewGuid().ToString("N")[..12], "Branch", Ct);
        var department = await organization.CreateDepartmentAsync("D" + Guid.NewGuid().ToString("N")[..12],
            "Department", branch.Id, null, Ct);
        return (branch.Id, department.Id);
    }
    private async Task GrantScopedAsync(long userId, long company, DataScope scope, long? branchId, long? departmentId)
    {
        await using var services = factory.Services.CreateAsyncScope();
        var roles = services.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Tracking role", null, scope, false, ["SAL.REPORT.VIEW"]), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(branchId, departmentId, false, true, [role]), Ct);
    }
    private async Task GrantAsync(long userId, long company, DataScope scope, params string[] permissions) {
        await using var services = factory.Services.CreateAsyncScope();
        var roles = services.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Tracking role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }
    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client) {
        const string password = "Strong pass 2026!";
        var username = "srt" + Guid.NewGuid().ToString("N")[..20];
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<SystemUserService>().CreateAsync(username, password, Ct);
        var challenge = await scope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (user.Id, (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
    }
    private MyErpDbContext Context(long companyId) {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2028, 3, 1)), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new SalesOrderDbModel(), new SalesDeliveryDbModel(), new SalesReturnDbModel(), new SalesInvoiceDbModel(),
                new SalesReportManifestDbModel()], company);
    }
    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, long companyId,
        string? language = null) {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (language is not null) request.Headers.AcceptLanguage.ParseAdd(language);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        return client.SendAsync(request, Ct);
    }
    private sealed class ApiFactory(TestDatabase database) : WebApplicationFactory<Program> {
        protected override void ConfigureWebHost(IWebHostBuilder builder) {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
        }
    }
}
