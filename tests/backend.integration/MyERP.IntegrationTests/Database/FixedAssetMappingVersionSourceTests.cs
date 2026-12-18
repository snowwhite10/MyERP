using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class FixedAssetMappingVersionSourceTests(TestDatabase database)
{
    [Fact]
    public async Task ReadsOnlyTheCurrentCompanyAndSelectedAssetClassVersion()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = 912345980L;
        var classId = 980L;
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FixedAssetAccountMapDbModel()], new FixedCompany(companyId));
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.fa_asset_account_map
              (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version)
            VALUES ({companyId}, {classId}, {101L}, {201L}, {new DateTime(2026, 12, 9)}, {1L}, {3})
            """, token);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.fa_asset_account_map
              (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version)
            VALUES ({companyId}, {classId + 1}, {102L}, {202L}, {new DateTime(2026, 12, 9)}, {1L}, {7})
            """, token);
        var scope = new FixedAssetPostingScope { AssetClassId = classId };
        var source = new FixedAssetMappingVersionSource(db, scope);
        Assert.Equal(3, await source.ReadCurrentVersionAsync(companyId, token));
        scope.AssetClassId = classId + 1;
        Assert.Equal(7, await source.ReadCurrentVersionAsync(companyId, token));
        scope.AssetClassId = classId + 2;
        Assert.Equal(0, await source.ReadCurrentVersionAsync(companyId, token));
        Assert.Equal(0, await source.ReadCurrentVersionAsync(companyId + 1, token));
        await transaction.RollbackAsync(token);
    }
}
