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
/// WU-PUR-008c2a（REQ_F4114.8.2，PUR-INV-OPT-001～008）：介面 4.20／4.21 發票表單來源選項以真實 SQL＋受權 HTTP 驗收——
/// 只需全公司範圍的 PUR.INVOICE.CREATE 或 EDIT（不需 ORDER／RECEIPT.VIEW、MD.VIEW；較窄範圍 403）；採購單選項只列目前公司
/// 未刪、Approved 且至少一個已過帳收貨行尚可開票者，回供應商代碼／名稱與可開票行數；行選項回該採購單全部已過帳收貨行
/// （含可開票 0），附收貨單號／日期、訂單行號、物料代碼／名稱、訂單保存單價與稅率、已收／已退／待退／已開票／比對預留量與
/// 可開票量；非 Approved、他公司、已刪或不存在採購單 422 INVALID_SOURCE_IDENTITY；修訂讀取 `/{id}/edit` 只需全公司 EDIT。
/// </summary>
public sealed class PurchaseInvoiceOptionsHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Route = "/api/v1/pur/invoices";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 5, 1);

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task InvoiceFormOptionsNeedCompanyCreateOrEditAndListOnlyApprovedOrdersWithInvoiceableReceiptLines()
    {
        var company = await NewCompanyAsync("invoice options");
        var other = await NewCompanyAsync("invoice options other");
        using var http = factory.CreateClient();
        var (creatorId, creatorToken) = await CreateUserAsync(http);
        var (editorId, editorToken) = await CreateUserAsync(http);
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        var (narrowId, narrowToken) = await CreateUserAsync(http);
        await GrantAsync(creatorId, company, DataScope.Company, PurchasingPermissions.InvoiceCreate);
        await GrantAsync(editorId, company, DataScope.Company, PurchasingPermissions.InvoiceEdit);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.InvoiceView,
            PurchasingPermissions.InvoiceMatch, PurchasingPermissions.OrderView, PurchasingPermissions.ReceiptView);
        // Invoices carry no branch/department/owner: a narrower CREATE/EDIT grant cannot write, so it sees no options.
        await GrantAsync(narrowId, company, DataScope.Self, PurchasingPermissions.InvoiceCreate,
            PurchasingPermissions.InvoiceEdit);

        long supplierId, plainId, secondId;
        string supplierCode, plainCode, secondCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "IP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Invoice plain part", BaseUomId = uom.Id };
            // Inactive since ordering: saved receipt lines still show its code/name.
            var second = new Item { CompanyId = company, Code = "IQ" + Guid.NewGuid().ToString("N")[..8],
                Name = "Invoice second part", BaseUomId = uom.Id, IsActive = false };
            var supplier = new Supplier { CompanyId = company, Code = "IS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Invoice supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            db.AddRange(plain, second, supplier);
            await db.SaveChangesAsync(Ct);
            (supplierId, plainId, secondId) = (supplier.Id, plain.Id, second.Id);
            (supplierCode, plainCode, secondCode) = (supplier.Code, plain.Code, second.Code);
        }

        var open = await OrderAsync(company, supplierId, Day, "Approved", (plainId, 2.5m, 5m), (secondId, 4m, 0m));
        // Older receipt first: line 1 partly returned/pending/invoiced/matched, line 2 fully invoiced (invoiceable 0).
        var first = await ReceiptAsync(company, open, "Posted", Day.AddDays(1),
            new(0, 10m, Returned: 2m, Pending: 1.5m, Invoiced: 3m, Matched: 0.5m),
            new ReceiptLineSeed(1, 4m, Invoiced: 3m, Matched: 1m));
        var later = await ReceiptAsync(company, open, "Posted", Day.AddDays(2), new ReceiptLineSeed(1, 2m));
        await ReceiptAsync(company, open, "Draft", Day.AddDays(3), new ReceiptLineSeed(0, 1m));
        await ReceiptAsync(company, open, "PendingApproval", Day.AddDays(3), new ReceiptLineSeed(0, 1m));

        var older = await OrderAsync(company, supplierId, Day.AddDays(-5), "Approved", (plainId, 1m, 0m));
        await ReceiptAsync(company, older, "Posted", Day.AddDays(-4), new ReceiptLineSeed(0, 3m));
        var exhausted = await OrderAsync(company, supplierId, Day, "Approved", (plainId, 1m, 0m));
        await ReceiptAsync(company, exhausted, "Posted", Day,
            new ReceiptLineSeed(0, 3m, Returned: 1m, Invoiced: 1m, Matched: 1m));
        var unreceived = await OrderAsync(company, supplierId, Day, "Approved", (plainId, 1m, 0m));
        await ReceiptAsync(company, unreceived, "PendingApproval", Day, new ReceiptLineSeed(0, 3m));
        var cancelled = await OrderAsync(company, supplierId, Day, "Cancelled", (plainId, 1m, 0m));
        await ReceiptAsync(company, cancelled, "Posted", Day, new ReceiptLineSeed(0, 3m));
        var deleted = await OrderAsync(company, supplierId, Day, "Approved", (plainId, 1m, 0m));
        await ReceiptAsync(company, deleted, "Posted", Day, new ReceiptLineSeed(0, 3m));
        await DeleteOrderAsync(company, deleted.Id);
        var foreign = await OrderAsync(other, supplierId, Day, "Approved", (plainId, 1m, 0m));
        await ReceiptAsync(other, foreign, "Posted", Day, new ReceiptLineSeed(0, 3m));

        // PUR-INV-OPT-001: anonymous 401; view-only, narrow-scope and other-company callers 403.
        foreach (var path in new[] { "order-options", $"order-options/{open.Id}/lines" }.Select(x => $"{Route}/{x}"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, path, viewerToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            await AssertProblemAsync(await SendAsync(http, path, narrowToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, creatorToken, other)).StatusCode);
        }

        foreach (var token in new[] { creatorToken, editorToken })
        {
            // PUR-INV-OPT-002: only Approved, live orders with invoiceable Posted receipt lines; newest first.
            var orders = await ReadAsync(http, $"{Route}/order-options?pageSize=20", token, company);
            Assert.Equal(2, orders.GetProperty("totalCount").GetInt64());
            var items = orders.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal([open.Id, older.Id], items.Select(x => x.GetProperty("id").GetInt64()));
            var head = items[0];
            Assert.Equal(open.DocumentNo, head.GetProperty("documentNo").GetString());
            Assert.Equal("2028-05-01", head.GetProperty("businessDate").GetString());
            Assert.Equal(supplierId, head.GetProperty("supplierId").GetInt64());
            Assert.Equal(supplierCode, head.GetProperty("supplierCode").GetString());
            Assert.Equal("Invoice supplier", head.GetProperty("supplierName").GetString());
            Assert.Equal("TWD", head.GetProperty("currency").GetString());
            Assert.Equal(2, head.GetProperty("invoiceableLineCount").GetInt32());

            // PUR-INV-OPT-003: keyword matches the order number; paging is stable.
            var keyword = await ReadAsync(http, $"{Route}/order-options?keyword={older.DocumentNo[3..12]}", token, company);
            Assert.Equal(older.Id, Assert.Single(keyword.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
            var paged = await ReadAsync(http, $"{Route}/order-options?page=2&pageSize=1", token, company);
            Assert.Equal(older.Id, Assert.Single(paged.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());

            // PUR-INV-OPT-004: every Posted receipt line incl. invoiceable 0, receipt date → receipt → line order.
            var detail = await ReadAsync(http, $"{Route}/order-options/{open.Id}/lines", token, company);
            Assert.Equal(open.Id, detail.GetProperty("order").GetProperty("id").GetInt64());
            Assert.Equal(2, detail.GetProperty("order").GetProperty("invoiceableLineCount").GetInt32());
            var lines = detail.GetProperty("lines").EnumerateArray().ToArray();
            Assert.Equal([first.LineIds[0], first.LineIds[1], later.LineIds[0]],
                lines.Select(x => x.GetProperty("receiptLineId").GetInt64()));
            Assert.Equal((first.Id, first.DocumentNo, "2028-05-02", 1), Receipt(lines[0]));
            Assert.Equal((first.Id, first.DocumentNo, "2028-05-02", 2), Receipt(lines[1]));
            Assert.Equal((later.Id, later.DocumentNo, "2028-05-03", 1), Receipt(lines[2]));
            Assert.Equal((open.LineIds[0], 1, plainId, plainCode, "Invoice plain part"), OrderLine(lines[0]));
            Assert.Equal((open.LineIds[1], 2, secondId, secondCode, "Invoice second part"), OrderLine(lines[1]));
            Assert.Equal((2.5m, 5m), Price(lines[0]));
            Assert.Equal((4m, 0m), Price(lines[2]));
            // invoiceable = 10 − 2 − 1.5 − 3 − 0.5 = 3; line 2 = 4 − 3 − 1 = 0.
            Assert.Equal((10m, 2m, 1.5m, 3m, 0.5m, 3m), Quantities(lines[0]));
            Assert.Equal((4m, 0m, 0m, 3m, 1m, 0m), Quantities(lines[1]));
            Assert.Equal((2m, 0m, 0m, 0m, 0m, 2m), Quantities(lines[2]));

            // PUR-INV-OPT-005: exhausted order still lists its lines (revision); no Posted receipt → empty.
            var exhaustedDetail = await ReadAsync(http, $"{Route}/order-options/{exhausted.Id}/lines", token, company);
            Assert.Equal(0, exhaustedDetail.GetProperty("order").GetProperty("invoiceableLineCount").GetInt32());
            Assert.Equal(0m, Assert.Single(exhaustedDetail.GetProperty("lines").EnumerateArray())
                .GetProperty("invoiceableQuantity").GetDecimal());
            var unreceivedDetail = await ReadAsync(http, $"{Route}/order-options/{unreceived.Id}/lines", token, company);
            Assert.Empty(unreceivedDetail.GetProperty("lines").EnumerateArray());

            // PUR-INV-OPT-006: non-Approved, deleted, other-company or unknown order → 422 without data.
            foreach (var refused in new[] { cancelled.Id, deleted.Id, foreign.Id, long.MaxValue })
                await AssertProblemAsync(await SendAsync(http, $"{Route}/order-options/{refused}/lines", token, company),
                    HttpStatusCode.UnprocessableEntity, "PUR.INVOICE.INVALID_SOURCE_IDENTITY");
        }

        // PUR-INV-OPT-007: invalid paging, any sort, non-positive order ID → 400.
        foreach (var invalid in new[] { "order-options?pageSize=0", "order-options?sort=documentNo", "order-options/0/lines" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await SendAsync(http, $"{Route}/{invalid}", creatorToken, company)).StatusCode);
    }

    /// <summary>
    /// PUR-INV-OPT-008：修訂頁讀取 `GET /{id}/edit` 只需全公司 PUR.INVOICE.EDIT（不需 VIEW），回與明細相同的保存內容；
    /// 只有 CREATE／VIEW、較窄 EDIT 或他公司 403；不存在 404。
    /// </summary>
    [Fact]
    public async Task InvoiceEditReadNeedsCompanyEditOnlyAndReturnsSavedDraft()
    {
        var company = await NewCompanyAsync("invoice edit read");
        var other = await NewCompanyAsync("invoice edit read other");
        using var http = factory.CreateClient();
        var (creatorId, creatorToken) = await CreateUserAsync(http);
        var (editorId, editorToken) = await CreateUserAsync(http);
        var (narrowId, narrowToken) = await CreateUserAsync(http);
        await GrantAsync(creatorId, company, DataScope.Company, PurchasingPermissions.InvoiceCreate,
            PurchasingPermissions.InvoiceView);
        await GrantAsync(editorId, company, DataScope.Company, PurchasingPermissions.InvoiceEdit);
        await GrantAsync(narrowId, company, DataScope.Department, PurchasingPermissions.InvoiceEdit);

        var order = await OrderAsync(company, 7, Day, "Approved", (51, 2m, 20m));
        var receipt = await ReceiptAsync(company, order, "Posted", Day, new ReceiptLineSeed(0, 5m));
        var number = "EDIT-READ-" + company;
        var created = await PostAsync(http, Route, new
        {
            supplierId = 7, purchaseOrderId = order.Id, currency = "TWD", businessDate = "2028-05-04",
            supplierInvoiceNumber = number, lines = new[] { new { lineNumber = 1, receiptLineId = receipt.LineIds[0],
                quantity = 1.5m, unitPrice = 2m, taxRatePercent = 20m, net = 3m, tax = .6m, gross = 3.6m } }
        }, creatorToken, company);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();

        var path = $"{Route}/{id}/edit";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
        foreach (var refused in new[] { creatorToken, narrowToken })
            await AssertProblemAsync(await SendAsync(http, path, refused, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, path, editorToken, other)).StatusCode);

        var saved = await ReadAsync(http, path, editorToken, company);
        Assert.Equal(id, saved.GetProperty("id").GetInt64());
        Assert.Equal(number, saved.GetProperty("supplierInvoiceNumber").GetString());
        Assert.Equal("Draft", saved.GetProperty("status").GetString());
        Assert.Equal(1, saved.GetProperty("version").GetInt32());
        Assert.Equal(order.Id, saved.GetProperty("purchaseOrderId").GetInt64());
        var line = Assert.Single(saved.GetProperty("lines").EnumerateArray());
        Assert.Equal((receipt.LineIds[0], 1.5m, 3.6m), (line.GetProperty("receiptLineId").GetInt64(),
            line.GetProperty("quantity").GetDecimal(), line.GetProperty("gross").GetDecimal()));

        await AssertProblemAsync(await SendAsync(http, $"{Route}/{long.MaxValue}/edit", editorToken, company),
            HttpStatusCode.NotFound, "PUR.INVOICE.NOT_FOUND");
    }

    /// <summary>
    /// WU-PUR-INV-UX-P3（PUR-INV-REF-001～003）：介面 4.19 列表與明細回已保存引用的供應商代碼／名稱（停用仍顯示，已刪或不存在
    /// 為 null，畫面退回 #ID）與採購單單號；只經 MD Contracts 批次讀取，不跨模組讀表。
    /// </summary>
    [Fact]
    public async Task InvoiceListAndDetailShowSavedSupplierCodeNameAndOrderNumber()
    {
        var company = await NewCompanyAsync("invoice references");
        using var http = factory.CreateClient();
        var (creatorId, creatorToken) = await CreateUserAsync(http);
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(creatorId, company, DataScope.Company, PurchasingPermissions.InvoiceCreate);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.InvoiceView);

        long liveId, goneId;
        string liveCode;
        await using (var db = Context(company))
        {
            // Inactive since ordering: the saved reference still shows its code/name.
            var live = new Supplier { CompanyId = company, Code = "RS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Reference supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var gone = new Supplier { CompanyId = company, Code = "RG" + Guid.NewGuid().ToString("N")[..8],
                Name = "Deleted supplier", ReviewStatus = PartnerReviewStatus.Approved };
            db.AddRange(live, gone);
            await db.SaveChangesAsync(Ct);
            gone.IsDeleted = true;
            await db.SaveChangesAsync(Ct);
            (liveId, goneId, liveCode) = (live.Id, gone.Id, live.Code);
        }

        async Task<(long Invoice, SeededOrder Order)> InvoiceAsync(long supplierId, string number)
        {
            var order = await OrderAsync(company, supplierId, Day, "Approved", (51, 2m, 0m));
            var receipt = await ReceiptAsync(company, order, "Posted", Day, new ReceiptLineSeed(0, 5m));
            var created = await PostAsync(http, Route, new
            {
                supplierId, purchaseOrderId = order.Id, currency = "TWD", businessDate = "2028-05-04",
                supplierInvoiceNumber = number, lines = new[] { new { lineNumber = 1, receiptLineId = receipt.LineIds[0],
                    quantity = 1m, unitPrice = 2m, taxRatePercent = 0m, net = 2m, tax = 0m, gross = 2m } }
            }, creatorToken, company);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            return ((await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64(), order);
        }

        var (named, namedOrder) = await InvoiceAsync(liveId, "REF-A-" + company);
        var (orphan, orphanOrder) = await InvoiceAsync(goneId, "REF-B-" + company);

        // PUR-INV-REF-001: list rows carry supplier code/name and the order number.
        var list = await ReadAsync(http, $"{Route}?pageSize=20&sort=supplierInvoiceNumber", viewerToken, company);
        var rows = list.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal([named, orphan], rows.Select(x => x.GetProperty("id").GetInt64()));
        Assert.Equal((liveCode, "Reference supplier", namedOrder.DocumentNo), References(rows[0]));
        // PUR-INV-REF-002: a deleted supplier reference has no display name (the screen falls back to its ID).
        Assert.Equal((null, null, orphanOrder.DocumentNo), References(rows[1]));
        Assert.Equal(goneId, rows[1].GetProperty("supplierId").GetInt64());

        // PUR-INV-REF-003: the detail returns the same saved references.
        Assert.Equal((liveCode, "Reference supplier", namedOrder.DocumentNo),
            References(await ReadAsync(http, $"{Route}/{named}", viewerToken, company)));
        Assert.Equal((null, null, orphanOrder.DocumentNo),
            References(await ReadAsync(http, $"{Route}/{orphan}", viewerToken, company)));
    }

    private static (string?, string?, string?) References(JsonElement x) => (x.GetProperty("supplierCode").GetString(),
        x.GetProperty("supplierName").GetString(), x.GetProperty("purchaseOrderDocumentNo").GetString());

    private static (long, string?, string?, int) Receipt(JsonElement line) => (line.GetProperty("receiptId").GetInt64(),
        line.GetProperty("receiptDocumentNo").GetString(), line.GetProperty("receiptDate").GetString(),
        line.GetProperty("receiptLineNumber").GetInt32());

    private static (long, int, long, string?, string?) OrderLine(JsonElement line) => (
        line.GetProperty("purchaseOrderLineId").GetInt64(), line.GetProperty("orderLineNumber").GetInt32(),
        line.GetProperty("materialId").GetInt64(), line.GetProperty("materialCode").GetString(),
        line.GetProperty("materialName").GetString());

    private static (decimal, decimal) Price(JsonElement line) =>
        (line.GetProperty("unitPrice").GetDecimal(), line.GetProperty("taxRatePercent").GetDecimal());

    private static (decimal, decimal, decimal, decimal, decimal, decimal) Quantities(JsonElement line) =>
        (line.GetProperty("receivedQuantity").GetDecimal(), line.GetProperty("postedReturned").GetDecimal(),
            line.GetProperty("pendingReturnReserved").GetDecimal(), line.GetProperty("postedInvoiced").GetDecimal(),
            line.GetProperty("matchedReserved").GetDecimal(), line.GetProperty("invoiceableQuantity").GetDecimal());

    private sealed record SeededOrder(long Id, string DocumentNo, long[] LineIds, long[] Items, long SupplierId);
    private sealed record SeededReceipt(long Id, string DocumentNo, long[] LineIds);

    private sealed record ReceiptLineSeed(int OrderLine, decimal Quantity, decimal Returned = 0m, decimal Pending = 0m,
        decimal Invoiced = 0m, decimal Matched = 0m);

    private async Task<SeededOrder> OrderAsync(long company, long supplierId, DateOnly date, string status,
        params (long Item, decimal Price, decimal Tax)[] items)
    {
        await using var db = Context(company);
        var order = new PurchaseOrderSource
        {
            CompanyId = company, SupplierId = supplierId, DocumentNo = $"PO-{Guid.NewGuid():N}"[..20], BusinessDate = date,
            Currency = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = status, OwnerId = 7,
            BranchId = 10, DepartmentId = 20, BaseNet = 0m, BaseTax = 0m, BaseGross = 0m
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var rows = items.Select((item, i) => new PurchaseOrderSourceLine
        {
            CompanyId = company, PurchaseOrderId = order.Id, LineNo = i + 1, MaterialId = item.Item, Quantity = 100m,
            UnitPrice = item.Price, TaxRatePercent = item.Tax, ExchangeRate = 1m, BaseNet = 100m * item.Price,
            BaseTax = 0m, BaseGross = 100m * item.Price
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        return new(order.Id, order.DocumentNo, rows.Select(x => x.Id).ToArray(), items.Select(x => x.Item).ToArray(), supplierId);
    }

    private async Task DeleteOrderAsync(long company, long id)
    {
        await using var db = Context(company);
        var order = await db.Set<PurchaseOrderSource>().SingleAsync(x => x.Id == id, Ct);
        order.IsDeleted = true;
        order.DeletedAt = new DateTime(2028, 5, 1);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<SeededReceipt> ReceiptAsync(long company, SeededOrder order, string status, DateOnly date,
        params ReceiptLineSeed[] lines)
    {
        await using var db = Context(company);
        var receipt = new PurchaseReceiptSource
        {
            CompanyId = company, PurchaseOrderId = order.Id, SupplierId = order.SupplierId, Currency = "TWD",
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
            Quantity = line.Quantity, WarehouseId = 1, UnitCost = 1m,
            PostedReceived = posted ? line.Quantity : 0m, PostedReturned = line.Returned,
            PendingReturnReserved = line.Pending, PostedInvoiced = line.Invoiced, MatchedReserved = line.Matched
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        return new(receipt.Id, receipt.DocumentNo, rows.Select(x => x.Id).ToArray());
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body, string token,
        long companyId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        return client.SendAsync(request, Ct);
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
            "Invoice option role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "pio" + Guid.NewGuid().ToString("N")[..20];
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
