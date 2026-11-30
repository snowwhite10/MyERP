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
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

public sealed class SalesOrderTrackingReportHttpTests(TestDatabase database) : IAsyncLifetime
{
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Route = "/api/v1/sal/reports/order-tracking";
    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }
    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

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

    private async Task<long> NewCompanyAsync() {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateCompanyAsync("T" + Guid.NewGuid().ToString("N")[..12], "Tracking company", Ct)).Id;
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
            [new SalesOrderDbModel(), new SalesDeliveryDbModel(), new SalesReturnDbModel(), new SalesInvoiceDbModel()], company);
    }
    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, long companyId) {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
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
