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
/// WU-BI-002c4（REQ_F4117.4.1～3，BI-INV-FREEZE-005／007，ADR-265）：BI 庫存三報表 facade 以真實 SQL／HTTP 驗證——
/// 每頁同時要求 BI.INVENTORY_REPORT.VIEW 與 INV.REPORT.VIEW；只委派 INV owner 契約，結果與 INV 路由一致；
/// BI 首頁的 sourceSetToken 可開 BI／INV 其他視圖；BI 權限在頁間被收回時下一頁 403，不回放保存集合。
/// </summary>
public sealed class BiInventoryFlowReportHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string BiView = "BI.INVENTORY_REPORT.VIEW";
    private const string BiExport = "BI.INVENTORY_REPORT.EXPORT";
    private const string BiDetail = "/api/v1/bi/reports/inventory-flow-detail";
    private const string BiBalance = "/api/v1/bi/reports/inventory-balance";
    private const string BiSummary = "/api/v1/bi/reports/inventory-flow-summary";
    private const string InvDetail = "/api/v1/inv/reports/inventory-flow-detail";
    private const string InvSummary = "/api/v1/inv/reports/inventory-flow-summary";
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
    public async Task BI_INV_FREEZE_005_BiFacadeRequiresBothGrantsAndServesTheInvOwnerSetUnchanged()
    {
        var company = await NewCompanyAsync("BI INV facade");
        var foreign = await NewCompanyAsync("BI INV foreign");
        using var http = factory.CreateClient();
        var (bothId, bothToken) = await CreateUserAsync(http);
        var (biOnlyId, biOnlyToken) = await CreateUserAsync(http);
        var (invOnlyId, invOnlyToken) = await CreateUserAsync(http);
        var (branchId, branchToken) = await CreateUserAsync(http);
        await GrantAsync(bothId, company, DataScope.Company, BiView, InventoryPermissions.ReportView);
        await GrantAsync(biOnlyId, company, DataScope.Company, BiView);
        await GrantAsync(invOnlyId, company, DataScope.Company, InventoryPermissions.ReportView);
        await GrantAsync(branchId, company, DataScope.Branch, BiView, InventoryPermissions.ReportView);

        long x, warehouse, a, b;
        await using (var db = Context(company))
        {
            var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, Ct);
            x = (await new ItemService(db).CreateAsync("X" + company, "Item X", null, unit.Id, null, null, Ct)).Id;
            warehouse = (await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, Ct)).Id;
            a = (await new StorageLocationService(db).CreateAsync(warehouse, "A" + company, "A", Ct)).Id;
            b = (await new StorageLocationService(db).CreateAsync(warehouse, "B" + company, "B", Ct)).Id;
            await PostAsync(db, "BI_OPEN", 1, Day.AddDays(-1), (StockDirection.In, x, warehouse, a, 5m));
            await PostAsync(db, "BI_TRANSFER", 2, Day,
                (StockDirection.Out, x, warehouse, a, 2m), (StockDirection.In, x, warehouse, b, 2m));
            await PostAsync(db, "BI_RECEIPT", 3, Day, (StockDirection.In, x, warehouse, a, 1.25m));
        }

        var path = "?from=2028-02-29&through=2028-02-29&pageSize=2";
        foreach (var route in new[] { BiDetail, BiBalance, BiSummary })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(route + path, Ct)).StatusCode);
            foreach (var denied in new[] { biOnlyToken, invOnlyToken, branchToken })
                await AssertProblemAsync(await SendAsync(http, route + path, denied, company),
                    HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, route + path, bothToken, foreign)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, $"{route}?from=2028-03-01&through=2028-02-29", bothToken, company),
                HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        }
        // Denied and invalid requests captured nothing.
        await using (var db = Context(company))
            Assert.Equal(0, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS Value FROM dbo.inv_report_manifest WHERE company_id = {company}").SingleAsync(Ct));

        var biFirst = await ReadAsync(http, BiDetail + path, bothToken, company);
        var sourceSet = biFirst.GetProperty("sourceSetToken").GetString()!;
        var biRows = await AllPagesAsync(http, BiDetail, path, biFirst, bothToken, company);
        Assert.Equal(3, biRows.Count);
        Assert.Equal(3, biFirst.GetProperty("totals").GetProperty("movementCount").GetInt32());
        Assert.Equal(1, biFirst.GetProperty("totals").GetProperty("openingRowCount").GetInt32());

        // The INV owner route serves the same frozen rows from the BI-issued source-set token (one owner protocol).
        var invFromBiSet = await ReadAsync(http,
            $"{InvDetail}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", bothToken, company);
        var invRows = await AllPagesAsync(http, InvDetail, path, invFromBiSet, bothToken, company);
        Assert.Equal(biRows.Select(r => r.GetRawText()), invRows.Select(r => r.GetRawText()));

        // Backdated commit after capture stays out of every BI view opened from the saved set.
        await using (var db = Context(company))
            await PostAsync(db, "BI_LATE", 4, Day, (StockDirection.In, x, warehouse, a, 9m));
        var balance = await ReadAsync(http,
            $"{BiBalance}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", bothToken, company);
        var balanceRows = await AllPagesAsync(http, BiBalance, path, balance, bothToken, company);
        Assert.Equal(2, balanceRows.Count);
        var atA = Assert.Single(balanceRows, r => r.GetProperty("locationId").GetInt64() == a);
        Assert.Equal(5m, atA.GetProperty("openingQuantity").GetDecimal());
        Assert.Equal(1.25m, atA.GetProperty("inboundQuantity").GetDecimal());
        Assert.Equal(2m, atA.GetProperty("outboundQuantity").GetDecimal());
        Assert.Equal(4.25m, atA.GetProperty("closingQuantity").GetDecimal());
        Assert.Equal(2m, Assert.Single(balanceRows, r => r.GetProperty("locationId").GetInt64() == b)
            .GetProperty("closingQuantity").GetDecimal());

        var summary = await ReadAsync(http,
            $"{BiSummary}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", bothToken, company);
        var summaryRows = await AllPagesAsync(http, BiSummary, path, summary, bothToken, company);
        var invSummary = await ReadAsync(http,
            $"{InvSummary}{path}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", bothToken, company);
        Assert.Equal(summaryRows.Select(r => r.GetRawText()),
            (await AllPagesAsync(http, InvSummary, path, invSummary, bothToken, company)).Select(r => r.GetRawText()));
        Assert.Equal(biRows.Count, summaryRows.Sum(r => r.GetProperty("movementCount").GetInt32()));
        Assert.Equal(biRows.Sum(r => r.GetProperty("quantity").GetDecimal()),
            summaryRows.Sum(r => r.GetProperty("quantity").GetDecimal()));

        // A fresh BI request is a new capture and sees the late commit once.
        var fresh = await ReadAsync(http, BiDetail + path, bothToken, company);
        Assert.Equal(4, fresh.GetProperty("totalCount").GetInt32());
        Assert.NotEqual(sourceSet, fresh.GetProperty("sourceSetToken").GetString());

        // Owner errors keep INV's named codes through the BI route.
        await AssertProblemAsync(await SendAsync(http,
            $"{BiDetail}{path}&continuationToken=abc", bothToken, company),
            HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        var cursor = fresh.GetProperty("nextToken").GetString()!;
        await using (var db = Context(company))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.inv_report_manifest SET expires_at = DATEADD(MINUTE, -20, SYSDATETIMEOFFSET()) WHERE company_id = {company}", Ct);
        await AssertProblemAsync(await SendAsync(http,
            $"{BiDetail}{path}&continuationToken={Uri.EscapeDataString(cursor)}", bothToken, company),
            HttpStatusCode.Conflict, "INV.REPORT.MANIFEST_EXPIRED");

        // BI grant revoked between pages: the next BI page is denied; the role change also voids the cursor at INV.
        var again = await ReadAsync(http, BiDetail + path, bothToken, company);
        var againCursor = again.GetProperty("nextToken").GetString()!;
        await GrantAsync(bothId, company, DataScope.Company, InventoryPermissions.ReportView);
        await AssertProblemAsync(await SendAsync(http,
            $"{BiDetail}{path}&continuationToken={Uri.EscapeDataString(againCursor)}", bothToken, company),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        await AssertProblemAsync(await SendAsync(http,
            $"{InvDetail}{path}&continuationToken={Uri.EscapeDataString(againCursor)}", bothToken, company),
            HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
    }

    /// <summary>
    /// WU-BI-002c6c（BI-INV-EXP-006／009，ADR-269）：匯出以畫面的 sourceSetToken 逐頁讀完同一 INV 保存集合——
    /// 畫面後才過帳的異動不入檔、不另建 manifest；三語、無合計列；缺 EXPORT 403、匿名 401、改每頁筆數 400。
    /// </summary>
    [Fact]
    public async Task BI_INV_EXP_009_ExportWritesTheViewedInvSetOnlyAndNeedsTheExportGrant()
    {
        var company = await NewCompanyAsync("BI INV export");
        using var http = factory.CreateClient();
        var (fullId, fullToken) = await CreateUserAsync(http);
        var (viewId, viewToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(fullId, company, DataScope.Company, BiView, BiExport, InventoryPermissions.ReportView);
        await GrantAsync(viewId, company, DataScope.Company, BiView, InventoryPermissions.ReportView);
        await GrantAsync(otherId, company, DataScope.Company, BiView, BiExport, InventoryPermissions.ReportView);

        long x, warehouse, a, b;
        await using (var db = Context(company))
        {
            var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, Ct);
            x = (await new ItemService(db).CreateAsync("X" + company, "Item X", null, unit.Id, null, null, Ct)).Id;
            warehouse = (await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, Ct)).Id;
            a = (await new StorageLocationService(db).CreateAsync(warehouse, "A" + company, "A", Ct)).Id;
            b = (await new StorageLocationService(db).CreateAsync(warehouse, "B" + company, "B", Ct)).Id;
            await PostAsync(db, "OPENING_STOCK", 1, Day.AddDays(-1), (StockDirection.In, x, warehouse, a, 5m));
            await PostAsync(db, "TRANSFER", 2, Day,
                (StockDirection.Out, x, warehouse, a, 2m), (StockDirection.In, x, warehouse, b, 2m));
            await PostAsync(db, "BI_RECEIPT", 3, Day, (StockDirection.In, x, warehouse, a, 1.25m));
        }

        var path = "?from=2028-02-29&through=2028-02-29&pageSize=1";
        var viewed = await ReadAsync(http, BiDetail + path, fullToken, company);
        Assert.Equal(3, viewed.GetProperty("totalCount").GetInt32());
        var set = Uri.EscapeDataString(viewed.GetProperty("sourceSetToken").GetString()!);
        await using (var db = Context(company))
            await PostAsync(db, "OTHER_RECEIPT", 4, Day, (StockDirection.In, x, warehouse, a, 9m));
        var manifests = await ManifestCountAsync(company);

        var detail = await SendAsync(http, $"{BiDetail}/export{path}&sourceSetToken={set}", fullToken, company, "en");
        Assert.True(detail.StatusCode == HttpStatusCode.OK, await detail.Content.ReadAsStringAsync(Ct));
        Assert.Equal("text/csv", detail.Content.Headers.ContentType!.MediaType);
        Assert.Contains("inventory-flow-detail-20280229-20280229.csv",
            detail.Content.Headers.ContentDisposition!.ToString());
        var bytes = await detail.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = Lines(bytes);
        Assert.Equal("Source type,Movement ID,Source ID,Source line no,Direction,Item ID,Warehouse ID,Location ID,"
            + "Quantity,Business date,Posted at", lines[0]);
        Assert.Equal(4, lines.Length); // header + 3 viewed movements; the later OTHER_RECEIPT is absent
        Assert.Equal(2, lines.Count(l => l.StartsWith("Stock transfer,", StringComparison.Ordinal)));
        Assert.Contains(lines.Select(TrimZeros), l => l.StartsWith("BI_RECEIPT,", StringComparison.Ordinal)
            && l.Contains($",In,{x},{warehouse},{a},1.25,2028-02-29,", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("Other receipt", StringComparison.Ordinal));
        Assert.Equal("3", detail.Headers.GetValues("X-Export-Row-Count").Single());

        var balance = await SendAsync(http, $"{BiBalance}/export{path}&sourceSetToken={set}", fullToken, company);
        Assert.Equal(HttpStatusCode.OK, balance.StatusCode);
        var balanceLines = Lines(await balance.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal("物料 ID,倉庫 ID,儲位 ID,期初數量,入庫數量,出庫數量,期末數量,負結存", balanceLines[0]);
        Assert.Equal(3, balanceLines.Length); // no total row
        Assert.Contains($"{x},{warehouse},{a},5,1.25,2,4.25,否", balanceLines.Select(TrimZeros));
        Assert.Contains($"{x},{warehouse},{b},0,2,0,2,否", balanceLines.Select(TrimZeros));

        var summary = await SendAsync(http, $"{BiSummary}/export{path}&sourceSetToken={set}", fullToken, company,
            "zh-CN");
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        var summaryLines = Lines(await summary.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal("物料 ID,仓库 ID,储位 ID,方向,异动笔数,数量", summaryLines[0]);
        Assert.Equal(3, summaryLines.Skip(1).Sum(l => int.Parse(l.Split(',')[4], CultureInfo.InvariantCulture)));
        Assert.Contains(summaryLines, l => TrimZeros(l) == $"{x},{warehouse},{a},出库,1,2");

        // Export reopened the saved set only: no new capture.
        Assert.Equal(manifests, await ManifestCountAsync(company));

        foreach (var route in new[] { BiDetail, BiBalance, BiSummary })
        {
            var export = $"{route}/export{path}&sourceSetToken={set}";
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(export, Ct)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, export, viewToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            await AssertProblemAsync(await SendAsync(http, export, otherToken, company),
                HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
            await AssertProblemAsync(await SendAsync(http,
                    $"{route}/export?from=2028-02-29&through=2028-02-29&pageSize=2&sourceSetToken={set}", fullToken,
                    company), HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
            await AssertProblemAsync(await SendAsync(http, $"{route}/export{path}", fullToken, company),
                HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        }
    }

    private static string[] Lines(byte[] bytes) =>
        System.Text.Encoding.UTF8.GetString(bytes).TrimStart('﻿')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    /// <summary>SQL decimal(19,6) round-trips with trailing zeros (2.000000); compare quantities by value text.</summary>
    private static string TrimZeros(string line) => string.Join(',', line.Split(',').Select(c =>
        c.Contains('.', StringComparison.Ordinal) && decimal.TryParse(c, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
            ? d.ToString("G29", CultureInfo.InvariantCulture)
            : c));

    private async Task<int> ManifestCountAsync(long company)
    {
        await using var db = Context(company);
        return await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM dbo.inv_report_manifest WHERE company_id = {company}").SingleAsync(Ct);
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
            "BI inventory flow role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "bif" + Guid.NewGuid().ToString("N")[..20];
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

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, long companyId,
        string? language = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (language is not null) request.Headers.AcceptLanguage.ParseAdd(language);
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
