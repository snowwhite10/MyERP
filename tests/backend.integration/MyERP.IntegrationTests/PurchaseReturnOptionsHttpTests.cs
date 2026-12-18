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
/// WU-PUR-007e5a（REQ_F4114.7.1～2，PUR-RET-OPT-001～008）：介面 4.17／4.18 退貨表單選項以真實 SQL＋受權 HTTP 驗收——
/// 只需 PUR.RETURN.CREATE 或 EDIT（不需 ORDER.VIEW、RECEIPT.VIEW、MD.VIEW）；採購單選項只列目前公司未刪且至少有一個
/// 已過帳收貨行尚可退者，回供應商代碼／名稱與可退行數；行選項回該採購單全部已過帳收貨行（含可退 0），附收貨單號、
/// 物料代碼／名稱／追蹤方式、倉庫代碼／名稱、已收／已退／待退／已開票量、可退量與未開票可退量、收貨單位成本與批序號；
/// 他公司、已刪或不存在採購單 422 INVALID_SOURCE；倉庫選項只列啟用倉庫。
/// </summary>
public sealed class PurchaseReturnOptionsHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Route = "/api/v1/pur/purchase-returns";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 4, 1);

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task ReturnFormOptionsNeedCreateOrEditAndListOnlyOrdersWithReturnablePostedReceiptLines()
    {
        var company = await NewCompanyAsync("return options");
        var other = await NewCompanyAsync("return options other");
        using var http = factory.CreateClient();
        var (creatorId, creatorToken) = await CreateUserAsync(http);
        var (editorId, editorToken) = await CreateUserAsync(http);
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(creatorId, company, DataScope.Self, PurchasingPermissions.ReturnCreate);
        await GrantAsync(editorId, company, DataScope.Self, PurchasingPermissions.ReturnEdit);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReturnView,
            PurchasingPermissions.ReturnSubmit, PurchasingPermissions.ReceiptCreate, PurchasingPermissions.OrderView);

        long supplierId, plainId, lotId, warehouseId, closedWarehouseId;
        string supplierCode, plainCode, lotCode, warehouseCode, closedWarehouseCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "TP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Return plain part", BaseUomId = uom.Id };
            var lot = new Item { CompanyId = company, Code = "TL" + Guid.NewGuid().ToString("N")[..8],
                Name = "Return lot part", BaseUomId = uom.Id, TrackingMode = "Lot" };
            var supplier = new Supplier { CompanyId = company, Code = "TS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Return supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var warehouse = new Warehouse { CompanyId = company, Code = "TW" + Guid.NewGuid().ToString("N")[..8],
                Name = "Return warehouse" };
            // Inactive since receiving: saved receipt lines still show its code/name, but it is no destination option.
            var closed = new Warehouse { CompanyId = company, Code = "TX" + Guid.NewGuid().ToString("N")[..8],
                Name = "Closed warehouse", IsActive = false };
            db.AddRange(plain, lot, supplier, warehouse, closed);
            await db.SaveChangesAsync(Ct);
            (supplierId, plainId, lotId, warehouseId, closedWarehouseId) =
                (supplier.Id, plain.Id, lot.Id, warehouse.Id, closed.Id);
            (supplierCode, plainCode, lotCode, warehouseCode, closedWarehouseCode) =
                (supplier.Code, plain.Code, lot.Code, warehouse.Code, closed.Code);
        }

        var open = await OrderAsync(company, supplierId, Day, plainId, lotId);
        // Older receipt first: line 1 partly returned/pending/invoiced, line 2 lot fully returned (returnable 0).
        var first = await ReceiptAsync(company, open, "Posted", Day.AddDays(1),
            new(0, 10m, warehouseId, 2.5m, Returned: 2m, Pending: 1.5m, Invoiced: 3m, Matched: 0.5m),
            new ReceiptLineSeed(1, 4m, closedWarehouseId, 3m, Returned: 4m, Lots: [("LOT-A", 3m), ("LOT-B", 1m)]));
        var second = await ReceiptAsync(company, open, "Posted", Day.AddDays(2),
            new ReceiptLineSeed(1, 2m, warehouseId, 3.25m, Lots: [("LOT-C", 2m)]));
        await ReceiptAsync(company, open, "Draft", Day.AddDays(3), new ReceiptLineSeed(0, 1m, warehouseId, 2.5m));
        await ReceiptAsync(company, open, "PendingApproval", Day.AddDays(3), new ReceiptLineSeed(0, 1m, warehouseId, 2.5m));

        var older = await OrderAsync(company, supplierId, Day.AddDays(-5), plainId);
        await ReceiptAsync(company, older, "Posted", Day.AddDays(-4), new ReceiptLineSeed(0, 3m, warehouseId, 2m));
        var exhausted = await OrderAsync(company, supplierId, Day, plainId);
        await ReceiptAsync(company, exhausted, "Posted", Day, new ReceiptLineSeed(0, 3m, warehouseId, 2m, Returned: 1m, Pending: 2m));
        var unreceived = await OrderAsync(company, supplierId, Day, plainId);
        await ReceiptAsync(company, unreceived, "PendingApproval", Day, new ReceiptLineSeed(0, 3m, warehouseId, 2m));
        var deleted = await OrderAsync(company, supplierId, Day, plainId);
        await ReceiptAsync(company, deleted, "Posted", Day, new ReceiptLineSeed(0, 3m, warehouseId, 2m));
        await DeleteOrderAsync(company, deleted.Id);
        var foreign = await OrderAsync(other, supplierId, Day, plainId);
        await ReceiptAsync(other, foreign, "Posted", Day, new ReceiptLineSeed(0, 3m, warehouseId, 2m));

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
            var head = items[0];
            Assert.Equal(open.DocumentNo, head.GetProperty("documentNo").GetString());
            Assert.Equal("2028-04-01", head.GetProperty("businessDate").GetString());
            Assert.Equal(supplierId, head.GetProperty("supplierId").GetInt64());
            Assert.Equal(supplierCode, head.GetProperty("supplierCode").GetString());
            Assert.Equal("Return supplier", head.GetProperty("supplierName").GetString());
            Assert.Equal("TWD", head.GetProperty("currency").GetString());
            Assert.Equal(2, head.GetProperty("returnableLineCount").GetInt32());

            var keyword = await ReadAsync(http, $"{Route}/order-options?keyword={older.DocumentNo[3..12]}", token, company);
            Assert.Equal(older.Id, Assert.Single(keyword.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
            var paged = await ReadAsync(http, $"{Route}/order-options?page=2&pageSize=1", token, company);
            Assert.Equal(older.Id, Assert.Single(paged.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());

            var detail = await ReadAsync(http, $"{Route}/order-options/{open.Id}/lines", token, company);
            Assert.Equal(open.Id, detail.GetProperty("order").GetProperty("id").GetInt64());
            Assert.Equal(2, detail.GetProperty("order").GetProperty("returnableLineCount").GetInt32());
            var lines = detail.GetProperty("lines").EnumerateArray().ToArray();
            Assert.Equal([first.LineIds[0], first.LineIds[1], second.LineIds[0]],
                lines.Select(x => x.GetProperty("receiptLineId").GetInt64()));
            Assert.Equal((first.Id, first.DocumentNo, "2028-04-02", 1), Receipt(lines[0]));
            Assert.Equal((first.Id, first.DocumentNo, "2028-04-02", 2), Receipt(lines[1]));
            Assert.Equal((second.Id, second.DocumentNo, "2028-04-03", 1), Receipt(lines[2]));
            Assert.Equal((plainId, plainCode, "Return plain part", "None"), Material(lines[0]));
            Assert.Equal((lotId, lotCode, "Return lot part", "Lot"), Material(lines[1]));
            Assert.Equal((warehouseId, warehouseCode, "Return warehouse"), Warehouse(lines[0]));
            Assert.Equal((closedWarehouseId, closedWarehouseCode, "Closed warehouse"), Warehouse(lines[1]));
            // returnable = 10 − 2 − 1.5 = 6.5; uninvoiced also subtracts invoiced 3 + matched 0.5 = 3.
            Assert.Equal((10m, 2m, 1.5m, 3.5m, 6.5m, 3m), Quantities(lines[0]));
            Assert.Equal((4m, 4m, 0m, 0m, 0m, 0m), Quantities(lines[1]));
            Assert.Equal((2m, 0m, 0m, 0m, 2m, 2m), Quantities(lines[2]));
            Assert.Equal(2.5m, lines[0].GetProperty("unitCost").GetDecimal());
            Assert.Equal(3.25m, lines[2].GetProperty("unitCost").GetDecimal());
            Assert.Empty(lines[0].GetProperty("tracking").EnumerateArray());
            Assert.Equal([("LOT-A", 3m), ("LOT-B", 1m)], lines[1].GetProperty("tracking").EnumerateArray()
                .Select(x => (x.GetProperty("lotNo").GetString(), x.GetProperty("quantity").GetDecimal())));

            var exhaustedDetail = await ReadAsync(http, $"{Route}/order-options/{exhausted.Id}/lines", token, company);
            Assert.Equal(0, exhaustedDetail.GetProperty("order").GetProperty("returnableLineCount").GetInt32());
            Assert.Equal(0m, Assert.Single(exhaustedDetail.GetProperty("lines").EnumerateArray())
                .GetProperty("returnableQuantity").GetDecimal());
            var unreceivedDetail = await ReadAsync(http, $"{Route}/order-options/{unreceived.Id}/lines", token, company);
            Assert.Empty(unreceivedDetail.GetProperty("lines").EnumerateArray());
            foreach (var refused in new[] { deleted.Id, foreign.Id, long.MaxValue })
                await AssertProblemAsync(await SendAsync(http, $"{Route}/order-options/{refused}/lines", token, company),
                    HttpStatusCode.UnprocessableEntity, "PUR.RETURN.INVALID_SOURCE");

            var warehouses = await ReadAsync(http, $"{Route}/warehouse-options?pageSize=20&sort=code", token, company);
            var option = Assert.Single(warehouses.GetProperty("items").EnumerateArray());
            Assert.Equal((warehouseId, warehouseCode), (option.GetProperty("id").GetInt64(),
                option.GetProperty("code").GetString()));
        }

        foreach (var invalid in new[] { "order-options?pageSize=0", "order-options?sort=documentNo",
                     "order-options/0/lines", "warehouse-options?sort=name" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await SendAsync(http, $"{Route}/{invalid}", creatorToken, company)).StatusCode);
    }

    /// <summary>
    /// WU-PUR-007e7a（PUR-RET-NAME-001～002）：退貨列表與詳情只需 PUR.RETURN.VIEW（不需 MD.VIEW），經 MD 已保存引用帶
    /// 供應商代碼／名稱（取自採購單）、行物料代碼／名稱、行倉庫代碼／名稱（停用仍顯示）；已軟刪物料回 null。
    /// </summary>
    [Fact]
    public async Task ReturnListAndDetailCarrySavedReferenceCodesAndNamesWithViewOnly()
    {
        var company = await NewCompanyAsync("return names");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReturnView);

        long supplierId, plainId, goneId, warehouseId, closedId;
        string supplierCode, plainCode, warehouseCode, closedCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "MP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Returned plain part", BaseUomId = uom.Id, IsActive = false };
            var gone = new Item { CompanyId = company, Code = "MG" + Guid.NewGuid().ToString("N")[..8],
                Name = "Deleted part", BaseUomId = uom.Id };
            var supplier = new Supplier { CompanyId = company, Code = "MS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Returned supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var warehouse = new Warehouse { CompanyId = company, Code = "MW" + Guid.NewGuid().ToString("N")[..8],
                Name = "Return named warehouse" };
            var closed = new Warehouse { CompanyId = company, Code = "MX" + Guid.NewGuid().ToString("N")[..8],
                Name = "Closed return warehouse", IsActive = false };
            db.AddRange(plain, gone, supplier, warehouse, closed);
            await db.SaveChangesAsync(Ct);
            gone.IsDeleted = true;
            await db.SaveChangesAsync(Ct);
            (supplierId, plainId, goneId, warehouseId, closedId) = (supplier.Id, plain.Id, gone.Id, warehouse.Id, closed.Id);
            (supplierCode, plainCode, warehouseCode, closedCode) = (supplier.Code, plain.Code, warehouse.Code, closed.Code);
        }

        var order = await OrderAsync(company, supplierId, Day, plainId, goneId);
        var receipt = await ReceiptAsync(company, order, "Posted", Day,
            new ReceiptLineSeed(0, 5m, warehouseId, 2m), new ReceiptLineSeed(1, 4m, warehouseId, 3m));
        long returnId;
        await using (var db = Context(company))
        {
            var header = new PurchaseReturn
            {
                CompanyId = company, DocumentNo = $"PRT-{Guid.NewGuid():N}"[..20], PurchaseOrderId = order.Id,
                BusinessDate = Day.AddDays(1), Status = "Draft", OwnerId = 7, BranchId = 10, DepartmentId = 20
            };
            db.Add(header);
            await db.SaveChangesAsync(Ct);
            db.AddRange(
                new PurchaseReturnLine { CompanyId = company, PurchaseReturnId = header.Id, LineNo = 1,
                    ReceiptLineId = receipt.LineIds[0], OriginalMovementId = 1, MaterialId = plainId,
                    WarehouseId = closedId, Quantity = 1m },
                new PurchaseReturnLine { CompanyId = company, PurchaseReturnId = header.Id, LineNo = 2,
                    ReceiptLineId = receipt.LineIds[1], OriginalMovementId = 2, MaterialId = goneId,
                    WarehouseId = warehouseId, Quantity = 1m });
            await db.SaveChangesAsync(Ct);
            returnId = header.Id;
        }

        var list = await ReadAsync(http, $"{Route}?pageSize=20", viewerToken, company);
        var row = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(returnId, row.GetProperty("id").GetInt64());
        Assert.Equal((supplierCode, "Returned supplier"), Named(row, "supplier"));

        var detail = await ReadAsync(http, $"{Route}/{returnId}", viewerToken, company);
        Assert.Equal((supplierCode, "Returned supplier"), Named(detail, "supplier"));
        var lines = detail.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal((plainCode, "Returned plain part"), Named(lines[0], "material"));
        Assert.Equal((closedCode, "Closed return warehouse"), Named(lines[0], "warehouse"));
        Assert.Equal(((string?)null, (string?)null), Named(lines[1], "material"));
        Assert.Equal(goneId, lines[1].GetProperty("materialId").GetInt64());
        Assert.Equal((warehouseCode, "Return named warehouse"), Named(lines[1], "warehouse"));
    }

    private static (string?, string?) Named(JsonElement element, string prefix) =>
        (element.GetProperty(prefix + "Code").GetString(), element.GetProperty(prefix + "Name").GetString());

    private static (long, string?, string?, int) Receipt(JsonElement line) => (line.GetProperty("receiptId").GetInt64(),
        line.GetProperty("receiptDocumentNo").GetString(), line.GetProperty("receiptDate").GetString(),
        line.GetProperty("receiptLineNumber").GetInt32());

    private static (long, string?, string?, string?) Material(JsonElement line) => (line.GetProperty("materialId").GetInt64(),
        line.GetProperty("materialCode").GetString(), line.GetProperty("materialName").GetString(),
        line.GetProperty("trackingMode").GetString());

    private static (long, string?, string?) Warehouse(JsonElement line) => (line.GetProperty("warehouseId").GetInt64(),
        line.GetProperty("warehouseCode").GetString(), line.GetProperty("warehouseName").GetString());

    private static (decimal, decimal, decimal, decimal, decimal, decimal) Quantities(JsonElement line) =>
        (line.GetProperty("receivedQuantity").GetDecimal(), line.GetProperty("postedReturned").GetDecimal(),
            line.GetProperty("pendingReturnReserved").GetDecimal(), line.GetProperty("invoicedOrMatched").GetDecimal(),
            line.GetProperty("returnableQuantity").GetDecimal(), line.GetProperty("uninvoicedReturnable").GetDecimal());

    private sealed record SeededOrder(long Id, string DocumentNo, long[] LineIds, long[] Items);
    private sealed record SeededReceipt(long Id, string DocumentNo, long[] LineIds);

    private sealed record ReceiptLineSeed(int OrderLine, decimal Quantity, long Warehouse, decimal UnitCost,
        decimal Returned = 0m, decimal Pending = 0m, decimal Invoiced = 0m, decimal Matched = 0m,
        (string Lot, decimal Quantity)[]? Lots = null);

    private async Task<SeededOrder> OrderAsync(long company, long supplierId, DateOnly date, params long[] items)
    {
        await using var db = Context(company);
        var order = new PurchaseOrderSource
        {
            CompanyId = company, SupplierId = supplierId, DocumentNo = $"PO-{Guid.NewGuid():N}"[..20], BusinessDate = date,
            Currency = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = "Approved", OwnerId = 7,
            BranchId = 10, DepartmentId = 20, BaseNet = 0m, BaseTax = 0m, BaseGross = 0m
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var rows = items.Select((item, i) => new PurchaseOrderSourceLine
        {
            CompanyId = company, PurchaseOrderId = order.Id, LineNo = i + 1, MaterialId = item, Quantity = 100m,
            UnitPrice = 1m, TaxRatePercent = 0m, ExchangeRate = 1m, BaseNet = 100m, BaseTax = 0m, BaseGross = 100m
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        return new(order.Id, order.DocumentNo, rows.Select(x => x.Id).ToArray(), items);
    }

    private async Task DeleteOrderAsync(long company, long id)
    {
        await using var db = Context(company);
        var order = await db.Set<PurchaseOrderSource>().SingleAsync(x => x.Id == id, Ct);
        order.IsDeleted = true;
        order.DeletedAt = new DateTime(2028, 4, 1);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<SeededReceipt> ReceiptAsync(long company, SeededOrder order, string status, DateOnly date,
        params ReceiptLineSeed[] lines)
    {
        await using var db = Context(company);
        var receipt = new PurchaseReceiptSource
        {
            CompanyId = company, PurchaseOrderId = order.Id, SupplierId = 101, Currency = "TWD",
            DocumentNo = $"GR-{Guid.NewGuid():N}"[..20], BusinessDate = date, Status = status,
            OwnerId = 7, BranchId = 10, DepartmentId = 20
        };
        db.Add(receipt);
        await db.SaveChangesAsync(Ct);
        var posted = status == "Posted";
        var rows = lines.Select((line, i) => new PurchaseReceiptSourceLine
        {
            CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = i + 1,
            PurchaseOrderLineId = order.LineIds[line.OrderLine], MaterialId = order.Items[line.OrderLine],
            Quantity = line.Quantity, WarehouseId = line.Warehouse, UnitCost = line.UnitCost,
            PostedReceived = posted ? line.Quantity : 0m, PostedReturned = line.Returned,
            PendingReturnReserved = line.Pending, PostedInvoiced = line.Invoiced, MatchedReserved = line.Matched
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        db.AddRange(rows.SelectMany((row, i) => (lines[i].Lots ?? []).Select((l, j) => new PurchaseReceiptLineTracking
        {
            CompanyId = company, LineId = row.Id, SeqNo = j + 1, LotNo = l.Lot, Quantity = l.Quantity
        })));
        await db.SaveChangesAsync(Ct);
        return new(receipt.Id, receipt.DocumentNo, rows.Select(x => x.Id).ToArray());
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
            .CreateCompanyAsync("T" + Guid.NewGuid().ToString("N")[..12], name, Ct)).Id;
    }

    private async Task GrantAsync(long userId, long company, DataScope scope, params string[] permissions)
    {
        await using var services = factory.Services.CreateAsyncScope();
        var roles = services.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("T" + Guid.NewGuid().ToString("N")[..12],
            "Return option role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "rto" + Guid.NewGuid().ToString("N")[..20];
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
        var stamper = new AuditStamper(new FixedClock(new DateTime(2028, 4, 1)), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new ItemDbModel(), new UomDbModel(), new SupplierDbModel(), new PaymentSetupDbModel(), new WarehouseDbModel(),
                new PurchaseInvoiceSourceDbModel(), new PurchaseReturnDbModel()], company);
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
