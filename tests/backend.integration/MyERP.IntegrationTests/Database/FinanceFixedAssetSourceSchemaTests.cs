using Microsoft.EntityFrameworkCore;
using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

public sealed class FinanceFixedAssetSourceSchemaTests(TestDatabase database)
{
    [Fact]
    public async Task TwoConnectionsCannotCommitTheSameAcquisitionSource()
    {
        const long company = 912345681;
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options;
        var models = new IModuleDbModel[]
            { new FixedAssetDbModel(), new GlPeriodDbModel(), new GlJournalDbModel() };
        var stamp = new DateTime(2026, 12, 7);
        long assetId;
        long journalId;
        await using (var setup = new MyErpDbContext(options, models, new FixedCompany(company)))
        {
            var asset = new FixedAsset
            {
                CompanyId = company, AssetCode = "FA-RACE", Description = "Machine", AssetClassId = 1,
                AcquisitionDate = new DateOnly(2026, 12, 7), InServiceDate = new DateOnly(2026, 12, 7),
                Cost = 100m, Residual = 0m, UsefulLifeMonths = 12, Currency = "TWD", CurrencyDecimals = 2,
                Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            var period = new GlPeriod
            {
                CompanyId = company, StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 31),
                Status = GlPeriodStatus.Open, Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            setup.AddRange(asset, period);
            await setup.SaveChangesAsync(ct);
            var key = new GlSourceKey
            {
                CompanyId = company, SourceModule = "FI", SourceType = FixedAssetAcquisitionSource.AcquisitionType, SourceId = asset.Id,
                SourceVersion = 1, Fingerprint = new string('A', 64), Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            setup.Add(key);
            await setup.SaveChangesAsync(ct);
            var journal = new GlJournal
            {
                CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = new DateOnly(2026, 12, 7), BaseCurrency = "TWD",
                TotalDebit = 100m, TotalCredit = 100m, Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            setup.Add(journal);
            await setup.SaveChangesAsync(ct);
            assetId = asset.Id;
            journalId = journal.Id;
        }

        await using var first = new MyErpDbContext(options, models, new FixedCompany(company));
        await using var transaction = await first.Database.BeginTransactionAsync(ct);
        first.Add(new FixedAssetAcquisitionSource
        {
            CompanyId = company, AssetId = assetId, SourceId = assetId, SourceVersion = 1,
            Fingerprint = new string('A', 64), GlJournalId = journalId,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        });
        await first.SaveChangesAsync(ct);

        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondTask = Task.Run(async () =>
        {
            await using var second = new MyErpDbContext(options, models, new FixedCompany(company));
            await second.Database.OpenConnectionAsync(ct);
            second.Add(new FixedAssetAcquisitionSource
            {
                CompanyId = company, AssetId = assetId, SourceId = assetId, SourceVersion = 1,
                Fingerprint = new string('A', 64), GlJournalId = journalId,
                Version = 1, CreatedAt = stamp, CreatedBy = 1
            });
            secondStarted.SetResult();
            return await Record.ExceptionAsync(() => second.SaveChangesAsync(ct));
        }, ct);
        await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
        await Task.Delay(200, ct);
        Assert.False(secondTask.IsCompleted, "the second connection must wait for the uncommitted source key");
        await transaction.CommitAsync(ct);
        var failure = await secondTask.WaitAsync(TimeSpan.FromSeconds(15), ct);
        var updateFailure = Assert.IsType<DbUpdateException>(failure);
        var sql = Assert.IsType<Microsoft.Data.SqlClient.SqlException>(updateFailure.InnerException);
        Assert.True(sql.Number is 2601 or 2627, sql.Message);
        await using var verify = database.CreateRawContext();
        Assert.Equal(1, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0}", company).SingleAsync(ct));

        await using var readDb = new MyErpDbContext(options, models, new FixedCompany(company));
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(1, company, null, null, false,
                new Dictionary<string, DataScope> { [FixedAssetDraftService.ViewPermission] = DataScope.Company }));
        var reader = new FixedAssetDraftService(readDb, new FixedCompany(company), authorization.Object,
            Mock.Of<IAssetClassLookup>(), Mock.Of<ICurrencyLookup>());
        Assert.Null((await reader.GetAsync(assetId, ct)).Posting);
        await readDb.Database.ExecuteSqlRawAsync("UPDATE dbo.fa_asset SET status = 'Posted' WHERE id = {0}", [assetId], ct);
        readDb.ChangeTracker.Clear();
        Assert.Equal(1, await readDb.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source s JOIN dbo.gl_journal j ON j.id = s.gl_journal_id AND j.company_id = s.company_id WHERE s.asset_id = {0} AND s.company_id = {1} AND j.status = 'Posted'", assetId, company).SingleAsync(ct));
        var posted = await reader.GetAsync(assetId, ct);
        Assert.Equal(FixedAssetStatus.Posted, posted.Status);
        Assert.Equal(journalId, posted.Posting?.JournalId);
        Assert.Equal(100m, posted.Posting?.Amount);
        Assert.Equal(new DateOnly(2026, 12, 7), posted.Posting?.BusinessDate);
        Assert.Equal(1, posted.Posting?.SourceVersion);

        await using var foreignDb = new MyErpDbContext(options, models, new FixedCompany(company + 1));
        var foreignAuth = new Mock<ICurrentAuthorization>();
        foreignAuth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(1, company + 1, null, null, false,
                new Dictionary<string, DataScope> { [FixedAssetDraftService.ViewPermission] = DataScope.Company }));
        var foreignReader = new FixedAssetDraftService(foreignDb, new FixedCompany(company + 1), foreignAuth.Object,
            Mock.Of<IAssetClassLookup>(), Mock.Of<ICurrencyLookup>());
        await Assert.ThrowsAsync<MyERP.Shared.Errors.NotFoundException>(() => foreignReader.GetAsync(assetId, ct));

        // Committed source keys cannot be updated. Save intentionally inconsistent evidence instead.
        foreach (var mismatch in new[] { "version", "fingerprint", "asset" })
        {
            var mismatchedAsset = new FixedAsset
            {
                CompanyId = company, AssetCode = $"FA-{mismatch.ToUpperInvariant()}",
                Description = "Machine", AssetClassId = 1,
                AcquisitionDate = new DateOnly(2026, 12, 7), InServiceDate = new DateOnly(2026, 12, 7),
                Cost = 100m, Residual = 0m, UsefulLifeMonths = 12, Currency = "TWD", CurrencyDecimals = 2,
                Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            readDb.Add(mismatchedAsset);
            await readDb.SaveChangesAsync(ct);
            var mismatchedKey = new GlSourceKey
            {
                CompanyId = company, SourceModule = "FI", SourceType = FixedAssetAcquisitionSource.AcquisitionType,
                SourceId = mismatch == "asset" ? mismatchedAsset.Id + 100000 : mismatchedAsset.Id,
                SourceVersion = mismatch == "version" ? 2 : 1,
                Fingerprint = new string(mismatch == "fingerprint" ? 'B' : 'A', 64),
                Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            readDb.Add(mismatchedKey);
            await readDb.SaveChangesAsync(ct);
            var mismatchedJournal = new GlJournal
            {
                CompanyId = company, PeriodId = await readDb.Database.SqlQueryRaw<long>(
                    "SELECT TOP (1) id AS [Value] FROM dbo.gl_period WHERE company_id = {0}", company).SingleAsync(ct),
                SourceKeyId = mismatchedKey.Id, BusinessDate = new DateOnly(2026, 12, 7),
                BaseCurrency = "TWD", TotalDebit = 100m, TotalCredit = 100m,
                Version = 1, CreatedAt = stamp, CreatedBy = 1
            };
            readDb.Add(mismatchedJournal);
            await readDb.SaveChangesAsync(ct);
            readDb.Add(new FixedAssetAcquisitionSource
            {
                CompanyId = company, AssetId = mismatchedAsset.Id, SourceId = mismatchedAsset.Id,
                SourceVersion = 1, Fingerprint = new string('A', 64), GlJournalId = mismatchedJournal.Id,
                Version = 1, CreatedAt = stamp, CreatedBy = 1
            });
            await readDb.SaveChangesAsync(ct);
            await readDb.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.fa_asset SET status = 'Posted' WHERE id = {0}", [mismatchedAsset.Id], ct);
            readDb.ChangeTracker.Clear();
            Assert.Null((await reader.GetAsync(mismatchedAsset.Id, ct)).Posting);
        }
    }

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
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.fa_asset SET is_deleted = 1, deleted_at = {stamp} WHERE id = {asset.Id}", ct);
        var duplicate = new FixedAssetAcquisitionSource
        {
            CompanyId = company, AssetId = asset.Id, SourceId = asset.Id, SourceVersion = 1,
            Fingerprint = new string('A', 64), GlJournalId = journal.Id,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(duplicate);
        var duplicateAssetFailure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        Assert.Contains("ux_fa_acquisition_source_company_id_asset_id", duplicateAssetFailure.InnerException?.Message,
            StringComparison.OrdinalIgnoreCase);
        db.Entry(duplicate).State = EntityState.Detached;
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0}", company).SingleAsync(ct));
        var secondAsset = new FixedAsset
        {
            CompanyId = company, AssetCode = "FA-SOURCE-2", Description = "Spare machine", AssetClassId = 1,
            AcquisitionDate = new DateOnly(2026, 12, 7), InServiceDate = new DateOnly(2026, 12, 7),
            Cost = 100m, Residual = 0m, UsefulLifeMonths = 12, Currency = "TWD", CurrencyDecimals = 2,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(secondAsset);
        await db.SaveChangesAsync(ct);
        var reusedJournalSource = new FixedAssetAcquisitionSource
        {
            CompanyId = company, AssetId = secondAsset.Id, SourceId = secondAsset.Id, SourceVersion = 1,
            Fingerprint = new string('B', 64), GlJournalId = journal.Id,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(reusedJournalSource);
        var duplicateJournalFailure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        Assert.Contains("ux_fa_acquisition_source_gl_journal_id", duplicateJournalFailure.InnerException?.Message,
            StringComparison.OrdinalIgnoreCase);
        db.Entry(reusedJournalSource).State = EntityState.Detached;
        var foreignJournalKey = new GlSourceKey
        {
            CompanyId = company, SourceModule = "FI", SourceType = "FA_TEST", SourceId = asset.Id + 1,
            SourceVersion = 1, Fingerprint = new string('B', 64), Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(foreignJournalKey);
        await db.SaveChangesAsync(ct);
        var foreignJournal = new GlJournal
        {
            CompanyId = company, PeriodId = period.Id, SourceKeyId = foreignJournalKey.Id,
            BusinessDate = new DateOnly(2026, 12, 7), BaseCurrency = "TWD",
            TotalDebit = 100m, TotalCredit = 100m, Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(foreignJournal);
        await db.SaveChangesAsync(ct);
        var foreignSource = new FixedAssetAcquisitionSource
        {
            CompanyId = company + 1, AssetId = asset.Id, SourceId = asset.Id, SourceVersion = 1,
            Fingerprint = new string('B', 64), GlJournalId = foreignJournal.Id,
            Version = 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(foreignSource);
        var foreignFailure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        var foreignSql = Assert.IsType<Microsoft.Data.SqlClient.SqlException>(foreignFailure.InnerException);
        Assert.Equal(547, foreignSql.Number);
        Assert.Contains("fk_fa_acquisition_source_", foreignSql.Message, StringComparison.OrdinalIgnoreCase);
        db.Entry(foreignSource).State = EntityState.Detached;
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(mutationSql, [source.Id], ct));
    }

    [Theory]
    [InlineData("", "ck_fa_acquisition_source_fingerprint")]
    [InlineData("not-a-sha256-digest", "ck_fa_acquisition_source_fingerprint")]
    [InlineData("lowercase", "ck_fa_acquisition_source_fingerprint")]
    [InlineData("wrong-type", "ck_fa_acquisition_source_type")]
    [InlineData("zero-company", "ck_fa_acquisition_source_identity")]
    [InlineData("zero-asset", "ck_fa_acquisition_source_identity")]
    [InlineData("zero-source", "ck_fa_acquisition_source_identity")]
    [InlineData("zero-version", "ck_fa_acquisition_source_identity")]
    [InlineData("zero-journal", "ck_fa_acquisition_source_identity")]
    [InlineData("zero-row-version", "ck_fa_acquisition_source_identity")]
    public async Task AcquisitionSourceRejectsInvalidFingerprintOrType(string invalid, string constraint)
    {
        const long company = 912345680;
        var ct = TestContext.Current.CancellationToken;
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FixedAssetDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(company));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stamp = new DateTime(2026, 12, 7);
        var asset = new FixedAsset
        {
            CompanyId = company, AssetCode = "FA-INVALID-SOURCE", Description = "Machine", AssetClassId = 1,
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
            CompanyId = invalid == "zero-company" ? 0 : company,
            AssetId = invalid == "zero-asset" ? 0 : asset.Id,
            SourceId = invalid == "zero-source" ? 0 : asset.Id,
            SourceVersion = invalid == "zero-version" ? 0 : 1,
            Fingerprint = constraint.Contains("fingerprint", StringComparison.Ordinal) ? invalid : new string('A', 64),
            SourceType = constraint.Contains("type", StringComparison.Ordinal) ? invalid : "FixedAssetAcquisition",
            GlJournalId = invalid == "zero-journal" ? 0 : journal.Id,
            Version = invalid == "zero-row-version" ? 0 : 1, CreatedAt = stamp, CreatedBy = 1
        };
        db.Add(source);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        var sql = Assert.IsType<Microsoft.Data.SqlClient.SqlException>(failure.InnerException);
        Assert.Equal(547, sql.Number);
        Assert.Contains(constraint, sql.Message, StringComparison.OrdinalIgnoreCase);
        db.Entry(source).State = EntityState.Detached;
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0}", company).SingleAsync(ct));
    }
}
