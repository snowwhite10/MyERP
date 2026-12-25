using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Application;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Domain;
using MyERP.Modules.Inventory.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.IntegrationTests.Database;

public sealed class InventoryLowStockSourceTests(TestDatabase database)
{
    private static readonly DateOnly Day = new(2026, 12, 2);
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0);

    private MyErpDbContext Context(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(Now), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new UomDbModel(), new ItemDbModel(), new WarehouseDbModel(),
             new InventoryReferenceDbModel(), new StockMovementDbModel(), new SafetyStockDbModel(),
             new InventoryLowStockManifestDbModel()], company);
    }

    private static InventoryLowStockSource Owner(MyErpDbContext db, long companyId,
        DataScope? scope = DataScope.Company, long actor = 7, DateTime? now = null,
        long[]? roles = null, IClock? clock = null) =>
        new(db, new FixedCompany(companyId), new FixedAuthorization(new UserCompanyAuthorization(
            actor, companyId, null, null, false, scope is null ? new Dictionary<string, DataScope>() :
                new Dictionary<string, DataScope> { [InventoryLowStockSource.ViewPermission] = scope.Value }, roles)),
            clock ?? new FixedClock(now ?? Now));

    /// <summary>P0-CLOCK-006：時間來源帶 100ns 尾數時，首次擷取的時間、到期時間與重讀結果一致。</summary>
    [Fact]
    public async Task P0_CLOCK_006_FirstCaptureTimeEqualsTheSavedAndRereadValue()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        InventoryLowStockSnapshot first;
        await using (var db = Context(company))
            first = await Owner(db, company, clock: PreciseClock.At(Now)).CaptureAsync(Day, null, token);

        await using var fresh = Context(company);
        Assert.Equal(first, await Owner(fresh, company, clock: PreciseClock.At(Now))
            .ReadAsync(first.ManifestId, Day, null, token));
        var captured = new DateTimeOffset(PreciseClock.Saved(Now), TimeSpan.FromHours(8));
        Assert.Equal((captured, captured.AddMinutes(10)), (first.CapturedAt, first.ExpiresAt));
    }

    [Fact]
    public async Task BI_INV_KPI_001_FixedPostedBalancesAndThresholdsAreReauthorised()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, token);
        var item = await new ItemService(db).CreateAsync("I" + company, "Item", null, unit.Id, null, null, token);
        var a = await new WarehouseService(db).CreateAsync("A" + company, "A", null, null, null, token);
        var b = await new WarehouseService(db).CreateAsync("B" + company, "B", null, null, null, token);
        db.Set<SafetyStockThreshold>().AddRange(
            new SafetyStockThreshold { CompanyId = company, ItemId = item.Id, WarehouseId = a.Id, MinimumQuantity = 5.000001m },
            new SafetyStockThreshold { CompanyId = company, ItemId = item.Id, WarehouseId = b.Id, MinimumQuantity = 3m });
        await db.SaveChangesAsync(token);
        var posting = new StockPostingService(db,
            new InventoryReferenceService(db, new InventoryReferenceGuard(db)), new FixedClock(Now));
        await posting.PostAsync(new InventoryPostingRequest("BI_IN", 100, Day.AddDays(-1),
            [new InventoryPostingLine(1, StockDirection.In, item.Id, a.Id, null, 7m)]), token);
        await posting.PostAsync(new InventoryPostingRequest("BI_MOVE", 101, Day,
            [new InventoryPostingLine(1, StockDirection.Out, item.Id, a.Id, null, 4m),
             new InventoryPostingLine(2, StockDirection.In, item.Id, b.Id, null, 4m)]), token);

        var owner = Owner(db, company);
        var first = await owner.CaptureAsync(Day, null, token);
        Assert.Equal(1, first.LowCount);
        Assert.Equal(2, first.ThresholdCount);
        Assert.Equal(first, await Owner(db, company).ReadAsync(first.ManifestId, Day, null, token));
        var saved = await db.Set<InventoryLowStockManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.Id == first.ManifestId, token);
        var duplicatePayload = JsonNode.Parse(saved.RowsJson)!.AsObject();
        var thresholdRows = duplicatePayload["thresholds"]!.AsArray();
        thresholdRows.Add(thresholdRows[0]!.DeepClone());
        var forgedJson = duplicatePayload.ToJsonString();
        var forged = new InventoryLowStockManifestRecord
        {
            CompanyId = company, CreatedBy = 7, CreatedAt = Now,
            ActorScopeDigest = saved.ActorScopeDigest, AsOfDate = Day, ExpiresAt = saved.ExpiresAt,
            RowsJson = forgedJson,
            RowsSha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(forgedJson))),
            ThresholdCount = saved.ThresholdCount + 1, MovementCount = saved.MovementCount, LowCount = saved.LowCount
        };
        db.Set<InventoryLowStockManifestRecord>().Add(forged);
        await db.SaveChangesAsync(token);
        var duplicateError = await Assert.ThrowsAsync<BusinessRuleException>(() => owner.ReadAsync(forged.Id, Day, null, token));
        Assert.Equal("INV.LOW_STOCK.SOURCE_INCOMPLETE", duplicateError.ErrorCode);
        var warehouseOnly = await owner.CaptureAsync(Day, b.Id, token);
        Assert.Equal(0, warehouseOnly.LowCount);
        Assert.Equal(1, warehouseOnly.ThresholdCount);
        Assert.Equal(warehouseOnly, await owner.ReadAsync(warehouseOnly.ManifestId, Day, b.Id, token));
        var prior = await owner.CaptureAsync(Day.AddDays(-1), null, token);
        Assert.Equal(1, prior.LowCount);
        Assert.NotEqual(first.ManifestId, prior.ManifestId);

        await posting.PostAsync(new InventoryPostingRequest("BI_LATE", 102, Day,
            [new InventoryPostingLine(1, StockDirection.In, item.Id, a.Id, null, 2.000001m)]), token);
        var refreshed = await owner.CaptureAsync(Day, null, token);
        Assert.Equal(0, refreshed.LowCount);
        Assert.Equal(1, (await Owner(db, company).ReadAsync(first.ManifestId, Day, null, token)).LowCount);
        var threshold = await db.Set<SafetyStockThreshold>().SingleAsync(x => x.WarehouseId == b.Id, token);
        threshold.IsDeleted = true;
        threshold.DeletedAt = Now;
        threshold.DeletedBy = 7;
        await db.SaveChangesAsync(token);
        var afterDelete = await owner.CaptureAsync(Day, null, token);
        Assert.Equal(1, afterDelete.ThresholdCount);
        Assert.Equal(2, (await owner.ReadAsync(first.ManifestId, Day, null, token)).ThresholdCount);
        await Assert.ThrowsAsync<ForbiddenException>(() => Owner(db, company, null).ReadAsync(first.ManifestId, Day, null, token));
        await Assert.ThrowsAsync<ForbiddenException>(() => Owner(db, company, DataScope.Self).ReadAsync(first.ManifestId, Day, null, token));
        await Assert.ThrowsAsync<ConflictException>(() => Owner(db, company, actor: 8).ReadAsync(first.ManifestId, Day, null, token));
        await Assert.ThrowsAsync<ConflictException>(() => Owner(db, company, roles: [10]).ReadAsync(first.ManifestId, Day, null, token));
        await Assert.ThrowsAsync<ConflictException>(() => Owner(db, company).ReadAsync(first.ManifestId, Day, a.Id, token));
        await Assert.ThrowsAsync<ConflictException>(() => Owner(db, company, now: Now.AddMinutes(10))
            .ReadAsync(first.ManifestId, Day, null, token));
        var foreignCompany = TestCompanies.Next();
        await using var foreign = Context(foreignCompany);
        await Assert.ThrowsAsync<ConflictException>(() => Owner(foreign, foreignCompany)
            .ReadAsync(first.ManifestId, Day, null, token));
        Assert.Equal(0, await db.Set<InventoryLowStockManifestRecord>().CountAsync(x => x.Id == 0, token));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.inv_low_stock_manifest SET low_count = 0 WHERE id = {first.ManifestId}", token));
        Assert.Equal(1, (await owner.ReadAsync(first.ManifestId, Day, null, token)).LowCount);
    }

    [Fact]
    public async Task BI_INV_KPI_002_EmptyIsRealZeroAndCorruptManifestFailsClosed()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var owner = Owner(db, company);
        var empty = await owner.CaptureAsync(Day, null, token);
        Assert.Equal(0, empty.LowCount);
        Assert.Equal(0, empty.ThresholdCount);
        Assert.Equal(empty, await owner.ReadAsync(empty.ManifestId, Day, null, token));
        var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, token);
        var item = await new ItemService(db).CreateAsync("I" + company, "Item", null, unit.Id, null, null, token);
        var warehouse = await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, token);
        db.Set<SafetyStockThreshold>().Add(new SafetyStockThreshold
        {
            CompanyId = company, ItemId = item.Id, WarehouseId = warehouse.Id, MinimumQuantity = 1m
        });
        await db.SaveChangesAsync(token);
        var withoutMovements = await owner.CaptureAsync(Day, null, token);
        Assert.Equal(1, withoutMovements.LowCount);
        Assert.Equal(1, withoutMovements.ThresholdCount);
        var manifestCount = await db.Set<InventoryLowStockManifestRecord>().CountAsync(token);
        Assert.Equal(withoutMovements, await owner.ReadAsync(withoutMovements.ManifestId, Day, null, token));
        Assert.Equal(withoutMovements, await owner.ReadAsync(withoutMovements.ManifestId, Day, null, token));
        Assert.Equal(manifestCount, await db.Set<InventoryLowStockManifestRecord>().CountAsync(token));
        await Assert.ThrowsAsync<RequestValidationException>(() => owner.CaptureAsync(default, null, token));
        await Assert.ThrowsAsync<RequestValidationException>(() => owner.CaptureAsync(Day, 0, token));

        var original = await db.Set<InventoryLowStockManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.Id == empty.ManifestId, token);
        var corrupt = new InventoryLowStockManifestRecord
        {
            CompanyId = company, CreatedBy = 7, CreatedAt = Now, ActorScopeDigest = original.ActorScopeDigest,
            AsOfDate = Day, ExpiresAt = original.ExpiresAt, RowsJson = original.RowsJson,
            RowsSha256 = new string('0', 64), ThresholdCount = 0, MovementCount = 0, LowCount = 0
        };
        db.Set<InventoryLowStockManifestRecord>().Add(corrupt);
        await db.SaveChangesAsync(token);
        var failure = await Assert.ThrowsAsync<BusinessRuleException>(() => owner.ReadAsync(corrupt.Id, Day, null, token));
        Assert.Equal("INV.LOW_STOCK.SOURCE_INCOMPLETE", failure.ErrorCode);
    }

    private sealed class FixedAuthorization(UserCompanyAuthorization? value) : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(value);
    }
}
