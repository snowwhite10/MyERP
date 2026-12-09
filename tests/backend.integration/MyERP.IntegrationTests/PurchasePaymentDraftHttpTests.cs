using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Infrastructure;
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

namespace MyERP.IntegrationTests;

public sealed partial class PurchasePaymentDraftHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Root = "/api/v1/ap/purchase-payments";
    private static readonly string Password = "T!9" + Guid.NewGuid().ToString("N") + "a";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly List<HttpClient> clients = [];
    private ApiFactory factory = null!;

    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients) client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_001_CreateEditDeleteAndReferenceReuse()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE", "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE"]);
        var body = new { supplierId, bankAccountId = bankId, bankReference = "WD-001",
            businessDate = "2026-11-30", amount = "123.4567", remark = "draft" };
        using var create = await writer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = created.GetProperty("id").GetInt64();
        Assert.Equal("Draft", created.GetProperty("status").GetString());
        Assert.Equal("TWD", created.GetProperty("currency").GetString());
        Assert.Equal(123.4567m, created.GetProperty("amount").GetDecimal());
        Assert.Equal(1, created.GetProperty("version").GetInt32());

        using var duplicate = await writer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("FI.PURCHASE_PAYMENT.BANK_REFERENCE_DUPLICATE", await duplicate.Content.ReadAsStringAsync(Ct));

        using var stale = await writer.PutAsJsonAsync($"{Root}/{id}", new { version = 0, body.supplierId,
            body.bankAccountId, body.bankReference, body.businessDate, body.amount, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var edit = await writer.PutAsJsonAsync($"{Root}/{id}", new { version = 1, body.supplierId,
            body.bankAccountId, body.bankReference, body.businessDate, amount = "124.0000", body.remark }, Ct);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var edited = await edit.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, edited.GetProperty("version").GetInt32());
        Assert.Equal(124m, edited.GetProperty("amount").GetDecimal());
        using var delete = await writer.DeleteAsync($"{Root}/{id}?version=2", Ct);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var hidden = await writer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var reused = await writer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Created, reused.StatusCode);
        await using var accounting = database.CreateRawContext();
        Assert.Equal(0, await accounting.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.gl_journal WHERE company_id = {0}", companyId).SingleAsync(Ct));
        Assert.Equal(0, await accounting.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_source WHERE company_id = {0}", companyId).SingleAsync(Ct));
        Assert.Equal(0, await accounting.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_posted_payable WHERE company_id = {0}", companyId).SingleAsync(Ct));
        Assert.Equal(0, await accounting.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement WHERE company_id = {0}", companyId).SingleAsync(Ct));
        Assert.Equal(0, await accounting.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fi_cash_book_line WHERE company_id = {0}", companyId).SingleAsync(Ct));
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_005_PermissionsRelationsAndNoneditableStatus()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE", "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE"]);
        var viewer = await LoginAsync(companyId, ["AP.PAYMENT.VIEW"]);
        var body = new { supplierId, bankAccountId = bankId, bankReference = "WD-STATUS",
            businessDate = "2026-11-30", amount = "100.0000", remark = (string?)null };
        using var anonymous = await factory.CreateClient().PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var denied = await viewer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var missingSupplier = await writer.PostAsJsonAsync(Root,
            new { supplierId = long.MaxValue, body.bankAccountId, body.bankReference, body.businessDate,
                body.amount, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, missingSupplier.StatusCode);
        using var missingFund = await writer.PostAsJsonAsync(Root,
            new { body.supplierId, bankAccountId = long.MaxValue, body.bankReference, body.businessDate,
                body.amount, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingFund.StatusCode);

        using var created = await writer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using var read = await viewer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using var deniedEdit = await viewer.PutAsJsonAsync($"{Root}/{id}", new { version = 1, body.supplierId,
            body.bankAccountId, body.bankReference, body.businessDate, body.amount, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, deniedEdit.StatusCode);
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.ap_purchase_payment_doc SET status = 'Pending' WHERE id = {id} AND company_id = {companyId}", Ct);
        using var pendingEdit = await writer.PutAsJsonAsync($"{Root}/{id}", new { version = 1, body.supplierId,
            body.bankAccountId, body.bankReference, body.businessDate, body.amount, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pendingEdit.StatusCode);
        using var pendingDelete = await writer.DeleteAsync($"{Root}/{id}?version=1", Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pendingDelete.StatusCode);
        using var stillReadable = await viewer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, stillReadable.StatusCode);
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_003_ConcurrentSameReferenceCreatesOnlyOneDraft()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, ["AP.PAYMENT.CREATE", "AP.PAYMENT.VIEW"]);
        var body = new { supplierId, bankAccountId = bankId, bankReference = "WD-RACE",
            businessDate = "2026-11-30", amount = "100.0000", remark = (string?)null };

        using var first = await writer.PostAsJsonAsync(Root, body, Ct);
        using var caseDuplicate = await writer.PostAsJsonAsync(Root,
            new { body.supplierId, body.bankAccountId, bankReference = "wd-race", body.businessDate,
                body.amount, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, caseDuplicate.StatusCode);
        Assert.Contains(PurchasePaymentDraftErrors.BankReferenceDuplicate,
            await caseDuplicate.Content.ReadAsStringAsync(Ct));

        var concurrentBody = new { body.supplierId, body.bankAccountId, bankReference = "WD-CONCURRENT",
            body.businessDate, body.amount, body.remark };
        var responses = await Task.WhenAll(
            writer.PostAsJsonAsync(Root, concurrentBody, Ct),
            writer.PostAsJsonAsync(Root, concurrentBody, Ct));
        using var left = responses[0];
        using var right = responses[1];
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        foreach (var response in responses.Where(x => x.StatusCode == HttpStatusCode.Conflict))
            Assert.Contains(PurchasePaymentDraftErrors.BankReferenceDuplicate,
                await response.Content.ReadAsStringAsync(Ct));

        await using var db = database.CreateRawContext();
        var saved = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_payment_doc " +
            "WHERE company_id = {0} AND bank_account_id = {1} AND bank_reference = {2} AND is_deleted = 0",
            companyId, bankId, "WD-CONCURRENT").SingleAsync(Ct);
        Assert.Equal(1, saved);
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_006_RejectedCanBeEditedButApprovedAndPostedCannot()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId,
            ["AP.PAYMENT.CREATE", "AP.PAYMENT.VIEW", "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE"]);
        var body = new { supplierId, bankAccountId = bankId, bankReference = "WD-STATES",
            businessDate = "2026-11-30", amount = "100.0000", remark = (string?)null };
        using var created = await writer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();

        await SetStatusAsync(id, companyId, "Rejected");
        using var edited = await writer.PutAsJsonAsync($"{Root}/{id}",
            new { version = 1, body.supplierId, body.bankAccountId, body.bankReference,
                body.businessDate, amount = "120.0000", body.remark }, Ct);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var result = await edited.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Draft", result.GetProperty("status").GetString());
        Assert.Equal(2, result.GetProperty("version").GetInt32());

        foreach (var status in new[] { "Approved", "Posted" })
        {
            await SetStatusAsync(id, companyId, status);
            using var deniedEdit = await writer.PutAsJsonAsync($"{Root}/{id}",
                new { version = 2, body.supplierId, body.bankAccountId, body.bankReference,
                    body.businessDate, amount = "130.0000", body.remark }, Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, deniedEdit.StatusCode);
            Assert.Contains(PurchasePaymentDraftErrors.InvalidStatus,
                await deniedEdit.Content.ReadAsStringAsync(Ct));
            using var deniedDelete = await writer.DeleteAsync($"{Root}/{id}?version=2", Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, deniedDelete.StatusCode);
            using var saved = await writer.GetAsync($"{Root}/{id}", Ct);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var detail = await saved.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(120m, detail.GetProperty("amount").GetDecimal());
            Assert.Equal(2, detail.GetProperty("version").GetInt32());
        }
    }

    private async Task SetStatusAsync(long id, long companyId, string status)
    {
        await using var db = database.CreateRawContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.ap_purchase_payment_doc SET status = {0} WHERE id = {1} AND company_id = {2}",
            [status, id, companyId], Ct);
    }

    private async Task<(long Company, long Supplier, long Bank)> SetupAsync()
    {
        long companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
            companyId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
                "PY" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "Purchase payment HTTP", Ct)).Id;
        await using var db = CreateCompanyContext(companyId);
        var currency = new Currency { CompanyId = companyId, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 4,
            IsBase = true };
        db.Add(currency);
        db.Add(new NumberRule { CompanyId = companyId, DocumentType = "AP.PAYMENT", Name = "Purchase payment",
            Prefix = "PY", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
            ResetPeriod = NumberResetPeriod.Monthly });
        await db.SaveChangesAsync(Ct);
        var bank = new FundAccount { CompanyId = companyId, Code = "BANK1", Name = "Bank", CurrencyId = currency.Id,
            FundType = "Bank", BankName = "Bank", BankAccountNo = "123" };
        var supplier = new Supplier { CompanyId = companyId, Code = "S1", Name = "Supplier",
            ReviewStatus = PartnerReviewStatus.Approved };
        db.AddRange(bank, supplier);
        await db.SaveChangesAsync(Ct);
        return (companyId, supplier.Id, bank.Id);
    }

    /// <summary>Test-only setup context: stamps audit columns but writes no sys_audit_log rows.</summary>
    private MyErpDbContext CreateCompanyContext(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2026, 11, 9)), new FixedUser(7), company);
        return new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new SystemOrganizationDbModel(), new CurrencyDbModel(), new FundSetupDbModel(),
                new SupplierDbModel(), new SupplierCategoryDbModel(), new AccountDbModel(),
                new GlPeriodDbModel(), new GlJournalDbModel(), new PurchasePaymentDbModel()], company);
    }

    private async Task<HttpClient> LoginAsync(long companyId, string[] permissions)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var role = await services.GetRequiredService<RoleService>().CreateAsync(
            new RoleInput("PY" + Guid.NewGuid().ToString("N")[..12], "Purchase payment role", null,
                DataScope.Company, false, permissions), Ct);
        var username = "py" + Guid.NewGuid().ToString("N")[..20];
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
