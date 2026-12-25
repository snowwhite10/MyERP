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
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Domain;
using MyERP.Modules.Inventory.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.Purchasing;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Approvals;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Modules.System.Domain;
using MyERP.Modules.System.Infrastructure;
using MyERP.Shared.Approvals;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

/// <summary>
/// WU-INV-015b（REQ_F4115.10.4、INV-XMOD-005／006 的 PUR 側）：已保存收貨經真實 API 的 SUBMIT 與 SYS 核准／駁回端點，
/// 同交易呼叫真實 INV 入庫。驗匿名 401、缺 SUBMIT 403、他公司 404、提交人不能自批、駁回零異動、核准只用已保存明細、
/// 重複決定不新增異動、待審明細被竄改或物料停用時 SYS／PUR／INV 全部不提交。SD 側同等驗收見
/// <see cref="SalesDeliveryAuthorizedHttpTests"/>（SD-DEL-HTTP-006）。
/// </summary>
public sealed class PurchaseReceiptApprovalHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Route = "/api/v1/pur/purchase-receipts";
    private const string Approvals = "/api/v1/sys/approvals";
    private static readonly DateOnly Day = new(2028, 2, 29);
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    /// <summary>PUR-RECV-HTTP-001：匿名、缺 SUBMIT、他公司均拒絕，收貨仍是 Draft，無預留、無 SYS 實例、無 INV 異動。</summary>
    [Fact]
    public async Task SubmitGuardsRefuseWithoutReservingOrPosting()
    {
        var company = await NewCompanyAsync("Receipt HTTP guards");
        var other = await NewCompanyAsync("Receipt HTTP other");
        using var http = factory.CreateClient();
        var (userId, viewerToken) = await CreateUserAsync(http);
        var (strangerId, strangerToken) = await CreateUserAsync(http);
        await GrantAsync(userId, company, DataScope.Company, PurchasingPermissions.ReceiptView);
        await GrantAsync(strangerId, other, DataScope.Company, PurchasingPermissions.ReceiptSubmit);
        var md = await SeedMasterDataAsync(company, userId);
        var (orderId, lineIds) = await SeedOrderAsync(company, userId, md, 5m);
        var receipt = await SeedReceiptAsync(company, userId, md, orderId, lineIds[0], 2m, 4m);
        var path = $"{Route}/{receipt.Id}/submit";

        using (var anonymous = await http.PostAsJsonAsync(path, new { version = receipt.Version }, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertProblemAsync(await SendAsync(http, HttpMethod.Post, path, new { version = receipt.Version },
            viewerToken, company), HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        using (var foreign = await SendAsync(http, HttpMethod.Post, path, new { version = receipt.Version },
                   strangerToken, other))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        await AssertReceiptAsync(company, receipt.Id, "Draft", lineIds[0], pending: 0m, posted: 0m, movements: 0);
        Assert.Null(await InstanceStateAsync(company, receipt.Id));
    }

    /// <summary>
    /// PUR-RECV-HTTP-002：經真實 SYS 端點——提交人自批 403；駁回釋回預留且零異動，重複駁回 422；核准按保存成本入庫並在
    /// 詳情顯示 Posted，重複核准不新增異動；待審明細被竄改（超過預留）或物料停用時整筆回滾，SYS 仍 Pending。
    /// </summary>
    [Fact]
    public async Task SysDecisionsPostThroughInventoryOnlyFromSavedPendingLines()
    {
        var company = await NewCompanyAsync("Receipt HTTP decisions");
        using var http = factory.CreateClient();
        var (userId, token) = await CreateUserAsync(http);
        var (approverId, approverToken) = await CreateUserAsync(http);
        await GrantAsync(userId, company, DataScope.Company,
            PurchasingPermissions.ReceiptSubmit, PurchasingPermissions.ReceiptView);
        await GrantAsync(approverId, company, DataScope.Company,
            SystemPermissions.ApprovalProcess, PurchasingPermissions.ReceiptView);
        var md = await SeedMasterDataAsync(company, userId);
        await using (var db = Context(company, userId))
            await new ApprovalFlowService(db).CreateAsync(new ApprovalFlowInput("PUR.RECEIPT", "Purchase receipt", false,
                [new ApprovalStepInput("Warehouse manager", ApproverType.User, null, approverId, null)]), Ct);
        var (orderId, lineIds) = await SeedOrderAsync(company, userId, md, 10m, 10m, 10m, 10m);
        var rejected = await SeedReceiptAsync(company, userId, md, orderId, lineIds[0], 2m, 4m);
        var approved = await SeedReceiptAsync(company, userId, md, orderId, lineIds[1], 3m, 4.333333m);
        var tampered = await SeedReceiptAsync(company, userId, md, orderId, lineIds[2], 1m, 4m);
        var inactive = await SeedReceiptAsync(company, userId, md, orderId, lineIds[3], 1m, 4m);
        foreach (var receipt in new[] { rejected, approved, tampered, inactive })
        {
            using var response = await SendAsync(http, HttpMethod.Post, $"{Route}/{receipt.Id}/submit",
                new { version = receipt.Version }, token, company);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("PendingApproval",
                (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        }
        await AssertReceiptAsync(company, approved.Id, "PendingApproval", lineIds[1], pending: 3m, posted: 0m, movements: 0);

        // The submitter is not the configured approver.
        var (approvedInstance, approvedVersion, _) = (await InstanceStateAsync(company, approved.Id))!.Value;
        await AssertProblemAsync(await DecideAsync(http, approvedInstance, "approve", null, approvedVersion, token, company),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        await AssertReceiptAsync(company, approved.Id, "PendingApproval", lineIds[1], pending: 3m, posted: 0m, movements: 0);

        // Rejection releases only this receipt's reservation and never reaches INV; a repeat cannot release twice.
        var (rejectedInstance, rejectedVersion, _) = (await InstanceStateAsync(company, rejected.Id))!.Value;
        using (var ok = await DecideAsync(http, rejectedInstance, "reject", "Damaged", rejectedVersion, approverToken, company))
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        await AssertReceiptAsync(company, rejected.Id, "Rejected", lineIds[0], pending: 0m, posted: 0m, movements: 0);
        await AssertProblemAsync(await DecideAsync(http, rejectedInstance, "reject", "Again",
                (await InstanceStateAsync(company, rejected.Id))!.Value.Version, approverToken, company),
            HttpStatusCode.UnprocessableEntity, "SYS.APPROVAL.NOT_PENDING");
        await AssertReceiptAsync(company, rejected.Id, "Rejected", lineIds[0], pending: 0m, posted: 0m, movements: 0);

        // Approval posts the saved line at its saved cost and warehouse; the detail shows Posted.
        using (var ok = await DecideAsync(http, approvedInstance, "approve", "Received", approvedVersion,
                   approverToken, company))
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        await AssertReceiptAsync(company, approved.Id, "Posted", lineIds[1], pending: 0m, posted: 3m, movements: 1);
        await using (var db = Context(company, userId))
        {
            var move = await Movements(db, approved.Id).SingleAsync(Ct);
            Assert.Equal((1, md.ItemId, md.WarehouseId, 3m, (decimal?)4.333333m, StockMovementDirection.In, Day),
                (move.SourceLineNo, move.ItemId, move.WarehouseId, move.Quantity, move.UnitCost, move.Direction,
                    move.BusinessDate));
        }
        using (var detail = await SendAsync(http, HttpMethod.Get, $"{Route}/{approved.Id}", null, approverToken, company))
        {
            Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
            Assert.Equal("Posted",
                (await detail.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        }
        using (var again = await DecideAsync(http, approvedInstance, "approve", "Again",
                   (await InstanceStateAsync(company, approved.Id))!.Value.Version, approverToken, company))
            Assert.Contains(again.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity });
        await AssertReceiptAsync(company, approved.Id, "Posted", lineIds[1], pending: 0m, posted: 3m, movements: 1);

        // A pending line edited behind PUR's back (quantity above its reservation) cannot post: everything rolls back.
        await using (var db = Context(company, userId))
            await db.Set<PurchaseReceiptSourceLine>().Where(x => x.PurchaseReceiptId == tampered.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(l => l.Quantity, 9m), Ct);
        var (tamperedInstance, tamperedVersion, _) = (await InstanceStateAsync(company, tampered.Id))!.Value;
        using (var refused = await DecideAsync(http, tamperedInstance, "approve", null, tamperedVersion,
                   approverToken, company))
            Assert.Contains(refused.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity });
        await AssertReceiptAsync(company, tampered.Id, "PendingApproval", lineIds[2], pending: 1m, posted: 0m, movements: 0);
        Assert.Equal((tamperedInstance, tamperedVersion, ApprovalStatus.Pending), await InstanceStateAsync(company, tampered.Id));

        // An item deactivated after SUBMIT is refused by INV's MD guard; SYS, PUR and INV keep nothing.
        await using (var db = Context(company, userId))
            await db.Set<Item>().Where(x => x.Id == md.ItemId).ExecuteUpdateAsync(x => x.SetProperty(i => i.IsActive, false), Ct);
        var (inactiveInstance, inactiveVersion, _) = (await InstanceStateAsync(company, inactive.Id))!.Value;
        await AssertProblemAsync(await DecideAsync(http, inactiveInstance, "approve", null, inactiveVersion,
            approverToken, company), HttpStatusCode.UnprocessableEntity, "MD.ITEM.INACTIVE");
        await AssertReceiptAsync(company, inactive.Id, "PendingApproval", lineIds[3], pending: 1m, posted: 0m, movements: 0);
        Assert.Equal((inactiveInstance, inactiveVersion, ApprovalStatus.Pending), await InstanceStateAsync(company, inactive.Id));
    }

    /// <summary>
    /// PUR-RECV-NULL-001（BR-PUR-028h）：已過帳收貨行只保存 posted_received（數量／倉庫／成本 NULL）、只缺成本、只缺數量
    /// （成本 0）時，真實 API 詳情 200，數量取已入庫數量，缺少的倉庫／成本為 null（成本 0 保留 0）；列表合計等於詳情數量
    /// 加總；CSV 缺少的倉庫／成本留空、不寫 0。
    /// </summary>
    [Fact]
    public async Task PostedLinesWithOnlyPostedQuantityReadThroughDetailListAndExport()
    {
        var company = await NewCompanyAsync("Receipt HTTP posted nulls");
        using var http = factory.CreateClient();
        var (userId, token) = await CreateUserAsync(http);
        await GrantAsync(userId, company, DataScope.Company,
            PurchasingPermissions.ReceiptView, PurchasingPermissions.ReceiptExport);
        var md = await SeedMasterDataAsync(company, userId);
        var (orderId, lineIds) = await SeedOrderAsync(company, userId, md, 5m, 5m, 5m);
        long receiptId;
        string documentNo;
        await using (var db = Context(company, userId))
        {
            var receipt = new PurchaseReceiptSource
            {
                CompanyId = company, PurchaseOrderId = orderId, SupplierId = md.SupplierId, Currency = "TWD",
                DocumentNo = $"GR-{Guid.NewGuid():N}"[..20], BusinessDate = Day, Status = "Posted", OwnerId = userId
            };
            db.Add(receipt);
            await db.SaveChangesAsync(Ct);
            db.AddRange(
                new PurchaseReceiptSourceLine { CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = 1,
                    PurchaseOrderLineId = lineIds[0], MaterialId = md.ItemId, PostedReceived = 3m },
                new PurchaseReceiptSourceLine { CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = 2,
                    PurchaseOrderLineId = lineIds[1], MaterialId = md.ItemId, Quantity = 2m,
                    WarehouseId = md.WarehouseId, PostedReceived = 2m },
                new PurchaseReceiptSourceLine { CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = 3,
                    PurchaseOrderLineId = lineIds[2], MaterialId = md.ItemId, WarehouseId = md.WarehouseId,
                    UnitCost = 0m, PostedReceived = 1.5m });
            await db.SaveChangesAsync(Ct);
            (receiptId, documentNo) = (receipt.Id, receipt.DocumentNo);
        }

        using var detailResponse = await SendAsync(http, HttpMethod.Get, $"{Route}/{receiptId}", null, token, company);
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        var detail = await detailResponse.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Posted", detail.GetProperty("status").GetString());
        var lines = detail.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal([1, 2, 3], lines.Select(x => x.GetProperty("lineNumber").GetInt32()));
        Assert.Equal([3m, 2m, 1.5m], lines.Select(x => x.GetProperty("quantity").GetDecimal()));
        Assert.Equal(JsonValueKind.Null, lines[0].GetProperty("warehouseId").ValueKind);
        Assert.Equal(JsonValueKind.Null, lines[0].GetProperty("warehouseCode").ValueKind);
        Assert.Equal(JsonValueKind.Null, lines[0].GetProperty("unitCost").ValueKind);
        Assert.Equal(md.WarehouseId, lines[1].GetProperty("warehouseId").GetInt64());
        Assert.Equal($"W{company}", lines[1].GetProperty("warehouseCode").GetString());
        Assert.Equal(JsonValueKind.Null, lines[1].GetProperty("unitCost").ValueKind);
        Assert.Equal(md.WarehouseId, lines[2].GetProperty("warehouseId").GetInt64());
        Assert.Equal(0m, lines[2].GetProperty("unitCost").GetDecimal());

        using var listResponse = await SendAsync(http, HttpMethod.Get,
            $"{Route}?keyword={Uri.EscapeDataString(documentNo)}", null, token, company);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var item = Assert.Single((await listResponse.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("items").EnumerateArray());
        Assert.Equal(receiptId, item.GetProperty("id").GetInt64());
        Assert.Equal(3, item.GetProperty("lineCount").GetInt32());
        Assert.Equal(lines.Sum(x => x.GetProperty("quantity").GetDecimal()), item.GetProperty("totalQuantity").GetDecimal());
        Assert.Equal(6.5m, item.GetProperty("totalQuantity").GetDecimal());

        var export = new HttpRequestMessage(HttpMethod.Get, $"{Route}/export?keyword={Uri.EscapeDataString(documentNo)}");
        export.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        export.Headers.Add("X-Company-Id", company.ToString(CultureInfo.InvariantCulture));
        export.Headers.AcceptLanguage.ParseAdd("en");
        using var exportResponse = await http.SendAsync(export, Ct);
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        Assert.Equal("3", exportResponse.Headers.GetValues("X-Export-Row-Count").Single());
        var rows = (await exportResponse.Content.ReadAsStringAsync(Ct)).TrimStart('\uFEFF').Split("\r\n");
        Assert.Equal(5, rows.Length); // header, three lines, trailing CRLF
        Assert.Equal("", rows[4]);
        // Columns: … line no, item, quantity, warehouse, unit cost, posted received.
        string Tail(string row) => string.Join(',', row.Split(',')[6..]);
        Assert.Equal($"1,{md.ItemId},3,,,3", Tail(rows[1]));
        Assert.Equal($"2,{md.ItemId},2,{md.WarehouseId},,2", Tail(rows[2]));
        Assert.Equal($"3,{md.ItemId},1.5,{md.WarehouseId},0,1.5", Tail(rows[3]));
        Assert.All(rows[1..4], row => Assert.StartsWith($"{documentNo},2028-02-29,Posted,", row));
    }

    // ------------------------------------------------------------------ helpers

    private sealed record MasterData(long SupplierId, long ItemId, long WarehouseId);

    private sealed record SeededReceipt(long Id, int Version);

    private static IQueryable<StockMovement> Movements(MyErpDbContext db, long receiptId) =>
        db.Set<StockMovement>().AsNoTracking()
            .Where(x => x.SourceType == ExternalInventorySourceTypes.PurchaseInbound && x.SourceId == receiptId)
            .OrderBy(x => x.SourceLineNo);

    private async Task AssertReceiptAsync(long company, long receiptId, string status, long orderLineId,
        decimal pending, decimal posted, int movements)
    {
        await using var db = Context(company, 7);
        Assert.Equal(status, await db.Set<PurchaseReceiptSource>().AsNoTracking().Where(x => x.Id == receiptId)
            .Select(x => x.Status).SingleAsync(Ct));
        var line = await db.Set<PurchaseOrderSourceLine>().AsNoTracking().SingleAsync(x => x.Id == orderLineId, Ct);
        Assert.Equal((pending, posted), (line.PendingReceiptReserved, line.PostedReceived));
        Assert.Equal(movements, await Movements(db, receiptId).CountAsync(Ct));
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string errorCode)
    {
        using (response)
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.True(status == response.StatusCode, $"Expected {status}, got {response.StatusCode}: {problem}");
            Assert.Equal(errorCode, problem.GetProperty("errorCode").GetString());
            Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        }
    }

    private async Task<(long Id, int Version, ApprovalStatus Status)?> InstanceStateAsync(long company, long receiptId)
    {
        await using var db = Context(company, 7);
        var instance = await db.Set<ApprovalInstance>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.DocumentType == "PUR.RECEIPT" && x.DocumentId == receiptId, Ct);
        return instance is null ? null : (instance.Id, instance.Version, instance.Status);
    }

    private async Task<MasterData> SeedMasterDataAsync(long company, long userId)
    {
        await using var db = Context(company, userId);
        var uom = await new UomService(db).CreateAsync("U" + company, "Unit", 6, Ct);
        var item = await new ItemService(db).CreateAsync("I" + company, "Item", null, uom.Id, null, null, Ct);
        var warehouse = await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, Ct);
        var supplier = new Supplier { CompanyId = company, Code = $"S{company}", Name = "Supplier",
            ReviewStatus = PartnerReviewStatus.Approved };
        db.Add(supplier);
        await db.SaveChangesAsync(Ct);
        return new MasterData(supplier.Id, item.Id, warehouse.Id);
    }

    /// <summary>Approved order; one line per quantity, each costing 4 base currency per unit.</summary>
    private async Task<(long OrderId, long[] LineIds)> SeedOrderAsync(long company, long ownerId, MasterData md,
        params decimal[] quantities)
    {
        await using var db = Context(company, ownerId);
        var total = quantities.Sum() * 4m;
        var order = new PurchaseOrderSource
        {
            CompanyId = company, SupplierId = md.SupplierId, DocumentNo = $"PO-{Guid.NewGuid():N}"[..20],
            BusinessDate = Day, Currency = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = "Approved",
            OwnerId = ownerId, BaseNet = total, BaseTax = 0m, BaseGross = total
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var rows = quantities.Select((quantity, i) => new PurchaseOrderSourceLine
        {
            CompanyId = company, PurchaseOrderId = order.Id, LineNo = i + 1, MaterialId = md.ItemId, Quantity = quantity,
            UnitPrice = 4m, TaxRatePercent = 0m, ExchangeRate = 1m, BaseNet = quantity * 4m, BaseTax = 0m,
            BaseGross = quantity * 4m
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        return (order.Id, rows.Select(x => x.Id).ToArray());
    }

    private async Task<SeededReceipt> SeedReceiptAsync(long company, long ownerId, MasterData md, long orderId,
        long orderLineId, decimal quantity, decimal unitCost)
    {
        await using var db = Context(company, ownerId);
        var receipt = new PurchaseReceiptSource
        {
            CompanyId = company, PurchaseOrderId = orderId, SupplierId = md.SupplierId, Currency = "TWD",
            DocumentNo = $"GR-{Guid.NewGuid():N}"[..20], BusinessDate = Day, Status = "Draft", OwnerId = ownerId
        };
        db.Add(receipt);
        await db.SaveChangesAsync(Ct);
        db.Add(new PurchaseReceiptSourceLine
        {
            CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = 1, PurchaseOrderLineId = orderLineId,
            MaterialId = md.ItemId, Quantity = quantity, WarehouseId = md.WarehouseId, UnitCost = unitCost
        });
        await db.SaveChangesAsync(Ct);
        return new SeededReceipt(receipt.Id, receipt.Version);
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
            "Receipt approval role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "ra" + Guid.NewGuid().ToString("N")[..20];
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<SystemUserService>().CreateAsync(username, password, Ct);
        var challenge = await scope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (user.Id, (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
    }

    private MyErpDbContext Context(long companyId, long userId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2028, 2, 29)), new FixedUser(userId), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new RequisitionDbModel(), new RfqDbModel(), new QuotationDbModel(), new RfqAwardDbModel(),
                new PurchaseInvoiceSourceDbModel(), new UomDbModel(), new ItemDbModel(), new SupplierDbModel(),
                new PaymentSetupDbModel(), new WarehouseDbModel(), new InventoryReferenceDbModel(),
                new StockMovementDbModel(), new StockTrackingDbModel(), new SystemOrganizationDbModel()], company);
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, long instanceId, string action,
        string? comment, int version, string token, long companyId) =>
        SendAsync(client, HttpMethod.Post, $"{Approvals}/{instanceId}/{action}", new { comment, version }, token,
            companyId);

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        object? body, string token, long companyId)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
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
