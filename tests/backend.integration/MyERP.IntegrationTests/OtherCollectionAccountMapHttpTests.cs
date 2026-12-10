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
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Security;

// 本檔原始 SQL 只由測試產生的數字 ID 組成，沒有外部輸入。
#pragma warning disable EF1002

namespace MyERP.IntegrationTests;

/// <summary>
/// FI-OC-MAP-HTTP-001～006（WU-FI-007b2b，REQ_F4116.2.7，BR-FI-052）：其他收款收入類別對照維護 HTTP。真實 SQL＋真實 API：
/// 路由與 Swagger、GL.OTHER_COLLECTION_MAP.VIEW／EDIT 分權、每個 MD 收入類別一列（含未設定、停用類別，排除支出類別）、
/// 單列建立／修改以列版本樂觀鎖、零變更不遞增、稽核、400 逐欄、404 類別、422 支出類別與非收入科目（AR 控制、未分配收款
/// 清算、銀行、費用、成本、停用、非末級、不存在）、跨公司隔離、映射中的科目 MD 不可刪除。
/// </summary>
public sealed class OtherCollectionAccountMapHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Map = "/api/v1/gl/other-collection-account-map";
    private const string Password = "Strong pass 2026!";
    private static readonly string[] Editor = ["GL.OTHER_COLLECTION_MAP.VIEW", "GL.OTHER_COLLECTION_MAP.EDIT"];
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
    public async Task RoutesRequireAuthenticationAndAppearInOpenApi()
    {
        // FI-OC-MAP-HTTP-001：未登入 401；Swagger 有列表 GET 與單列 PUT，沒有 DELETE。
        using var client = factory.CreateClient();
        using (var get = await client.GetAsync(Map, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        using (var put = await client.PutAsJsonAsync($"{Map}/1", new { version = 0, incomeAccountCode = "4101" }, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
        using var swagger = await client.GetAsync("/openapi/v1.json", Ct);
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        Assert.True(paths.GetProperty(Map).TryGetProperty("get", out _));
        var item = paths.GetProperty(Map + "/{incomeCategoryId}");
        Assert.True(item.TryGetProperty("put", out _));
        Assert.False(item.TryGetProperty("delete", out _));
    }

    [Fact]
    public async Task ViewAndEditAreSeparatePermissions()
    {
        // FI-OC-MAP-HTTP-002：VIEW 只可讀；只有 EDIT 不可讀；其他收款單據、其他付款對照或收款映射權限都不能讀寫本對照。
        // 拒絕不寫資料。
        var setup = await SetupAsync();
        var viewer = await LoginAsync(setup.Company, ["GL.OTHER_COLLECTION_MAP.VIEW"]);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(Map, Ct)).StatusCode);
        await AssertDeniedAsync(await viewer.PutAsJsonAsync($"{Map}/{setup.Misc}", Body(0, "4101"), Ct));
        var editOnly = await LoginAsync(setup.Company, ["GL.OTHER_COLLECTION_MAP.EDIT"]);
        await AssertDeniedAsync(await editOnly.GetAsync(Map, Ct));
        var collector = await LoginAsync(setup.Company,
        [
            "AR.OTHER_COLLECTION.VIEW", "AR.OTHER_COLLECTION.CREATE", "GL.COLLECTION_MAP.VIEW", "GL.COLLECTION_MAP.EDIT",
            "GL.OTHER_PAYMENT_MAP.VIEW", "GL.OTHER_PAYMENT_MAP.EDIT"
        ]);
        await AssertDeniedAsync(await collector.GetAsync(Map, Ct));
        await AssertDeniedAsync(await collector.PutAsJsonAsync($"{Map}/{setup.Misc}", Body(0, "4101"), Ct));
        Assert.Equal(0, await MapCountAsync(setup.Company));
    }

    [Fact]
    public async Task ListHasOneRowPerIncomeCategoryWithLabels()
    {
        // FI-OC-MAP-HTTP-003：每個收入類別（含停用）一列，依代碼排序；支出類別不列；未設定列 configured=false、version 0；
        // 已設定列帶 MD 科目代碼／名稱／可用狀態；他公司的對照不出現。
        var setup = await SetupAsync();
        var other = await SetupAsync();
        var editor = await LoginAsync(setup.Company, Editor);
        Assert.Equal(HttpStatusCode.OK, (await editor.PutAsJsonAsync($"{Map}/{setup.Misc}", Body(0, "4101"), Ct)).StatusCode);
        var otherEditor = await LoginAsync(other.Company, Editor);
        Assert.Equal(HttpStatusCode.OK,
            (await otherEditor.PutAsJsonAsync($"{Map}/{other.Rent}", Body(0, "4102"), Ct)).StatusCode);

        var rows = await ListAsync(editor);
        Assert.Equal(["MISCINC", "OLDINC", "RENTINC"], rows.Select(x => x.GetProperty("incomeCategoryCode").GetString()));
        var misc = rows[0];
        Assert.Equal((setup.Misc, "雜項收入", true, true, 1, "4101", "Sales", true),
            (misc.GetProperty("incomeCategoryId").GetInt64(), misc.GetProperty("incomeCategoryName").GetString(),
                misc.GetProperty("incomeCategoryActive").GetBoolean(), misc.GetProperty("configured").GetBoolean(),
                misc.GetProperty("version").GetInt32(), misc.GetProperty("incomeAccount").GetProperty("code").GetString(),
                misc.GetProperty("incomeAccount").GetProperty("name").GetString(),
                misc.GetProperty("incomeAccount").GetProperty("isUsable").GetBoolean()));
        Assert.False(rows[1].GetProperty("incomeCategoryActive").GetBoolean());
        foreach (var unset in rows.Skip(1))
        {
            Assert.False(unset.GetProperty("configured").GetBoolean());
            Assert.Equal(0, unset.GetProperty("version").GetInt32());
            Assert.Equal(JsonValueKind.Null, unset.GetProperty("incomeAccount").ValueKind);
        }
    }

    [Fact]
    public async Task CreateUpdateAndZeroChangeFollowVersionAndAreAudited()
    {
        // FI-OC-MAP-HTTP-004：版本 0 建立（v1、changed）；同科目（去空白）changed=false 不遞增；改科目 v2；
        // 舊版本與已存在時用 0 都 409；停用類別仍可設定；稽核 CREATE,UPDATE,CREATE。
        var setup = await SetupAsync();
        var editor = await LoginAsync(setup.Company, Editor);
        var created = await SaveAsync(editor, setup.Rent, Body(0, " 4102 "));
        Assert.True(created.GetProperty("changed").GetBoolean());
        Assert.Equal((1, "4102"), (created.GetProperty("row").GetProperty("version").GetInt32(),
            created.GetProperty("row").GetProperty("incomeAccount").GetProperty("code").GetString()));
        var same = await SaveAsync(editor, setup.Rent, Body(1, "4102"));
        Assert.False(same.GetProperty("changed").GetBoolean());
        Assert.Equal(1, same.GetProperty("row").GetProperty("version").GetInt32());
        var updated = await SaveAsync(editor, setup.Rent, Body(1, "4101"));
        Assert.True(updated.GetProperty("changed").GetBoolean());
        Assert.Equal(2, updated.GetProperty("row").GetProperty("version").GetInt32());
        await AssertProblemAsync(await editor.PutAsJsonAsync($"{Map}/{setup.Rent}", Body(1, "4102"), Ct),
            HttpStatusCode.Conflict, "FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT");
        await AssertProblemAsync(await editor.PutAsJsonAsync($"{Map}/{setup.Rent}", Body(0, "4102"), Ct),
            HttpStatusCode.Conflict, "FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT");
        var inactive = await SaveAsync(editor, setup.OldInc, Body(0, "4102"));
        Assert.Equal(1, inactive.GetProperty("row").GetProperty("version").GetInt32());

        Assert.Equal($"{setup.Accounts["4101"]}|2", await SqlAsync<string>(
            $"SELECT CONCAT(income_account_id, '|', version) AS [Value] FROM dbo.gl_other_collection_account_map WHERE company_id={setup.Company} AND income_category_id={setup.Rent}"));
        Assert.Equal("CREATE,UPDATE,CREATE", await SqlAsync<string>(
            $"SELECT STRING_AGG(action, ',') WITHIN GROUP (ORDER BY id) AS [Value] FROM dbo.sys_audit_log WHERE table_name='gl_other_collection_account_map' AND company_id={setup.Company}"));
    }

    [Fact]
    public async Task InvalidInputCategoryAndAccountsAreRejectedWithoutWriting()
    {
        // FI-OC-MAP-HTTP-005：400 逐欄（空科目、負版本、超長）；404 不存在／他公司類別；422 支出類別；
        // 422 FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID 並帶 reason：不存在、停用、非末級、AR 控制（資產）、未分配收款清算（負債）、
        // 銀行（資產）、費用、成本。全部不寫入。
        var setup = await SetupAsync();
        var other = await SetupAsync();
        var editor = await LoginAsync(setup.Company, Editor);

        using (var invalid = await editor.PutAsJsonAsync($"{Map}/{setup.Misc}",
                   new { version = -1, incomeAccountCode = " " }, Ct))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            var errors = (await invalid.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
            Assert.True(errors.TryGetProperty("version", out _));
            Assert.True(errors.TryGetProperty("incomeAccountCode", out _));
        }
        Assert.Equal(HttpStatusCode.BadRequest,
            (await editor.PutAsJsonAsync($"{Map}/{setup.Misc}", Body(0, new string('4', 31)), Ct)).StatusCode);
        await AssertProblemAsync(await editor.PutAsJsonAsync($"{Map}/999999999", Body(0, "4101"), Ct),
            HttpStatusCode.NotFound, "FI.OTHER_COLLECTION_MAP.CATEGORY_NOT_FOUND");
        await AssertProblemAsync(await editor.PutAsJsonAsync($"{Map}/{other.Misc}", Body(0, "4101"), Ct),
            HttpStatusCode.NotFound, "FI.OTHER_COLLECTION_MAP.CATEGORY_NOT_FOUND");
        await AssertProblemAsync(await editor.PutAsJsonAsync($"{Map}/{setup.Expense}", Body(0, "4101"), Ct),
            HttpStatusCode.UnprocessableEntity, "FI.OTHER_COLLECTION_MAP.CATEGORY_INVALID");

        foreach (var (code, reason) in new[]
                 {
                     ("9999", "MD.ACCOUNT.NOT_FOUND"), ("4199", "MD.ACCOUNT.INACTIVE"), ("4", "MD.ACCOUNT.NOT_POSTABLE"),
                     ("1131", "FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT"),
                     ("2181", "FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT"),
                     ("1102", "FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT"),
                     ("6101", "FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT"),
                     ("5101", "FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT")
                 })
        {
            using var response = await editor.PutAsJsonAsync($"{Map}/{setup.Misc}", Body(0, code), Ct);
            var problem = await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity,
                "FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID");
            Assert.Equal(reason, problem.GetProperty("reason").GetString());
            Assert.Equal("incomeAccountCode", problem.GetProperty("field").GetString());
        }
        Assert.Equal(0, await MapCountAsync(setup.Company));
    }

    [Fact]
    public async Task MappedAccountIsInUseForMasterData()
    {
        // FI-OC-MAP-HTTP-006：對照中的科目（以 ID 儲存）在 MD 視為使用中，刪除 409 MD.ACCOUNT.IN_USE；未對照的科目可刪除。
        var setup = await SetupAsync();
        var editor = await LoginAsync(setup.Company, Editor);
        await SaveAsync(editor, setup.Misc, Body(0, "4101"));
        await AssertProblemAsync(await setup.Admin.DeleteAsync($"/api/v1/md/accounts/{setup.Accounts["4101"]}?version=1", Ct),
            HttpStatusCode.Conflict, "MD.ACCOUNT.IN_USE");
        Assert.Equal(HttpStatusCode.NoContent,
            (await setup.Admin.DeleteAsync($"/api/v1/md/accounts/{setup.Accounts["4102"]}?version=1", Ct)).StatusCode);
    }

    private static object Body(int version, string code) => new { version, incomeAccountCode = code };

    private static async Task<JsonElement> SaveAsync(HttpClient client, long categoryId, object body)
    {
        using var response = await client.PutAsJsonAsync($"{Map}/{categoryId}", body, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement[]> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Map, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items").EnumerateArray()];
    }

    private static async Task AssertDeniedAsync(HttpResponseMessage response)
    {
        using (response)
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status,
        string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, problem.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem;
    }

    private Task<int> MapCountAsync(long companyId) => SqlAsync<int>(
        $"SELECT COUNT(*) AS [Value] FROM dbo.gl_other_collection_account_map WHERE company_id={companyId}");

    private async Task<T> SqlAsync<T>(string sql)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<T>(sql).SingleAsync(Ct);
    }

    private sealed record Setup(long Company, long Misc, long Rent, long OldInc, long Expense,
        IReadOnlyDictionary<string, long> Accounts, HttpClient Admin);

    /// <summary>
    /// 公司經 SYS 服務建立；其餘經 MD API：科目 1 資產（1102 銀行、1131 應收控制）、2 負債（2181 未分配收款）、
    /// 4 收入（4101 銷售、4102 租金收入、4199 停用）、5 成本（5101）、6 費用（6101）；收入類別 MISCINC、RENTINC、
    /// OLDINC（停用），支出類別 COURIER。
    /// </summary>
    private async Task<Setup> SetupAsync()
    {
        long companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
            companyId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
                "OC" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "Other collection map", Ct)).Id;
        var admin = await LoginAsync(companyId, [], fullAccess: true);
        var accounts = new Dictionary<string, long>(StringComparer.Ordinal);
        async Task AccountAsync(string code, string name, string? parent, string? type)
        {
            using var response = await admin.PostAsJsonAsync("/api/v1/md/accounts", new
            {
                code, name, parentId = parent is null ? (long?)null : accounts[parent], accountType = type
            }, Ct);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            accounts[code] = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        foreach (var (code, name, type) in new[]
                 {
                     ("1", "Assets", "Asset"), ("2", "Liabilities", "Liability"), ("4", "Revenue", "Revenue"),
                     ("5", "Cost", "Cost"), ("6", "Expenses", "Expense")
                 })
            await AccountAsync(code, name, null, type);
        foreach (var (code, name, parent) in new[]
                 {
                     ("1102", "Bank", "1"), ("1131", "Receivable", "1"), ("2181", "Unapplied collection", "2"),
                     ("4101", "Sales", "4"), ("4102", "Rent income", "4"), ("4199", "Old income", "4"),
                     ("5101", "Freight cost", "5"), ("6101", "Freight", "6")
                 })
            await AccountAsync(code, name, parent, null);
        using (var deactivate = await admin.PutAsJsonAsync($"/api/v1/md/accounts/{accounts["4199"]}",
                   new { name = "Old income", balanceDirection = "Credit", isActive = false, version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        async Task<long> CategoryAsync(string code, string name, string direction)
        {
            using var response = await admin.PostAsJsonAsync("/api/v1/md/income-expense-categories",
                new { code, name, direction, ledgerAccountId = (long?)null }, Ct);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        var misc = await CategoryAsync("MISCINC", "雜項收入", "Income");
        var rent = await CategoryAsync("RENTINC", "租金收入", "Income");
        var oldInc = await CategoryAsync("OLDINC", "舊收入", "Income");
        var expense = await CategoryAsync("COURIER", "快遞費", "Expense");
        using (var deactivate = await admin.PutAsJsonAsync($"/api/v1/md/income-expense-categories/{oldInc}",
                   new { name = "舊收入", direction = "Income", ledgerAccountId = (long?)null, isActive = false, version = 1 },
                   Ct))
            Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        return new(companyId, misc, rent, oldInc, expense, accounts, admin);
    }

    private async Task<HttpClient> LoginAsync(long companyId, string[] permissions, bool fullAccess = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var roles = services.GetRequiredService<RoleService>();
        var role = await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Other collection map role", null, DataScope.Company, fullAccess, permissions), Ct);
        var username = "oc" + Guid.NewGuid().ToString("N")[..20];
        var user = await services.GetRequiredService<SystemUserService>().CreateAsync(username, Password, Ct);
        await roles.AssignAsync(user.Id, companyId, new UserCompanyAssignment(null, null, true, true, [role.Id]), Ct);
        var challenge = await services.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var client = factory.CreateClient();
        clients.Add(client);
        using var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
        client.DefaultRequestHeaders.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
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
