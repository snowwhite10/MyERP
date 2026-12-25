using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Purchasing;
using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// FI-PUR-HTTP-001～002（WU-FI-003b，REQ_F4116.9.1～3、BR-FI-015～022、FI-PUR-011）：已保存採購發票全程經真實 API
/// （建立 → MATCH → RESOLVE 接受差異 → POST）與正式 FI 應付過帳服務在同一交易整合。FI 拒絕時 PUR 不標 Posted、
/// 預留不動；成功後 FI 應付／傳票金額＝採購單基準＋已接受差異（按採購單匯率快照換算），收貨預留轉已開票量；重放不重寫。
/// 採購單／收貨以 SQL 安排（同 ADR-204／206），FI／MD 設定經正式服務。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    private sealed class PostHttpFactory(TestDatabase database) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
        }
    }

    private sealed record HttpArrange(long Company, long OrderId, long ReceiptLineId);

    private sealed record HttpSourceRow(long SourceId, long SupplierId, long GlJournalId, string Currency,
        decimal GrossAmount, decimal BaseNetAmount, decimal BaseTaxAmount, decimal BaseGrossAmount, decimal ExchangeRate);

    private sealed record HttpPayableRow(long PurchaseSourceId, string Currency, decimal OriginalAmount,
        decimal OpenAmount, decimal OriginalBaseAmount, decimal OpenBaseAmount);

    private sealed record HttpJournalTotals(decimal Debit, decimal Credit);

    /// <summary>真實公司＋MD 本位幣 TWD、採購科目、FI 開放期間 2026-11（不含映射）；USD 採購單 5×2.000000 稅 20%、匯率快照 31.5，收貨已過帳 5。</summary>
    private async Task<HttpArrange> ArrangeHttpPurchaseAsync(PostHttpFactory factory, CancellationToken token)
    {
        long company;
        await using (var scope = factory.Services.CreateAsyncScope())
            company = (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateCompanyAsync("F" + Guid.NewGuid().ToString("N")[..12], "FI purchase HTTP", token)).Id;
        await using (var provider = Provider(company, mapping: null))
            await SeedPurchaseAccountsAsync(provider, company, token, withMap: false);

        await using var db = database.CreateRawContext();
        async Task<long> Last(FormattableString sql) => await db.Database.SqlQuery<long>(sql).SingleAsync(token);
        await db.Database.ExecuteSqlAsync($"INSERT dbo.pur_purchase_order(company_id,supplier_id,currency,base_currency_code,exchange_rate,status,is_deleted,created_at,created_by,version) VALUES ({company},{PurchaseSupplierId},'USD','TWD',31.5,'Approved',0,'2026-01-01',1,1)", token);
        var orderId = await Last($"SELECT MAX(id) AS [Value] FROM dbo.pur_purchase_order WHERE company_id={company}");
        await db.Database.ExecuteSqlAsync($"INSERT dbo.pur_purchase_order_line(company_id,purchase_order_id,line_no,material_id,quantity,unit_price,tax_rate_percent,created_at,created_by,version) VALUES ({company},{orderId},1,51,5,2,20,'2026-01-01',1,1)", token);
        var orderLineId = await Last($"SELECT MAX(id) AS [Value] FROM dbo.pur_purchase_order_line WHERE company_id={company}");
        await db.Database.ExecuteSqlAsync($"INSERT dbo.pur_purchase_receipt(company_id,purchase_order_id,supplier_id,currency,status,is_deleted,created_at,created_by,version) VALUES ({company},{orderId},{PurchaseSupplierId},'USD','Posted',0,'2026-01-01',1,1)", token);
        var receiptId = await Last($"SELECT MAX(id) AS [Value] FROM dbo.pur_purchase_receipt WHERE company_id={company}");
        await db.Database.ExecuteSqlAsync($"INSERT dbo.pur_purchase_receipt_line(company_id,purchase_receipt_id,purchase_order_line_id,line_no,material_id,posted_received,posted_returned,pending_return_reserved,posted_invoiced,matched_reserved,created_at,created_by,version) VALUES ({company},{receiptId},{orderLineId},1,51,5,0,0,0,0,'2026-01-01',1,1)", token);
        var receiptLineId = await Last($"SELECT MAX(id) AS [Value] FROM dbo.pur_purchase_receipt_line WHERE company_id={company}");
        return new(company, orderId, receiptLineId);
    }

    private static async Task<(long Id, string Token)> HttpUserAsync(PostHttpFactory factory, HttpClient client,
        long company, CancellationToken token, params string[] permissions)
    {
        const string password = "Strong pass 2026!";
        var username = "fp" + Guid.NewGuid().ToString("N")[..20];
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var user = await sp.GetRequiredService<SystemUserService>().CreateAsync(username, password, token);
        var roles = sp.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("F" + Guid.NewGuid().ToString("N")[..12],
            "FI purchase HTTP role", null, DataScope.Company, false, permissions), token)).Id;
        await roles.AssignAsync(user.Id, company, new UserCompanyAssignment(null, null, false, true, [role]), token);
        var challenge = await sp.GetRequiredService<CaptchaService>().CreateAsync(token);
        var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password, captchaId = challenge.Id, captchaCode = challenge.Code }, token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (user.Id, (await login.Content.ReadFromJsonAsync<JsonElement>(token)).GetProperty("accessToken")
            .GetString()!);
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> HttpSendAsync(HttpClient client,
        HttpMethod method, string path, object? body, string bearer, long company, CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Headers.Add("X-Company-Id", company.ToString(CultureInfo.InvariantCulture));
        using var response = await client.SendAsync(request, token);
        var text = await response.Content.ReadAsStringAsync(token);
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private async Task<string> InvoiceStateAsync(long invoiceId, long receiptLineId, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQuery<string>($"""
            SELECT CONCAT(i.status, ':', i.version, ':', FORMAT(r.matched_reserved, '0.####'), ':', FORMAT(r.posted_invoiced, '0.####'), ':',
                          CASE WHEN i.fi_purchase_source_id IS NULL THEN 'no-fi' ELSE 'fi' END) AS [Value]
            FROM dbo.pur_purchase_invoice i JOIN dbo.pur_purchase_receipt_line r ON r.id = {receiptLineId}
            WHERE i.id = {invoiceId}
            """).SingleAsync(token);
    }

    /// <summary>
    /// FI-PUR-HTTP-001：Disputed 不得過帳；RESOLVE 接受差異後 FI 缺映射 → 422 保留 FI 錯誤碼、PUR 仍 Matched 且無 FI 列；
    /// 設定映射後同一版本 200 Posted，FI 應付／傳票＝採購單基準 12＋已接受差異 0.6（USD）× 31.5，收貨預留 5 轉已開票 5；
    /// 以過帳請求版本或 Posted 版本重放 200 不重寫，過期版本 409；明細 GET 帶出同一組 FI 參照。
    /// </summary>
    [Fact]
    public async Task FI_PUR_HTTP_001_SavedInvoiceWithAcceptedDifferencePostsThroughRealApiAndFiInOneTransaction()
    {
        var token = TestContext.Current.CancellationToken;
        await using var factory = new PostHttpFactory(database);
        var arranged = await ArrangeHttpPurchaseAsync(factory, token);
        var company = arranged.Company;
        using var http = factory.CreateClient();
        var (_, bearer) = await HttpUserAsync(factory, http, company, token,
            PurchasingPermissions.InvoiceCreate, PurchasingPermissions.InvoiceMatch,
            PurchasingPermissions.InvoiceResolve, PurchasingPermissions.InvoiceView, PurchasingPermissions.InvoicePost);

        var (created, createdBody) = await HttpSendAsync(http, HttpMethod.Post, "/api/v1/pur/invoices", new
        {
            supplierId = PurchaseSupplierId, purchaseOrderId = arranged.OrderId, currency = "USD",
            businessDate = "2026-11-06", supplierInvoiceNumber = "FIHTTP-" + company,
            lines = new[] { new { lineNumber = 1, receiptLineId = arranged.ReceiptLineId, quantity = 5m,
                unitPrice = 2.1m, taxRatePercent = 20m, net = 10.5m, tax = 2.1m, gross = 12.6m } }
        }, bearer, company, token);
        Assert.True(created == HttpStatusCode.Created, createdBody.ToString());
        var invoiceId = createdBody.GetProperty("id").GetInt64();
        var path = $"/api/v1/pur/invoices/{invoiceId}";

        var (_, match) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/match?version=1", new { }, bearer,
            company, token);
        Assert.Equal(("Disputed", 2), (match.GetProperty("status").GetString(), match.GetProperty("version").GetInt32()));
        var (disputed, disputedBody) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version=2", new { },
            bearer, company, token);
        Assert.Equal((HttpStatusCode.UnprocessableEntity, PurchaseInvoicePostService.InvalidPostStatus),
            (disputed, disputedBody.GetProperty("errorCode").GetString()));
        Assert.Equal("Disputed:2:5:0:no-fi", await InvoiceStateAsync(invoiceId, arranged.ReceiptLineId, token));

        var (_, resolved) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/resolve?version=2",
            new { lines = new[] { new { lineNo = 1, action = "Accept", reason = "Price increase agreed" } } },
            bearer, company, token);
        Assert.Equal(("Matched", 3), (resolved.GetProperty("status").GetString(), resolved.GetProperty("version").GetInt32()));

        // FI 拒絕（未設定採購發票科目映射）：PUR 不得標 Posted，預留、版本與 FI 表都不變。
        var (refused, refusedBody) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version=3", new { },
            bearer, company, token);
        Assert.Equal((HttpStatusCode.UnprocessableEntity, PurchasePostingErrors.MappingMissing),
            (refused, refusedBody.GetProperty("errorCode").GetString()));
        Assert.Equal("Matched:3:5:0:no-fi", await InvoiceStateAsync(invoiceId, arranged.ReceiptLineId, token));
        Assert.Equal((0, 0, 0, 0), await PurchaseCountsAsync(company, token));

        await using (var provider = Provider(company, mapping: null))
            await SavePurchaseMapAsync(provider, "2141", "5101", "1151", token);
        var (posted, postedBody) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version=3", new { },
            bearer, company, token);
        Assert.True(posted == HttpStatusCode.OK, postedBody.ToString());
        var saved = postedBody.Deserialize<PurchaseInvoicePostSaved>(JsonSerializerOptions.Web)!;
        Assert.Equal((invoiceId, 4, "Posted", false), (saved.Id, saved.Version, saved.Status, saved.Replayed));
        Assert.True(saved is { FiPurchaseSourceId: > 0, FiPayableId: > 0, FiJournalId: > 0 });
        Assert.Equal("Posted:4:0:5:fi", await InvoiceStateAsync(invoiceId, arranged.ReceiptLineId, token));
        Assert.Equal((1, 1, 1, 3), await PurchaseCountsAsync(company, token));

        await using (var db = database.CreateRawContext())
        {
            // 已接受差異（RESOLVE 保存）＋採購單基準＝FI 原幣應付；本位幣按採購單快照 31.5。
            var acceptedGross = await db.Database.SqlQuery<decimal>($"SELECT SUM(gross_difference) AS [Value] FROM dbo.pur_purchase_invoice_resolution WHERE invoice_id={invoiceId} AND action='Accept'").SingleAsync(token);
            Assert.Equal(0.6m, acceptedGross);
            var source = await db.Database.SqlQuery<HttpSourceRow>($"SELECT source_id, supplier_id, gl_journal_id, currency, gross_amount, base_net_amount, base_tax_amount, base_gross_amount, exchange_rate FROM dbo.ap_purchase_source WHERE id={saved.FiPurchaseSourceId}").SingleAsync(token);
            Assert.Equal(new HttpSourceRow(invoiceId, PurchaseSupplierId, saved.FiJournalId, "USD", 12.6m, 330.75m,
                66.15m, 396.90m, 31.5m), source);
            Assert.Equal((5m * 2m * 1.2m + acceptedGross) * 31.5m, source.BaseGrossAmount);
            var payable = await db.Database.SqlQuery<HttpPayableRow>($"SELECT purchase_source_id, currency, original_amount, open_amount, original_base_amount, open_base_amount FROM dbo.ap_posted_payable WHERE id={saved.FiPayableId}").SingleAsync(token);
            Assert.Equal(new HttpPayableRow(saved.FiPurchaseSourceId, "USD", 12.6m, 12.6m, 396.90m, 396.90m), payable);
            var journal = await db.Database.SqlQuery<HttpJournalTotals>($"SELECT SUM(debit) AS debit, SUM(credit) AS credit FROM dbo.gl_journal_line WHERE journal_id={saved.FiJournalId}").SingleAsync(token);
            Assert.Equal(new HttpJournalTotals(396.90m, 396.90m), journal);
        }

        // 重放：請求版本 3 或 Posted 版本 4 都回同一結果、不呼叫 FI；過期版本 409。
        foreach (var version in new[] { 3, 4 })
        {
            var (replay, replayBody) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version={version}",
                new { }, bearer, company, token);
            Assert.Equal(HttpStatusCode.OK, replay);
            Assert.Equal(saved with { Replayed = true },
                replayBody.Deserialize<PurchaseInvoicePostSaved>(JsonSerializerOptions.Web));
        }
        var (stale, _) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version=2", new { }, bearer,
            company, token);
        Assert.Equal(HttpStatusCode.Conflict, stale);
        Assert.Equal((1, 1, 1, 3), await PurchaseCountsAsync(company, token));

        var (_, detail) = await HttpSendAsync(http, HttpMethod.Get, path, null, bearer, company, token);
        Assert.Equal(("Posted", 4, saved.FiPurchaseSourceId, saved.FiPayableId, saved.FiJournalId),
            (detail.GetProperty("status").GetString(), detail.GetProperty("version").GetInt32(),
                detail.GetProperty("fiPurchaseSourceId").GetInt64(), detail.GetProperty("fiPayableId").GetInt64(),
                detail.GetProperty("fiJournalId").GetInt64()));
    }

    /// <summary>
    /// FI-PUR-HTTP-002：Matched 後保存的收貨預留被改動（低於發票數量，證據與 MATCH 時不一致）→ POST 經 PUR 保存來源重驗
    /// 422，FI 不寫入、發票仍 Matched；只有 MATCH 權限的使用者 403。
    /// </summary>
    [Fact]
    public async Task FI_PUR_HTTP_002_ChangedSavedReceiptEvidenceIsRevalidatedBeforeFiAndPermissionIsEnforced()
    {
        var token = TestContext.Current.CancellationToken;
        await using var factory = new PostHttpFactory(database);
        var arranged = await ArrangeHttpPurchaseAsync(factory, token);
        var company = arranged.Company;
        await using (var provider = Provider(company, mapping: null))
            await SavePurchaseMapAsync(provider, "2141", "5101", "1151", token);
        using var http = factory.CreateClient();
        var (_, bearer) = await HttpUserAsync(factory, http, company, token,
            PurchasingPermissions.InvoiceCreate, PurchasingPermissions.InvoiceMatch, PurchasingPermissions.InvoicePost);
        var (_, matcher) = await HttpUserAsync(factory, http, company, token, PurchasingPermissions.InvoiceMatch);

        var (_, createdBody) = await HttpSendAsync(http, HttpMethod.Post, "/api/v1/pur/invoices", new
        {
            supplierId = PurchaseSupplierId, purchaseOrderId = arranged.OrderId, currency = "USD",
            businessDate = "2026-11-06", supplierInvoiceNumber = "FIHTTP2-" + company,
            lines = new[] { new { lineNumber = 1, receiptLineId = arranged.ReceiptLineId, quantity = 4m,
                unitPrice = 2m, taxRatePercent = 20m, net = 8m, tax = 1.6m, gross = 9.6m } }
        }, bearer, company, token);
        var invoiceId = createdBody.GetProperty("id").GetInt64();
        var path = $"/api/v1/pur/invoices/{invoiceId}";
        var (_, match) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/match?version=1", new { }, bearer,
            company, token);
        Assert.Equal("Matched", match.GetProperty("status").GetString());

        var (forbidden, _) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version=2", new { }, matcher,
            company, token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden);

        // 保存的收貨預留被外部改動（不經 PUR API）：POST 重讀保存來源，不得以 MATCH 當時的結果過帳。
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlAsync($"UPDATE dbo.pur_purchase_receipt_line SET matched_reserved=3 WHERE id={arranged.ReceiptLineId}", token);
        var (rejected, rejectedBody) = await HttpSendAsync(http, HttpMethod.Post, $"{path}/post?version=2", new { },
            bearer, company, token);
        Assert.True(rejected == HttpStatusCode.UnprocessableEntity, rejectedBody.ToString());
        Assert.StartsWith("PUR.", rejectedBody.GetProperty("errorCode").GetString());
        Assert.Equal("Matched:2:3:0:no-fi", await InvoiceStateAsync(invoiceId, arranged.ReceiptLineId, token));
        Assert.Equal((0, 0, 0, 0), await PurchaseCountsAsync(company, token));
    }

    /// <summary>
    /// PUR-POST-109（WU-FI-003b 發現）：時鐘帶 100ns 精度時，首次過帳回應的 postedAt 必須等於 <c>datetime2(6)</c> 保存值，
    /// 與重放／明細一致（否則用戶看到的過帳時間與資料庫不同）。
    /// </summary>
    [Fact]
    public async Task PUR_POST_109_FirstPostResponseTimeEqualsTheSavedMicrosecondValue()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = Provider(companyId, mapping: null, services =>
        {
            new PurchasingModule().AddServices(services,
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
            services.AddSingleton(new PostActor());
            services.AddScoped<ICurrentAuthorization, PostAuthorization>();
            services.AddSingleton<MyERP.Shared.Time.IClock>(
                new FixedClock(new DateTime(2026, 11, 6, 9, 30, 0).AddTicks(1234567)));
        });
        await SeedPurchaseAccountsAsync(provider, companyId, token);
        var arranged = await ArrangePurchaseInvoiceAsync(companyId, "Matched", 2.1m, acceptedAtVersion: 1,
            token: token);

        var saved = await PostInvoiceAsync(provider, arranged.InvoiceId, 2, token);
        Assert.Equal(new DateTime(2026, 11, 6, 9, 30, 0).AddTicks(1234560), saved.PostedAt);
        Assert.Equal(saved.PostedAt, (await PostRowAsync(arranged, token)).PostedAt);
        Assert.Equal(saved with { Replayed = true }, await PostInvoiceAsync(provider, arranged.InvoiceId, 3, token));
    }

    /// <summary>P0-CLOCK-005：正式時鐘帶 100ns 尾數時，首次過帳回應、保存值與重放一致。</summary>
    [Fact]
    public async Task P0_CLOCK_005_FirstPostedInvoiceTimeEqualsTheSavedAndReplayedValue()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var now = new DateTime(2026, 11, 6, 9, 30, 0);
        await using var provider = Provider(companyId, mapping: null, services =>
        {
            new PurchasingModule().AddServices(services,
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
            services.AddSingleton(new PostActor());
            services.AddScoped<ICurrentAuthorization, PostAuthorization>();
            services.AddSingleton(PreciseClock.At(now));
        });
        await SeedPurchaseAccountsAsync(provider, companyId, token);
        var arranged = await ArrangePurchaseInvoiceAsync(companyId, "Matched", 2.1m, acceptedAtVersion: 1,
            token: token);

        var saved = await PostInvoiceAsync(provider, arranged.InvoiceId, 2, token);
        Assert.Equal(PreciseClock.Saved(now), saved.PostedAt);
        Assert.Equal(saved.PostedAt, (await PostRowAsync(arranged, token)).PostedAt);
        Assert.Equal(saved with { Replayed = true }, await PostInvoiceAsync(provider, arranged.InvoiceId, 3, token));
    }
}
