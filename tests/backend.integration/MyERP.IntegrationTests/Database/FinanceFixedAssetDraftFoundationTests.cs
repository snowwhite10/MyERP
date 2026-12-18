using Microsoft.EntityFrameworkCore;

namespace MyERP.IntegrationTests.Database;

/// <summary>WU-FI-012a1: a Draft asset reserves its company code without creating GL activity.</summary>
public sealed class FinanceFixedAssetDraftFoundationTests(TestDatabase database)
{
    private const string Insert = "INSERT INTO dbo.fa_asset (company_id, asset_code, description, asset_class_id, acquisition_date, in_service_date, cost, residual, useful_life_months, currency, currency_decimals, status, is_deleted, created_at, created_by, version) VALUES ({0}, {1}, N'Machine', 1, '2024-02-29', '2024-02-29', {2}, {3}, {4}, 'TWD', 2, {5}, {6}, SYSDATETIME(), 1, 1)";

    [Fact]
    public async Task DraftSchemaReservesCodeAcrossSoftDeleteAndSeparatesCompanies()
    {
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var columns = await db.Database.SqlQueryRaw<string>(
            "SELECT name AS [Value] FROM sys.columns WHERE object_id = OBJECT_ID('dbo.fa_asset')").ToListAsync(token);
        Assert.Contains("asset_code", columns);
        Assert.Contains("currency_decimals", columns);
        Assert.DoesNotContain("net_book_value", columns);
        var glBefore = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal").SingleAsync(token);
        await db.Database.ExecuteSqlRawAsync(Insert, [1L, "FA-FOUND-1", 100.0000m, 1.0000m, 12, "Draft", false], token);
        Assert.Equal(glBefore, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal").SingleAsync(token));
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.fa_asset SET is_deleted = 1, deleted_at = SYSDATETIME() WHERE company_id = 1 AND asset_code = 'FA-FOUND-1'", token);
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(Insert, [1L, "FA-FOUND-1", 100.0000m, 1.0000m, 12, "Draft", false], token));
        await db.Database.ExecuteSqlRawAsync(Insert, [2L, "FA-FOUND-1", 100.0000m, 1.0000m, 12, "Draft", false], token);
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_asset WHERE asset_code = 'FA-FOUND-1'").SingleAsync(token));
        var foreignKeys = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('dbo.fa_asset')").SingleAsync(token);
        Assert.Equal(0, foreignKeys);
    }

    [Theory]
    [InlineData("0", "0", 12, "Draft", 0)]
    [InlineData("100", "100", 12, "Draft", 0)]
    [InlineData("100", "0", 0, "Draft", 0)]
    [InlineData("100", "0", 601, "Draft", 0)]
    [InlineData("100", "0", 12, "Posted", 1)]
    public async Task DraftRejectsInvalidAmountsLifeAndDeletion(string cost, string residual, int life, string status, int deleted)
    {
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var sql = "INSERT INTO dbo.fa_asset (company_id, asset_code, description, asset_class_id, acquisition_date, in_service_date, cost, residual, useful_life_months, currency, currency_decimals, status, is_deleted, deleted_at, created_at, created_by, version) " +
            $"VALUES (1, 'FA-BAD', N'Machine', 1, '2024-02-29', '2024-02-29', {cost}, {residual}, {life}, 'TWD', 2, '{status}', {deleted}, " +
            (deleted == 0 ? "NULL" : "SYSDATETIME()") + ", SYSDATETIME(), 1, 1)";
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync(sql, token));
    }

    [Theory]
    [InlineData("asset_code", "'lower'")]
    [InlineData("asset_class_id", "0")]
    [InlineData("in_service_date", "'2024-02-28'")]
    [InlineData("currency", "'twd'")]
    [InlineData("currency_decimals", "5")]
    [InlineData("cost", "100.0010")]
    public async Task DraftRejectsInvalidIdentityDateAndCurrency(string column, string value)
    {
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var values = new Dictionary<string, string>
        {
            ["company_id"] = "1", ["asset_code"] = "'FA-CHECK'", ["description"] = "N'Machine'",
            ["asset_class_id"] = "1", ["acquisition_date"] = "'2024-02-29'",
            ["in_service_date"] = "'2024-02-29'", ["cost"] = "100.0000", ["residual"] = "0.0000",
            ["useful_life_months"] = "12", ["currency"] = "'TWD'", ["currency_decimals"] = "2",
            ["status"] = "'Draft'", ["is_deleted"] = "0", ["created_at"] = "SYSDATETIME()",
            ["created_by"] = "1", ["version"] = "1"
        };
        values[column] = value;
        var sql = "INSERT INTO dbo.fa_asset (" + string.Join(", ", values.Keys) + ") VALUES (" + string.Join(", ", values.Values) + ")";
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync(sql, token));
    }
}
