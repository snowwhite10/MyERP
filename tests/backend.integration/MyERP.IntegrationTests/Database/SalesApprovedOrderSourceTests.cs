using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Application;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.IntegrationTests.Database;

/// <summary>BI-KPI-SD-001～004：SD 擁有的已核准銷售訂單數來源（REQ_F4116.5.3），真實 SQL Snapshot 與保存的來源集。</summary>
public sealed class SalesApprovedOrderSourceTests(TestDatabase database)
{
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly Through = new(2026, 12, 31);
    private static readonly DateTime Now = new(2026, 12, 29, 12, 0, 0);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MyErpDbContext Context(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(Now), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new SalesPriceRuleDbModel(), new SalesQuotationDbModel(), new SalesOrderDbModel(), new SalesApprovedOrderManifestDbModel()],
            company);
    }

    private static SalesApprovedOrderSource Owner(MyErpDbContext db, long companyId, DataScope? scope = DataScope.Company,
        long actor = 7, DateTime? now = null, long[]? roles = null) =>
        new(db, new FixedCompany(companyId), new FixedAuthorization(new UserCompanyAuthorization(
            actor, companyId, null, null, false, scope is null ? new Dictionary<string, DataScope>() :
                new Dictionary<string, DataScope> { [SalesApprovedOrderSource.ViewPermission] = scope.Value }, roles)),
            new FixedClock(now ?? Now));

    private static async Task<long> AddOrderAsync(MyErpDbContext db, long companyId, SalesOrderStatus status, DateTime? firstApprovedAt)
    {
        var order = new SalesOrder
        {
            CompanyId = companyId, OwnerUserId = 7, DocumentNo = "SO" + Guid.NewGuid().ToString("N")[..10], CustomerId = 1,
            CustomerCode = "C1", CustomerName = "Customer", BusinessDate = From, CurrencyCode = "MYR", BaseCurrencyCode = "MYR",
            ExchangeRate = 1m, Status = status, FirstApprovedAt = firstApprovedAt, ApprovedAt = firstApprovedAt,
        };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        return order.Id;
    }

    [Fact]
    public async Task BI_KPI_SD_001_CountsDistinctOrdersFirstApprovedInTheIntervalAndKeepsTheSavedSet()
    {
        var company = TestCompanies.Next();
        await using var db = Context(company);
        await AddOrderAsync(db, company, SalesOrderStatus.Approved, new DateTime(2026, 12, 1, 0, 0, 0));
        await AddOrderAsync(db, company, SalesOrderStatus.Approved, new DateTime(2026, 12, 31, 23, 59, 59));
        // 第一次核准在區間前（之後重新核准也不算）、區間後、已取消的訂單不計
        await AddOrderAsync(db, company, SalesOrderStatus.Approved, new DateTime(2026, 11, 30, 23, 59, 59));
        await AddOrderAsync(db, company, SalesOrderStatus.Approved, new DateTime(2027, 1, 1));
        await AddOrderAsync(db, company, SalesOrderStatus.Cancelled, new DateTime(2026, 12, 10));
        await AddOrderAsync(db, company, SalesOrderStatus.Pending, null);
        var other = TestCompanies.Next();
        await AddOrderAsync(db, other, SalesOrderStatus.Approved, new DateTime(2026, 12, 5));

        var first = await Owner(db, company).CaptureAsync(From, Through, Ct);
        Assert.Equal((2, 3), (first.ApprovedCount, first.SourceCount));
        Assert.Equal(new DateTimeOffset(Now, TimeSpan.FromHours(8)).AddMinutes(10), first.ExpiresAt);

        // 之後新核准的訂單不改變已保存的來源集
        await AddOrderAsync(db, company, SalesOrderStatus.Approved, new DateTime(2026, 12, 15));
        await using var fresh = Context(company);
        Assert.Equal(first, await Owner(fresh, company).ReadAsync(first.ManifestId, From, Through, Ct));
        Assert.Equal(3, (await Owner(fresh, company).CaptureAsync(From, Through, Ct)).ApprovedCount);

        var empty = await Owner(fresh, company).CaptureAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), Ct);
        Assert.Equal((0, 0), (empty.ApprovedCount, empty.SourceCount));
    }

    [Fact]
    public async Task BI_KPI_SD_002_ReadRejectsChangedActorScopeIntervalAndExpiry()
    {
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var saved = await Owner(db, company).CaptureAsync(From, Through, Ct);
        foreach (var read in new Func<Task>[]
        {
            () => Owner(db, company, actor: 8).ReadAsync(saved.ManifestId, From, Through, Ct),
            () => Owner(db, company, roles: [99]).ReadAsync(saved.ManifestId, From, Through, Ct),
            () => Owner(db, company).ReadAsync(saved.ManifestId, From, Through.AddDays(-1), Ct),
            () => Owner(db, company, now: Now.AddMinutes(10)).ReadAsync(saved.ManifestId, From, Through, Ct),
            () => Owner(db, company).ReadAsync(long.MaxValue, From, Through, Ct),
            () => Owner(db, company).ReadAsync(0, From, Through, Ct),
        })
        {
            var error = await Assert.ThrowsAsync<ConflictException>(read);
            Assert.Equal("SAL.APPROVED_ORDER_KPI.MANIFEST_INVALID", error.ErrorCode);
        }

        var other = TestCompanies.Next();
        await using var otherDb = Context(other);
        await Assert.ThrowsAsync<ConflictException>(() => Owner(otherDb, other).ReadAsync(saved.ManifestId, From, Through, Ct));
    }

    [Fact]
    public async Task BI_KPI_SD_003_PermissionScopeAndIntervalAreValidatedWithoutSaving()
    {
        var company = TestCompanies.Next();
        await using var db = Context(company);
        await Assert.ThrowsAsync<ForbiddenException>(() => Owner(db, company, scope: null).CaptureAsync(From, Through, Ct));
        await Assert.ThrowsAsync<ForbiddenException>(() => Owner(db, company, scope: DataScope.Self).CaptureAsync(From, Through, Ct));
        foreach (var (from, through) in new[] { (Through, From), (new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 2)), (default(DateOnly), Through) })
            await Assert.ThrowsAsync<RequestValidationException>(() => Owner(db, company).CaptureAsync(from, through, Ct));
        Assert.Equal(366, (await Owner(db, company).CaptureAsync(new DateOnly(2028, 1, 1), new DateOnly(2028, 12, 31), Ct)).Through.DayNumber
            - new DateOnly(2028, 1, 1).DayNumber + 1);
        Assert.Equal(1, await db.Set<SalesApprovedOrderManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
    }

    [Fact]
    public async Task BI_KPI_SD_004_CorruptSavedEvidenceIsIncompleteAndSavedRowsAreImmutable()
    {
        var company = TestCompanies.Next();
        await using var db = Context(company);
        await AddOrderAsync(db, company, SalesOrderStatus.Approved, new DateTime(2026, 12, 2));
        var saved = await Owner(db, company).CaptureAsync(From, Through, Ct);
        var record = await db.Set<SalesApprovedOrderManifestRecord>().AsNoTracking().SingleAsync(x => x.Id == saved.ManifestId, Ct);
        var tampered = record.RowsJson.Replace("\"status\":\"Approved\"", "\"status\":\"Cancelled\"", StringComparison.Ordinal)
            .Replace("\"status\":3", "\"status\":4", StringComparison.Ordinal);
        Assert.NotEqual(record.RowsJson, tampered);
        var corrupt = new SalesApprovedOrderManifestRecord
        {
            CompanyId = company, CreatedBy = 7, CreatedAt = Now, ActorScopeDigest = record.ActorScopeDigest, FromDate = From,
            ThroughDate = Through, ExpiresAt = record.ExpiresAt, RowsJson = tampered, RowsSha256 = record.RowsSha256,
            SourceCount = 1, ApprovedCount = 1,
        };
        db.Add(corrupt);
        await db.SaveChangesAsync(Ct);
        var failure = await Assert.ThrowsAsync<BusinessRuleException>(() => Owner(db, company).ReadAsync(corrupt.Id, From, Through, Ct));
        Assert.Equal("SAL.APPROVED_ORDER_KPI.SOURCE_INCOMPLETE", failure.ErrorCode);

        // 觸發器拒絕修改或刪除保存的來源集
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.sal_approved_order_manifest SET approved_count = 0 WHERE id = {0}", [saved.ManifestId], Ct));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            "DELETE dbo.sal_approved_order_manifest WHERE id = {0}", [saved.ManifestId], Ct));
    }

    private sealed class FixedAuthorization(UserCompanyAuthorization? value) : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(value);
    }
}
