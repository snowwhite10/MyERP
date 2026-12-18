using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.IntegrationTests.Database;

public sealed class PurchaseTrackingManifestStoreTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly OperationalReportBinding Binding = new(1, new string('a', 64),
        OperationalReportKind.PurchaseOrderTracking, Day, Day, null, null, false, 1);

    [Fact]
    public async Task StoreRoundTripRejectsChangedBindingAndTamperedRows()
    {
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
            [new PurchaseReportManifestDbModel()], new FixedCompany(1));
        var store = new PurchaseTrackingManifestStore(db);
        var rows = new[]
        {
            new PurchaseOrderTrackingRow(101, "PO-101", Day, "Approved", 12, "S", "Supplier", "TWD",
                201, 1, 13, "M", "Material", 2m, 1m, 0m, 0m, 1m, 20m),
            new PurchaseOrderTrackingRow(102, "PO-102", Day, "Cancelled", 12, "S", "Supplier", "TWD",
                202, 1, 13, "M", "Material", 3m, 0m, 0m, 0m, 0m, 30m)
        };
        var now = new DateTimeOffset(2028, 2, 29, 12, 0, 0, TimeSpan.FromHours(8));
        var id = await store.SaveAsync(Binding, PurchaseTrackingManifest.Create(rows), 7, now, now.AddMinutes(10), Ct);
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

        await db.Set<PurchaseReportManifestRecord>().Where(x => x.Id == id)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsJson, "[]"), Ct);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(Binding, id, now.AddMinutes(1), Ct));
    }
}
