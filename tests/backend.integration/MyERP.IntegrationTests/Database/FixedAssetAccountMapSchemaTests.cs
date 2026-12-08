using Microsoft.EntityFrameworkCore;

namespace MyERP.IntegrationTests.Database;

public sealed class FixedAssetAccountMapSchemaTests(TestDatabase database)
{
    [Fact]
    public async Task CompanyAndClassHaveOnePermanentVersionedMapping()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = database.CreateRawContext();
        var table = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name = 'fa_asset_account_map'")
            .SingleAsync(ct);
        Assert.Equal(1, table);
        var uniqueIndex = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*) AS [Value] FROM sys.indexes
            WHERE object_id = OBJECT_ID('dbo.fa_asset_account_map')
              AND name = 'ux_fa_asset_account_map_company_id_asset_class_id'
              AND is_unique = 1 AND has_filter = 0
            """).SingleAsync(ct);
        Assert.Equal(1, uniqueIndex);
        var columns = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*) AS [Value] FROM sys.columns
            WHERE object_id = OBJECT_ID('dbo.fa_asset_account_map')
              AND name IN ('company_id','asset_class_id','asset_account_id','clearing_account_id','version')
            """).SingleAsync(ct);
        Assert.Equal(5, columns);

        const long company = 912345701;
        const long otherCompany = company + 1;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.fa_asset_account_map
              (company_id, asset_class_id, asset_account_id, clearing_account_id,
               created_at, created_by, version)
            VALUES ({company}, {1L}, {101L}, {201L}, {new DateTime(2026, 12, 8)}, {1L}, {1})
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.fa_asset_account_map
              (company_id, asset_class_id, asset_account_id, clearing_account_id,
               created_at, created_by, version)
            VALUES ({otherCompany}, {1L}, {101L}, {201L}, {new DateTime(2026, 12, 8)}, {1L}, {1})
            """, ct);
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.fa_asset_account_map
              (company_id, asset_class_id, asset_account_id, clearing_account_id,
               created_at, created_by, version)
            VALUES ({company}, {1L}, {102L}, {202L}, {new DateTime(2026, 12, 8)}, {1L}, {1})
            """, ct));
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.fa_asset_account_map SET version = {1}
            WHERE company_id = {company} AND asset_class_id = {1L}
            """, ct));
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.fa_asset_account_map SET version = {2}, asset_account_id = {103L}
            WHERE company_id = {company} AND asset_class_id = {1L}
            """, ct);
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE dbo.fa_asset_account_map WHERE company_id = {company} AND asset_class_id = {1L}
            """, ct));
        Assert.Equal(103L, await db.Database.SqlQueryRaw<long>(
            "SELECT asset_account_id AS [Value] FROM dbo.fa_asset_account_map WHERE company_id = {0}", company)
            .SingleAsync(ct));
    }
}
