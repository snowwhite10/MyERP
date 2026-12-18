using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class FiStatementManifestTests(TestDatabase database)
{
    [Fact]
    public async Task FI_STMT_019_CustomerManifestIsDurableAndCannotBeChanged()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(companyId));
        var captured = new DateTime(2026, 12, 4, 2, 0, 0);
        var row = new FiStatementManifestRecord
        {
            CompanyId = companyId, CreatedAt = captured, CreatedBy = 7,
            PartnerId = 42, FromDate = new DateOnly(2026, 12, 1),
            ThroughDate = new DateOnly(2026, 12, 3), BaseCurrency = "CNY",
            ActorScopeDigest = new string('a', 64), ExpiresAt = new DateTimeOffset(captured, TimeSpan.FromHours(8)).AddMinutes(10),
            RowsJson = "[]", RowsSha256 = new string('b', 64), LineCount = 0
        };
        db.Set<FiStatementManifestRecord>().Add(row);
        await db.SaveChangesAsync(token);
        Assert.True(row.Id > 0);
        Assert.Equal(1, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId && x.PartnerId == 42, token));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.ar_statement_manifest SET line_count = 1 WHERE id = {row.Id}", token));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.ar_statement_manifest WHERE id = {row.Id}", token));
        db.ChangeTracker.Clear();
        db.Set<FiStatementManifestRecord>().Add(new FiStatementManifestRecord
        {
            CompanyId = companyId, CreatedAt = captured, CreatedBy = 7,
            PartnerId = 42, FromDate = new DateOnly(2026, 12, 3),
            ThroughDate = new DateOnly(2026, 12, 1), BaseCurrency = "CNY",
            ActorScopeDigest = new string('a', 64), ExpiresAt = row.ExpiresAt,
            RowsJson = "[]", RowsSha256 = new string('b', 64), LineCount = 0
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(token));
        Assert.Equal(1, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
    }
}
