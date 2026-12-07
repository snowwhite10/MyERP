using Microsoft.EntityFrameworkCore;
using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

public sealed class FixedAssetDraftServiceTests(TestDatabase database)
{
    [Fact]
    public async Task DraftCreateEditAndRejectedInputsNeverPostGl()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var current = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2026, 12, 8)), new FixedUser(7), current);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new FixedAssetDbModel(), new GlJournalDbModel()], current);
        var auth = new Mock<ICurrentAuthorization>();
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope>
                {
                    [FixedAssetDraftService.CreatePermission] = DataScope.Company,
                    [FixedAssetDraftService.EditPermission] = DataScope.Company,
                    [FixedAssetDraftService.ViewPermission] = DataScope.Company
                }));
        var mdClass = new Mock<IAssetClassLookup>();
        var active = true;
        mdClass.Setup(x => x.FindByIdAsync(17, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AssetClassInfo(17, companyId, 1, "PLANT", "Plant", active));
        var currency = new Mock<ICurrencyLookup>();
        currency.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CurrencyInfo("TWD", "Taiwan dollar", null, 2, true, true));
        var service = new FixedAssetDraftService(db, current, auth.Object, mdClass.Object, currency.Object);
        var input = new FixedAssetDraftRequest("fa-test", "Machine", 17,
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), 1000m, 100m, 12, "PO-1");
        var glBefore = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal").SingleAsync(token);
        var created = await service.CreateAsync(input, token);
        Assert.Equal("FA-TEST", created.AssetCode);
        Assert.Equal("TWD", created.Currency);
        Assert.Equal("Draft", created.Status.ToString());
        Assert.Equal(glBefore, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal").SingleAsync(token));
        var invalidId = await Assert.ThrowsAsync<RequestValidationException>(() => service.GetAsync(0, token));
        Assert.Contains("id", invalidId.Errors.Keys);
        active = false;
        var invalid = await Assert.ThrowsAsync<RequestValidationException>(() =>
            service.CreateAsync(input with { AssetCode = "FA-OTHER" }, token));
        Assert.Contains("assetClassId", invalid.Errors.Keys);
        active = true;
        var updated = await service.ReplaceAsync(created.Id, created.Version, input with { Description = "New machine" }, token);
        Assert.Equal("New machine", updated.Description);
        await Assert.ThrowsAsync<ConflictException>(() => service.ReplaceAsync(created.Id, created.Version, input, token));
        var duplicate = await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(input, token));
        Assert.Equal(FixedAssetDraftService.DuplicateCode, duplicate.ErrorCode);
        Assert.Equal(1, await db.Set<MyERP.Modules.Finance.Domain.FixedAsset>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
        Assert.Equal(glBefore, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal").SingleAsync(token));
        foreach (var status in new[] { "Pending", "Posted" })
        {
            db.ChangeTracker.Clear();
            await db.Database.ExecuteSqlRawAsync("UPDATE dbo.fa_asset SET status = {0} WHERE id = {1}", [status, created.Id], token);
            var blocked = await Assert.ThrowsAsync<BusinessRuleException>(() =>
                service.ReplaceAsync(created.Id, updated.Version, input, token));
            Assert.Equal(FixedAssetDraftService.InvalidStatusCode, blocked.ErrorCode);
        }
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.fa_asset SET status = 'Draft', is_deleted = 1, deleted_at = {0} WHERE id = {1}",
            [new DateTime(2026, 12, 8), created.Id], token);
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(created.Id, token));
        await Assert.ThrowsAsync<NotFoundException>(() => service.ReplaceAsync(created.Id, updated.Version, input, token));
        Assert.Equal(glBefore, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal").SingleAsync(token));
        await db.Database.ExecuteSqlRawAsync("DELETE FROM dbo.fa_asset WHERE id = {0}", [created.Id], token);
    }
}
