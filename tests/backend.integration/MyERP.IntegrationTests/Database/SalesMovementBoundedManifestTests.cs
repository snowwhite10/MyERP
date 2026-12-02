using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using MyERP.Modules.Sales.Application;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.IntegrationTests.Database;

public sealed class SalesMovementBoundedManifestTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2028, 2, 29);
    private static readonly OperationalReportBinding Binding = new(1, new string('a', 64),
        OperationalReportKind.SalesDetail, Day, Day, null, null, false, 200);
    private static readonly DateTimeOffset Now = new(2028, 2, 29, 12, 0, 0, TimeSpan.FromHours(8));

    [Theory]
    [InlineData(0)]
    [InlineData(200)]
    public async Task BI_SD_PERF_010_BoundedRowsRoundTripAndBinding(int count)
    {
        await using var db = CreateDb();
        var store = new SalesMovementManifestStore(db);
        var id = await store.SaveBoundedAsync(Binding, Generate(count), 7, Now, Now.AddMinutes(10), Ct);
        Assert.Equal(count, await db.Set<SalesReportMovementRowRecord>()
            .CountAsync(x => x.ManifestId == id && x.CompanyId == 1, Ct));
        var rows = await store.LoadAsync(Binding, id, Now.AddMinutes(1), Ct);
        Assert.NotNull(rows);
        Assert.Equal(count, rows.Length);
        Assert.Equal(Enumerable.Range(1, count).Select(x => (long)x), rows.Select(x => x.LineId));
        Assert.Null(await store.LoadAsync(Binding with { CompanyId = 2 }, id, Now.AddMinutes(1), Ct));
        Assert.Null(await store.LoadAsync(Binding with { ActorScopeDigest = new string('b', 64) }, id,
            Now.AddMinutes(1), Ct));
        Assert.Null(await store.LoadAsync(Binding, id, Now.AddMinutes(10), Ct));
    }

    [Fact]
    public async Task BI_SD_PERF_011_BoundedRowsRejectTamperAndRollbackOnBadSource()
    {
        await using var db = CreateDb();
        var store = new SalesMovementManifestStore(db);
        var id = await store.SaveBoundedAsync(Binding, Generate(2), 7, Now, Now.AddMinutes(10), Ct);
        await db.Set<SalesReportMovementRowRecord>().Where(x => x.ManifestId == id && x.Ordinal == 1)
            .ExecuteUpdateAsync(x => x.SetProperty(r => r.RowJson, "{}"), Ct);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(Binding, id, Now, Ct));

        const long failedActor = 70001;
        await Assert.ThrowsAsync<DbUpdateException>(() => store.SaveBoundedAsync(Binding, BadRows(), failedActor,
            Now, Now.AddMinutes(10), Ct));
        Assert.Equal(0, await db.Set<SalesReportManifestRecord>()
            .CountAsync(x => x.CreatedBy == failedActor, Ct));
        Assert.Equal(0, await db.Set<SalesReportMovementRowRecord>()
            .CountAsync(x => x.CreatedBy == failedActor, Ct));
    }

    [Theory]
    [InlineData("header")]
    [InlineData("ordinal")]
    [InlineData("count")]
    [InlineData("row-sha")]
    [InlineData("column")]
    public async Task BI_SD_PERF_016_RejectEveryRowStoreIntegrityMismatch(string change)
    {
        await using var db = CreateDb();
        var store = new SalesMovementManifestStore(db);
        var id = await store.SaveBoundedAsync(Binding, Generate(2), 7, Now, Now.AddMinutes(10), Ct);
        switch (change)
        {
            case "header":
                const string header = "{\"storage\":\"rows-v1\",\"digest\":\"not-a-digest\"}";
                var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(header)));
                await db.Set<SalesReportManifestRecord>().Where(x => x.Id == id)
                    .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsJson, header)
                        .SetProperty(m => m.RowsSha256, sha), Ct);
                break;
            case "ordinal":
                await db.Set<SalesReportMovementRowRecord>().Where(x => x.ManifestId == id && x.Ordinal == 2)
                    .ExecuteUpdateAsync(x => x.SetProperty(r => r.Ordinal, 3), Ct);
                break;
            case "count":
                await db.Set<SalesReportManifestRecord>().Where(x => x.Id == id)
                    .ExecuteUpdateAsync(x => x.SetProperty(m => m.TotalCount, 3), Ct);
                break;
            case "row-sha":
                await db.Set<SalesReportMovementRowRecord>().Where(x => x.ManifestId == id && x.Ordinal == 1)
                    .ExecuteUpdateAsync(x => x.SetProperty(r => r.RowSha256, new string('b', 64)), Ct);
                break;
            case "column":
                await db.Set<SalesReportMovementRowRecord>().Where(x => x.ManifestId == id && x.Ordinal == 1)
                    .ExecuteUpdateAsync(x => x.SetProperty(r => r.Quantity, 999m), Ct);
                break;
        }
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(Binding, id, Now, Ct));
    }

    private MyErpDbContext CreateDb() => new(new DbContextOptionsBuilder<MyErpDbContext>()
        .UseMyErpSqlServer(database.ConnectionString).Options, [new SalesReportManifestDbModel()],
        new FixedCompany(1));

    private static async IAsyncEnumerable<SalesDetailRow> Generate(int count)
    {
        for (var i = 1; i <= count; i++)
        {
            yield return Row(i);
            if (i % 200 == 0) await Task.Yield();
        }
    }

    private static async IAsyncEnumerable<SalesDetailRow> BadRows()
    {
        for (var i = 1; i <= 201; i++) yield return Row(i);
        yield return Row(1);
        await Task.CompletedTask;
    }

    private static SalesDetailRow Row(int id) => new("Order", id, $"SO-{id}", Day, id, id, id,
        id, null, 1, "C", "Client", "TWD", 1, "I", "Item", 1m, 10m, 1m, 11m);
}
