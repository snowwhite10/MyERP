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
using MyERP.Modules.Purchasing;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

/// <summary>
/// WU-PUR-007e3a（REQ_F4114.2.2～3，PUR-RECV-OPT-001～008）：介面 4.5／4.6 收貨表單選項以真實 SQL＋受權 HTTP 驗收——
/// 只需 PUR.RECEIPT.CREATE 或 EDIT（不需 ORDER.VIEW、MD.VIEW）；採購單選項只列目前公司未刪、已核准且尚有可收行者，
/// 回供應商代碼／名稱與可收行數；行選項回物料代碼／名稱／追蹤方式、核准／已收／待審／可收量及與保存一致的本位幣單位成本；
/// 非核准、他公司或已刪採購單 422 INVALID_SOURCE；倉庫選項只列啟用倉庫。
/// </summary>
public sealed class PurchaseReceiptOptionsHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Route = "/api/v1/pur/purchase-receipts";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 3, 1);

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task ReceiptFormOptionsNeedCreateOrEditAndListOnlyReceivableApprovedOrders()
    {
        var company = await NewCompanyAsync("receipt options");
        var other = await NewCompanyAsync("receipt options other");
        using var http = factory.CreateClient();
        var (creatorId, creatorToken) = await CreateUserAsync(http);
        var (editorId, editorToken) = await CreateUserAsync(http);
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(creatorId, company, DataScope.Self, PurchasingPermissions.ReceiptCreate);
        await GrantAsync(editorId, company, DataScope.Self, PurchasingPermissions.ReceiptEdit);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReceiptView,
            PurchasingPermissions.OrderView, PurchasingPermissions.OrderCreate, PurchasingPermissions.ReturnCreate);

        long supplierId, plainId, lotId, warehouseId;
        string supplierCode, plainCode, lotCode, warehouseCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "RP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Receipt plain part", BaseUomId = uom.Id };
            var lot = new Item { CompanyId = company, Code = "RL" + Guid.NewGuid().ToString("N")[..8],
                Name = "Receipt lot part", BaseUomId = uom.Id, TrackingMode = "Lot" };
            // Inactive supplier on an already approved order is still shown by its saved code/name.
            var supplier = new Supplier { CompanyId = company, Code = "RS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Receipt supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var warehouse = new Warehouse { CompanyId = company, Code = "RW" + Guid.NewGuid().ToString("N")[..8],
                Name = "Receipt warehouse" };
            var inactiveWarehouse = new Warehouse { CompanyId = company, Code = "RX" + Guid.NewGuid().ToString("N")[..8],
                Name = "Closed warehouse", IsActive = false };
            db.AddRange(plain, lot, supplier, warehouse, inactiveWarehouse);
            await db.SaveChangesAsync(Ct);
            (supplierId, plainId, lotId, warehouseId) = (supplier.Id, plain.Id, lot.Id, warehouse.Id);
            (supplierCode, plainCode, lotCode, warehouseCode) = (supplier.Code, plain.Code, lot.Code, warehouse.Code);
        }

        // open: line 1 partly received/pending, line 2 fully received, line 3 without base cost.
        var open = await OrderAsync(company, supplierId, "Approved", Day,
            (plainId, 10m, 3m, 2.5m, 31m), (lotId, 4m, 4m, 0m, 12m), (plainId, 1m, 0m, 0m, null));
        var older = await OrderAsync(company, supplierId, "Approved", Day.AddDays(-5), (lotId, 3m, 0m, 0m, 9m));
        var full = await OrderAsync(company, supplierId, "Approved", Day, (plainId, 2m, 1m, 1m, 8m));
        var draft = await OrderAsync(company, supplierId, "Draft", Day, (plainId, 2m, 0m, 0m, 8m));
        var cancelled = await OrderAsync(company, supplierId, "Cancelled", Day, (plainId, 2m, 0m, 0m, 8m));
        var deleted = await OrderAsync(company, supplierId, "Approved", Day, (plainId, 2m, 0m, 0m, 8m), deleted: true);
        var foreign = await OrderAsync(other, supplierId, "Approved", Day, (plainId, 2m, 0m, 0m, 8m));

        var paths = new[] { "order-options", $"order-options/{open.Id}/lines", "warehouse-options" };
        foreach (var path in paths.Select(x => $"{Route}/{x}"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, path, viewerToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, creatorToken, other)).StatusCode);
        }

        foreach (var token in new[] { creatorToken, editorToken })
        {
            var orders = await ReadAsync(http, $"{Route}/order-options?pageSize=20", token, company);
            Assert.Equal(2, orders.GetProperty("totalCount").GetInt64());
            var items = orders.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal([open.Id, older.Id], items.Select(x => x.GetProperty("id").GetInt64()));
            var first = items[0];
            Assert.Equal(open.DocumentNo, first.GetProperty("documentNo").GetString());
            Assert.Equal("2028-03-01", first.GetProperty("businessDate").GetString());
            Assert.Equal(supplierId, first.GetProperty("supplierId").GetInt64());
            Assert.Equal(supplierCode, first.GetProperty("supplierCode").GetString());
            Assert.Equal("Receipt supplier", first.GetProperty("supplierName").GetString());
            Assert.Equal("TWD", first.GetProperty("currency").GetString());
            Assert.Equal(2, first.GetProperty("receivableLineCount").GetInt32());

            var keyword = await ReadAsync(http, $"{Route}/order-options?keyword={older.DocumentNo[3..12]}", token, company);
            Assert.Equal(older.Id, Assert.Single(keyword.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
            var paged = await ReadAsync(http, $"{Route}/order-options?page=2&pageSize=1", token, company);
            Assert.Equal(older.Id, Assert.Single(paged.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());

            var detail = await ReadAsync(http, $"{Route}/order-options/{open.Id}/lines", token, company);
            Assert.Equal(open.Id, detail.GetProperty("order").GetProperty("id").GetInt64());
            Assert.Equal(2, detail.GetProperty("order").GetProperty("receivableLineCount").GetInt32());
            var lines = detail.GetProperty("lines").EnumerateArray().ToArray();
            Assert.Equal([1, 2, 3], lines.Select(x => x.GetProperty("lineNo").GetInt32()));
            Assert.Equal(open.LineIds, lines.Select(x => x.GetProperty("id").GetInt64()));
            Assert.Equal((plainId, plainCode, "Receipt plain part", "None"), Material(lines[0]));
            Assert.Equal((lotId, lotCode, "Receipt lot part", "Lot"), Material(lines[1]));
            Assert.Equal((10m, 3m, 2.5m, 4.5m), Quantities(lines[0]));
            Assert.Equal((4m, 4m, 0m, 0m), Quantities(lines[1]));
            Assert.Equal(3.1m, lines[0].GetProperty("unitCost").GetDecimal());
            Assert.Equal(3m, lines[1].GetProperty("unitCost").GetDecimal());
            Assert.Equal(JsonValueKind.Null, lines[2].GetProperty("unitCost").ValueKind);

            var fullDetail = await ReadAsync(http, $"{Route}/order-options/{full.Id}/lines", token, company);
            Assert.Equal(0, fullDetail.GetProperty("order").GetProperty("receivableLineCount").GetInt32());
            foreach (var refused in new[] { draft.Id, cancelled.Id, deleted.Id, foreign.Id, long.MaxValue })
                await AssertProblemAsync(await SendAsync(http, $"{Route}/order-options/{refused}/lines", token, company),
                    HttpStatusCode.UnprocessableEntity, "PUR.RECEIPT.INVALID_SOURCE");

            var warehouses = await ReadAsync(http, $"{Route}/warehouse-options?pageSize=20&sort=code", token, company);
            var warehouse = Assert.Single(warehouses.GetProperty("items").EnumerateArray());
            Assert.Equal((warehouseId, warehouseCode), (warehouse.GetProperty("id").GetInt64(),
                warehouse.GetProperty("code").GetString()));
        }

        foreach (var invalid in new[] { "order-options?pageSize=0", "order-options?sort=documentNo",
                     "order-options/0/lines", "warehouse-options?sort=name" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await SendAsync(http, $"{Route}/{invalid}", creatorToken, company)).StatusCode);
    }

    /// <summary>
    /// WU-PUR-007e7a（PUR-RECV-NAME-001～003）：收貨列表與詳情只需 PUR.RECEIPT.VIEW（不需 MD.VIEW、ORDER.VIEW），
    /// 經 MD 已保存引用帶供應商代碼／名稱、物料代碼／名稱、倉庫代碼／名稱（停用仍顯示），詳情另帶採購單號與採購單行號；
    /// 已軟刪物料或他公司 ID 回 null（前端退回 #ID），不影響其他欄位。
    /// </summary>
    [Fact]
    public async Task ReceiptListAndDetailCarrySavedReferenceCodesAndNamesWithViewOnly()
    {
        var company = await NewCompanyAsync("receipt names");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReceiptView);

        long supplierId, plainId, goneId, warehouseId, closedId;
        string supplierCode, plainCode, warehouseCode, closedCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "NP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Named plain part", BaseUomId = uom.Id, IsActive = false };
            var gone = new Item { CompanyId = company, Code = "NG" + Guid.NewGuid().ToString("N")[..8],
                Name = "Deleted part", BaseUomId = uom.Id };
            var supplier = new Supplier { CompanyId = company, Code = "NS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Named supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var warehouse = new Warehouse { CompanyId = company, Code = "NW" + Guid.NewGuid().ToString("N")[..8],
                Name = "Named warehouse" };
            var closed = new Warehouse { CompanyId = company, Code = "NX" + Guid.NewGuid().ToString("N")[..8],
                Name = "Closed named warehouse", IsActive = false };
            db.AddRange(plain, gone, supplier, warehouse, closed);
            await db.SaveChangesAsync(Ct);
            gone.IsDeleted = true;
            await db.SaveChangesAsync(Ct);
            (supplierId, plainId, goneId, warehouseId, closedId) = (supplier.Id, plain.Id, gone.Id, warehouse.Id, closed.Id);
            (supplierCode, plainCode, warehouseCode, closedCode) = (supplier.Code, plain.Code, warehouse.Code, closed.Code);
        }

        var order = await OrderAsync(company, supplierId, "Approved", Day, (goneId, 5m, 0m, 0m, 5m), (plainId, 8m, 0m, 0m, 16m));
        // Receipt line 1 receives order line 2 (plain, closed warehouse); line 2 receives order line 1 (deleted item).
        var receipt = await ReceiptAsync(company, order, supplierId,
            (order.LineIds[1], plainId, 3m, closedId), (order.LineIds[0], goneId, 2m, warehouseId));
        var orphan = await ReceiptAsync(company, order, long.MaxValue, (order.LineIds[1], plainId, 1m, warehouseId));

        var list = await ReadAsync(http, $"{Route}?pageSize=20&sort=documentNo", viewerToken, company);
        var rows = list.GetProperty("items").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetInt64());
        Assert.Equal((supplierCode, "Named supplier"), Supplier(rows[receipt.Id]));
        Assert.Equal(order.DocumentNo, rows[receipt.Id].GetProperty("purchaseOrderDocumentNo").GetString());
        Assert.Equal(((string?)null, (string?)null), Supplier(rows[orphan.Id]));
        Assert.Equal(long.MaxValue, rows[orphan.Id].GetProperty("supplierId").GetInt64());

        var detail = await ReadAsync(http, $"{Route}/{receipt.Id}", viewerToken, company);
        Assert.Equal(order.DocumentNo, detail.GetProperty("purchaseOrderNo").GetString());
        Assert.Equal((supplierCode, "Named supplier"), Supplier(detail));
        var lines = detail.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal([2, 1], lines.Select(x => x.GetProperty("purchaseOrderLineNumber").GetInt32()));
        Assert.Equal((plainCode, "Named plain part"), Named(lines[0], "material"));
        Assert.Equal((closedCode, "Closed named warehouse"), Named(lines[0], "warehouse"));
        Assert.Equal(((string?)null, (string?)null), Named(lines[1], "material"));
        Assert.Equal(goneId, lines[1].GetProperty("materialId").GetInt64());
        Assert.Equal((warehouseCode, "Named warehouse"), Named(lines[1], "warehouse"));

        var orphanDetail = await ReadAsync(http, $"{Route}/{orphan.Id}", viewerToken, company);
        Assert.Equal(((string?)null, (string?)null), Supplier(orphanDetail));
        Assert.Equal(2, Assert.Single(orphanDetail.GetProperty("lines").EnumerateArray())
            .GetProperty("purchaseOrderLineNumber").GetInt32());
    }

    private static (string?, string?) Supplier(JsonElement row) =>
        (row.GetProperty("supplierCode").GetString(), row.GetProperty("supplierName").GetString());

    private static (string?, string?) Named(JsonElement line, string prefix) =>
        (line.GetProperty(prefix + "Code").GetString(), line.GetProperty(prefix + "Name").GetString());

    private sealed record SeededReceipt(long Id, string DocumentNo);

    /// <summary>Draft receipt; lines: (order line, item, quantity, warehouse).</summary>
    private async Task<SeededReceipt> ReceiptAsync(long company, SeededOrder order, long supplierId,
        params (long OrderLine, long Item, decimal Quantity, long Warehouse)[] lines)
    {
        await using var db = Context(company);
        var receipt = new PurchaseReceiptSource
        {
            CompanyId = company, PurchaseOrderId = order.Id, SupplierId = supplierId, Currency = "TWD",
            DocumentNo = $"GR-{Guid.NewGuid():N}"[..20], BusinessDate = Day, Status = "Draft",
            OwnerId = 7, BranchId = 10, DepartmentId = 20
        };
        db.Add(receipt);
        await db.SaveChangesAsync(Ct);
        db.AddRange(lines.Select((line, i) => new PurchaseReceiptSourceLine
        {
            CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = i + 1, PurchaseOrderLineId = line.OrderLine,
            MaterialId = line.Item, Quantity = line.Quantity, WarehouseId = line.Warehouse, UnitCost = 2m
        }));
        await db.SaveChangesAsync(Ct);
        return new(receipt.Id, receipt.DocumentNo);
    }

    private static (long, string?, string?, string?) Material(JsonElement line) => (line.GetProperty("materialId").GetInt64(),
        line.GetProperty("materialCode").GetString(), line.GetProperty("materialName").GetString(),
        line.GetProperty("trackingMode").GetString());

    private static (decimal, decimal, decimal, decimal) Quantities(JsonElement line) =>
        (line.GetProperty("orderedQuantity").GetDecimal(), line.GetProperty("postedReceived").GetDecimal(),
            line.GetProperty("pendingReserved").GetDecimal(), line.GetProperty("availableQuantity").GetDecimal());

    private sealed record SeededOrder(long Id, string DocumentNo, long[] LineIds);

    /// <summary>Lines: (item, ordered, received, pending, base net or null).</summary>
    private async Task<SeededOrder> OrderAsync(long company, long supplierId, string status, DateOnly date,
        params (long Item, decimal Quantity, decimal Received, decimal Pending, decimal? BaseNet)[] lines) =>
        await OrderAsync(company, supplierId, status, date, false, lines);

    private async Task<SeededOrder> OrderAsync(long company, long supplierId, string status, DateOnly date,
        (long Item, decimal Quantity, decimal Received, decimal Pending, decimal? BaseNet) line, bool deleted) =>
        await OrderAsync(company, supplierId, status, date, deleted, [line]);

    private async Task<SeededOrder> OrderAsync(long company, long supplierId, string status, DateOnly date, bool deleted,
        (long Item, decimal Quantity, decimal Received, decimal Pending, decimal? BaseNet)[] lines)
    {
        await using var db = Context(company);
        var order = new PurchaseOrderSource
        {
            CompanyId = company, SupplierId = supplierId, DocumentNo = $"PO-{Guid.NewGuid():N}"[..20], BusinessDate = date,
            Currency = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = status, OwnerId = 7,
            BranchId = 10, DepartmentId = 20, BaseNet = 0m, BaseTax = 0m, BaseGross = 0m,
            CancelReason = status == "Cancelled" ? "Supplier closed" : null
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var rows = lines.Select((x, i) => new PurchaseOrderSourceLine
        {
            CompanyId = company, PurchaseOrderId = order.Id, LineNo = i + 1, MaterialId = x.Item, Quantity = x.Quantity,
            UnitPrice = 1m, TaxRatePercent = 0m, ExchangeRate = 1m, BaseNet = x.BaseNet, BaseTax = 0m,
            BaseGross = x.BaseNet, PostedReceived = x.Received, PendingReceiptReserved = x.Pending
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        if (deleted)
        {
            order.IsDeleted = true;
            order.DeletedAt = new DateTime(2028, 3, 1);
            await db.SaveChangesAsync(Ct);
        }
        return new(order.Id, order.DocumentNo, rows.Select(x => x.Id).ToArray());
    }

    private static async Task<JsonElement> ReadAsync(HttpClient http, string path, string token, long company)
    {
        var response = await SendAsync(http, path, token, company);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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
            .CreateCompanyAsync("R" + Guid.NewGuid().ToString("N")[..12], name, Ct)).Id;
    }

    private async Task GrantAsync(long userId, long company, DataScope scope, params string[] permissions)
    {
        await using var services = factory.Services.CreateAsyncScope();
        var roles = services.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Receipt option role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "rco" + Guid.NewGuid().ToString("N")[..20];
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
        var stamper = new AuditStamper(new FixedClock(new DateTime(2028, 3, 1)), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new ItemDbModel(), new UomDbModel(), new SupplierDbModel(), new PaymentSetupDbModel(), new WarehouseDbModel(),
                new PurchaseInvoiceSourceDbModel()], company);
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
