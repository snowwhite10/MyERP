using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class FixedAssetClassLookupTests(TestDatabase database)
{
    private MyErpDbContext Context(long? companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
        [new AssetClassDbModel()], new FixedCompany(companyId));

    [Fact]
    public async Task LookupKeepsCompanyInactiveAndDeletedBoundaries()
    {
        var token = TestContext.Current.CancellationToken;
        await using var db = Context(901);
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO dbo.md_asset_class (company_id, code, name, is_active, is_deleted, created_at, created_by, version) VALUES (901, 'FA-MACHINE', N'Machine', 1, 0, SYSDATETIME(), 1, 1)", token);
        var id = await db.Database.SqlQueryRaw<long>("SELECT id AS [Value] FROM dbo.md_asset_class WHERE company_id = 901 AND code = 'FA-MACHINE'").SingleAsync(token);
        var lookup = new AssetClassLookup(db);
        var found = await lookup.FindByIdAsync(id, token);
        Assert.Equal("FA-MACHINE", found?.Code);
        Assert.True(found?.IsActive);
        await db.Database.ExecuteSqlRawAsync("UPDATE dbo.md_asset_class SET is_active = 0 WHERE id = {0}", [id], token);
        Assert.False((await lookup.FindByIdAsync(id, token))?.IsActive);
        await using var other = Context(902);
        Assert.Null(await new AssetClassLookup(other).FindByIdAsync(id, token));
        await db.Database.ExecuteSqlRawAsync("UPDATE dbo.md_asset_class SET is_deleted = 1 WHERE id = {0}", [id], token);
        Assert.Null(await lookup.FindByIdAsync(id, token));
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO dbo.md_asset_class (company_id, code, name, is_active, is_deleted, created_at, created_by, version) VALUES (901, 'FA-MACHINE', N'Reused', 1, 0, SYSDATETIME(), 1, 1)", token));
    }

    [Fact]
    public async Task MissingCompanyAndInvalidIdNeverExposeAClass()
    {
        var token = TestContext.Current.CancellationToken;
        await using var db = Context(null);
        var lookup = new AssetClassLookup(db);
        await Assert.ThrowsAsync<ForbiddenException>(() => lookup.FindByIdAsync(1, token));
        await using var valid = Context(901);
        Assert.Null(await new AssetClassLookup(valid).FindByIdAsync(0, token));
    }
}
