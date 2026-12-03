using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

public sealed class FiStatementStoreTests(TestDatabase database)
{
    [Fact]
    public async Task FI_STMT_008_TwoConnectionsKeepEarlierSavedSetAfterBackdatedInsert()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var from = new DateOnly(2026, 12, 2);
        var through = from.AddDays(1);
        var capturedAt = new DateTimeOffset(2026, 12, 4, 3, 0, 0, TimeSpan.FromHours(8));
        var first = new FiStatementMovement(101, companyId, 42, "CNY", from.AddDays(-1),
            capturedAt.DateTime.AddDays(-1), 1, FiStatementMovementKind.Charge, 100m,
            true, "SD", 501, 601);
        var second = new FiStatementMovement(102, companyId, 42, "CNY", from,
            capturedAt.DateTime, 2, FiStatementMovementKind.Allocation, 25m,
            true, "FI", 502, 602);

        await using var firstDb = NewDb(companyId);
        await using var secondDb = NewDb(companyId);
        var firstStore = new FiStatementManifestStore(firstDb);
        var secondStore = new FiStatementManifestStore(secondDb);
        var initial = await firstStore.SaveVerifiedAsync(FiStatementManifestCodec.Create(
            companyId, 42, "CNY", from, through, [first], 7, capturedAt,
            new string('a', 64)), token);
        var oldRead = await secondStore.ReadAsync(initial.Id, companyId, 42, 7,
            new string('a', 64), capturedAt, token);
        Assert.Equal(100m, oldRead.Opening);
        Assert.Empty(oldRead.Lines);

        // A second committed capture with a backdated line must not rewrite the earlier set.
        var fresh = await secondStore.SaveVerifiedAsync(FiStatementManifestCodec.Create(
            companyId, 42, "CNY", from, through, [first, second], 7,
            capturedAt.AddSeconds(1), new string('a', 64)), token);
        var oldAgain = await firstStore.ReadAsync(initial.Id, companyId, 42, 7,
            new string('a', 64), capturedAt.AddSeconds(1), token);
        var freshRead = await firstStore.ReadAsync(fresh.Id, companyId, 42, 7,
            new string('a', 64), capturedAt.AddSeconds(1), token);
        Assert.Equal(100m, oldAgain.Opening);
        Assert.Empty(oldAgain.Lines);
        Assert.Equal(75m, freshRead.Closing);
        Assert.Single(freshRead.Lines);
        Assert.Equal(25m, freshRead.Allocations);
        Assert.Equal(2, await firstDb.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 43, 7, new string('a', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId + 1, 42, 7, new string('a', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 42, 8, new string('a', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 42, 7, new string('b', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 42, 7, new string('a', 64), capturedAt.AddMinutes(10), token));

        var corrupted = FiStatementManifestCodec.Create(companyId, 42, "CNY", from,
            through, [first], 7, capturedAt, new string('a', 64));
        corrupted.RowsSha256 = new string('0', 64);
        await Assert.ThrowsAsync<BusinessRuleException>(() => secondStore.SaveVerifiedAsync(
            corrupted, token));
        Assert.Equal(2, await secondDb.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
    }

    private MyErpDbContext NewDb(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
        [new FiStatementManifestDbModel()], new FixedCompany(companyId));
}
