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
using MyERP.Modules.System.Infrastructure;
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
