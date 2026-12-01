using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Application;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Domain;
using MyERP.Modules.Inventory.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class InventoryReportManifestTests(TestDatabase database)
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0);
    private const string ActorDigest = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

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

    private static StockPostingService Posting(MyErpDbContext db) =>
        new(db, new InventoryReferenceService(db, new InventoryReferenceGuard(db)), new FixedClock(Now));

    [Fact]
    public async Task BI_INV_FREEZE_001_CapturesOpeningAndBothTransferLegsWithoutLaterBackdatedCommit()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var unit = await new UomService(db).CreateAsync("U" + company, "Unit", 0, token);
        var item = await new ItemService(db).CreateAsync("I" + company, "Item", null, unit.Id, null, null, token);
        var warehouse = await new WarehouseService(db).CreateAsync("W" + company, "Warehouse", null, null, null, token);
        var a = await new StorageLocationService(db).CreateAsync(warehouse.Id, "A" + company, "A", token);
        var b = await new StorageLocationService(db).CreateAsync(warehouse.Id, "B" + company, "B", token);
        await Posting(db).PostAsync(new InventoryPostingRequest("BI_OPEN", 1, Day.AddDays(-1),
            [new InventoryPostingLine(1, StockDirection.In, item.Id, warehouse.Id, a.Id, 5m)]), token);
        await Posting(db).PostAsync(new InventoryPostingRequest("BI_TRANSFER", 2, Day,
            [new InventoryPostingLine(1, StockDirection.Out, item.Id, warehouse.Id, a.Id, 2m),
             new InventoryPostingLine(2, StockDirection.In, item.Id, warehouse.Id, b.Id, 2m)]), token);

        var source = new InventoryMovementManifestSource(db);
        var saved = await source.CaptureAsync(new(Day, Day, item.Id, null, null, 1),
            ActorDigest, 7, new DateTimeOffset(Now, TimeSpan.FromHours(8)), token);
        Assert.Equal(3, saved.Rows.Count);
        Assert.Contains(saved.Rows, x => x.BusinessDate < Day && x.Direction == StockMovementDirection.In);
        Assert.Equal(2, saved.Rows.Count(x => x.SourceType == "BI_TRANSFER"));

        await Posting(db).PostAsync(new InventoryPostingRequest("BI_LATE", 3, Day,
            [new InventoryPostingLine(1, StockDirection.In, item.Id, warehouse.Id, a.Id, 1m)]), token);
        await using var second = Context(company);
        var loaded = await new InventoryMovementManifestSource(second).LoadAsync(saved.Id,
            new(Day, Day, item.Id, null, null, 1), ActorDigest, 7,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), token);
        Assert.NotNull(loaded);
        Assert.Equal(saved.Rows, loaded.Rows);
        Assert.DoesNotContain(loaded.Rows, x => x.SourceType == "BI_LATE");
        Assert.Null(await new InventoryMovementManifestSource(second).LoadAsync(saved.Id,
            new(Day, Day, item.Id, null, null, 1), ActorDigest, 8,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), token));
        Assert.Null(await new InventoryMovementManifestSource(second).LoadAsync(saved.Id,
            new(Day, Day, item.Id, warehouse.Id, null, 1), ActorDigest, 7,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), token));
        Assert.Null(await new InventoryMovementManifestSource(second).LoadAsync(saved.Id,
            new(Day, Day, item.Id, null, null, 1), new string('b', 64), 7,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), token));
        Assert.Null(await new InventoryMovementManifestSource(second).LoadAsync(saved.Id,
            new(Day, Day, item.Id, null, null, 1), ActorDigest, 7,
            new DateTimeOffset(Now.AddMinutes(10), TimeSpan.FromHours(8)), token));
        await using var otherCompany = Context(TestCompanies.Next());
        Assert.Null(await new InventoryMovementManifestSource(otherCompany).LoadAsync(saved.Id,
            new(Day, Day, item.Id, null, null, 1), ActorDigest, 7,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), token));

        var record = await second.Set<InventoryReportManifestRecord>().SingleAsync(x => x.Id == saved.Id, token);
        var changedJson = record.RowsJson.Replace("BI_TRANSFER", "BI_TAMPER", StringComparison.Ordinal);
        await second.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.inv_report_manifest SET rows_json = {changedJson} WHERE id = {saved.Id}", token);
        await Assert.ThrowsAsync<InvalidDataException>(() => new InventoryMovementManifestSource(second).LoadAsync(saved.Id,
            new(Day, Day, item.Id, null, null, 1), ActorDigest, 7,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), token));
    }
}
