using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Security;
using MyERP.Shared.Errors;
using Moq;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class FiRevenueManifestTests(TestDatabase database)
{
    [Fact]
    public async Task BI_FI_REVENUE_002_EmptySqlCaptureIsDurableAndActorBound()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        var current = new FixedCompany(company);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiRevenueManifestDbModel(), new SalesSourceDbModel(), new GlJournalDbModel()], current);
        var clock = new FixedClock(new DateTime(2026, 12, 2, 16, 0, 0));
        var auth = new FixedAuthorization(new UserCompanyAuthorization(7, company, null, null, false,
            new Dictionary<string, DataScope> { [FinanceRevenueSource.ViewPermission] = DataScope.Company }));
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MyERP.Modules.MasterData.Contracts.CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var reader = new FinanceRevenueSource(db, current, auth, currencies.Object, clock);
        var day = new DateOnly(2026, 12, 2);
        var captured = await reader.CaptureAsync(day, day, token);
        Assert.Equal(0m, captured.Amount);
        Assert.Equal(0, captured.SourceCount);
        Assert.True(captured.ManifestId > 0);
        Assert.Equal(captured, await reader.ReadAsync(captured.ManifestId, day, day, token));
        Assert.Equal(1, await db.Set<FiRevenueManifestRecord>().CountAsync(x => x.Id == captured.ManifestId, token));
        await Assert.ThrowsAsync<ConflictException>(() => reader.ReadAsync(captured.ManifestId,
            day.AddDays(-1), day, token));
        var otherActor = new FinanceRevenueSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(8, company, null, null, false,
                new Dictionary<string, DataScope> { [FinanceRevenueSource.ViewPermission] = DataScope.Company })),
            currencies.Object, clock);
        await Assert.ThrowsAsync<ConflictException>(() => otherActor.ReadAsync(captured.ManifestId, day, day, token));
        var changedScope = new FinanceRevenueSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(7, company, null, null, false,
                new Dictionary<string, DataScope> { [FinanceRevenueSource.ViewPermission] = DataScope.Self })),
            currencies.Object, clock);
        await Assert.ThrowsAsync<ConflictException>(() => changedScope.ReadAsync(captured.ManifestId, day, day, token));
        var revoked = new FinanceRevenueSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(7, company, null, null, false,
                new Dictionary<string, DataScope>())), currencies.Object, clock);
        await Assert.ThrowsAsync<ForbiddenException>(() => revoked.ReadAsync(captured.ManifestId, day, day, token));
        var expired = new FinanceRevenueSource(db, current, auth, currencies.Object,
            new FixedClock(clock.LocalNow.AddMinutes(11)));
        await Assert.ThrowsAsync<ConflictException>(() => expired.ReadAsync(captured.ManifestId, day, day, token));
        var stored = await db.Set<FiRevenueManifestRecord>().AsNoTracking().SingleAsync(x => x.Id == captured.ManifestId, token);
        db.Set<FiRevenueManifestRecord>().Add(new FiRevenueManifestRecord
        {
            CompanyId = company, CreatedBy = 7, CreatedAt = stored.CreatedAt, Version = 1,
            ActorScopeDigest = stored.ActorScopeDigest, FromDate = day, ThroughDate = day,
            BaseCurrency = "CNY", ExpiresAt = stored.ExpiresAt, RowsJson = stored.RowsJson,
            RowsSha256 = new string('0', 64), TotalCount = stored.TotalCount
        });
        await db.SaveChangesAsync(token);
        var corruptId = db.Set<FiRevenueManifestRecord>().Local.Single(x => x.RowsSha256 == new string('0', 64)).Id;
        var integrity = await Assert.ThrowsAsync<ConflictException>(() => reader.ReadAsync(corruptId, day, day, token));
        Assert.Equal("FI.REVENUE.SOURCE_INCOMPLETE", integrity.ErrorCode);
    }

    private sealed class FixedAuthorization(UserCompanyAuthorization? value) : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken token) => Task.FromResult(value);
    }

    [Fact]
    public async Task BI_FI_REVENUE_003_PostedGlWithoutFiSourceFailsClosed()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        var current = new FixedCompany(company);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiRevenueManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(), new GlPeriodDbModel(),
                new GlJournalDbModel()], current);
        var day = new DateOnly(2026, 12, 2);
        var now = new DateTime(2026, 12, 2, 16, 0, 0);
        var period = new GlPeriod { CompanyId = company, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        await db.SaveChangesAsync(token);
        var key = new GlSourceKey { CompanyId = company, SourceModule = "SD", SourceType = "Invoice",
            SourceId = 123, SourceVersion = 1, Fingerprint = "test", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = company, PeriodId = period.Id,
            SourceKeyId = key.Id, BusinessDate = day, BaseCurrency = "CNY", TotalDebit = 100,
            TotalCredit = 100, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MyERP.Modules.MasterData.Contracts.CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var auth = new FixedAuthorization(new UserCompanyAuthorization(7, company, null, null, false,
            new Dictionary<string, DataScope> { [FinanceRevenueSource.ViewPermission] = DataScope.Company }));
        var reader = new FinanceRevenueSource(db, current, auth, currencies.Object, new FixedClock(now));
        var error = await Assert.ThrowsAsync<ConflictException>(() => reader.CaptureAsync(day, day, token));
        Assert.Equal("FI.REVENUE.SOURCE_INCOMPLETE", error.ErrorCode);
        Assert.Equal(0, await db.Set<FiRevenueManifestRecord>().CountAsync(x => x.CompanyId == company, token));

        db.Set<CreditKey>().Add(new CreditKey { CompanyId = company, CustomerId = 44,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        db.Set<SalesSource>().Add(new SalesSource
        {
            CompanyId = company, CustomerId = 44, SourceType = SalesSourceType.Invoice,
            SourceId = 123, SourceVersion = 1, Fingerprint = "test", GlJournalId =
                await db.Set<GlJournal>().Where(x => x.SourceKeyId == key.Id).Select(x => x.Id).SingleAsync(token),
            BusinessDate = day, Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
            NetAmount = 100m, TaxAmount = 5m, GrossAmount = 105m,
            BaseNetAmount = 100m, BaseTaxAmount = 5m, BaseGrossAmount = 105m,
            CreatedAt = now, CreatedBy = 7, Version = 1
        });
        await db.SaveChangesAsync(token);
        var captured = await reader.CaptureAsync(day, day, token);
        Assert.Equal(100m, captured.Amount);
        Assert.Equal(1, captured.SourceCount);
        Assert.Equal(captured, await reader.ReadAsync(captured.ManifestId, day, day, token));
        var creditKey = new GlSourceKey { CompanyId = company, SourceModule = "SD", SourceType = "Return",
            SourceId = 124, SourceVersion = 1, Fingerprint = "credit", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(creditKey);
        await db.SaveChangesAsync(token);
        var creditJournal = new GlJournal { CompanyId = company, PeriodId = period.Id,
            SourceKeyId = creditKey.Id, BusinessDate = day, BaseCurrency = "CNY", TotalDebit = 20m,
            TotalCredit = 20m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().Add(creditJournal);
        await db.SaveChangesAsync(token);
        db.Set<SalesSource>().Add(new SalesSource
        {
            CompanyId = company, CustomerId = 44, SourceType = SalesSourceType.Return,
            SourceId = 124, SourceVersion = 1, Fingerprint = "credit", GlJournalId = creditJournal.Id,
            BusinessDate = day, Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
            NetAmount = 20m, TaxAmount = 0m, GrossAmount = 20m,
            BaseNetAmount = 20m, BaseTaxAmount = 0m, BaseGrossAmount = 20m,
            CreatedAt = now, CreatedBy = 7, Version = 1
        });
        await db.SaveChangesAsync(token);
        Assert.Equal(100m, (await reader.ReadAsync(captured.ManifestId, day, day, token)).Amount);
        var refreshed = await reader.CaptureAsync(day, day, token);
        Assert.Equal(80m, refreshed.Amount);
        Assert.Equal(2, refreshed.SourceCount);
        var prior = await reader.CaptureAsync(day.AddDays(-1), day.AddDays(-1), token);
        Assert.Equal(0m, prior.Amount);
        Assert.Equal(0, prior.SourceCount);
        Assert.NotEqual(refreshed.ManifestId, prior.ManifestId);
    }

    [Fact]
    public async Task BI_FI_REVENUE_001_DurableManifestIsBoundToActorCompanyAndDates()
    {
        var token = TestContext.Current.CancellationToken;
        var company = TestCompanies.Next();
        var current = new FixedCompany(company);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiRevenueManifestDbModel()], current);
        var day = new DateOnly(2026, 12, 2);
        var now = new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.FromHours(8));
        var manifest = new FiRevenueManifestRecord
        {
            CompanyId = company, CreatedBy = 7, CreatedAt = now.DateTime,
            FromDate = day, ThroughDate = day, ExpiresAt = now.AddMinutes(10),
            ActorScopeDigest = new string('a', 64), BaseCurrency = "CNY",
            RowsJson = "[]", RowsSha256 = new string('b', 64), TotalCount = 0
        };
        db.Set<FiRevenueManifestRecord>().Add(manifest);
        await db.SaveChangesAsync(token);
        Assert.True(manifest.Id > 0);
        Assert.Equal(1, await db.Set<FiRevenueManifestRecord>().CountAsync(x =>
            x.Id == manifest.Id && x.CompanyId == company && x.CreatedBy == 7 &&
            x.FromDate == day && x.ThroughDate == day && x.BaseCurrency == "CNY", token));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.ar_revenue_manifest SET total_count = 1 WHERE id = {manifest.Id}", token));
    }
}
