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
/// WU-BI-002a2（REQ_F4117.1.2～4，BI-OPS-002／007／008／009／013／015／016 的 PUR 部分，ADR-241）：
/// PUR 擁有者讀取採購明細與按物料／按供應商匯總，以真實 SQL＋受權 HTTP 驗收——
/// 明細每個 Approved 訂單行、已過帳收貨行、已過帳退貨行各一列（以各自業務日期篩選，Cancelled 訂單行與待審／草稿單據不計）；
/// 匯總只對同一明細集合分組（物料＋幣別／供應商＋幣別），全集合計與明細對帳；停用 MD 保留保存代碼名稱；讀取不改任何 PUR 列。
/// </summary>
public sealed class PurchaseMovementReportHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Detail = "/api/v1/pur/reports/purchase-detail";
    private const string ByProduct = "/api/v1/pur/reports/summary-by-product";
    private const string BySupplier = "/api/v1/pur/reports/summary-by-supplier";
    private const string Range = "from=2027-03-01&through=2028-02-29";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly string[] BiRoutes = [
        "/api/v1/bi/reports/purchase-detail",
        "/api/v1/bi/reports/purchase-by-product",
        "/api/v1/bi/reports/purchase-by-supplier"];

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task BI_PUR_FACADE_002_DelegatesThreeFrozenViewsWithDualAuthority()
    {
        var company = await NewCompanyAsync("BI purchase movement");
        var foreign = await NewCompanyAsync("BI purchase foreign");
        using var http = factory.CreateClient();
        var (bothId, bothToken) = await CreateUserAsync(http);
        var (biId, biToken) = await CreateUserAsync(http);
        var (purId, purToken) = await CreateUserAsync(http);
        await GrantAsync(bothId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW");
        await GrantAsync(biId, company, DataScope.Company, "BI.PURCHASE_REPORT.VIEW");
        await GrantAsync(purId, company, DataScope.Company, PurchasingPermissions.ReportView);
        var first = await OrderAsync(company, 11, "Approved", Day.AddDays(-1), 7, (31, 1m, 10m, 1m));
        var second = await OrderAsync(company, 12, "Approved", Day, 7, (32, 2m, 20m, 2m));
        var path = $"?{Range}&pageSize=1";
        var ownerRoutes = new[] { Detail, ByProduct, BySupplier };
        for (var i = 0; i < BiRoutes.Length; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(BiRoutes[i] + path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await SendAsync(http, BiRoutes[i] + path, biToken, company)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await SendAsync(http, BiRoutes[i] + path, purToken, company)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await SendAsync(http, BiRoutes[i] + path, bothToken, foreign)).StatusCode);
        }
        var detail = await ReadAsync(http, BiRoutes[0] + path, bothToken, company);
        var owner = await ReadAsync(http, ownerRoutes[0] + path, bothToken, company);
        Assert.Equal(owner.GetProperty("totalCount").GetInt64(), detail.GetProperty("totalCount").GetInt64());
        Assert.Equal(first.LineIds[0], detail.GetProperty("items")[0].GetProperty("lineId").GetInt64());
        var sourceSetToken = detail.GetProperty("sourceSetToken").GetString()!;
        var detailCursor = detail.GetProperty("nextToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(sourceSetToken));
        Assert.False(string.IsNullOrWhiteSpace(detailCursor));
        await OrderAsync(company, 13, "Approved", Day.AddDays(-1), 7, (33, 3m, 30m, 3m));
        var pages = new JsonElement[3];
        pages[0] = detail;
        for (var i = 1; i < BiRoutes.Length; i++)
        {
            pages[i] = await ReadAsync(http,
                $"{BiRoutes[i]}{path}&sourceSetToken={Uri.EscapeDataString(sourceSetToken)}", bothToken, company);
            Assert.Equal(sourceSetToken, pages[i].GetProperty("sourceSetToken").GetString());
            Assert.Equal(2, pages[i].GetProperty("totalCount").GetInt32());
            Assert.Equal(2, pages[i].GetProperty("totals").GetProperty("orderLineCount").GetInt32());
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
                $"{BiRoutes[i]}{path}&continuationToken={Uri.EscapeDataString(detailCursor)}", bothToken, company)).StatusCode);
        }
        for (var i = 0; i < BiRoutes.Length; i++)
        {
            var cursor = pages[i].GetProperty("nextToken").GetString()!;
            var continued = await ReadAsync(http,
                $"{BiRoutes[i]}{path}&continuationToken={Uri.EscapeDataString(cursor)}", bothToken, company);
            Assert.Equal(2, continued.GetProperty("totals").GetProperty("orderLineCount").GetInt32());
            Assert.Equal(2, continued.GetProperty("totalCount").GetInt32());
            Assert.Equal(3, (await ReadAsync(http, BiRoutes[i] + path, bothToken, company))
                .GetProperty("totals").GetProperty("orderLineCount").GetInt32());
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
                $"{BiRoutes[i]}{path}&supplierId=99&continuationToken={Uri.EscapeDataString(cursor)}",
                bothToken, company)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http,
                $"{BiRoutes[i]}{path}&continuationToken={Uri.EscapeDataString(cursor)}", biToken, company)).StatusCode);
        }
        Assert.Equal(second.LineIds[0], (await ReadAsync(http,
            $"{BiRoutes[0]}{path}&continuationToken={Uri.EscapeDataString(detailCursor)}", bothToken, company))
            .GetProperty("items")[0].GetProperty("lineId").GetInt64());
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(otherId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{BiRoutes[0]}{path}&sourceSetToken={Uri.EscapeDataString(sourceSetToken)}", otherToken, company)).StatusCode);
        await GrantAsync(bothId, company, DataScope.Self, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW");
        Assert.Equal(0, (await ReadAsync(http, BiRoutes[0] + path, bothToken, company))
            .GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{BiRoutes[0]}{path}&continuationToken={Uri.EscapeDataString(detailCursor)}", bothToken, company)).StatusCode);
    }

    /// <summary>BI-PUR-EXP-009（WU-BI-002c6a，ADR-267）：三個匯出都以畫面 sourceSetToken 讀完同一保存集合。</summary>
    [Fact]
    public async Task BI_PUR_EXP_009_ExportsWriteTheViewedSourceSetWithBiExportGrant()
    {
        var company = await NewCompanyAsync("BI purchase export");
        using var http = factory.CreateClient();
        var (fullId, fullToken) = await CreateUserAsync(http);
        var (viewId, viewToken) = await CreateUserAsync(http);
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(fullId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW", "BI.PURCHASE_REPORT.EXPORT");
        await GrantAsync(viewId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW");
        await GrantAsync(otherId, company, DataScope.Company, PurchasingPermissions.ReportView,
            "BI.PURCHASE_REPORT.VIEW", "BI.PURCHASE_REPORT.EXPORT");
        await OrderAsync(company, 11, "Approved", Day.AddDays(-1), 7, (31, 1m, 10m, 1m));
        await OrderAsync(company, 12, "Approved", "USD", Day, 7, (32, 2m, 20m, 2m));
        var path = $"?{Range}&pageSize=1";
        var viewed = await ReadAsync(http, BiRoutes[0] + path, fullToken, company);
        var set = Uri.EscapeDataString(viewed.GetProperty("sourceSetToken").GetString()!);
        await OrderAsync(company, 13, "Approved", Day.AddDays(-1), 7, (33, 3m, 30m, 3m));
        var before = await FingerprintAsync(company);
        var expectedRows = new[] { 2, 2, 2 };
        for (var i = 0; i < BiRoutes.Length; i++)
        {
            var export = $"{BiRoutes[i]}/export{path}&sourceSetToken={set}";
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(export, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, export, viewToken, company)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, $"{BiRoutes[i]}/export{path}", fullToken, company),
                HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
            Assert.Equal(HttpStatusCode.BadRequest,
                (await SendAsync(http, export, otherToken, company)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
                $"{BiRoutes[i]}/export?{Range}&pageSize=2&sourceSetToken={set}", fullToken, company)).StatusCode);
            var request = new HttpRequestMessage(HttpMethod.Get, export);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", fullToken);
            request.Headers.Add("X-Company-Id", company.ToString(CultureInfo.InvariantCulture));
            request.Headers.AcceptLanguage.ParseAdd("en");
            var response = await http.SendAsync(request, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal("en", Assert.Single(response.Content.Headers.ContentLanguage));
            Assert.Equal(expectedRows[i].ToString(CultureInfo.InvariantCulture),
                Assert.Single(response.Headers.GetValues("X-Export-Row-Count")));
            var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
            Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
            var lines = System.Text.Encoding.UTF8.GetString(bytes[3..])
                .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            // header + two saved rows (the later backdated order is not in the viewed set) + TWD and USD totals
            Assert.Equal(5, lines.Length);
            Assert.Equal("Total", lines[3].Split(',')[0]);
            // amounts keep PUR's saved scale, exactly as the JSON report returns them
            var twd = lines[3].Split(',');
            var usd = lines[4].Split(',');
            Assert.Contains("TWD", twd);
            Assert.Contains("USD", usd);
            Assert.Equal(["10.0000", "1.0000", "11.0000"], twd[^3..]);
            Assert.Equal(["20.0000", "2.0000", "22.0000"], usd[^3..]);
        }
        var detail = await SendAsync(http, $"{BiRoutes[0]}/export{path}&sourceSetToken={set}", fullToken, company);
        var detailLines = (await detail.Content.ReadAsStringAsync(Ct)).TrimStart('﻿')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("來源類型,單號,", detailLines[0]);
        Assert.StartsWith("採購訂單,PO-", detailLines[1]);
        Assert.Contains(",2028-02-28,已核准,1,", detailLines[1]);
        Assert.Contains(",2028-02-29,已核准,1,", detailLines[2]);
        Assert.Equal(before, await FingerprintAsync(company));
    }

    [Fact]
    public async Task DetailListsEachMovementOnceAndSummariesReconcileByCurrency()
    {
        var company = await NewCompanyAsync("purchase detail");
        var other = await NewCompanyAsync("purchase detail other");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        var (selfId, selfToken) = await CreateUserAsync(http);
        var (orderOnlyId, orderOnlyToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReportView);
        await GrantAsync(selfId, company, DataScope.Self, PurchasingPermissions.ReportView);
        await GrantAsync(orderOnlyId, company, DataScope.Company, PurchasingPermissions.OrderView,
            PurchasingPermissions.ReceiptView, PurchasingPermissions.ReturnView);

        long supplierId, usdSupplierId, plainId, boltId;
        string supplierCode, plainCode;
        await using (var db = Context(company))
        {
            var uom = new UnitOfMeasure { CompanyId = company, Code = "EA", Name = "Each", DecimalPlaces = 6 };
            db.Add(uom);
            await db.SaveChangesAsync(Ct);
            var plain = new Item { CompanyId = company, Code = "DP" + Guid.NewGuid().ToString("N")[..8],
                Name = "Detail plain part", BaseUomId = uom.Id, IsActive = false };
            var bolt = new Item { CompanyId = company, Code = "DB" + Guid.NewGuid().ToString("N")[..8],
                Name = "Detail bolt", BaseUomId = uom.Id };
            var supplier = new Supplier { CompanyId = company, Code = "DS" + Guid.NewGuid().ToString("N")[..8],
                Name = "Detail supplier", ReviewStatus = PartnerReviewStatus.Approved, IsActive = false };
            var usdSupplier = new Supplier { CompanyId = company, Code = "DU" + Guid.NewGuid().ToString("N")[..8],
                Name = "USD supplier", ReviewStatus = PartnerReviewStatus.Approved };
            db.AddRange(plain, bolt, supplier, usdSupplier);
            await db.SaveChangesAsync(Ct);
            (supplierId, usdSupplierId, plainId, boltId) = (supplier.Id, usdSupplier.Id, plain.Id, bolt.Id);
            (supplierCode, plainCode) = (supplier.Code, plain.Code);
        }

        // first (TWD, owned by self): plain 10 @ net 100 / tax 5 / gross 105, bolt 4 @ 40/2/42.
        var first = await OrderAsync(company, supplierId, "Approved", "TWD", Day.AddDays(-2), selfId,
            (plainId, 10m, 100m, 5m), (boltId, 4m, 40m, 2m));
        // Receipt 1 (Posted): plain 6, bolt 4; plain 2 later returned by a Posted return.
        var receipt = await ReceiptAsync(company, first, supplierId, "Posted", "TWD", Day.AddDays(-1), selfId,
            (first.LineIds[0], plainId, 6m), (first.LineIds[1], boltId, 4m));
        var pendingReceipt = await ReceiptAsync(company, first, supplierId, "PendingApproval", "TWD", Day, selfId,
            (first.LineIds[0], plainId, 0m));
        var postedReturn = await ReturnAsync(company, first, "Posted", Day, selfId, (receipt.LineIds[0], plainId, 2m));
        var draftReturn = await ReturnAsync(company, first, "Draft", Day, selfId, (receipt.LineIds[0], plainId, 1m));
        // usd (USD, other owner) on the inclusive first day with six-decimal quantity.
        var usd = await OrderAsync(company, usdSupplierId, "Approved", "USD", new DateOnly(2027, 3, 1), 7,
            (plainId, 2.123456m, 12.34m, 0.62m));
        // Excluded: cancelled order line, Draft/PendingApproval/Rejected orders, outside dates, deleted, other company.
        var cancelled = await OrderAsync(company, supplierId, "Cancelled", Day, 7, (boltId, 3m, 9m, 0m));
        var excludedOrders = new List<long> { cancelled.Id };
        foreach (var status in new[] { "Draft", "PendingApproval", "Rejected" })
            excludedOrders.Add((await OrderAsync(company, supplierId, status, Day, 7, (boltId, 1m, 1m, 0m))).Id);
        excludedOrders.Add((await OrderAsync(company, supplierId, "Approved", new DateOnly(2027, 2, 28), 7,
            (boltId, 1m, 1m, 0m))).Id);
        var lateOrder = await OrderAsync(company, supplierId, "Approved", Day.AddDays(1), 7, (boltId, 1m, 1m, 0m));
        excludedOrders.Add(lateOrder.Id);
        // A Posted receipt dated after the range belongs to an in-range-irrelevant order and must not appear.
        var lateReceipt = await ReceiptAsync(company, lateOrder, supplierId, "Posted", "TWD", Day.AddDays(1), 7,
            (lateOrder.LineIds[0], boltId, 1m));
        excludedOrders.Add((await OrderAsync(company, supplierId, "Approved", Day, 7, deleted: true,
            lines: [(boltId, 1m, 1m, 0m)])).Id);
        excludedOrders.Add((await OrderAsync(other, supplierId, "Approved", Day, 7, (boltId, 1m, 1m, 0m))).Id);

        var query = $"{Detail}?{Range}&pageSize=50";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(query, Ct)).StatusCode);
        foreach (var route in new[] { Detail, ByProduct, BySupplier })
        {
            await AssertProblemAsync(await SendAsync(http, $"{route}?{Range}", orderOnlyToken, company),
                HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(http, $"{route}?{Range}", viewerToken, other)).StatusCode);
        }

        var before = await FingerprintAsync(company);
        var detail = await ReadAsync(http, query, viewerToken, company);
        Assert.Equal(6, detail.GetProperty("totalCount").GetInt64());
        Assert.Equal("2027-03-01", detail.GetProperty("from").GetString());
        Assert.Equal(JsonValueKind.String, detail.GetProperty("generatedAt").ValueKind);
        var rows = detail.GetProperty("items").EnumerateArray().ToArray();
        // Business date → source type (Order, Receipt, Return) → document ID → line number; each movement once.
        Assert.Equal([("Order", usd.LineIds[0]), ("Order", first.LineIds[0]), ("Order", first.LineIds[1]),
                ("Receipt", receipt.LineIds[0]), ("Receipt", receipt.LineIds[1]), ("Return", postedReturn.LineIds[0])],
            rows.Select(x => (x.GetProperty("sourceType").GetString(), x.GetProperty("lineId").GetInt64())));
        Assert.DoesNotContain(rows, x => excludedOrders.Contains(x.GetProperty("orderId").GetInt64()));
        Assert.DoesNotContain(rows, x => x.GetProperty("documentId").GetInt64() == pendingReceipt.Id
            && x.GetProperty("sourceType").GetString() == "Receipt");
        Assert.DoesNotContain(rows, x => x.GetProperty("documentId").GetInt64() == draftReturn.Id
            && x.GetProperty("sourceType").GetString() == "Return");
        Assert.DoesNotContain(rows, x => x.GetProperty("documentId").GetInt64() == lateReceipt.Id
            && x.GetProperty("sourceType").GetString() == "Receipt");

        var usdRow = rows[0];
        Assert.Equal((usd.Id, usd.DocumentNo, "2027-03-01", "USD"), (usdRow.GetProperty("documentId").GetInt64(),
            usdRow.GetProperty("documentNo").GetString(), usdRow.GetProperty("businessDate").GetString(),
            usdRow.GetProperty("currency").GetString()));
        Assert.Equal(2.123456m, usdRow.GetProperty("quantity").GetDecimal());
        Assert.Equal((12.34m, 0.62m, 12.96m), Amounts(usdRow));

        var orderRow = rows[1];
        Assert.Equal((first.Id, first.Id, first.LineIds[0], 1), (orderRow.GetProperty("orderId").GetInt64(),
            orderRow.GetProperty("documentId").GetInt64(), orderRow.GetProperty("orderLineId").GetInt64(),
            orderRow.GetProperty("lineNo").GetInt32()));
        Assert.Equal((supplierId, supplierCode, "Detail supplier"), (orderRow.GetProperty("supplierId").GetInt64(),
            orderRow.GetProperty("supplierCode").GetString(), orderRow.GetProperty("supplierName").GetString()));
        Assert.Equal((plainId, plainCode, "Detail plain part"), (orderRow.GetProperty("materialId").GetInt64(),
            orderRow.GetProperty("materialCode").GetString(), orderRow.GetProperty("materialName").GetString()));
        Assert.Equal("Approved", orderRow.GetProperty("status").GetString());
        Assert.Equal(10m, orderRow.GetProperty("quantity").GetDecimal());
        Assert.Equal(10m, orderRow.GetProperty("unitPrice").GetDecimal());
        Assert.Equal((100m, 5m, 105m), Amounts(orderRow));
        Assert.Equal(JsonValueKind.Null, orderRow.GetProperty("receiptLineId").ValueKind);

        var receiptRow = rows[3];
        Assert.Equal((receipt.Id, receipt.DocumentNo, first.Id, first.LineIds[0], "Posted"),
            (receiptRow.GetProperty("documentId").GetInt64(), receiptRow.GetProperty("documentNo").GetString(),
                receiptRow.GetProperty("orderId").GetInt64(), receiptRow.GetProperty("orderLineId").GetInt64(),
                receiptRow.GetProperty("status").GetString()));
        Assert.Equal("2028-02-28", receiptRow.GetProperty("businessDate").GetString());
        Assert.Equal(6m, receiptRow.GetProperty("quantity").GetDecimal());
        Assert.Equal(10m, receiptRow.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(JsonValueKind.Null, receiptRow.GetProperty("originalGross").ValueKind);
        Assert.Equal(receipt.LineIds[0], receiptRow.GetProperty("receiptLineId").GetInt64());

        var returnRow = rows[5];
        Assert.Equal((postedReturn.Id, postedReturn.DocumentNo, first.Id, first.LineIds[0], receipt.LineIds[0]),
            (returnRow.GetProperty("documentId").GetInt64(), returnRow.GetProperty("documentNo").GetString(),
                returnRow.GetProperty("orderId").GetInt64(), returnRow.GetProperty("orderLineId").GetInt64(),
                returnRow.GetProperty("receiptLineId").GetInt64()));
        Assert.Equal((2m, "TWD", supplierId), (returnRow.GetProperty("quantity").GetDecimal(),
            returnRow.GetProperty("currency").GetString(), returnRow.GetProperty("supplierId").GetInt64()));

        AssertTotals(detail.GetProperty("totals"), 3, 2, 1);

        // Totals span the whole set while page 2 shows the remainder.
        var page2 = await ReadAsync(http, $"{Detail}?{Range}&page=2&pageSize=4", viewerToken, company);
        Assert.Equal(6, page2.GetProperty("totalCount").GetInt64());
        AssertTotals(page2.GetProperty("totals"), 3, 2, 1);
        Assert.Equal([receipt.LineIds[1], postedReturn.LineIds[0]], page2.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("lineId").GetInt64()));

        // Filters apply to every movement type.
        var bolts = await ReadAsync(http, $"{query}&materialId={boltId}", viewerToken, company);
        Assert.Equal([first.LineIds[1], receipt.LineIds[1]], bolts.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("lineId").GetInt64()));
        var usdOnly = await ReadAsync(http, $"{query}&supplierId={usdSupplierId}", viewerToken, company);
        Assert.Equal(usd.LineIds[0], Assert.Single(usdOnly.GetProperty("items").EnumerateArray())
            .GetProperty("lineId").GetInt64());
        var empty = await ReadAsync(http, $"{Detail}?from=2026-01-01&through=2026-01-31", viewerToken, company);
        Assert.Equal(0, empty.GetProperty("totalCount").GetInt64());
        AssertTotals(empty.GetProperty("totals"), 0, 0, 0);
        Assert.Empty(empty.GetProperty("totals").GetProperty("currencies").EnumerateArray());

        // Self scope applies to each document's owner.
        var own = await ReadAsync(http, query, selfToken, company);
        Assert.Equal(5, own.GetProperty("totalCount").GetInt64());
        Assert.DoesNotContain(own.GetProperty("items").EnumerateArray(), x => x.GetProperty("orderId").GetInt64() == usd.Id);

        // By product: one group per material and currency; reconciles with detail quantities and amounts.
        var products = await ReadAsync(http, $"{ByProduct}?{Range}", viewerToken, company);
        Assert.Equal(3, products.GetProperty("totalCount").GetInt64());
        AssertTotals(products.GetProperty("totals"), 3, 2, 1);
        var groups = products.GetProperty("items").EnumerateArray().ToArray();
        // Fixed order: material ID, then currency.
        var expectedOrder = new[] { (plainId, "TWD"), (plainId, "USD"), (boltId, "TWD") }
            .OrderBy(x => x.Item1).ThenBy(x => x.Item2, StringComparer.Ordinal).ToArray();
        Assert.Equal(expectedOrder, groups.Select(x => (x.GetProperty("materialId").GetInt64(),
            x.GetProperty("currency").GetString()!)));
        var plainTwd = groups.Single(x => x.GetProperty("materialId").GetInt64() == plainId
            && x.GetProperty("currency").GetString() == "TWD");
        Assert.Equal((plainCode, "Detail plain part"), (plainTwd.GetProperty("materialCode").GetString(),
            plainTwd.GetProperty("materialName").GetString()));
        Assert.Equal((1, 1, 1), Counts(plainTwd));
        Assert.Equal((10m, 6m, 2m), (plainTwd.GetProperty("orderedQuantity").GetDecimal(),
            plainTwd.GetProperty("postedReceivedQuantity").GetDecimal(),
            plainTwd.GetProperty("postedReturnedQuantity").GetDecimal()));
        Assert.Equal((100m, 5m, 105m), OrderedAmounts(plainTwd));
        var plainUsd = groups.Single(x => x.GetProperty("materialId").GetInt64() == plainId
            && x.GetProperty("currency").GetString() == "USD");
        Assert.Equal((2.123456m, 0m, 0m), (plainUsd.GetProperty("orderedQuantity").GetDecimal(),
            plainUsd.GetProperty("postedReceivedQuantity").GetDecimal(),
            plainUsd.GetProperty("postedReturnedQuantity").GetDecimal()));
        var boltTwd = groups.Single(x => x.GetProperty("materialId").GetInt64() == boltId);
        Assert.Equal((1, 1, 0), Counts(boltTwd));
        Assert.Equal((4m, 4m, 0m), (boltTwd.GetProperty("orderedQuantity").GetDecimal(),
            boltTwd.GetProperty("postedReceivedQuantity").GetDecimal(),
            boltTwd.GetProperty("postedReturnedQuantity").GetDecimal()));
        Assert.Equal(3, groups.Sum(x => x.GetProperty("orderLineCount").GetInt32()));
        var productPage2 = await ReadAsync(http, $"{ByProduct}?{Range}&page=2&pageSize=2", viewerToken, company);
        Assert.Equal(3, productPage2.GetProperty("totalCount").GetInt64());
        AssertTotals(productPage2.GetProperty("totals"), 3, 2, 1);
        Assert.Single(productPage2.GetProperty("items").EnumerateArray());

        // By supplier: inactive supplier keeps saved code/name; one group per supplier and currency.
        var suppliers = await ReadAsync(http, $"{BySupplier}?{Range}", viewerToken, company);
        Assert.Equal(2, suppliers.GetProperty("totalCount").GetInt64());
        AssertTotals(suppliers.GetProperty("totals"), 3, 2, 1);
        var supplierGroups = suppliers.GetProperty("items").EnumerateArray().ToArray();
        var main = supplierGroups.Single(x => x.GetProperty("supplierId").GetInt64() == supplierId);
        Assert.Equal((supplierCode, "Detail supplier", "TWD"), (main.GetProperty("supplierCode").GetString(),
            main.GetProperty("supplierName").GetString(), main.GetProperty("currency").GetString()));
        Assert.Equal((2, 2, 1), Counts(main));
        Assert.Equal((140m, 7m, 147m), OrderedAmounts(main));
        var usdGroup = supplierGroups.Single(x => x.GetProperty("supplierId").GetInt64() == usdSupplierId);
        Assert.Equal((1, 0, 0), Counts(usdGroup));
        Assert.Equal((12.34m, 0.62m, 12.96m), OrderedAmounts(usdGroup));
        var selfSuppliers = await ReadAsync(http, $"{BySupplier}?{Range}", selfToken, company);
        Assert.Equal(supplierId, Assert.Single(selfSuppliers.GetProperty("items").EnumerateArray())
            .GetProperty("supplierId").GetInt64());

        Assert.Equal(before, await FingerprintAsync(company));

        foreach (var route in new[] { Detail, ByProduct, BySupplier })
        foreach (var (invalid, field) in new[]
                 {
                     ("through=2028-02-29", "from"), ("from=2028-01-01", "through"),
                     ("from=2028-02-01&through=2028-01-31", "through"),
                     ("from=2027-02-28&through=2028-02-29", "through"),
                     ("from=2028-01-01&through=2028-01-31&supplierId=0", "supplierId"),
                     ("from=2028-01-01&through=2028-01-31&materialId=-1", "materialId"),
                     ("from=2028-01-01&through=2028-01-31&page=0", "page"),
                     ("from=2028-01-01&through=2028-01-31&pageSize=201", "pageSize"),
                     ("from=2028-01-01&through=2028-01-31&sort=documentNo", "sort")
                 })
        {
            var response = await SendAsync(http, $"{route}?{invalid}", viewerToken, company);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"{route}?{invalid} should flag {field}");
        }
    }

    private static void AssertTotals(JsonElement totals, int orderLines, int receiptLines, int returnLines)
    {
        Assert.Equal((orderLines, receiptLines, returnLines), (totals.GetProperty("orderLineCount").GetInt32(),
            totals.GetProperty("receiptLineCount").GetInt32(), totals.GetProperty("returnLineCount").GetInt32()));
        if (orderLines == 0) return;
        var currencies = totals.GetProperty("currencies").EnumerateArray().ToArray();
        Assert.Equal(["TWD", "USD"], currencies.Select(x => x.GetProperty("currency").GetString()));
        Assert.Equal((140m, 7m, 147m), OrderedAmounts(currencies[0]));
        Assert.Equal((12.34m, 0.62m, 12.96m), OrderedAmounts(currencies[1]));
    }

    [Fact]
    public async Task ContinuationsFreezeDetailAndBothSummaryViews()
    {
        var company = await NewCompanyAsync("purchase movement continuation");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, PurchasingPermissions.ReportView);
        var first = await OrderAsync(company, 11, "Approved", Day.AddDays(-1), 7,
            (31, 1m, 10m, 1m));
        var second = await OrderAsync(company, 12, "Approved", Day, 7,
            (32, 2m, 20m, 2m));
        var receipt = await ReceiptAsync(company, first, 11, "Posted", "TWD", Day, 7,
            (first.LineIds[0], 31, 1m));
        var purchaseReturn = await ReturnAsync(company, first, "Posted", Day, 7,
            (receipt.LineIds[0], 31, 0.5m));
        var routes = new[] { Detail, ByProduct, BySupplier };
        var path = $"?{Range}&pageSize=1";
        var firstPages = new JsonElement[3];
        for (var i = 0; i < routes.Length; i++)
        {
            firstPages[i] = await ReadAsync(http, routes[i] + path, viewerToken, company);
            Assert.False(string.IsNullOrWhiteSpace(firstPages[i].GetProperty("nextToken").GetString()));
        }
        await OrderAsync(company, 13, "Approved", Day.AddDays(-1), 7, (33, 3m, 30m, 3m));
        var sharedSource = firstPages[0].GetProperty("sourceSetToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(sharedSource));
        var sharedProduct = await ReadAsync(http,
            $"{ByProduct}{path}&sourceSetToken={Uri.EscapeDataString(sharedSource!)}", viewerToken, company);
        Assert.Equal(2, sharedProduct.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, sharedProduct.GetProperty("totals").GetProperty("orderLineCount").GetInt32());
        await AssertProblemAsync(await SendAsync(http,
            $"{BySupplier}{path}&sourceSetToken={Uri.EscapeDataString(sharedSource![..^1] + (sharedSource[^1] == 'A' ? 'B' : 'A'))}",
            viewerToken, company), HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        for (var i = 0; i < routes.Length; i++)
        {
            var cursor = firstPages[i].GetProperty("nextToken").GetString()!;
            var continued = await ReadAsync(http,
                $"{routes[i]}{path}&continuationToken={Uri.EscapeDataString(cursor)}", viewerToken, company);
            Assert.Equal(i == 0 ? 4 : 2, continued.GetProperty("totalCount").GetInt64());
            Assert.Equal(2, continued.GetProperty("totals").GetProperty("orderLineCount").GetInt32());
            Assert.Equal(33m, continued.GetProperty("totals").GetProperty("currencies").EnumerateArray()
                .Sum(x => x.GetProperty("orderedGross").GetDecimal()));
            if (i == 0)
            {
                var rows = new List<JsonElement> { Assert.Single(firstPages[i].GetProperty("items").EnumerateArray()),
                    Assert.Single(continued.GetProperty("items").EnumerateArray()) };
                var current = continued;
                while (current.GetProperty("nextToken").ValueKind == JsonValueKind.String)
                {
                    current = await ReadAsync(http,
                        $"{routes[i]}{path}&continuationToken={Uri.EscapeDataString(current.GetProperty("nextToken").GetString()!)}",
                        viewerToken, company);
                    rows.Add(Assert.Single(current.GetProperty("items").EnumerateArray()));
                }
                Assert.Equal([first.LineIds[0], second.LineIds[0], receipt.LineIds[0], purchaseReturn.LineIds[0]],
                    rows.Select(x => x.GetProperty("lineId").GetInt64()));
                Assert.Equal((first.Id, first.LineIds[0], receipt.LineIds[0]),
                    (rows[3].GetProperty("orderId").GetInt64(), rows[3].GetProperty("orderLineId").GetInt64(),
                        rows[3].GetProperty("receiptLineId").GetInt64()));
            }
            else Assert.Equal(JsonValueKind.Null, continued.GetProperty("nextToken").ValueKind);
            Assert.Equal(i == 0 ? 5 : 3, (await ReadAsync(http, routes[i] + path, viewerToken, company))
                .GetProperty("totalCount").GetInt32());
            await AssertProblemAsync(await SendAsync(http,
                $"{routes[i]}{path}&materialId=31&continuationToken={Uri.EscapeDataString(cursor)}",
                viewerToken, company), HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
            await AssertProblemAsync(await SendAsync(http,
                $"{routes[i]}{path}&continuationToken={Uri.EscapeDataString(cursor[..^1] + (cursor[^1] == 'A' ? 'B' : 'A'))}",
                viewerToken, company), HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        }
        var detailToken = firstPages[0].GetProperty("nextToken").GetString()!;
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{ByProduct}{path}&continuationToken={Uri.EscapeDataString(detailToken)}", viewerToken, company)).StatusCode);
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(otherId, company, DataScope.Company, PurchasingPermissions.ReportView);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(detailToken)}", otherToken, company)).StatusCode);
        await using (var db = Context(company))
        {
            var productManifestId = await db.Set<PurchaseReportManifestRecord>()
                .Where(x => x.CompanyId == company).OrderBy(x => x.Id).Skip(1).Select(x => x.Id).FirstAsync(Ct);
            await db.Set<PurchaseReportManifestRecord>().Where(x => x.Id == productManifestId)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsSha256, new string('0', 64)), Ct);
        }
        await AssertProblemAsync(await SendAsync(http,
            $"{ByProduct}{path}&continuationToken={Uri.EscapeDataString(firstPages[1].GetProperty("nextToken").GetString()!)}",
            viewerToken, company), HttpStatusCode.Conflict, "PUR.REPORT.MANIFEST_CORRUPT");
        await using (var db = Context(company))
        {
            var detailManifestId = await db.Set<PurchaseReportManifestRecord>()
                .Where(x => x.CompanyId == company).OrderBy(x => x.Id).Select(x => x.Id).FirstAsync(Ct);
            await db.Set<PurchaseReportManifestRecord>().Where(x => x.Id == detailManifestId)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsJson, m => m.RowsJson + " "), Ct);
        }
        await AssertProblemAsync(await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(detailToken)}", viewerToken, company),
            HttpStatusCode.Conflict, "PUR.REPORT.MANIFEST_CORRUPT");
        await using (var db = Context(company))
            await db.Set<PurchaseReportManifestRecord>().Where(x => x.CompanyId == company)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.ExpiresAt,
                    new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)), Ct);
        await AssertProblemAsync(await SendAsync(http,
            $"{BySupplier}{path}&continuationToken={Uri.EscapeDataString(firstPages[2].GetProperty("nextToken").GetString()!)}",
            viewerToken, company), HttpStatusCode.Conflict, "PUR.REPORT.MANIFEST_EXPIRED");
        await GrantAsync(viewerId, company, DataScope.Self, PurchasingPermissions.ReportView);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(detailToken)}", viewerToken, company)).StatusCode);
    }

    private static (decimal, decimal, decimal) Amounts(JsonElement row) =>
        (row.GetProperty("originalNet").GetDecimal(), row.GetProperty("originalTax").GetDecimal(),
            row.GetProperty("originalGross").GetDecimal());

    private static (decimal, decimal, decimal) OrderedAmounts(JsonElement row) =>
        (row.GetProperty("orderedNet").GetDecimal(), row.GetProperty("orderedTax").GetDecimal(),
            row.GetProperty("orderedGross").GetDecimal());

    private static (int, int, int) Counts(JsonElement row) =>
        (row.GetProperty("orderLineCount").GetInt32(), row.GetProperty("receiptLineCount").GetInt32(),
            row.GetProperty("returnLineCount").GetInt32());

    private async Task<string> FingerprintAsync(long company)
    {
        await using var db = Context(company);
        var orders = await db.Set<PurchaseOrderSource>().IgnoreQueryFilters().Where(x => x.CompanyId == company)
            .OrderBy(x => x.Id).Select(x => $"{x.Id}:{x.Version}:{x.Status}").ToListAsync(Ct);
        var lines = await db.Set<PurchaseOrderSourceLine>().Where(x => x.CompanyId == company).OrderBy(x => x.Id)
            .Select(x => $"{x.Id}:{x.Version}:{x.PostedReceived}").ToListAsync(Ct);
        var receipts = await db.Set<PurchaseReceiptSourceLine>().Where(x => x.CompanyId == company).OrderBy(x => x.Id)
            .Select(x => $"{x.Id}:{x.Version}:{x.PostedReceived}:{x.PostedReturned}").ToListAsync(Ct);
        var returns = await db.Set<PurchaseReturn>().IgnoreQueryFilters().Where(x => x.CompanyId == company)
            .OrderBy(x => x.Id).Select(x => $"{x.Id}:{x.Version}:{x.Status}").ToListAsync(Ct);
        return string.Join('|', orders.Concat(lines).Concat(receipts).Concat(returns));
    }

    private sealed record Seeded(long Id, string DocumentNo, long[] LineIds);

    /// <summary>Lines: (item, ordered, original net, original tax); unit price = net / quantity.</summary>
    private Task<Seeded> OrderAsync(long company, long supplierId, string status, string currency, DateOnly date,
        long owner, params (long Item, decimal Quantity, decimal Net, decimal Tax)[] lines) =>
        OrderAsync(company, supplierId, status, date, owner, false, lines, currency);

    private Task<Seeded> OrderAsync(long company, long supplierId, string status, DateOnly date, long owner,
        params (long Item, decimal Quantity, decimal Net, decimal Tax)[] lines) =>
        OrderAsync(company, supplierId, status, date, owner, false, lines, "TWD");

    private async Task<Seeded> OrderAsync(long company, long supplierId, string status, DateOnly date, long owner,
        bool deleted, (long Item, decimal Quantity, decimal Net, decimal Tax)[] lines, string currency = "TWD")
    {
        await using var db = Context(company);
        var order = new PurchaseOrderSource
        {
            CompanyId = company, SupplierId = supplierId, DocumentNo = $"PO-{Guid.NewGuid():N}"[..20], BusinessDate = date,
            Currency = currency, BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = status, OwnerId = owner,
            BranchId = 10, DepartmentId = 20, BaseNet = 0m, BaseTax = 0m, BaseGross = 0m,
            CancelReason = status == "Cancelled" ? "Supplier closed" : null
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var rows = lines.Select((x, i) => new PurchaseOrderSourceLine
        {
            CompanyId = company, PurchaseOrderId = order.Id, LineNo = i + 1, MaterialId = x.Item, Quantity = x.Quantity,
            UnitPrice = x.Quantity == 2.123456m ? 5.811m : decimal.Round(x.Net / x.Quantity, 6),
            TaxRatePercent = 5m, ExchangeRate = 1m, OriginalNet = x.Net, OriginalTax = x.Tax,
            OriginalGross = x.Net + x.Tax, BaseNet = x.Net, BaseTax = x.Tax, BaseGross = x.Net + x.Tax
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

    /// <summary>Receipt lines: (order line, item, Posted received).</summary>
    private async Task<Seeded> ReceiptAsync(long company, Seeded order, long supplierId, string status, string currency,
        DateOnly date, long owner, params (long OrderLine, long Item, decimal Received)[] lines)
    {
        await using var db = Context(company);
        var receipt = new PurchaseReceiptSource
        {
            CompanyId = company, PurchaseOrderId = order.Id, SupplierId = supplierId, Currency = currency,
            DocumentNo = $"GR-{Guid.NewGuid():N}"[..20], BusinessDate = date, Status = status,
            OwnerId = owner, BranchId = 10, DepartmentId = 20
        };
        db.Add(receipt);
        await db.SaveChangesAsync(Ct);
        var rows = lines.Select((line, i) => new PurchaseReceiptSourceLine
        {
            CompanyId = company, PurchaseReceiptId = receipt.Id, LineNo = i + 1, PurchaseOrderLineId = line.OrderLine,
            MaterialId = line.Item, Quantity = line.Received == 0m ? 1.5m : line.Received, WarehouseId = 1, UnitCost = 2m,
            PostedReceived = line.Received
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        return new(receipt.Id, receipt.DocumentNo, rows.Select(x => x.Id).ToArray());
    }

    /// <summary>Return lines: (receipt line, item, quantity).</summary>
    private async Task<Seeded> ReturnAsync(long company, Seeded order, string status, DateOnly date, long owner,
        params (long ReceiptLine, long Item, decimal Quantity)[] lines)
    {
        await using var db = Context(company);
        var document = new PurchaseReturn
        {
            CompanyId = company, PurchaseOrderId = order.Id, DocumentNo = $"RT-{Guid.NewGuid():N}"[..20],
            BusinessDate = date, Status = "Draft", OwnerId = owner, BranchId = 10, DepartmentId = 20
        };
        db.Add(document);
        await db.SaveChangesAsync(Ct);
        var rows = lines.Select((line, i) => new PurchaseReturnLine
        {
            CompanyId = company, PurchaseReturnId = document.Id, ReceiptLineId = line.ReceiptLine,
            OriginalMovementId = 900 + i, LineNo = i + 1, MaterialId = line.Item, WarehouseId = 1, Quantity = line.Quantity,
            OriginalUnitCost = status == "Posted" ? 2m : null
        }).ToArray();
        db.AddRange(rows);
        await db.SaveChangesAsync(Ct);
        if (status != "Draft")
        {
            document.Status = status;
            await db.SaveChangesAsync(Ct);
        }
        return new(document.Id, document.DocumentNo, rows.Select(x => x.Id).ToArray());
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
            "Purchase detail role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "pmd" + Guid.NewGuid().ToString("N")[..20];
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
                new PurchaseInvoiceSourceDbModel(), new PurchaseReturnDbModel(), new PurchaseReportManifestDbModel()], company);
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
