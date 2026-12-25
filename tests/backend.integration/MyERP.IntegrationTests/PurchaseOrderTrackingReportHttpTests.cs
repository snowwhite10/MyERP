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
using MyERP.Shared.Infrastructure.Auditing;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

/// <summary>
/// WU-BI-002a1（REQ_F4117.1.1，BI-OPS-001／007／008／013／014／015／016／021 的 PUR 採購訂單追蹤部分，ADR-240）：
/// PUR 擁有者讀取 <c>GET /api/v1/pur/reports/order-tracking</c> 以真實 SQL＋受權 HTTP 驗收——只需 PUR.REPORT.VIEW 並套資料範圍；
/// 只列目前公司未刪的 Approved／Cancelled 訂單行（Draft／PendingApproval／Rejected 不是已承諾訂單）；
/// 訂購、已過帳收貨、已過帳退貨、待審收貨分開，待審不加入已收；未結量 = 訂購 − 已過帳收貨（取消行為 0 並標示）；
/// 日期含首尾且最多 366 天；全集合計跨頁；停用供應商／物料仍以保存代碼名稱顯示；讀取不改任何 PUR 列。
/// </summary>
public sealed class PurchaseOrderTrackingReportHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Route = "/api/v1/pur/reports/order-tracking";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task OrderTrackingSeparatesOrderedPostedReceivedReturnedAndPendingWithinScope()
    {
        var company = await NewCompanyAsync("order tracking");
        var other = await NewCompanyAsync("order tracking other");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        var (selfId, selfToken) = await CreateUserAsync(http);
        var (orderOnlyId, orderOnlyToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReportView);
        await GrantAsync(selfId, company, DataScope.Self, PurchasingPermissions.ReportView);
        await GrantAsync(orderOnlyId, company, DataScope.Company, PurchasingPermissions.OrderView,
            PurchasingPermissions.ReceiptView, PurchasingPermissions.ReturnView);

        long supplierId, otherSupplierId, plainId, boltId;
        string supplierCode, plainCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "TP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Tracked plain part", BaseUomId = uom.Id, IsActive = false };
            var bolt = new Item { CompanyId = company, Code = "TB" + Guid.NewGuid().ToString("N")[..8],
                Name = "Tracked bolt", BaseUomId = uom.Id };
            var supplier = new Supplier { CompanyId = company, Code = "TS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Tracking supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var otherSupplier = new Supplier { CompanyId = company, Code = "TO" + Guid.NewGuid().ToString("N")[..8],
                Name = "Other tracking supplier", ReviewStatus = PartnerReviewStatus.Approved };
            db.AddRange(plain, bolt, supplier, otherSupplier);
            await db.SaveChangesAsync(Ct);
            (supplierId, otherSupplierId, plainId, boltId) = (supplier.Id, otherSupplier.Id, plain.Id, bolt.Id);
            (supplierCode, plainCode) = (supplier.Code, plain.Code);
        }

        // first: line 1 = 10 ordered, 6 Posted received (2 later returned), 1.5 pending; line 2 fully received.
        var first = await OrderAsync(company, supplierId, "Approved", Day, owner: selfId,
            (plainId, 10m, 6m, 1.5m, 120m), (boltId, 4m, 4m, 0m, 40m));
        await ReceiptAsync(company, first, supplierId, "Posted", (first.LineIds[0], plainId, 4m, 2m),
            (first.LineIds[1], boltId, 4m, 0m));
        await ReceiptAsync(company, first, supplierId, "Posted", (first.LineIds[0], plainId, 2m, 0m));
        await ReceiptAsync(company, first, supplierId, "PendingApproval", (first.LineIds[0], plainId, 0m, 0m));
        var cancelled = await OrderAsync(company, supplierId, "Cancelled", Day.AddDays(-1), owner: 7,
            (boltId, 3m, 1m, 0m, 9m));
        var boundaryStart = await OrderAsync(company, otherSupplierId, "Approved", new DateOnly(2027, 3, 1), owner: 7,
            (boltId, 2.123456m, 0m, 0m, 5m));
        var outside = await OrderAsync(company, supplierId, "Approved", new DateOnly(2027, 2, 28), owner: 7,
            (boltId, 1m, 0m, 0m, 1m));
        var afterEnd = await OrderAsync(company, supplierId, "Approved", Day.AddDays(1), owner: 7, (boltId, 1m, 0m, 0m, 1m));
        var excluded = new List<long> { outside.Id, afterEnd.Id };
        foreach (var status in new[] { "Draft", "PendingApproval", "Rejected" })
            excluded.Add((await OrderAsync(company, supplierId, status, Day, owner: 7, (boltId, 1m, 0m, 0m, 1m))).Id);
        excluded.Add((await OrderAsync(company, supplierId, "Approved", Day, owner: 7, deleted: true,
            lines: [(boltId, 1m, 0m, 0m, 1m)])).Id);
        excluded.Add((await OrderAsync(other, supplierId, "Approved", Day, owner: 7, (boltId, 1m, 0m, 0m, 1m))).Id);

        var query = $"{Route}?from=2027-03-01&through=2028-02-29&pageSize=50";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(query, Ct)).StatusCode);
        await AssertProblemAsync(await SendAsync(http, query, orderOnlyToken, company),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, query, viewerToken, other)).StatusCode);

        var before = await FingerprintAsync(company);
        var report = await ReadAsync(http, query, viewerToken, company);
        Assert.Equal(4, report.GetProperty("totalCount").GetInt64());
        Assert.Equal("2027-03-01", report.GetProperty("from").GetString());
        Assert.Equal("2028-02-29", report.GetProperty("through").GetString());
        Assert.Equal(JsonValueKind.String, report.GetProperty("generatedAt").ValueKind);
        var totals = report.GetProperty("totals");
        Assert.Equal((4, 2, 1), (totals.GetProperty("lineCount").GetInt32(), totals.GetProperty("openLineCount").GetInt32(),
            totals.GetProperty("cancelledLineCount").GetInt32()));
        var rows = report.GetProperty("items").EnumerateArray().ToArray();
        Assert.DoesNotContain(rows, x => excluded.Contains(x.GetProperty("orderId").GetInt64()));
        // Business date then order ID then line number.
        Assert.Equal([boundaryStart.LineIds[0], cancelled.LineIds[0], first.LineIds[0], first.LineIds[1]],
            rows.Select(x => x.GetProperty("lineId").GetInt64()));

        var open = rows[2];
        Assert.Equal(first.Id, open.GetProperty("orderId").GetInt64());
        Assert.Equal(first.DocumentNo, open.GetProperty("documentNo").GetString());
        Assert.Equal("2028-02-29", open.GetProperty("businessDate").GetString());
        Assert.Equal("Approved", open.GetProperty("status").GetString());
        Assert.Equal((supplierId, supplierCode, "Tracking supplier"), (open.GetProperty("supplierId").GetInt64(),
            open.GetProperty("supplierCode").GetString(), open.GetProperty("supplierName").GetString()));
        Assert.Equal((1, plainId, plainCode, "Tracked plain part"), (open.GetProperty("lineNo").GetInt32(),
            open.GetProperty("materialId").GetInt64(), open.GetProperty("materialCode").GetString(),
            open.GetProperty("materialName").GetString()));
        Assert.Equal("TWD", open.GetProperty("currency").GetString());
        Assert.Equal((10m, 6m, 2m, 1.5m, 4m), Quantities(open));
        Assert.Equal(120m, open.GetProperty("originalGross").GetDecimal());
        Assert.Equal((4m, 4m, 0m, 0m, 0m), Quantities(rows[3]));

        var cancelledRow = rows[1];
        Assert.Equal("Cancelled", cancelledRow.GetProperty("status").GetString());
        Assert.Equal((3m, 1m, 0m, 0m, 0m), Quantities(cancelledRow));
        Assert.Equal(2.123456m, rows[0].GetProperty("orderedQuantity").GetDecimal());
        Assert.Equal(2.123456m, rows[0].GetProperty("openQuantity").GetDecimal());

        // Totals span the full set while a later page shows the remaining rows.
        var page2 = await ReadAsync(http, $"{Route}?from=2027-03-01&through=2028-02-29&page=2&pageSize=3", viewerToken, company);
        Assert.Equal(4, page2.GetProperty("totalCount").GetInt64());
        Assert.Equal(4, page2.GetProperty("totals").GetProperty("lineCount").GetInt32());
        Assert.Equal(first.LineIds[1], Assert.Single(page2.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());

        var bySupplier = await ReadAsync(http, $"{query}&supplierId={otherSupplierId}", viewerToken, company);
        Assert.Equal(boundaryStart.LineIds[0], Assert.Single(bySupplier.GetProperty("items").EnumerateArray())
            .GetProperty("lineId").GetInt64());
        var byMaterial = await ReadAsync(http, $"{query}&materialId={plainId}", viewerToken, company);
        Assert.Equal(first.LineIds[0], Assert.Single(byMaterial.GetProperty("items").EnumerateArray())
            .GetProperty("lineId").GetInt64());
        var openOnly = await ReadAsync(http, $"{query}&openOnly=true", viewerToken, company);
        Assert.Equal([boundaryStart.LineIds[0], first.LineIds[0]], openOnly.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("lineId").GetInt64()));
        var empty = await ReadAsync(http, $"{Route}?from=2026-01-01&through=2026-01-31", viewerToken, company);
        Assert.Equal(0, empty.GetProperty("totalCount").GetInt64());
        Assert.Equal(0, empty.GetProperty("totals").GetProperty("lineCount").GetInt32());
        Assert.Empty(empty.GetProperty("items").EnumerateArray());

        // Self scope sees only orders it owns.
        var own = await ReadAsync(http, query, selfToken, company);
        Assert.Equal([first.LineIds[0], first.LineIds[1]], own.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("lineId").GetInt64()));
        Assert.Equal(2, own.GetProperty("totals").GetProperty("lineCount").GetInt32());

        Assert.Equal(before, await FingerprintAsync(company));

        foreach (var (invalid, field) in new[]
                 {
                     ("through=2028-02-29", "from"), ("from=2028-01-01", "through"),
                     ("from=2028-02-01&through=2028-01-31", "through"),
                     ("from=2027-02-28&through=2028-02-29", "through"),
                     ("from=2028-01-01&through=2028-01-31&supplierId=0", "supplierId"),
                     ("from=2028-01-01&through=2028-01-31&materialId=-1", "materialId"),
                     ("from=2028-01-01&through=2028-01-31&pageSize=201", "pageSize"),
                     ("from=2028-01-01&through=2028-01-31&sort=documentNo", "sort")
                 })
        {
            var response = await SendAsync(http, $"{Route}?{invalid}", viewerToken, company);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"{invalid} should flag {field}");
        }
    }

    [Fact]
    public async Task BI_PUR_FACADE_001_RequiresBothPermissionsAndDelegatesFrozenTracking()
    {
        const string biRoute = "/api/v1/bi/reports/purchase-order-tracking";
        var company = await NewCompanyAsync("BI tracking facade");
        var foreign = await NewCompanyAsync("BI tracking foreign");
        using var http = factory.CreateClient();
        var (bothId, bothToken) = await CreateUserAsync(http);
        var (biId, biToken) = await CreateUserAsync(http);
        var (purId, purToken) = await CreateUserAsync(http);
        await GrantAsync(bothId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW");
        await GrantAsync(biId, company, DataScope.Company, "BI.PURCHASE_REPORT.VIEW");
        await GrantAsync(purId, company, DataScope.Company, PurchasingPermissions.ReportView);
        var first = await OrderAsync(company, 12, "Approved", Day.AddDays(-1), 7, (31, 4m, 1m, 0m, 8m));
        var second = await OrderAsync(company, 12, "Cancelled", Day, 7, (31, 2m, 0m, 0m, 4m));
        var query = "?from=2028-02-28&through=2028-02-29&pageSize=1";

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(biRoute + query, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, biRoute + query, biToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, biRoute + query, purToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, biRoute + query, bothToken, foreign)).StatusCode);

        var page1 = await ReadAsync(http, biRoute + query, bothToken, company);
        var owner = await ReadAsync(http, Route + query, bothToken, company);
        Assert.Equal(owner.GetProperty("totalCount").GetInt64(), page1.GetProperty("totalCount").GetInt64());
        Assert.Equal(first.LineIds[0], Assert.Single(page1.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        Assert.Equal(4m, page1.GetProperty("items")[0].GetProperty("orderedQuantity").GetDecimal());
        Assert.Equal(1m, page1.GetProperty("items")[0].GetProperty("postedReceived").GetDecimal());
        var cursor = page1.GetProperty("nextToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(cursor));
        await OrderAsync(company, 12, "Approved", Day.AddDays(-1), 7, (31, 1m, 0m, 0m, 1m));
        var page2 = await ReadAsync(http, biRoute + query + "&continuationToken=" + Uri.EscapeDataString(cursor!),
            bothToken, company);
        Assert.Equal(2, page2.GetProperty("totalCount").GetInt64());
        Assert.Equal(second.LineIds[0], Assert.Single(page2.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        Assert.Equal(0m, page2.GetProperty("items")[0].GetProperty("openQuantity").GetDecimal());
        Assert.Equal(3, (await ReadAsync(http, biRoute + query, bothToken, company)).GetProperty("totalCount").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            biRoute + query + "&supplierId=99&continuationToken=" + Uri.EscapeDataString(cursor!), bothToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http,
            biRoute + query + "&continuationToken=" + Uri.EscapeDataString(cursor!), biToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            biRoute + "?from=2028-02-29&through=2028-02-28", bothToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            biRoute + query + "&sort=orderId", bothToken, company)).StatusCode);
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(otherId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            biRoute + query + "&continuationToken=" + Uri.EscapeDataString(cursor!), otherToken, company)).StatusCode);
        await using (var db = Context(company))
            await db.Set<PurchaseReportManifestRecord>().Where(x => x.CompanyId == company)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.ExpiresAt,
                    new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)), Ct);
        await AssertProblemAsync(await SendAsync(http,
            biRoute + query + "&continuationToken=" + Uri.EscapeDataString(cursor!), bothToken, company),
            HttpStatusCode.Conflict, "PUR.REPORT.MANIFEST_EXPIRED");
    }

    /// <summary>
    /// WU-BI-002c6d-T（REQ_F4117.1.5，BR-BI-040，BI-TRACK-EXP-001／002／003／005／006／008）：BI 採購訂單追蹤 CSV 經真實 HTTP＋SQL
    /// 匯出畫面第一頁 sourceSetToken 指向的 PUR 保存集合——之後的過帳收貨與新訂單不改變檔案；重複匯出位元組相同；
    /// 只有 Approved／Cancelled；公式安全、UTF-8 BOM、列數標頭與實際列一致；權限、篩選、actor、scope、過期全部在寫檔前拒絕；
    /// 只有成功匯出寫 SECURITY/EXPORT 稽核，採購業務列不變。
    /// </summary>
    [Fact]
    public async Task BI_TRACK_EXP_PurchaseExportWritesTheViewedFrozenSetOnlyWithPermissionsAndAudit()
    {
        const string biRoute = "/api/v1/bi/reports/purchase-order-tracking";
        var company = await NewCompanyAsync("BI tracking export");
        var foreign = await NewCompanyAsync("BI tracking export foreign");
        using var http = factory.CreateClient();
        var (fullId, fullToken) = await CreateUserAsync(http);
        var (noExportId, noExportToken) = await CreateUserAsync(http);
        var (noBiId, noBiToken) = await CreateUserAsync(http);
        var (noOwnerId, noOwnerToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        string[] all = [PurchasingPermissions.ReportView, "BI.PURCHASE_REPORT.VIEW", "BI.PURCHASE_REPORT.EXPORT"];
        await GrantAsync(fullId, company, DataScope.Company, all);
        await GrantAsync(otherId, company, DataScope.Company, all);
        await GrantAsync(noExportId, company, DataScope.Company, PurchasingPermissions.ReportView, "BI.PURCHASE_REPORT.VIEW");
        await GrantAsync(noBiId, company, DataScope.Company, PurchasingPermissions.ReportView, "BI.PURCHASE_REPORT.EXPORT");
        await GrantAsync(noOwnerId, company, DataScope.Company, "BI.PURCHASE_REPORT.VIEW", "BI.PURCHASE_REPORT.EXPORT");

        long supplierId, itemId;
        string supplierCode, itemCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var item = new Item { CompanyId = company, Code = "XB" + Guid.NewGuid().ToString("N")[..8],
                Name = "Bolt, \"M8\"", BaseUomId = uom.Id };
            var supplier = new Supplier { CompanyId = company, Code = "XS" + Guid.NewGuid().ToString("N")[..8],
                Name = "=HYPERLINK(\"x\")", ReviewStatus = PartnerReviewStatus.Approved };
            db.AddRange(item, supplier);
            await db.SaveChangesAsync(Ct);
            (supplierId, itemId, supplierCode, itemCode) = (supplier.Id, item.Id, supplier.Code, item.Code);
        }
        var approved = await OrderAsync(company, supplierId, "Approved", Day.AddDays(-1), 7, (itemId, 4.5m, 1m, 0.25m, 8.125m));
        var cancelled = await OrderAsync(company, supplierId, "Cancelled", Day, 7, (itemId, 2m, 0m, 0m, 4m));
        foreach (var status in new[] { "Draft", "PendingApproval", "Rejected" })
            await OrderAsync(company, supplierId, status, Day, 7, (itemId, 1m, 0m, 0m, 1m));
        await OrderAsync(company, supplierId, "Approved", Day, 7, true, [(itemId, 1m, 0m, 0m, 1m)]);
        await OrderAsync(foreign, supplierId, "Approved", Day, 7, (itemId, 1m, 0m, 0m, 1m));

        // 366 days including 29 Feb is a valid view; page size 1 makes the export follow a continuation.
        var filters = $"?from=2027-03-01&through=2028-02-29&supplierId={supplierId}&pageSize=1";
        var page1 = await ReadAsync(http, biRoute + filters, fullToken, company);
        Assert.Equal(2, page1.GetProperty("totalCount").GetInt64());
        var set = page1.GetProperty("sourceSetToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(set));
        var exportPath = $"{biRoute}/export{filters}&sourceSetToken={Uri.EscapeDataString(set!)}";

        // Later Posted movement and a new committed order do not change the exported old set.
        await using (var db = Context(company))
            await db.Set<PurchaseOrderSourceLine>().Where(x => x.Id == approved.LineIds[0])
                .ExecuteUpdateAsync(x => x.SetProperty(l => l.PostedReceived, 4.25m), Ct);
        await OrderAsync(company, supplierId, "Approved", Day.AddDays(-2), 7, (itemId, 9m, 0m, 0m, 9m));
        var before = await FingerprintAsync(company);
        var auditBefore = await ExportAuditsAsync(company);

        var response = await SendAsync(http, exportPath, fullToken, company, "en");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType.CharSet);
        Assert.Equal("en", Assert.Single(response.Content.Headers.ContentLanguage));
        Assert.Equal("purchase-order-tracking-20270301-20280229.csv",
            response.Content.Headers.ContentDisposition!.FileName?.Trim('"'));
        Assert.Equal("2", Assert.Single(response.Headers.GetValues("X-Export-Row-Count")));
        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = System.Text.Encoding.UTF8.GetString(bytes[3..]).Split("\r\n")[..^1];
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("Order no,Order ID,Date,Status,Line no,Supplier code,Supplier name,Material code", lines[0]);
        var names = $",{supplierCode},\"'=HYPERLINK(\"\"x\"\")\",{itemCode},\"Bolt, \"\"M8\"\"\",TWD,";
        AssertCsvLine(lines[1], $"{approved.DocumentNo},{approved.Id},2028-02-28,Approved,1{names}", 4.5m, 1m, 0m, 0.25m, 3.5m, 8.125m);
        AssertCsvLine(lines[2], $"{cancelled.DocumentNo},{cancelled.Id},2028-02-29,Cancelled,1{names}", 2m, 0m, 0m, 0m, 0m, 4m);

        var repeat = await SendAsync(http, exportPath, fullToken, company, "en");
        Assert.Equal(bytes, await repeat.Content.ReadAsByteArrayAsync(Ct));
        var chinese = await SendAsync(http, exportPath, fullToken, company, "zh-TW");
        var zh = System.Text.Encoding.UTF8.GetString(await chinese.Content.ReadAsByteArrayAsync(Ct));
        Assert.StartsWith("\uFEFF訂單號,訂單 ID,日期,狀態", zh);
        Assert.Contains(",已核准,", zh);
        Assert.Contains(",已取消,", zh);
        var audits = (await ExportAuditsAsync(company)).Except(auditBefore).ToArray();
        Assert.Equal(3, audits.Length);
        Assert.All(audits, a => Assert.Contains("purchase-order-tracking", a));
        Assert.All(audits, a => Assert.Contains("\"rowCount\":2", a));

        // Every refusal happens before any file and leaves no audit.
        auditBefore = await ExportAuditsAsync(company);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(exportPath, Ct)).StatusCode);
        foreach (var token in new[] { noExportToken, noBiToken, noOwnerToken })
            await AssertProblemAsync(await SendAsync(http, exportPath, token, company), HttpStatusCode.Forbidden,
                "COMMON.PERMISSION.DENIED");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, exportPath, fullToken, foreign)).StatusCode);
        var encoded = Uri.EscapeDataString(set!);
        foreach (var invalid in new[]
                 {
                     $"{biRoute}/export{filters}",
                     $"{biRoute}/export?from=2027-03-01&through=2028-02-29&supplierId=99&pageSize=1&sourceSetToken={encoded}",
                     $"{biRoute}/export?from=2027-03-01&through=2028-02-29&supplierId={supplierId}&pageSize=2&sourceSetToken={encoded}",
                     $"{biRoute}/export?from=2027-03-02&through=2028-02-29&supplierId={supplierId}&pageSize=1&sourceSetToken={encoded}",
                     $"{exportPath}&continuationToken={Uri.EscapeDataString(page1.GetProperty("nextToken").GetString()!)}",
                     $"{exportPath}&page=2",
                     $"{biRoute}/export{filters}&sourceSetToken={Uri.EscapeDataString(set![..^1] + (set[^1] == 'A' ? 'B' : 'A'))}",
                     $"{biRoute}/export?from=2027-02-28&through=2028-02-29&pageSize=1&sourceSetToken={encoded}",
                     $"{biRoute}/export?from=2028-02-30&through=2028-02-29&pageSize=1&sourceSetToken={encoded}",
                 })
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, invalid, fullToken, company)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, exportPath, otherToken, company)).StatusCode);

        // An empty viewed set still has a token and exports only the heading.
        var empty = await ReadAsync(http, $"{biRoute}?from=2026-01-01&through=2026-01-31&pageSize=1", fullToken, company);
        Assert.Equal(0, empty.GetProperty("totalCount").GetInt64());
        var emptyExport = await SendAsync(http, $"{biRoute}/export?from=2026-01-01&through=2026-01-31&pageSize=1&sourceSetToken="
            + Uri.EscapeDataString(empty.GetProperty("sourceSetToken").GetString()!), fullToken, company, "en");
        Assert.Equal(HttpStatusCode.OK, emptyExport.StatusCode);
        Assert.Equal("0", Assert.Single(emptyExport.Headers.GetValues("X-Export-Row-Count")));
        Assert.Single((await emptyExport.Content.ReadAsStringAsync(Ct)).TrimStart('\uFEFF').Split("\r\n",
            StringSplitOptions.RemoveEmptyEntries));
        Assert.Single((await ExportAuditsAsync(company)).Except(auditBefore));

        // Narrowed scope no longer matches the saved binding; an expired set is 409 — both without a file or audit.
        auditBefore = await ExportAuditsAsync(company);
        await using (var db = Context(company))
            await db.Set<PurchaseReportManifestRecord>().Where(x => x.CompanyId == company)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.ExpiresAt,
                    new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)), Ct);
        await AssertProblemAsync(await SendAsync(http, exportPath, fullToken, company), HttpStatusCode.Conflict,
            "PUR.REPORT.MANIFEST_EXPIRED");
        await GrantAsync(fullId, company, DataScope.Self, all);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http, exportPath, fullToken, company)).StatusCode);
        Assert.Equal(auditBefore, await ExportAuditsAsync(company));
        Assert.Equal(before, await FingerprintAsync(company));
    }

    /// <summary>Exact text up to the currency cell, then the numeric cells compared as decimals (SQL keeps its own scale).</summary>
    private static void AssertCsvLine(string line, string prefix, params decimal[] numbers)
    {
        Assert.StartsWith(prefix, line);
        Assert.Equal(numbers, line[prefix.Length..].Split(',').Select(x => decimal.Parse(x, CultureInfo.InvariantCulture)));
    }

    private async Task<string[]> ExportAuditsAsync(long company)
    {
        await using var db = Context(company);
        return await db.Set<AuditLogEntry>().Where(x => x.CompanyId == company && x.Action == "EXPORT")
            .OrderBy(x => x.Id).Select(x => x.Id + ":" + x.Category + ":" + x.Changes).ToArrayAsync(Ct);
    }

    [Fact]
    public async Task ContinuationKeepsCompleteCommittedSetWhenEarlierDatedOrderArrives()
    {
        var company = await NewCompanyAsync("tracking continuation");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReportView);
        var first = await OrderAsync(company, 12, "Approved", Day.AddDays(-1), 7, (31, 1m, 0m, 0m, 1m));
        var second = await OrderAsync(company, 12, "Approved", Day, 7, (31, 2m, 0m, 0m, 2m));
        var path = $"{Route}?from=2028-02-28&through=2028-02-29&pageSize=1";
        var page1 = await ReadAsync(http, path, viewerToken, company);
        Assert.Equal(first.LineIds[0], Assert.Single(page1.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        var cursor = page1.GetProperty("nextToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(cursor));
        await OrderAsync(company, 12, "Approved", Day.AddDays(-1), 7, (31, 3m, 0m, 0m, 3m));
        var page2 = await ReadAsync(http, $"{path}&continuationToken={Uri.EscapeDataString(cursor!)}", viewerToken, company);
        Assert.Equal(2, page2.GetProperty("totalCount").GetInt32());
        Assert.Equal(second.LineIds[0], Assert.Single(page2.GetProperty("items").EnumerateArray()).GetProperty("lineId").GetInt64());
        Assert.Equal(JsonValueKind.Null, page2.GetProperty("nextToken").ValueKind);
        var fresh = await ReadAsync(http, path, viewerToken, company);
        Assert.Equal(3, fresh.GetProperty("totalCount").GetInt32());

        var encoded = Uri.EscapeDataString(cursor!);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(http, $"{path}&supplierId=99&continuationToken={encoded}", viewerToken, company)).StatusCode);
        await AssertProblemAsync(await SendAsync(http,
            $"{path}&continuationToken={Uri.EscapeDataString(cursor![..^1] + (cursor[^1] == 'A' ? 'B' : 'A'))}",
            viewerToken, company), HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(otherId, company, DataScope.Company, PurchasingPermissions.ReportView);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(http, $"{path}&continuationToken={encoded}", otherToken, company)).StatusCode);
        await using (var db = Context(company))
            await db.Set<PurchaseReportManifestRecord>().Where(x => x.CompanyId == company)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.ExpiresAt,
                    new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)), Ct);
        await AssertProblemAsync(await SendAsync(http, $"{path}&continuationToken={encoded}", viewerToken, company),
            HttpStatusCode.Conflict, "PUR.REPORT.MANIFEST_EXPIRED");
        await GrantAsync(viewerId, company, DataScope.Self, PurchasingPermissions.ReportView);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(http, $"{path}&continuationToken={encoded}", viewerToken, company)).StatusCode);
    }

    private static (decimal, decimal, decimal, decimal, decimal) Quantities(JsonElement row) =>
        (row.GetProperty("orderedQuantity").GetDecimal(), row.GetProperty("postedReceived").GetDecimal(),
            row.GetProperty("postedReturned").GetDecimal(), row.GetProperty("pendingReceipt").GetDecimal(),
            row.GetProperty("openQuantity").GetDecimal());

    private async Task<string> FingerprintAsync(long company)
    {
        await using var db = Context(company);
        var orders = await db.Set<PurchaseOrderSource>().IgnoreQueryFilters().Where(x => x.CompanyId == company)
            .OrderBy(x => x.Id).Select(x => $"{x.Id}:{x.Version}:{x.Status}").ToListAsync(Ct);
        var lines = await db.Set<PurchaseOrderSourceLine>().Where(x => x.CompanyId == company).OrderBy(x => x.Id)
            .Select(x => $"{x.Id}:{x.Version}:{x.PostedReceived}:{x.PendingReceiptReserved}").ToListAsync(Ct);
        var receipts = await db.Set<PurchaseReceiptSourceLine>().Where(x => x.CompanyId == company).OrderBy(x => x.Id)
            .Select(x => $"{x.Id}:{x.Version}:{x.PostedReceived}:{x.PostedReturned}").ToListAsync(Ct);
        return string.Join('|', orders.Concat(lines).Concat(receipts));
    }

    private sealed record SeededOrder(long Id, string DocumentNo, long[] LineIds);

    /// <summary>Lines: (item, ordered, Posted received, pending receipt, original gross).</summary>
    private Task<SeededOrder> OrderAsync(long company, long supplierId, string status, DateOnly date, long owner,
        params (long Item, decimal Quantity, decimal Received, decimal Pending, decimal Gross)[] lines) =>
        OrderAsync(company, supplierId, status, date, owner, false, lines);

    private async Task<SeededOrder> OrderAsync(long company, long supplierId, string status, DateOnly date, long owner,
        bool deleted, (long Item, decimal Quantity, decimal Received, decimal Pending, decimal Gross)[] lines)
    {
        await using var db = Context(company);
        var order = new PurchaseOrderSource
        {
            CompanyId = company, SupplierId = supplierId, DocumentNo = $"PO-{Guid.NewGuid():N}"[..20], BusinessDate = date,
            Currency = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = status, OwnerId = owner,
            BranchId = 10, DepartmentId = 20, BaseNet = 0m, BaseTax = 0m, BaseGross = 0m,
            CancelReason = status == "Cancelled" ? "Supplier closed" : null
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var rows = lines.Select((x, i) => new PurchaseOrderSourceLine
        {
            CompanyId = company, PurchaseOrderId = order.Id, LineNo = i + 1, MaterialId = x.Item, Quantity = x.Quantity,
            UnitPrice = 1m, TaxRatePercent = 0m, ExchangeRate = 1m, OriginalNet = x.Gross, OriginalTax = 0m,
            OriginalGross = x.Gross, BaseNet = x.Gross, BaseTax = 0m, BaseGross = x.Gross,
            PostedReceived = x.Received, PendingReceiptReserved = x.Pending
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        if (deleted)
        {
            order.IsDeleted = true;
            order.DeletedAt = new DateTime(2028, 3, 1);
            await db.SaveChangesAsync(Ct);
        }
        return new(order.Id, order.DocumentNo!, rows.Select(x => x.Id).ToArray());
    }

    /// <summary>Receipt lines: (order line, item, Posted received, Posted returned).</summary>
    private async Task ReceiptAsync(long company, SeededOrder order, long supplierId, string status,
        params (long OrderLine, long Item, decimal Received, decimal Returned)[] lines)
    {
        await using var db = Context(company);
        var receipt = new PurchaseReceiptSource
        {
            CompanyId = company, PurchaseOrderId = order.Id, SupplierId = supplierId, Currency = "TWD",
            DocumentNo = $"GR-{Guid.NewGuid():N}"[..20], BusinessDate = Day, Status = status,
            OwnerId = 7, BranchId = 10, DepartmentId = 20
        };
        db.Add(receipt);
        await db.SaveChangesAsync(Ct);
        db.AddRange(lines.Select((line, i) => new PurchaseReceiptSourceLine
        {
            CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = i + 1, PurchaseOrderLineId = line.OrderLine,
            MaterialId = line.Item, Quantity = line.Received == 0m ? 1.5m : line.Received, WarehouseId = 1, UnitCost = 2m,
            PostedReceived = line.Received, PostedReturned = line.Returned
        }));
        await db.SaveChangesAsync(Ct);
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
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Order tracking role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "pot" + Guid.NewGuid().ToString("N")[..20];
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
                new PurchaseInvoiceSourceDbModel(), new PurchaseReportManifestDbModel(), new AuditLogDbModel()], company);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, long companyId,
        string? language = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (language is not null) request.Headers.AcceptLanguage.ParseAdd(language);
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
