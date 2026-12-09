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
/// FI-AP-PAY-WF-001～005（WU-FI-006b1，REQ_F4116.3.4／3.5，BR-FI-048、BR-FI-171）：採購付款送審／撤回與 SYS 最終審批
/// 同交易過帳，經真實 HTTP、真實 SQL、真實 SYS 審批引擎與授權。核准 → 借 1191 暫付款／貸 1102 銀行、
/// <c>ap_payment_source</c> 未核銷＝金額、現金帳貸方一筆、單據 Posted；駁回 → Rejected 無帳務；零步驟送審即過帳；
/// 過帳失敗整筆回滾（單據、SYS 輪次皆不留）；AP.PAYMENT.SUBMIT 分權、跨公司 404、雙送審只一筆成功。
/// </summary>
public sealed class PurchasePaymentWorkflowHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Root = "/api/v1/ap/purchase-payments";
    private const string Password = "Strong pass 2026!";
    private const string BusinessDate = "2026-11-10";
    private static readonly string[] Writer =
        ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE", "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE", "AP.PAYMENT.SUBMIT"];
    private static readonly string[] Approver = ["SYS.APPROVAL.VIEW", "SYS.APPROVAL.PROCESS"];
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
    public async Task FI_AP_PAY_WF_001_SubmitWithdrawAndFinalApprovalPostInTheSameDecision()
    {
        // 正常／狀態：一步流程送審 → Pending v2、無過帳；Pending 不可修改、刪除、再送審（422）；舊版本撤回 409；
        // 撤回 → Draft v3、SYS 輪次 Cancelled；再送審 → 審批人核准 → 同一決定內過帳：Posted、借 1191／貸 1102、
        // 來源未核銷＝金額、現金帳一筆；已過帳不可撤回、修改或刪除（422）。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, Approver);
        await FlowAsync(setup, approverId);
        var writer = await LoginAsync(setup.Company, Writer);
        var id = await CreateAsync(writer, setup, "PAY-WF-1", 750.25m);

        var submitted = await SubmitAsync(writer, id, 1, HttpStatusCode.OK);
        Assert.Equal(("Pending", 2, "Pending"), (submitted.GetProperty("status").GetString(),
            submitted.GetProperty("version").GetInt32(), submitted.GetProperty("approval").GetProperty("status").GetString()));
        Assert.Equal(JsonValueKind.Null, submitted.GetProperty("posting").ValueKind);
        Assert.Equal("Pending|2|0", await RowAsync(id));
        Assert.Equal(0, await SourceCountAsync(setup.Company));
        await AssertProblemAsync(await writer.PutAsJsonAsync($"{Root}/{id}", Body(setup, "PAY-WF-1", version: 2), Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.DeleteAsync($"{Root}/{id}?version=2", Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 2 }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 1 }, Ct),
            HttpStatusCode.Conflict, "COMMON.CONCURRENCY.CONFLICT");

        using (var withdrawn = await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 2 }, Ct))
        {
            Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
            var body = await withdrawn.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(("Draft", 3, "Cancelled"), (body.GetProperty("status").GetString(),
                body.GetProperty("version").GetInt32(), body.GetProperty("approval").GetProperty("status").GetString()));
        }
        var again = await SubmitAsync(writer, id, 3, HttpStatusCode.OK);
        var instance = again.GetProperty("approval").GetProperty("instanceId").GetInt64();

        using (var approved = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instance}/approve",
                   new { comment = "OK", version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var detail = await ReadAsync(writer, id);
        Assert.Equal("Posted", detail.GetProperty("status").GetString());
        Assert.Equal("1191:750.2500:0.0000|1102:0.0000:750.2500", await SqlAsync<string>(
            $"SELECT STRING_AGG(CONCAT(l.account_code,':',l.debit,':',l.credit),'|') WITHIN GROUP (ORDER BY l.sequence) AS [Value] FROM dbo.gl_journal_line l JOIN dbo.gl_journal j ON j.id = l.journal_id WHERE j.company_id={setup.Company}"));
        Assert.Equal("750.2500|750.2500", await SqlAsync<string>(
            $"SELECT CONCAT(amount,'|',unapplied_amount) AS [Value] FROM dbo.ap_payment_source WHERE company_id={setup.Company} AND source_id={id}"));
        Assert.Equal(1, await SqlAsync<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.fi_cash_book_line WHERE company_id={setup.Company}"));
        var version = detail.GetProperty("version").GetInt32();
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.DeleteAsync($"{Root}/{id}?version={version}", Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.INVALID_STATUS");
    }

    [Fact]
    public async Task FI_AP_PAY_WF_002_RejectionReturnsThePaymentForEditingWithoutLedgerEffect()
    {
        // 駁回（REQ_F4116.3.5）：SYS 駁回 → Rejected、無來源列、傳票或現金帳；Rejected 可直接再送審，或修改回 Draft 後再送審。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, Approver);
        await FlowAsync(setup, approverId);
        var writer = await LoginAsync(setup.Company, Writer);
        var id = await CreateAsync(writer, setup, "PAY-WF-R");
        var instance = (await SubmitAsync(writer, id, 1, HttpStatusCode.OK)).GetProperty("approval")
            .GetProperty("instanceId").GetInt64();

        using (var rejected = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instance}/reject",
                   new { comment = "缺少發票", version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        var detail = await ReadAsync(writer, id);
        Assert.Equal(("Rejected", 3), (detail.GetProperty("status").GetString(), detail.GetProperty("version").GetInt32()));
        Assert.Equal(0, await SourceCountAsync(setup.Company));
        Assert.Equal(0, await JournalCountAsync(setup.Company));
        using var edited = await writer.PutAsJsonAsync($"{Root}/{id}", Body(setup, "PAY-WF-R", 480m, version: 3), Ct);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var draft = await edited.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Draft", draft.GetProperty("status").GetString());
        var resubmitted = await SubmitAsync(writer, id, draft.GetProperty("version").GetInt32(), HttpStatusCode.OK);
        Assert.Equal("Pending", resubmitted.GetProperty("status").GetString());
        Assert.Equal(480m, await SqlAsync<decimal>(
            $"SELECT TOP 1 amount AS [Value] FROM dbo.sys_approval_instance WHERE company_id={setup.Company} AND document_type='AP.PAYMENT' AND document_id={id} ORDER BY id DESC"));
    }

    [Fact]
    public async Task FI_AP_PAY_WF_003_ZeroStepPostsDuringSubmitAndPostingFailureRollsBackEverything()
    {
        // 零步驟／錯誤：沒有啟用流程 → SYS 自動核准，送審回應即 Posted 並含過帳結果（金額、未核銷、銀行參考、傳票）；
        // 映射缺失 → 422 FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING，單據仍 Draft v1、無 SYS 輪次、無帳務；
        // 資金帳戶停用 → 送審 422 FI.PURCHASE_PAYMENT.FUND_ACCOUNT_INACTIVE，不呼叫 SYS。
        var setup = await SetupAsync(withMap: false);
        var writer = await LoginAsync(setup.Company, Writer);
        var unmapped = await CreateAsync(writer, setup, "PAY-WF-NOMAP");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{unmapped}/submit", new { version = 1 }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING");
        Assert.Equal("Draft|1|0", await RowAsync(unmapped));
        Assert.Equal(0, await InstanceCountAsync(setup.Company, unmapped));
        Assert.Equal(0, await JournalCountAsync(setup.Company));

        await MapAsync(setup);
        var result = await SubmitAsync(writer, unmapped, 1, HttpStatusCode.OK);
        Assert.Equal(("Posted", "Approved"), (result.GetProperty("status").GetString(),
            result.GetProperty("approval").GetProperty("status").GetString()));
        var posting = result.GetProperty("posting");
        Assert.Equal((500m, 500m, "PAY-WF-NOMAP"), (posting.GetProperty("amount").GetDecimal(),
            posting.GetProperty("unappliedAmount").GetDecimal(), posting.GetProperty("bankReference").GetString()));
        Assert.True(posting.GetProperty("journalId").GetInt64() > 0);
        Assert.Equal(1, await SourceCountAsync(setup.Company));
        Assert.Equal("Posted", await SqlAsync<string>(
            $"SELECT status AS [Value] FROM dbo.ap_purchase_payment_doc WHERE id={unmapped}"));

        var inactive = await CreateAsync(writer, setup, "PAY-WF-INACTIVE");
        await SetFundActiveAsync(setup, false);
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{inactive}/submit", new { version = 1 }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PURCHASE_PAYMENT.FUND_ACCOUNT_INACTIVE");
        Assert.Equal("Draft|1|0", await RowAsync(inactive));
        Assert.Equal(0, await InstanceCountAsync(setup.Company, inactive));
        Assert.Equal(1, await SourceCountAsync(setup.Company));
    }

    [Fact]
    public async Task FI_AP_PAY_WF_004_SubmitAndWithdrawNeedSubmitAuthorityInTheCurrentCompany()
    {
        // 權限：匿名 401；只有 VIEW／CREATE／EDIT 的使用者送審與撤回 403；他公司 404；不存在 404；已刪除 404；
        // 版本 0 409；全部不改單據、不建 SYS 輪次。Swagger 公開 submit／withdraw。
        var setup = await SetupAsync();
        var writer = await LoginAsync(setup.Company, Writer);
        var editor = await LoginAsync(setup.Company, ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE", "AP.PAYMENT.EDIT"]);
        var other = await SetupAsync();
        var outsider = await LoginAsync(other.Company, Writer);
        var id = await CreateAsync(writer, setup, "PAY-WF-AUTH");

        using (var anonymous = await factory.CreateClient().PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertProblemAsync(await editor.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        await AssertProblemAsync(await editor.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 1 }, Ct),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        await AssertProblemAsync(await outsider.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PURCHASE_PAYMENT.NOT_FOUND");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{long.MaxValue}/submit", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PURCHASE_PAYMENT.NOT_FOUND");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 0 }, Ct),
            HttpStatusCode.Conflict, "COMMON.CONCURRENCY.CONFLICT");
        Assert.Equal("Draft|1|0", await RowAsync(id));
        Assert.Equal(0, await InstanceCountAsync(setup.Company, id));

        var deleted = await CreateAsync(writer, setup, "PAY-WF-DEL");
        using (var delete = await writer.DeleteAsync($"{Root}/{deleted}?version=1", Ct))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{deleted}/submit", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PURCHASE_PAYMENT.NOT_FOUND");

        using var swagger = await factory.CreateClient().GetAsync("/openapi/v1.json", Ct);
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        Assert.True(paths.GetProperty(Root + "/{id}/submit").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty(Root + "/{id}/withdraw").TryGetProperty("post", out _));
    }

    [Fact]
    public async Task FI_AP_PAY_WF_005_ConcurrentSubmitsOfTheSameVersionPostOnlyOnce()
    {
        // 衝突：零步驟下兩個同版本送審同時到達 → 一個 200 Posted，另一個 409（版本已變）；只有一筆來源列、一張傳票、
        // 一個 SYS 輪次。
        var setup = await SetupAsync();
        var writer = await LoginAsync(setup.Company, Writer);
        var id = await CreateAsync(writer, setup, "PAY-WF-RACE");

        var responses = await Task.WhenAll(
            writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct),
            writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct));
        try
        {
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict],
                responses.Select(x => x.StatusCode).OrderBy(x => (int)x).ToArray());
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
        Assert.Equal(1, await SourceCountAsync(setup.Company));
        Assert.Equal(1, await JournalCountAsync(setup.Company));
        Assert.Equal(1, await InstanceCountAsync(setup.Company, id));
    }

    private sealed record Setup(long Company, long Supplier, long Bank, HttpClient Admin);

    private static object Body(Setup setup, string reference, decimal amount = 500m, int? version = null) =>
        version is { } v
            ? new { version = v, supplierId = setup.Supplier, bankAccountId = setup.Bank, bankReference = reference,
                businessDate = BusinessDate, amount, remark = (string?)null }
            : new { supplierId = setup.Supplier, bankAccountId = setup.Bank, bankReference = reference,
                businessDate = BusinessDate, amount, remark = (string?)"付款" };

    private static async Task<long> CreateAsync(HttpClient client, Setup setup, string reference, decimal amount = 500m)
    {
        using var response = await client.PostAsJsonAsync(Root, Body(setup, reference, amount), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
    }

    private static async Task<JsonElement> SubmitAsync(HttpClient client, long id, int version, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync($"{Root}/{id}/submit", new { version }, Ct);
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client, long id)
    {
        using var response = await client.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(code, body.GetProperty("errorCode").GetString());
            Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("traceId").GetString()));
        }
    }

    private Task<string> RowAsync(long id) => SqlAsync<string>(
        $"SELECT CONCAT(status,'|',version,'|',CAST(is_deleted AS int)) AS [Value] FROM dbo.ap_purchase_payment_doc WHERE id={id}");

    private Task<int> SourceCountAsync(long companyId) => SqlAsync<int>(
        $"SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_source WHERE company_id={companyId}");

    private Task<int> JournalCountAsync(long companyId) => SqlAsync<int>(
        $"SELECT COUNT(*) AS [Value] FROM dbo.gl_journal WHERE company_id={companyId}");

    private Task<int> InstanceCountAsync(long companyId, long id) => SqlAsync<int>(
        $"SELECT COUNT(*) AS [Value] FROM dbo.sys_approval_instance WHERE company_id={companyId} AND document_type='AP.PAYMENT' AND document_id={id}");

    private async Task<T> SqlAsync<T>(string sql)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<T>(sql).SingleAsync(Ct);
    }

    /// <summary>
    /// 公司＋本位幣 TWD、AP.PAYMENT 單號規則與已核准供應商直接寫入；其餘經 API：MD 科目（1102 銀行、1191 暫付款、2141 應付）、
    /// 資金帳戶 BANK1（TWD→1102）、2026-11 GL 開放期間，及（預設）付款科目映射 1191／2141。
    /// </summary>
    private async Task<Setup> SetupAsync(bool withMap = true)
    {
        long companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
            companyId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
                "PW" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "Purchase payment workflow", Ct)).Id;
        long twdId, supplierId;
        await using (var db = new MyErpDbContext(
                         new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
                         [new SystemOrganizationDbModel(), new CurrencyDbModel(), new SupplierDbModel(),
                             new SupplierCategoryDbModel()], new FixedCompany(companyId)))
        {
            var twd = new Currency { CompanyId = companyId, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 0, IsBase = true };
            var supplier = new Supplier { CompanyId = companyId, Code = "S1", Name = "Supplier",
                ReviewStatus = PartnerReviewStatus.Approved };
            db.AddRange(twd, supplier);
            db.Add(new NumberRule
            {
                CompanyId = companyId, DocumentType = "AP.PAYMENT", Name = "Purchase payment", Prefix = "PY",
                DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4, ResetPeriod = NumberResetPeriod.Monthly,
            });
            await db.SaveChangesAsync(Ct);
            (twdId, supplierId) = (twd.Id, supplier.Id);
        }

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
        await AccountAsync("1", "Assets", null, "Asset");
        await AccountAsync("1102", "Bank", "1", null);
        await AccountAsync("1191", "Prepayment clearing", "1", null);
        await AccountAsync("2", "Liabilities", null, "Liability");
        await AccountAsync("2141", "Accounts payable", "2", null);
        long bank;
        using (var response = await admin.PostAsJsonAsync("/api/v1/md/fund-accounts", new
               {
                   code = "BANK1", name = "Mega TWD", currencyId = twdId, fundType = "Bank", bankName = "Mega",
                   bankAccountNo = "BANK1", ledgerAccountId = accounts["1102"]
               }, Ct))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            bank = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        using (var period = await admin.PostAsJsonAsync("/api/v1/gl/periods",
                   new { startDate = "2026-11-01", endDate = "2026-11-30" }, Ct))
            Assert.Equal(HttpStatusCode.Created, period.StatusCode);
        var setup = new Setup(companyId, supplierId, bank, admin);
        if (withMap) await MapAsync(setup);
        return setup;
    }

    private static async Task MapAsync(Setup setup)
    {
        using var map = await setup.Admin.PutAsJsonAsync("/api/v1/gl/purchase-payment-account-map",
            new { version = 0, unappliedPaymentAccountCode = "1191", payableAccountCode = "2141" }, Ct);
        Assert.Equal(HttpStatusCode.OK, map.StatusCode);
    }

    private static async Task SetFundActiveAsync(Setup setup, bool active)
    {
        using var read = await setup.Admin.GetAsync("/api/v1/md/fund-accounts?pageSize=200", Ct);
        var fund = (await read.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("id").GetInt64() == setup.Bank);
        using var response = await setup.Admin.PutAsJsonAsync($"/api/v1/md/fund-accounts/{setup.Bank}", new
        {
            name = fund.GetProperty("name").GetString(), fundType = "Bank", bankName = "Mega", bankAccountNo = "BANK1",
            ledgerAccountId = fund.GetProperty("ledgerAccountId").GetInt64(), isActive = active,
            version = fund.GetProperty("version").GetInt32()
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task FlowAsync(Setup setup, long approverId)
    {
        using var response = await setup.Admin.PostAsJsonAsync("/api/v1/sys/approval-flows", new
        {
            documentType = "AP.PAYMENT", name = "Purchase payment", allowSelfApproval = false,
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
        var role = await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Purchase payment workflow role", null, DataScope.Company, fullAccess, permissions), Ct);
        var username = "pw" + Guid.NewGuid().ToString("N")[..20];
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
