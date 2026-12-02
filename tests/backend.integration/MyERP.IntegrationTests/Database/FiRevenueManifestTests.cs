using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class FiRevenueManifestTests(TestDatabase database)
{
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
