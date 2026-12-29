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
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Modules.System.Domain;
using MyERP.Modules.System.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

// 本檔原始 SQL 只由測試產生的數字 ID 組成，沒有外部輸入。
#pragma warning disable EF1002

namespace MyERP.IntegrationTests;

/// <summary>
/// 資金帳戶期初 HTTP（REQ_F4115.12.3～12.5，ADR-283、ADR-308）：真實 SQL＋真實 SYS 授權與審批引擎。涵蓋建立、修改、版本衝突、
/// 欄位驗證、權限、公司隔離、送審、撤回、駁回後再送審、核准同交易過帳（傳票＋現金帳一筆），以及負數與零金額期初。
/// </summary>
public sealed class CashOpeningHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Root = "/api/v1/cm/cash-openings";
    private const string Password = "Strong pass 2026!";
    private const string EffectiveDate = "2026-11-10";
    private static readonly string[] Writer =
        ["CM.CASH_OPENING.VIEW", "CM.CASH_OPENING.CREATE", "CM.CASH_OPENING.EDIT", "CM.CASH_OPENING.SUBMIT"];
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
    public async Task CreateAndEditKeepOneVersionedDraftPerFundAccount()
    {
        // FI-CASH-038／040：201 草稿；同帳戶第二筆 409；修改遞增版本；舊版本 409；沒有傳票。
        var setup = await SetupAsync();
        var writer = await LoginAsync(setup.Company, Writer);
        await AssertProblemAsync(await writer.GetAsync($"{Root}/{setup.Bank}", Ct), HttpStatusCode.NotFound,
            "FI.CASH_OPENING.NOT_FOUND");

        var draft = await CreateAsync(writer, setup, "1000.25");
        Assert.Equal(("Draft", 1, 1000.25m, "TWD", "3101"), (draft.GetProperty("status").GetString(),
            draft.GetProperty("version").GetInt32(), draft.GetProperty("amount").GetDecimal(),
            draft.GetProperty("baseCurrency").GetString(), draft.GetProperty("offsetAccountCode").GetString()));
        await AssertProblemAsync(await writer.PostAsJsonAsync(Root, Body(setup, "5"), Ct), HttpStatusCode.Conflict,
            "FI.CASH_OPENING.ALREADY_EXISTS");

        using (var updated = await writer.PutAsJsonAsync($"{Root}/{setup.Bank}", Edit(setup, 1, "999999999999999.9999"), Ct))
        {
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            var saved = await updated.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal((2, 999999999999999.9999m), (saved.GetProperty("version").GetInt32(),
                saved.GetProperty("amount").GetDecimal()));
        }
        await AssertProblemAsync(await writer.PutAsJsonAsync($"{Root}/{setup.Bank}", Edit(setup, 1, "7"), Ct),
            HttpStatusCode.Conflict, "COMMON.CONCURRENCY.CONFLICT");
        Assert.Equal("Draft|2|0|0", await StateAsync(setup));
    }

    [Fact]
    public async Task InvalidAmountOffsetAndAccountAreRefusedWithoutSaving()
    {
        // FI-CASH-039／044／049：五位小數與非零缺對方科目 400；非權益科目、外幣帳戶 422；都不寫資料。
        var setup = await SetupAsync();
        var writer = await LoginAsync(setup.Company, Writer);
        foreach (var body in new[] { Body(setup, "1.00001"), Body(setup, "10", noOffset: true) })
            using (var response = await writer.PostAsJsonAsync(Root, body, Ct))
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemAsync(await writer.PostAsJsonAsync(Root, Body(setup, "10", offset: setup.BankLedger), Ct),
            HttpStatusCode.UnprocessableEntity, "FI.CASH_OPENING.OFFSET_ACCOUNT_INVALID");
        using (var foreign = await writer.PostAsJsonAsync(Root, Body(setup, "10", fund: setup.UsdBank), Ct))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, foreign.StatusCode);
        Assert.Equal(0, await SqlAsync<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.fi_cash_opening WHERE company_id={setup.Company}"));
    }

    [Fact]
    public async Task EachActionNeedsItsPermissionAndOtherCompaniesSeeNothing()
    {
        // FI-CASH-042／052：未登入 401；只有 VIEW 不可建立、修改、送審、撤回；其他公司 404；拒絕不改資料。
        var setup = await SetupAsync();
        using (var anonymous = factory.CreateClient())
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Root}/{setup.Bank}", Ct)).StatusCode);
        var writer = await LoginAsync(setup.Company, Writer);
        await CreateAsync(writer, setup, "10");

        var viewer = await LoginAsync(setup.Company, ["CM.CASH_OPENING.VIEW"]);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync($"{Root}/{setup.Bank}", Ct)).StatusCode);
        await AssertDeniedAsync(await viewer.PostAsJsonAsync(Root, Body(setup, "10"), Ct));
        await AssertDeniedAsync(await viewer.PutAsJsonAsync($"{Root}/{setup.Bank}", Edit(setup, 1, "11"), Ct));
        await AssertDeniedAsync(await ActAsync(viewer, setup, "submit", 1));
        await AssertDeniedAsync(await ActAsync(viewer, setup, "withdraw", 1));

        var other = await SetupAsync();
        var outsider = await LoginAsync(other.Company, Writer);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"{Root}/{setup.Bank}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ActAsync(outsider, setup, "submit", 1)).StatusCode);
        Assert.Equal("Draft|1|0|0", await StateAsync(setup));
    }

    [Fact]
    public async Task WithdrawAndRejectReturnTheOpeningForEditingAndApprovalPostsItOnce()
    {
        // FI-CASH-047／050／053：送審 Pending 不可修改；撤回 → Draft；駁回 → Rejected 無帳務；修改後再送審；
        // 核准 → Posted，傳票借 1102／貸 3101、現金帳一筆借方；已過帳不可再修改、送審或撤回。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, ["SYS.APPROVAL.VIEW", "SYS.APPROVAL.PROCESS"]);
        await FlowAsync(setup, approverId);
        var writer = await LoginAsync(setup.Company, Writer);
        await CreateAsync(writer, setup, "1000.25");

        var (version, _) = await SubmitAsync(writer, setup, 1, "Pending");
        await AssertProblemAsync(await writer.PutAsJsonAsync($"{Root}/{setup.Bank}", Edit(setup, version, "1"), Ct),
            HttpStatusCode.UnprocessableEntity, "FI.CASH_OPENING.INVALID_STATUS");
        await AssertProblemAsync(await ActAsync(writer, setup, "withdraw", version - 1), HttpStatusCode.Conflict,
            "COMMON.CONCURRENCY.CONFLICT");
        using (var withdrawn = await ActAsync(writer, setup, "withdraw", version))
        {
            Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
            var opening = (await withdrawn.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("opening");
            Assert.Equal("Draft", opening.GetProperty("status").GetString());
            version = opening.GetProperty("version").GetInt32();
        }

        (_, var instance) = await SubmitAsync(writer, setup, version, "Pending");
        await DecideAsync(approver, instance, "reject");
        var rejected = await ReadAsync(writer, setup);
        Assert.Equal("Rejected", rejected.GetProperty("status").GetString());
        Assert.Equal(2, rejected.GetProperty("approvalHistory").GetArrayLength());
        Assert.EndsWith("|0|0", await StateAsync(setup), StringComparison.Ordinal);
        using (var edited = await writer.PutAsJsonAsync($"{Root}/{setup.Bank}",
                   Edit(setup, rejected.GetProperty("version").GetInt32(), "1200.5"), Ct))
        {
            Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
            var saved = await edited.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal("Draft", saved.GetProperty("status").GetString());
            version = saved.GetProperty("version").GetInt32();
        }

        (_, instance) = await SubmitAsync(writer, setup, version, "Pending");
        await DecideAsync(approver, instance, "approve");
        var posted = await ReadAsync(writer, setup);
        Assert.Equal("Posted", posted.GetProperty("status").GetString());
        Assert.Equal("1102:1200.5000:0.0000|3101:0.0000:1200.5000", await JournalAsync(posted));
        version = posted.GetProperty("version").GetInt32();
        Assert.Equal($"Posted|{version}|1|1", await StateAsync(setup));
        await AssertProblemAsync(await writer.PutAsJsonAsync($"{Root}/{setup.Bank}", Edit(setup, version, "1"), Ct),
            HttpStatusCode.UnprocessableEntity, "FI.CASH_OPENING.INVALID_STATUS");
        foreach (var action in new[] { "submit", "withdraw" })
            await AssertProblemAsync(await ActAsync(writer, setup, action, version),
                HttpStatusCode.UnprocessableEntity, "FI.CASH_OPENING.INVALID_STATUS");
    }

    [Fact]
    public async Task WithoutApprovalStepsNegativePostsReversedAndZeroPostsNoJournal()
    {
        // FI-CASH-027／028／048：零步驟送審即過帳；負數期初借權益、貸銀行；零金額為 Posted 但沒有傳票與現金帳。
        var setup = await SetupAsync();
        var writer = await LoginAsync(setup.Company, Writer);
        await CreateAsync(writer, setup, "-300.5");
        await SubmitAsync(writer, setup, 1, "Posted");
        Assert.Equal("1102:0.0000:300.5000|3101:300.5000:0.0000", await JournalAsync(await ReadAsync(writer, setup)));
        Assert.EndsWith("|1|1", await StateAsync(setup), StringComparison.Ordinal);

        var empty = await SetupAsync();
        var second = await LoginAsync(empty.Company, Writer);
        await CreateAsync(second, empty, "0", noOffset: true);
        await SubmitAsync(second, empty, 1, "Posted");
        Assert.Equal(JsonValueKind.Null, (await ReadAsync(second, empty)).GetProperty("glJournalId").ValueKind);
        Assert.EndsWith("|0|0", await StateAsync(empty), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClosedPeriodRollsBackTheSubmission()
    {
        // FI-CASH-051：生效日沒有開放期間 → 過帳被拒，期初仍是 Draft v1，沒有傳票、現金帳或審批輪次。
        var setup = await SetupAsync();
        var writer = await LoginAsync(setup.Company, Writer);
        await CreateAsync(writer, setup, "10", date: "2026-10-31");
        using (var refused = await ActAsync(writer, setup, "submit", 1))
            Assert.InRange((int)refused.StatusCode, 400, 499);
        Assert.Equal("Draft|1|0|0", await StateAsync(setup));
        Assert.Equal(0, await SqlAsync<int>("SELECT COUNT(*) AS [Value] FROM dbo.sys_approval_instance " +
            $"WHERE company_id={setup.Company} AND document_type='CM.CASH_OPENING'"));
    }

    private sealed record Setup(long Company, long Bank, long UsdBank, long BankLedger, long Equity, HttpClient Admin);

    private static object Body(Setup setup, string amount, long? offset = null, long? fund = null, bool noOffset = false,
        string date = EffectiveDate) => new
        {
            fundAccountId = fund ?? setup.Bank, effectiveDate = date, amount,
            offsetAccountId = noOffset ? (long?)null : offset ?? setup.Equity
        };

    private static object Edit(Setup setup, int version, string amount) =>
        new { version, effectiveDate = EffectiveDate, amount, offsetAccountId = setup.Equity };

    private static async Task<JsonElement> CreateAsync(HttpClient client, Setup setup, string amount, bool noOffset = false,
        string date = EffectiveDate)
    {
        using var response = await client.PostAsJsonAsync(Root, Body(setup, amount, noOffset: noOffset, date: date), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static Task<HttpResponseMessage> ActAsync(HttpClient client, Setup setup, string action, int version) =>
        client.PostAsJsonAsync($"{Root}/{setup.Bank}/{action}", new { version }, Ct);

    private static async Task<(int Version, long Instance)> SubmitAsync(HttpClient client, Setup setup, int version,
        string expected)
    {
        using var response = await ActAsync(client, setup, "submit", version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(expected, body.GetProperty("opening").GetProperty("status").GetString());
        return (body.GetProperty("opening").GetProperty("version").GetInt32(),
            body.GetProperty("approval").GetProperty("instanceId").GetInt64());
    }

    private static async Task DecideAsync(HttpClient approver, long instance, string decision)
    {
        using var response = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instance}/{decision}",
            new { comment = "Checked", version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client, Setup setup)
    {
        using var response = await client.GetAsync($"{Root}/{setup.Bank}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task AssertDeniedAsync(HttpResponseMessage response) =>
        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(code, body.GetProperty("errorCode").GetString());
        }
    }

    /// <summary>Status | version | journals of the company | cash-book lines of the company.</summary>
    private Task<string> StateAsync(Setup setup) => SqlAsync<string>(
        $"SELECT CONCAT(status,'|',version,'|',(SELECT COUNT(*) FROM dbo.gl_journal WHERE company_id={setup.Company}),'|'," +
        $"(SELECT COUNT(*) FROM dbo.fi_cash_book_line WHERE company_id={setup.Company})) AS [Value] " +
        $"FROM dbo.fi_cash_opening WHERE company_id={setup.Company}");

    private Task<string> JournalAsync(JsonElement opening) => SqlAsync<string>(
        "SELECT STRING_AGG(CONCAT(account_code,':',debit,':',credit),'|') WITHIN GROUP (ORDER BY account_code) AS [Value] " +
        $"FROM dbo.gl_journal_line WHERE journal_id={opening.GetProperty("glJournalId").GetInt64()}");

    private async Task<T> SqlAsync<T>(string sql)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<T>(sql).SingleAsync(Ct);
    }

    /// <summary>公司＋本位幣 TWD＋USD；經 API 建立科目 1102 銀行、3101 期初權益，資金帳戶 BANK1（TWD）與 BANKUSD，2026-11 開放期間。</summary>
    private async Task<Setup> SetupAsync()
    {
        long companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
            companyId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
                "CO" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "Cash opening HTTP", Ct)).Id;
        long twdId, usdId;
        await using (var db = new MyErpDbContext(
                         new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
                         [new SystemOrganizationDbModel(), new CurrencyDbModel()], new FixedCompany(companyId)))
        {
            var twd = new Currency { CompanyId = companyId, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 0, IsBase = true };
            var usd = new Currency { CompanyId = companyId, Code = "USD", Name = "US dollar", DecimalPlaces = 2 };
            db.AddRange(twd, usd);
            await db.SaveChangesAsync(Ct);
            (twdId, usdId) = (twd.Id, usd.Id);
        }

        var admin = await LoginAsync(companyId, [], fullAccess: true);
        async Task<long> PostAsync(string url, object body)
        {
            using var response = await admin.PostAsJsonAsync(url, body, Ct);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        Task<long> AccountAsync(string code, string name, long? parentId, string? accountType) =>
            PostAsync("/api/v1/md/accounts", new { code, name, parentId, accountType });
        var bankLedger = await AccountAsync("1102", "Bank", await AccountAsync("1", "Assets", null, "Asset"), null);
        var equity = await AccountAsync("3101", "Opening equity", await AccountAsync("3", "Equity", null, "Equity"), null);
        Task<long> FundAsync(string code, long currencyId) => PostAsync("/api/v1/md/fund-accounts", new
        {
            code, name = code, currencyId, fundType = "Bank", bankName = "Mega", bankAccountNo = code, ledgerAccountId = bankLedger
        });
        var bank = await FundAsync("BANK1", twdId);
        var usdBank = await FundAsync("BANKUSD", usdId);
        using (var period = await admin.PostAsJsonAsync("/api/v1/gl/periods",
                   new { startDate = "2026-11-01", endDate = "2026-11-30" }, Ct))
            Assert.Equal(HttpStatusCode.Created, period.StatusCode);
        return new(companyId, bank, usdBank, bankLedger, equity, admin);
    }

    private static async Task FlowAsync(Setup setup, long approverId)
    {
        using var response = await setup.Admin.PostAsJsonAsync("/api/v1/sys/approval-flows", new
        {
            documentType = "CM.CASH_OPENING", name = "Cash opening", allowSelfApproval = false,
            steps = new object[] { new { name = "Finance manager", approverType = "User", userId = approverId } }
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<HttpClient> LoginAsync(long companyId, string[] permissions, bool fullAccess = false) =>
        (await LoginWithIdAsync(companyId, permissions, fullAccess)).Client;

    private async Task<(long UserId, HttpClient Client)> LoginWithIdAsync(long companyId, string[] permissions,
        bool fullAccess = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var roles = services.GetRequiredService<RoleService>();
        var role = await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12], "Cash opening role",
            null, DataScope.Company, fullAccess, permissions), Ct);
        var username = "co" + Guid.NewGuid().ToString("N")[..20];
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
        return (user.Id, client);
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
