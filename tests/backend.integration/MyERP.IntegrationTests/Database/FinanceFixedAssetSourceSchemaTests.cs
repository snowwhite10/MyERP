using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

public sealed class FinanceFixedAssetSourceSchemaTests(TestDatabase database)
{
    [Fact]
    public async Task AcquisitionSourceHasPermanentCompanyScopedAssetAndJournalIdentity()
    {
        await using var db = database.CreateRawContext();
        var ct = TestContext.Current.CancellationToken;
        var table = await db.Database.SqlQueryRaw<int>(
            "SELECT CASE WHEN OBJECT_ID('dbo.fa_acquisition_source', 'U') IS NULL THEN 0 ELSE 1 END AS [Value]")
            .SingleAsync(ct);
        Assert.Equal(1, table);
        var columns = await db.Database.SqlQueryRaw<string>(
            "SELECT name AS [Value] FROM sys.columns WHERE object_id = OBJECT_ID('dbo.fa_acquisition_source')")
            .ToListAsync(ct);
        Assert.Contains("asset_id", columns);
        Assert.Contains("gl_journal_id", columns);
        Assert.Contains("fingerprint", columns);
        Assert.Contains("source_type", columns);
        Assert.Contains("source_id", columns);
        Assert.DoesNotContain("net_book_value", columns);
        var unique = await db.Database.SqlQueryRaw<string>(
            "SELECT name AS [Value] FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.fa_acquisition_source') AND is_unique = 1")
            .ToListAsync(ct);
        Assert.Contains("ux_fa_acquisition_source_company_id_asset_id", unique);
        Assert.Contains("ux_fa_acquisition_source_company_id_source_type_source_id", unique);
        Assert.Contains("ux_fa_acquisition_source_gl_journal_id", unique);
        var foreignKeys = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('dbo.fa_acquisition_source')")
            .SingleAsync(ct);
        Assert.Equal(2, foreignKeys);
        var trigger = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.triggers WHERE parent_id = OBJECT_ID('dbo.fa_acquisition_source') AND name = 'tr_fa_acquisition_source_immutable'")
            .SingleAsync(ct);
        Assert.Equal(1, trigger);
    }

    [Theory]
    [InlineData("UPDATE dbo.fa_acquisition_source SET fingerprint = REPLICATE('B', 64) WHERE id = {0}")]
    [InlineData("DELETE FROM dbo.fa_acquisition_source WHERE id = {0}")]
    public async Task CommittedSourceRejectsMutationAndDuplicateAssetOrJournal(string mutationSql)
    {
        const long company = 912345679;
        var ct = TestContext.Current.CancellationToken;
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FixedAssetDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(company));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stamp = new DateTime(2026, 12, 7);
        var asset = new FixedAsset
        {
            CompanyId = company, AssetCode = "FA-SOURCE-1", Description = "Machine", AssetClassId = 1,
            AcquisitionDate = new DateOnly(2026, 12, 7), InServiceDate = new DateOnly(2026, 12, 7),
            Cost = 100m, Residual = 0m, UsefulLifeMonths = 12, Currency = "TWD", CurrencyDecimals = 2,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        var period = new GlPeriod
        {
            CompanyId = company, StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 31),
            Status = GlPeriodStatus.Open, Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.AddRange(asset, period);
        await db.SaveChangesAsync(ct);
        var key = new GlSourceKey
        {
            CompanyId = company, SourceModule = "FI", SourceType = "FA_TEST", SourceId = asset.Id,
            SourceVersion = 1, Fingerprint = new string('A', 64), Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(key);
        await db.SaveChangesAsync(ct);
        var journal = new GlJournal
        {
            CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
            BusinessDate = new DateOnly(2026, 12, 7), BaseCurrency = "TWD",
            TotalDebit = 100m, TotalCredit = 100m, Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(journal);
        await db.SaveChangesAsync(ct);
        var source = new FixedAssetAcquisitionSource
        {
            CompanyId = company, AssetId = asset.Id, SourceId = asset.Id, SourceVersion = 1,
            Fingerprint = new string('A', 64), GlJournalId = journal.Id,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(source);
        await db.SaveChangesAsync(ct);
        var duplicate = new FixedAssetAcquisitionSource
        {
            CompanyId = company, AssetId = asset.Id, SourceId = asset.Id, SourceVersion = 1,
            Fingerprint = new string('A', 64), GlJournalId = journal.Id,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(duplicate);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        db.Entry(duplicate).State = EntityState.Detached;
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0}", company).SingleAsync(ct));
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(mutationSql, [source.Id], ct));
    }
}
