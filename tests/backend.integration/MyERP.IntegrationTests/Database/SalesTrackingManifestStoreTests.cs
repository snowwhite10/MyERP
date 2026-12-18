using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Application;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.IntegrationTests.Database;

public sealed class SalesTrackingManifestStoreTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly OperationalReportBinding Binding = new(1, new string('a', 64),
        OperationalReportKind.SalesOrderTracking, Day, Day, null, null, false, 1);

    [Fact]
    public async Task StoreRoundTripRejectsChangedBindingAndTamperedRows()
    {
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
            [new SalesReportManifestDbModel()], new FixedCompany(1));
        var store = new SalesTrackingManifestStore(db);
        var rows = new[]
        {
            new SalesOrderTrackingRow(101, "SO-101", Day, "Approved", 12, "C", "Client", "TWD",
                201, 1, 13, "I", "Item", 2m, 1m, 0m, 0m, 0m, 1m, 20m),
            new SalesOrderTrackingRow(102, "SO-102", Day, "Cancelled", 12, "C", "Client", "TWD",
                202, 1, 13, "I", "Item", 3m, 0m, 0m, 0m, 0m, 0m, 30m)
        };
        var now = new DateTimeOffset(2028, 2, 29, 12, 0, 0, TimeSpan.FromHours(8));
        Assert.Throws<ArgumentException>(() => SalesTrackingManifest.Create([rows[0], rows[0]]));
        Assert.Throws<ArgumentException>(() => SalesTrackingManifest.Create([rows[0] with { LineId = 0 }]));
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(
            Binding with { ActorScopeDigest = new string('z', 64) }, SalesTrackingManifest.Create(rows),
            7, now, now.AddMinutes(10), Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(
            Binding with { Through = Day.AddDays(366) }, SalesTrackingManifest.Create(rows),
            7, now, now.AddMinutes(10), Ct));
        var id = await store.SaveAsync(Binding, SalesTrackingManifest.Create(rows), 7, now, now.AddMinutes(10), Ct);
        Assert.True(id > 0);
        var restored = await store.LoadAsync(Binding, id, now.AddMinutes(1), Ct);
        Assert.NotNull(restored);
        Assert.Equal([201L], restored.Page(1, 1).Items.Select(x => x.LineId));
        Assert.Equal([202L], restored.Page(2, 1).Items.Select(x => x.LineId));
        Assert.Equal((2, 1, 1), (restored.Totals.LineCount, restored.Totals.OpenLineCount,
            restored.Totals.CancelledLineCount));
        Assert.Null(await store.LoadAsync(Binding with { ActorScopeDigest = new string('b', 64) }, id,
            now.AddMinutes(1), Ct));
        Assert.Null(await store.LoadAsync(Binding with { CompanyId = 2 }, id, now.AddMinutes(1), Ct));
        Assert.Null(await store.LoadAsync(Binding with { PageSize = 2 }, id, now.AddMinutes(1), Ct));
        Assert.Null(await store.LoadAsync(Binding, id, now.AddMinutes(10), Ct));

        await db.Set<SalesReportManifestRecord>().Where(x => x.Id == id)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsJson, "[]"), Ct);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(Binding, id, now.AddMinutes(1), Ct));

        var (validJson, validDigest) = SalesTrackingManifestPayload.Encode(SalesTrackingManifest.Create(rows));
        await db.Set<SalesReportManifestRecord>().Where(x => x.Id == id)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsJson, validJson)
                .SetProperty(m => m.RowsSha256, validDigest)
                .SetProperty(m => m.TotalCount, 1), Ct);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(Binding, id, now.AddMinutes(1), Ct));
    }
}
