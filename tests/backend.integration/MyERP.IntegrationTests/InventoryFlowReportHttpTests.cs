using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Inventory;
using MyERP.Modules.Inventory.Application;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

/// <summary>
/// WU-BI-002b2（REQ_F4117.4.1～3，BI-INV-FREEZE-002／005／007，BI-OPS-006／010／013／014 的 INV 部分，ADR-263）：
/// INV 擁有者以同一保存 Posted 流水集合（含期初）提供明細、結存與匯總三視圖；固定跨頁 token 與來源集合 token
/// 綁定公司、actor 權限摘要、篩選與頁大小；每頁重驗 INV.REPORT.VIEW 與公司範圍；倒填提交不進入舊集合。
/// </summary>
public sealed class InventoryFlowReportHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Detail = "/api/v1/inv/reports/inventory-flow-detail";
    private const string Balance = "/api/v1/inv/reports/inventory-balance";
    private const string Summary = "/api/v1/inv/reports/inventory-flow-summary";
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly DateTime Now = new(2028, 3, 1, 10, 0, 0);
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task BI_INV_FREEZE_005_ThreeViewsShareOneFrozenSourceAcrossPagesWithCurrentAuthority()
    {
        var company = await NewCompanyAsync("INV flow report");
        var foreign = await NewCompanyAsync("INV flow foreign");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        var (movementOnlyId, movementOnlyToken) = await CreateUserAsync(http);
        var (branchId, branchToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, InventoryPermissions.ReportView);
        await GrantAsync(otherId, company, DataScope.Company, InventoryPermissions.ReportView);
        await GrantAsync(movementOnlyId, company, DataScope.Company, InventoryPermissions.MovementView);
        await GrantAsync(branchId, company, DataScope.Branch, InventoryPermissions.ReportView);

        long x, y, warehouse, a, b;
        await using (var db = Context(company))
        {
            var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, Ct);
            x = (await new ItemService(db).CreateAsync("X" + company, "Item X", null, unit.Id, null, null, Ct)).Id;
            y = (await new ItemService(db).CreateAsync("Y" + company, "Item Y", null, unit.Id, null, null, Ct)).Id;
            warehouse = (await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, Ct)).Id;
            a = (await new StorageLocationService(db).CreateAsync(warehouse, "A" + company, "A", Ct)).Id;
            b = (await new StorageLocationService(db).CreateAsync(warehouse, "B" + company, "B", Ct)).Id;
            await PostAsync(db, "BI_OPEN", 1, Day.AddDays(-1), (StockDirection.In, x, warehouse, a, 5m));
            await PostAsync(db, "BI_TRANSFER", 2, Day,
                (StockDirection.Out, x, warehouse, a, 2m), (StockDirection.In, x, warehouse, b, 2m));
            await PostAsync(db, "BI_RECEIPT", 3, Day, (StockDirection.In, y, warehouse, a, 3.5m));
            await PostAsync(db, "BI_AFTER", 4, Day.AddDays(1), (StockDirection.In, y, warehouse, a, 9m));
        }

        var path = "?from=2028-02-29&through=2028-02-29&pageSize=1";
        foreach (var route in new[] { Detail, Balance, Summary })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(route + path, Ct)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, route + path, movementOnlyToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            await AssertProblemAsync(await SendAsync(http, route + path, branchToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, route + path, viewerToken, foreign)).StatusCode);
        }

        // Detail: in-period movements only (both transfer legs, leap-day inclusive end), opening kept as source evidence.
        var detail = await ReadAsync(http, Detail + path, viewerToken, company);
        Assert.Equal(3, detail.GetProperty("totalCount").GetInt32());
        var totals = detail.GetProperty("totals");
        Assert.Equal(4, totals.GetProperty("sourceRowCount").GetInt32());
        Assert.Equal(1, totals.GetProperty("openingRowCount").GetInt32());
        Assert.Equal(3, totals.GetProperty("movementCount").GetInt32());
        Assert.Equal(2, totals.GetProperty("inboundCount").GetInt32());
        Assert.Equal(1, totals.GetProperty("outboundCount").GetInt32());
        Assert.Equal(3, totals.GetProperty("balanceRowCount").GetInt32());
        Assert.Equal(0, totals.GetProperty("negativeClosingCount").GetInt32());
        var detailCursor = detail.GetProperty("nextToken").GetString()!;
        var sourceSet = detail.GetProperty("sourceSetToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(detailCursor));
        Assert.False(string.IsNullOrWhiteSpace(sourceSet));

        // A backdated commit after capture never enters the frozen set; a fresh request sees it once.
        await using (var db = Context(company))
            await PostAsync(db, "BI_LATE", 5, Day, (StockDirection.In, x, warehouse, a, 1m));

        var detailRows = await AllPagesAsync(http, Detail, path, detail, viewerToken, company);
        Assert.Equal(3, detailRows.Count);
        Assert.Equal(2, detailRows.Count(r => r.GetProperty("sourceType").GetString() == "BI_TRANSFER"));
        Assert.DoesNotContain(detailRows, r => r.GetProperty("sourceType").GetString() is "BI_LATE" or "BI_OPEN" or "BI_AFTER");
        Assert.All(detailRows, r => Assert.Equal("2028-02-29", r.GetProperty("businessDate").GetString()));
        Assert.Equal(detailRows.Select(r => r.GetProperty("movementId").GetInt64()).Distinct().Count(), detailRows.Count);
        var transferOut = Assert.Single(detailRows, r => r.GetProperty("direction").GetString() == "Out");
        Assert.Equal(a, transferOut.GetProperty("locationId").GetInt64());
        Assert.Equal(2m, transferOut.GetProperty("quantity").GetDecimal());

        var balance = await ReadAsync(http,
            $"{Balance}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", viewerToken, company);
        Assert.Equal(sourceSet, balance.GetProperty("sourceSetToken").GetString());
        var balanceRows = await AllPagesAsync(http, Balance, path, balance, viewerToken, company);
        Assert.Equal(3, balanceRows.Count);
        AssertBalance(balanceRows[0], x, a, 5m, 0m, 2m, 3m);
        AssertBalance(balanceRows[1], x, b, 0m, 2m, 0m, 2m);
        AssertBalance(balanceRows[2], y, a, 0m, 3.5m, 0m, 3.5m);

        var summary = await ReadAsync(http,
            $"{Summary}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", viewerToken, company);
        var summaryRows = await AllPagesAsync(http, Summary, path, summary, viewerToken, company);
        Assert.Equal(3, summaryRows.Count);
        Assert.Equal(detailRows.Count, summaryRows.Sum(r => r.GetProperty("movementCount").GetInt32()));
        foreach (var dir in new[] { "In", "Out" })
            Assert.Equal(detailRows.Where(r => r.GetProperty("direction").GetString() == dir)
                    .Sum(r => r.GetProperty("quantity").GetDecimal()),
                summaryRows.Where(r => r.GetProperty("direction").GetString() == dir)
                    .Sum(r => r.GetProperty("quantity").GetDecimal()));
        Assert.Equal(balanceRows.Sum(r => r.GetProperty("inboundQuantity").GetDecimal()),
            summaryRows.Where(r => r.GetProperty("direction").GetString() == "In").Sum(r => r.GetProperty("quantity").GetDecimal()));

        var fresh = await ReadAsync(http, Detail + path, viewerToken, company);
        Assert.Equal(4, fresh.GetProperty("totalCount").GetInt32());
        Assert.NotEqual(sourceSet, fresh.GetProperty("sourceSetToken").GetString());

        // Token misuse: tampered, cross-view, other page number, changed filter, both tokens, other actor.
        var tampered = detailCursor[..^2] + (detailCursor[^2] == 'A' ? "B" : "A") + detailCursor[^1];
        await AssertProblemAsync(await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(tampered)}", viewerToken, company),
            HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Balance}{path}&continuationToken={Uri.EscapeDataString(detailCursor)}", viewerToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&page=3&continuationToken={Uri.EscapeDataString(detailCursor)}", viewerToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&locationId={a}&continuationToken={Uri.EscapeDataString(detailCursor)}", viewerToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&warehouseId={warehouse}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", viewerToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(detailCursor)}&sourceSetToken={Uri.EscapeDataString(sourceSet)}",
            viewerToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", otherToken, company)).StatusCode);

        // Saved evidence edited or expired: named 422 / 409, never old rows.
        long manifestId;
        await using (var db = Context(company))
        {
            manifestId = await db.Database.SqlQuery<long>(
                $"SELECT MAX(id) AS Value FROM dbo.inv_report_manifest WHERE company_id = {company} AND created_by = {viewerId}")
                .SingleAsync(Ct);
        }
        var latest = fresh.GetProperty("sourceSetToken").GetString()!;
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.inv_report_manifest SET rows_json = REPLACE(rows_json, 'BI_LATE', 'BI_EDIT') WHERE id = {manifestId}", Ct);
        await AssertProblemAsync(await SendAsync(http,
            $"{Summary}{path}&sourceSetToken={Uri.EscapeDataString(latest)}", viewerToken, company),
            HttpStatusCode.UnprocessableEntity, "INV.REPORT.SOURCE_INCOMPLETE");
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.inv_report_manifest SET expires_at = DATEADD(MINUTE, -20, SYSDATETIMEOFFSET()) WHERE company_id = {company}", Ct);
        await AssertProblemAsync(await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(detailCursor)}", viewerToken, company),
            HttpStatusCode.Conflict, "INV.REPORT.MANIFEST_EXPIRED");

        // Authority narrowed between pages: the next page is denied, not served from the saved set.
        var again = await ReadAsync(http, Detail + path, viewerToken, company);
        var againCursor = again.GetProperty("nextToken").GetString()!;
        await GrantAsync(viewerId, company, DataScope.Branch, InventoryPermissions.ReportView);
        await AssertProblemAsync(await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(againCursor)}", viewerToken, company),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
    }

    [Fact]
    public async Task BI_INV_FREEZE_002_RejectsInvalidFiltersBeforeCaptureAndReturnsEmptySet()
    {
        var company = await NewCompanyAsync("INV flow bounds");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, InventoryPermissions.ReportView);
        foreach (var query in new[]
                 {
                     "through=2028-02-29", "from=2028-02-29", "from=2028-03-01&through=2028-02-29",
                     "from=2027-01-01&through=2028-01-02", "from=2028-02-29&through=2028-02-29&pageSize=201",
                     "from=2028-02-29&through=2028-02-29&pageSize=0", "from=2028-02-29&through=2028-02-29&itemId=0",
                     "from=2028-02-29&through=2028-02-29&warehouseId=-1", "from=2028-02-29&through=2028-02-29&locationId=0",
                     "from=2028-02-29&through=2028-02-29&sort=itemId", "from=2028-02-29&through=2028-02-29&page=0",
                     "from=2028-02-29&through=2028-02-29&continuationToken=abc"
                 })
            foreach (var route in new[] { Detail, Balance, Summary })
                await AssertProblemAsync(await SendAsync(http, $"{route}?{query}", viewerToken, company),
                    HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        await using (var db = Context(company))
            Assert.Equal(0, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS Value FROM dbo.inv_report_manifest WHERE company_id = {company}").SingleAsync(Ct));

        // 365-day span ending on a leap day is accepted; an empty company yields an empty but signed source set.
        foreach (var route in new[] { Detail, Balance, Summary })
        {
            var empty = await ReadAsync(http, $"{route}?from=2027-03-01&through=2028-02-29&pageSize=200",
                viewerToken, company);
            Assert.Equal(0, empty.GetProperty("totalCount").GetInt32());
            Assert.Equal(0, empty.GetProperty("items").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, empty.GetProperty("nextToken").ValueKind);
            Assert.False(string.IsNullOrWhiteSpace(empty.GetProperty("sourceSetToken").GetString()));
            Assert.Equal(0, empty.GetProperty("totals").GetProperty("sourceRowCount").GetInt32());
        }
    }

    private static void AssertBalance(JsonElement row, long item, long location, decimal opening, decimal inbound,
        decimal outbound, decimal closing)
    {
        Assert.Equal(item, row.GetProperty("itemId").GetInt64());
        Assert.Equal(location, row.GetProperty("locationId").GetInt64());
        Assert.Equal(opening, row.GetProperty("openingQuantity").GetDecimal());
        Assert.Equal(inbound, row.GetProperty("inboundQuantity").GetDecimal());
        Assert.Equal(outbound, row.GetProperty("outboundQuantity").GetDecimal());
        Assert.Equal(closing, row.GetProperty("closingQuantity").GetDecimal());
        Assert.False(row.GetProperty("negativeClosing").GetBoolean());
    }

    private static async Task<List<JsonElement>> AllPagesAsync(HttpClient http, string route, string path,
        JsonElement first, string token, long company)
    {
        var rows = first.GetProperty("items").EnumerateArray().ToList();
        var page = first;
        var total = first.GetProperty("totalCount").GetInt32();
        for (var expected = 2; page.GetProperty("nextToken").GetString() is { } next; expected++)
        {
            page = await ReadAsync(http, $"{route}{path}&continuationToken={Uri.EscapeDataString(next)}", token, company);
            Assert.Equal(expected, page.GetProperty("page").GetInt32());
            Assert.Equal(total, page.GetProperty("totalCount").GetInt32());
            Assert.Equal(first.GetProperty("sourceSetToken").GetString(), page.GetProperty("sourceSetToken").GetString());
            rows.AddRange(page.GetProperty("items").EnumerateArray());
        }
        Assert.Equal(total, rows.Count);
        return rows;
    }

    private static async Task PostAsync(MyErpDbContext db, string sourceType, long sourceId, DateOnly date,
        params (StockDirection Direction, long Item, long Warehouse, long Location, decimal Quantity)[] lines)
    {
        var posting = new StockPostingService(db, new InventoryReferenceService(db, new InventoryReferenceGuard(db)),
            new FixedClock(Now));
        await posting.PostAsync(new InventoryPostingRequest(sourceType, sourceId, date,
            lines.Select((l, i) => new InventoryPostingLine(i + 1, l.Direction, l.Item, l.Warehouse, l.Location, l.Quantity))
                .ToArray()), Ct);
    }

    private static async Task<JsonElement> ReadAsync(HttpClient http, string path, string token, long company)
    {
        var response = await SendAsync(http, path, token, company);
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"{path} -> {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string errorCode)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(errorCode, problem.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
    }

    private async Task<long> NewCompanyAsync(string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateCompanyAsync("T" + Guid.NewGuid().ToString("N")[..12], name, Ct)).Id;
    }

    private async Task GrantAsync(long userId, long company, DataScope scope, params string[] permissions)
    {
        await using var services = factory.Services.CreateAsyncScope();
        var roles = services.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Inventory flow role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "ifr" + Guid.NewGuid().ToString("N")[..20];
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<SystemUserService>().CreateAsync(username, password, Ct);
        var challenge = await scope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (user.Id, (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
    }

    private MyErpDbContext Context(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(Now), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new UomDbModel(), new ItemDbModel(), new WarehouseDbModel(), new InventoryReferenceDbModel(),
             new StockMovementDbModel(), new InventoryReportManifestDbModel()], company);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, long companyId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        return client.SendAsync(request, Ct);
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
