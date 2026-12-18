using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Inventory;
using MyERP.Modules.Inventory.Application;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

// The 100,000-row seed takes page locks on inv_reference and inv_stock_movement.
// Running it beside normal inventory postings can deadlock despite distinct company ids.
[CollectionDefinition("Inventory flow bulk seed", DisableParallelization = true)]
public sealed class InventoryFlowBulkSeedGroup;

/// <summary>
/// WU-BI-002b3（REQ_F4117.4.1～2，BI-INV-FREEZE-002／004／006，BI-OPS-013 的 INV 部分，ADR-264）：
/// 庫存三報表在真實 SQL／HTTP 下的高量界限、跨頁總額對帳、全排除空集合、保存來源錯誤注入與 MD 停用／刪除保留歷史 ID；
/// 報表讀取不改 <c>inv_stock_movement</c>。高量資料以集合式 SQL 直接寫入專屬測試公司的參照與異動帳（不碰庫存彙總），
/// 期後與超限列則走正式過帳服務。
/// </summary>
[Collection("Inventory flow bulk seed")]
public sealed class InventoryFlowReportBoundaryTests(TestDatabase database) : IAsyncLifetime
{
    private const string Detail = "/api/v1/inv/reports/inventory-flow-detail";
    private const string Balance = "/api/v1/inv/reports/inventory-balance";
    private const string Summary = "/api/v1/inv/reports/inventory-flow-summary";
    private static readonly DateOnly From = new(2028, 2, 1);
    private static readonly DateOnly Through = new(2028, 2, 29);
    private static readonly DateTime Now = new(2028, 3, 1, 10, 0, 0);
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task BI_INV_FREEZE_002_HundredThousandSourceRowsReconcileAcrossPagesAndOneMoreIsRejected()
    {
        const int count = InventoryMovementManifestSource.MaxRows;
        const int opening = 1_000;
        var company = await NewCompanyAsync("INV flow 100k");
        using var http = factory.CreateClient();
        http.Timeout = TimeSpan.FromMinutes(5);
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, InventoryPermissions.ReportView);

        long x, y, warehouse, a, b;
        await using (var db = Context(company))
        {
            var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, Ct);
            x = (await new ItemService(db).CreateAsync("X" + company, "Item X", null, unit.Id, null, null, Ct)).Id;
            y = (await new ItemService(db).CreateAsync("Y" + company, "Item Y", null, unit.Id, null, null, Ct)).Id;
            warehouse = (await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, Ct)).Id;
            a = (await new StorageLocationService(db).CreateAsync(warehouse, "A" + company, "A", Ct)).Id;
            b = (await new StorageLocationService(db).CreateAsync(warehouse, "B" + company, "B", Ct)).Id;
            await BulkSeedAsync(db, company, count, opening, x, y, warehouse, a);
            // Movements after the inclusive end never count toward the 100,000-row bound.
            await PostAsync(db, "BI_AFTER", 1, Through.AddDays(1), (StockDirection.In, x, warehouse, b, 4m));
        }
        var oracle = await OracleAsync(company);
        Assert.Equal(count, oracle.SourceRows);
        Assert.Equal(opening, oracle.OpeningRows);
        var ledgerBefore = await LedgerFingerprintAsync(company);

        // Capture A: detail with 200 rows per page; walk the first pages through continuation tokens.
        var path = "?from=2028-02-01&through=2028-02-29&pageSize=200";
        var timer = Stopwatch.StartNew();
        var detail = await ReadAsync(http, Detail + path, viewerToken, company);
        var captureElapsed = timer.Elapsed;
        Assert.Equal(count - opening, detail.GetProperty("totalCount").GetInt32());
        var totals = detail.GetProperty("totals");
        Assert.Equal(count, totals.GetProperty("sourceRowCount").GetInt32());
        Assert.Equal(opening, totals.GetProperty("openingRowCount").GetInt32());
        Assert.Equal(oracle.InCount + oracle.OutCount, totals.GetProperty("movementCount").GetInt32());
        Assert.Equal(oracle.InCount, totals.GetProperty("inboundCount").GetInt32());
        Assert.Equal(oracle.OutCount, totals.GetProperty("outboundCount").GetInt32());
        Assert.Equal(oracle.Balances.Count, totals.GetProperty("balanceRowCount").GetInt32());
        Assert.Equal(0, totals.GetProperty("negativeClosingCount").GetInt32());

        var detailRows = detail.GetProperty("items").EnumerateArray().ToList();
        var page = detail;
        timer.Restart();
        for (var expected = 2; expected <= 3; expected++)
        {
            page = await ReadAsync(http, $"{Detail}{path}&continuationToken=" +
                Uri.EscapeDataString(page.GetProperty("nextToken").GetString()!), viewerToken, company);
            Assert.Equal(expected, page.GetProperty("page").GetInt32());
            Assert.Equal(count - opening, page.GetProperty("totalCount").GetInt32());
            detailRows.AddRange(page.GetProperty("items").EnumerateArray());
        }
        var continuationElapsed = timer.Elapsed;
        Assert.Equal(600, detailRows.Count);
        Assert.Equal(600, detailRows.Select(r => r.GetProperty("movementId").GetInt64()).Distinct().Count());
        var keys = detailRows.Select(r => (Date: DateOnly.Parse(r.GetProperty("businessDate").GetString()!,
            CultureInfo.InvariantCulture), Id: r.GetProperty("movementId").GetInt64())).ToList();
        Assert.Equal(keys.OrderBy(k => k.Date).ThenBy(k => k.Id), keys);
        Assert.All(keys, k => Assert.InRange(k.Date, From, Through));
        var pageThreeCursor = page.GetProperty("nextToken").GetString()!;

        // Capture B: one summary / balance row per page; every page total reconciles to the SQL ledger oracle.
        var single = "?from=2028-02-01&through=2028-02-29&pageSize=1";
        var summary = await ReadAsync(http, Summary + single, viewerToken, company);
        Assert.Equal(totals.GetRawText(), summary.GetProperty("totals").GetRawText());
        var summaryRows = await AllPagesAsync(http, Summary, single, summary, viewerToken, company);
        Assert.Equal(oracle.SummaryKeys, summaryRows.Count);
        Assert.Equal(oracle.InCount + oracle.OutCount, summaryRows.Sum(r => r.GetProperty("movementCount").GetInt32()));
        Assert.Equal(oracle.InQuantity, SumWhere(summaryRows, "In"));
        Assert.Equal(oracle.OutQuantity, SumWhere(summaryRows, "Out"));

        var sourceSet = summary.GetProperty("sourceSetToken").GetString()!;
        var balance = await ReadAsync(http,
            $"{Balance}{single}&sourceSetToken={Uri.EscapeDataString(sourceSet)}", viewerToken, company);
        var balanceRows = await AllPagesAsync(http, Balance, single, balance, viewerToken, company);
        Assert.Equal(oracle.Balances.Count, balanceRows.Count);
        foreach (var row in balanceRows)
        {
            var key = (row.GetProperty("itemId").GetInt64(), row.GetProperty("locationId").GetInt64());
            var expected = oracle.Balances[key];
            Assert.Equal(expected.Opening, row.GetProperty("openingQuantity").GetDecimal());
            Assert.Equal(expected.Inbound, row.GetProperty("inboundQuantity").GetDecimal());
            Assert.Equal(expected.Outbound, row.GetProperty("outboundQuantity").GetDecimal());
            Assert.Equal(expected.Opening + expected.Inbound - expected.Outbound,
                row.GetProperty("closingQuantity").GetDecimal());
        }
        Assert.Equal(oracle.OpeningQuantity + oracle.InQuantity - oracle.OutQuantity,
            balanceRows.Sum(r => r.GetProperty("closingQuantity").GetDecimal()));

        // Reading never changes the ledger; exactly the two captures were saved.
        Assert.Equal(ledgerBefore, await LedgerFingerprintAsync(company));
        Assert.Equal(2, await ManifestCountAsync(company));

        // One more Posted row inside the period: every view rejects the whole request with a named reason, saves nothing.
        await using (var db = Context(company))
            await PostAsync(db, "BI_EXTRA", 2, Through, (StockDirection.In, x, warehouse, b, 1m));
        foreach (var route in new[] { Detail, Balance, Summary })
            await AssertProblemAsync(await SendAsync(http, route + path, viewerToken, company),
                HttpStatusCode.UnprocessableEntity, "INV.REPORT.SOURCE_LIMIT");
        Assert.Equal(2, await ManifestCountAsync(company));

        // The frozen 100,000-row set still continues unchanged; a narrower filter fits under the bound.
        var pageFour = await ReadAsync(http,
            $"{Detail}{path}&continuationToken={Uri.EscapeDataString(pageThreeCursor)}", viewerToken, company);
        Assert.Equal(4, pageFour.GetProperty("page").GetInt32());
        Assert.Equal(count - opening, pageFour.GetProperty("totalCount").GetInt32());
        Assert.DoesNotContain(pageFour.GetProperty("items").EnumerateArray(),
            r => r.GetProperty("sourceType").GetString() == "BI_EXTRA");
        var narrow = await ReadAsync(http, $"{Detail}{path}&locationId={b}", viewerToken, company);
        Assert.Equal(1, narrow.GetProperty("totalCount").GetInt32());
        Assert.Equal("BI_EXTRA", Assert.Single(narrow.GetProperty("items").EnumerateArray())
            .GetProperty("sourceType").GetString());
        Assert.True(captureElapsed < TimeSpan.FromMinutes(2), $"100,000-row capture took {captureElapsed}.");
        TestContext.Current.AddAttachment("BI_INV_FREEZE_002_100k.txt",
            $"rows={count}; capture+firstPage={captureElapsed}; twoContinuations={continuationElapsed}");
    }

    [Fact]
    public async Task BI_INV_FREEZE_004_006_EmptySetsHistoricalIdsAndInjectedSourceErrors()
    {
        var day = new DateOnly(2028, 2, 29);
        var company = await NewCompanyAsync("INV flow inject");
        using var http = factory.CreateClient();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, DataScope.Company, InventoryPermissions.ReportView);

        long x, y, warehouse, a, b;
        await using (var db = Context(company))
        {
            var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, Ct);
            x = (await new ItemService(db).CreateAsync("X" + company, "Item X", null, unit.Id, null, null, Ct)).Id;
            y = (await new ItemService(db).CreateAsync("Y" + company, "Item Y", null, unit.Id, null, null, Ct)).Id;
            warehouse = (await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, Ct)).Id;
            a = (await new StorageLocationService(db).CreateAsync(warehouse, "A" + company, "A", Ct)).Id;
            b = (await new StorageLocationService(db).CreateAsync(warehouse, "B" + company, "B", Ct)).Id;
            await PostAsync(db, "BI_OPEN", 1, day.AddDays(-1), (StockDirection.In, x, warehouse, a, 5m));
            await PostAsync(db, "BI_TRANSFER", 2, day,
                (StockDirection.Out, x, warehouse, a, 2m), (StockDirection.In, x, warehouse, b, 2m));
            await PostAsync(db, "BI_RECEIPT", 3, day, (StockDirection.In, y, warehouse, a, 3.5m));
        }
        var ledgerBefore = await LedgerFingerprintAsync(company);
        var path = "?from=2028-02-29&through=2028-02-29&pageSize=1";
        var before = await ReadAsync(http, Detail + path, viewerToken, company);

        // BI-INV-FREEZE-006: inactive and soft-deleted items keep their historical IDs and totals.
        await using (var db = Context(company))
        {
            var items = new ItemService(db);
            var item = await db.Set<MyERP.Modules.MasterData.Domain.Item>().AsNoTracking().SingleAsync(i => i.Id == x, Ct);
            await items.UpdateAsync(x, item.Name, null, item.BaseUomId, null, null, false, item.Version, null, Ct);
            var deleted = await db.Set<MyERP.Modules.MasterData.Domain.Item>().AsNoTracking().SingleAsync(i => i.Id == y, Ct);
            await items.DeleteAsync(y, deleted.Version, Ct);
        }
        var after = await ReadAsync(http, Detail + path, viewerToken, company);
        Assert.Equal(before.GetProperty("totals").GetRawText(), after.GetProperty("totals").GetRawText());
        var afterRows = await AllPagesAsync(http, Detail, path, after, viewerToken, company);
        Assert.Equal(new[] { x, x, y }.Order(), afterRows.Select(r => r.GetProperty("itemId").GetInt64()).Order());
        var afterBalance = await ReadAsync(http, $"{Balance}{path}&sourceSetToken=" +
            Uri.EscapeDataString(after.GetProperty("sourceSetToken").GetString()!), viewerToken, company);
        var balanceRows = await AllPagesAsync(http, Balance, path, afterBalance, viewerToken, company);
        Assert.Contains(balanceRows, r => r.GetProperty("itemId").GetInt64() == y
            && r.GetProperty("closingQuantity").GetDecimal() == 3.5m);

        // BI-INV-FREEZE-004: every row excluded yields an empty but saved, signed set.
        var noneBefore = await ManifestCountAsync(company);
        var empty = await ReadAsync(http, $"{Detail}?from=2028-02-01&through=2028-02-27&pageSize=1",
            viewerToken, company);
        Assert.Equal(0, empty.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, empty.GetProperty("totals").GetProperty("sourceRowCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("nextToken").ValueKind);
        Assert.Equal(noneBefore + 1, await ManifestCountAsync(company));
        var (emptyId, _) = await LatestManifestAsync(company, viewerId);
        await using (var db = Context(company))
            Assert.Equal("[]", await db.Database.SqlQuery<string>(
                $"SELECT rows_json AS Value FROM dbo.inv_report_manifest WHERE id = {emptyId}").SingleAsync(Ct));
        var filtered = await ReadAsync(http, $"{Summary}{path}&locationId={b}&itemId={y}", viewerToken, company);
        Assert.Equal(0, filtered.GetProperty("totalCount").GetInt32());

        // Only opening rows in range: detail and summary empty, balance carries the closing forward.
        var later = "?from=2028-03-01&through=2028-03-01&pageSize=200";
        Assert.Equal(0, (await ReadAsync(http, Detail + later, viewerToken, company)).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await ReadAsync(http, Summary + later, viewerToken, company)).GetProperty("totalCount").GetInt32());
        var carried = await ReadAsync(http, Balance + later, viewerToken, company);
        Assert.Equal(3, carried.GetProperty("totalCount").GetInt32());
        Assert.Equal(4, carried.GetProperty("totals").GetProperty("openingRowCount").GetInt32());
        Assert.Equal(8.5m, carried.GetProperty("items").EnumerateArray().Sum(r => r.GetProperty("closingQuantity").GetDecimal()));
        Assert.All(carried.GetProperty("items").EnumerateArray(),
            r => Assert.Equal(r.GetProperty("openingQuantity").GetDecimal(), r.GetProperty("closingQuantity").GetDecimal()));

        // Error injection with a valid SHA: every structurally broken or out-of-filter saved source is a named 422.
        var cases = new (string Name, string Filter, Func<JsonArray, JsonNode> Mutate)[]
        {
            ("duplicate", $"&itemId={x}", r => { r.Add(r[1]!.DeepClone()); return r; }),
            ("order", $"&itemId={x}", r => new JsonArray(r.Reverse().Select(n => n!.DeepClone()).ToArray())),
            ("quantity", $"&itemId={x}", r => Set(r, 0, "quantity", 0)),
            ("after-through", $"&itemId={x}", r => Set(r, r.Count - 1, "businessDate", "2028-03-01")),
            ("direction", $"&itemId={x}", r => Set(r, 1, "direction", 7)),
            ("other-item", $"&itemId={x}", r => Set(r, 1, "itemId", y)),
            ("other-warehouse", $"&warehouseId={warehouse}", r => Set(r, 1, "warehouseId", warehouse + 100_000)),
            ("other-location", $"&locationId={a}", r => Set(r, 1, "locationId", b)),
            ("no-source-type", "", r => Set(r, 1, "sourceType", "")),
            ("no-source-id", "", r => Set(r, 1, "sourceId", 0)),
            ("no-source-line", "", r => Set(r, 1, "sourceLineNo", 0)),
            ("no-item", "", r => Set(r, 1, "itemId", 0)),
            ("no-warehouse", "", r => Set(r, 1, "warehouseId", 0)),
            ("bad-location", "", r => Set(r, 1, "locationId", 0)),
            ("no-movement-id", "", r => Set(r, 1, "id", 0)),
            ("json-object", "", _ => new JsonObject()),
        };
        foreach (var (name, filter, mutate) in cases)
        {
            var first = await ReadAsync(http, Detail + path + filter, viewerToken, company);
            var cursor = first.GetProperty("nextToken").GetString();
            Assert.False(string.IsNullOrEmpty(cursor), name);
            var (manifestId, json) = await LatestManifestAsync(company, viewerId);
            var mutated = mutate(JsonNode.Parse(json)!.AsArray());
            var text = mutated.ToJsonString();
            var rowsCount = mutated is JsonArray array ? array.Count : 0;
            await RewriteManifestAsync(company, manifestId, text, rowsCount);
            var response = await SendAsync(http,
                $"{Detail}{path}{filter}&continuationToken={Uri.EscapeDataString(cursor!)}", viewerToken, company);
            Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity,
                $"{name}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}");
            await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "INV.REPORT.SOURCE_INCOMPLETE");
        }

        // Saved count disagreeing with the rows is also rejected on the source-set route.
        var countCase = await ReadAsync(http, Summary + path, viewerToken, company);
        var (countId, countJson) = await LatestManifestAsync(company, viewerId);
        await RewriteManifestAsync(company, countId, countJson, JsonNode.Parse(countJson)!.AsArray().Count + 1);
        await AssertProblemAsync(await SendAsync(http, $"{Balance}{path}&sourceSetToken=" +
                Uri.EscapeDataString(countCase.GetProperty("sourceSetToken").GetString()!), viewerToken, company),
            HttpStatusCode.UnprocessableEntity, "INV.REPORT.SOURCE_INCOMPLETE");

        Assert.Equal(ledgerBefore, await LedgerFingerprintAsync(company));
    }

    private static JsonArray Set(JsonArray rows, int index, string property, JsonNode? value)
    {
        rows[index]![property] = value;
        return rows;
    }

    private static decimal SumWhere(List<JsonElement> rows, string direction) =>
        rows.Where(r => r.GetProperty("direction").GetString() == direction).Sum(r => r.GetProperty("quantity").GetDecimal());

    /// <summary>集合式寫入 count 筆參照＋Posted 異動：前 opening 筆是期初（From 前一日、物料交替、數量 2），其餘平均落在 From～Through，
    /// 偶數序號屬 Y，序號整除 4 為出庫，數量 1。</summary>
    private static async Task BulkSeedAsync(MyErpDbContext db, long company, int count, int opening, long x, long y,
        long warehouse, long location)
    {
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
        var codes = await db.Database.SqlQuery<string>($"""
            SELECT CONCAT(i.code, '|', j.code, '|', w.code, '|', l.code) AS Value
            FROM dbo.md_item i CROSS JOIN dbo.md_item j CROSS JOIN dbo.md_warehouse w CROSS JOIN dbo.md_storage_location l
            WHERE i.id = {x} AND j.id = {y} AND w.id = {warehouse} AND l.id = {location}
            """).SingleAsync(Ct);
        var parts = codes.Split('|');
        var prefix = $"BI_BULK:{company}:";
        var openingDate = From.AddDays(-1).ToDateTime(TimeOnly.MinValue);
        var from = From.ToDateTime(TimeOnly.MinValue);
        var days = Through.DayNumber - From.DayNumber + 1;
        // 每批 4,000 列（低於 SQL Server 5,000 鎖的升級門檻），避免表級鎖與並行測試類別的過帳互相死鎖。
        const int batch = 4_000;
        for (var start = 0; start < count; start += batch)
        {
            var take = Math.Min(batch, count - start);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
            SET NOCOUNT ON;
            WITH n AS (SELECT TOP ({take}) {start} + ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
                       FROM sys.all_columns c1 CROSS JOIN sys.all_columns c2)
            INSERT INTO dbo.inv_reference (source_key, item_id, item_code, warehouse_id, warehouse_code, location_id,
                location_code, company_id, created_at, created_by, version)
            SELECT CONCAT({prefix}, n.i), CASE WHEN n.i % 2 = 0 THEN {y} ELSE {x} END,
                   CASE WHEN n.i % 2 = 0 THEN {parts[1]} ELSE {parts[0]} END, {warehouse}, {parts[2]}, {location},
                   {parts[3]}, {company}, {Now}, 7, 1
            FROM n;
            INSERT INTO dbo.inv_stock_movement (source_type, source_id, source_line_no, direction, reference_id, item_id,
                warehouse_id, location_id, quantity, unit_cost, business_date, posted_at, company_id, created_at,
                created_by, version)
            SELECT 'BI_BULK', k.i, 1, CASE WHEN k.i > {opening} AND k.i % 4 = 0 THEN 'Out' ELSE 'In' END, k.id,
                   k.item_id, k.warehouse_id, k.location_id, CASE WHEN k.i <= {opening} THEN 2 ELSE 1 END, NULL,
                   CASE WHEN k.i <= {opening} THEN CAST({openingDate} AS date)
                        ELSE DATEADD(day, k.i % {days}, CAST({from} AS date)) END,
                   {Now}, {company}, {Now}, 7, 1
            FROM (SELECT r.id, r.item_id, r.warehouse_id, r.location_id,
                         CAST(SUBSTRING(r.source_key, LEN({prefix}) + 1, 20) AS bigint) AS i
                  FROM dbo.inv_reference r WHERE r.company_id = {company} AND r.source_key LIKE 'BI_BULK:%') k
            WHERE k.i > {start} AND k.i <= {start + take};
            """, Ct);
        }
    }

    private sealed record Oracle(int SourceRows, int OpeningRows, int InCount, int OutCount, decimal InQuantity,
        decimal OutQuantity, decimal OpeningQuantity, int SummaryKeys,
        Dictionary<(long Item, long Location), (decimal Opening, decimal Inbound, decimal Outbound)> Balances);

    /// <summary>獨立於報表的 SQL 帳本對照：同一日期、公司條件下直接彙總 inv_stock_movement。</summary>
    private async Task<Oracle> OracleAsync(long company)
    {
        await using var db = Context(company);
        var from = From.ToDateTime(TimeOnly.MinValue);
        var through = Through.ToDateTime(TimeOnly.MinValue);
        var lines = await db.Database.SqlQuery<string>($"""
            SELECT CONCAT(item_id, '|', ISNULL(location_id, 0), '|',
                   SUM(CASE WHEN business_date < CAST({from} AS date) THEN 1 ELSE 0 END), '|',
                   SUM(CASE WHEN business_date < CAST({from} AS date) THEN CASE direction WHEN 'In' THEN quantity ELSE -quantity END ELSE 0 END), '|',
                   SUM(CASE WHEN business_date >= CAST({from} AS date) AND direction = 'In' THEN 1 ELSE 0 END), '|',
                   SUM(CASE WHEN business_date >= CAST({from} AS date) AND direction = 'In' THEN quantity ELSE 0 END), '|',
                   SUM(CASE WHEN business_date >= CAST({from} AS date) AND direction = 'Out' THEN 1 ELSE 0 END), '|',
                   SUM(CASE WHEN business_date >= CAST({from} AS date) AND direction = 'Out' THEN quantity ELSE 0 END)) AS Value
            FROM dbo.inv_stock_movement
            WHERE company_id = {company} AND business_date <= CAST({through} AS date)
            GROUP BY item_id, location_id
            """).ToListAsync(Ct);
        var balances = new Dictionary<(long, long), (decimal, decimal, decimal)>();
        int sourceRows = 0, openingRows = 0, inCount = 0, outCount = 0, summaryKeys = 0;
        decimal inQty = 0, outQty = 0, openQty = 0;
        foreach (var p in lines.Select(l => l.Split('|')))
        {
            var (oRows, oQty, iC, iQ, uC, uQ) = (int.Parse(p[2], CultureInfo.InvariantCulture),
                decimal.Parse(p[3], CultureInfo.InvariantCulture), int.Parse(p[4], CultureInfo.InvariantCulture),
                decimal.Parse(p[5], CultureInfo.InvariantCulture), int.Parse(p[6], CultureInfo.InvariantCulture),
                decimal.Parse(p[7], CultureInfo.InvariantCulture));
            balances[(long.Parse(p[0], CultureInfo.InvariantCulture), long.Parse(p[1], CultureInfo.InvariantCulture))] =
                (oQty, iQ, uQ);
            sourceRows += oRows + iC + uC;
            openingRows += oRows;
            inCount += iC;
            outCount += uC;
            inQty += iQ;
            outQty += uQ;
            openQty += oQty;
            summaryKeys += (iC > 0 ? 1 : 0) + (uC > 0 ? 1 : 0);
        }
        return new Oracle(sourceRows, openingRows, inCount, outCount, inQty, outQty, openQty, summaryKeys, balances);
    }

    private async Task<string> LedgerFingerprintAsync(long company)
    {
        await using var db = Context(company);
        return await db.Database.SqlQuery<string>($"""
            SELECT CONCAT(COUNT_BIG(*), ':', CHECKSUM_AGG(BINARY_CHECKSUM(id, source_type, source_id, source_line_no,
                   direction, reference_id, item_id, warehouse_id, location_id, quantity, business_date, posted_at,
                   updated_at, version))) AS Value
            FROM dbo.inv_stock_movement WHERE company_id = {company}
            """).SingleAsync(Ct);
    }

    private async Task<int> ManifestCountAsync(long company)
    {
        await using var db = Context(company);
        return await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM dbo.inv_report_manifest WHERE company_id = {company}").SingleAsync(Ct);
    }

    private async Task<(long Id, string Json)> LatestManifestAsync(long company, long actor)
    {
        await using var db = Context(company);
        var id = await db.Database.SqlQuery<long>(
            $"SELECT MAX(id) AS Value FROM dbo.inv_report_manifest WHERE company_id = {company} AND created_by = {actor}")
            .SingleAsync(Ct);
        var json = await db.Database.SqlQuery<string>(
            $"SELECT rows_json AS Value FROM dbo.inv_report_manifest WHERE id = {id}").SingleAsync(Ct);
        return (id, json);
    }

    /// <summary>以正確 SHA 改寫保存來源，確保拒絕來自結構／篩選驗證，而非雜湊不符。</summary>
    private async Task RewriteManifestAsync(long company, long id, string json, int totalCount)
    {
        var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        await using var db = Context(company);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.inv_report_manifest SET rows_json = {json}, rows_sha256 = {sha}, total_count = {totalCount} WHERE id = {id}",
            Ct);
    }

    private static async Task<List<JsonElement>> AllPagesAsync(HttpClient http, string route, string path,
        JsonElement first, string token, long company)
    {
        var rows = first.GetProperty("items").EnumerateArray().ToList();
        var page = first;
        var total = first.GetProperty("totalCount").GetInt32();
        for (var expected = 2; page.GetProperty("nextToken").GetString() is { } next; expected++)
        {
            page = await ReadAsync(http, $"{route}{path}&continuationToken={Uri.EscapeDataString(next)}", token, company);
            Assert.Equal(expected, page.GetProperty("page").GetInt32());
            Assert.Equal(total, page.GetProperty("totalCount").GetInt32());
            Assert.Equal(first.GetProperty("totals").GetRawText(), page.GetProperty("totals").GetRawText());
            rows.AddRange(page.GetProperty("items").EnumerateArray());
        }
        Assert.Equal(total, rows.Count);
        return rows;
    }

    private static async Task PostAsync(MyErpDbContext db, string sourceType, long sourceId, DateOnly date,
        params (StockDirection Direction, long Item, long Warehouse, long Location, decimal Quantity)[] lines)
    {
        var posting = new StockPostingService(db, new InventoryReferenceService(db, new InventoryReferenceGuard(db)),
            new FixedClock(Now));
        await posting.PostAsync(new InventoryPostingRequest(sourceType, sourceId, date,
            lines.Select((l, i) => new InventoryPostingLine(i + 1, l.Direction, l.Item, l.Warehouse, l.Location, l.Quantity))
                .ToArray()), Ct);
    }

    private static async Task<JsonElement> ReadAsync(HttpClient http, string path, string token, long company)
    {
        var response = await SendAsync(http, path, token, company);
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"{path} -> {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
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
            "Inventory flow role", null, scope, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "ifb" + Guid.NewGuid().ToString("N")[..20];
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
        var stamper = new AuditStamper(new FixedClock(Now), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new UomDbModel(), new ItemDbModel(), new WarehouseDbModel(), new InventoryReferenceDbModel(),
             new StockMovementDbModel(), new InventoryReportManifestDbModel()], company);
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
