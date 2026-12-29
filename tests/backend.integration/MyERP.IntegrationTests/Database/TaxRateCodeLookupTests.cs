using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

/// <summary>MD batch tax-rate codes for other modules' saved documents (PUR quotation comparison, PUR-UI-LABELS).</summary>
public sealed class TaxRateCodeLookupTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CodesCurrentCompanyRatesIncludingInactiveCodesAndDeletedRatesButNeverOtherCompanies()
    {
        var company = TestCompanies.Next();
        var other = TestCompanies.Next();
        var active = await SeedAsync(company, "INVAT5", 5m, codeActive: true, rateDeleted: false);
        var inactive = await SeedAsync(company, "INOLD", 3m, codeActive: false, rateDeleted: false);
        var deleted = await SeedAsync(company, "INDEL", 7m, codeActive: true, rateDeleted: true);
        var foreign = await SeedAsync(other, "INFOR", 5m, codeActive: true, rateDeleted: false);

        await using var db = Context(company);
        var codes = await new TaxRateCodeLookup(db).CodesAsync(
            [active.Id, inactive.Id, deleted.Id, foreign.Id, long.MaxValue, active.Id, 0], Ct);

        Assert.Equal(3, codes.Count);
        Assert.Equal(("INVAT5", "INVAT5 name", 5m), (codes[active.Id].Code, codes[active.Id].Name, codes[active.Id].RatePercent));
        Assert.Equal("INOLD", codes[inactive.Id].Code);
        Assert.Equal(("INDEL", 7m), (codes[deleted.Id].Code, codes[deleted.Id].RatePercent));
        Assert.False(codes.ContainsKey(foreign.Id));
        Assert.False(codes.ContainsKey(long.MaxValue));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task EmptyIdsSkipTheQueryAndMissingCompanyIsForbidden()
    {
        await using (var db = Context(TestCompanies.Next()))
            Assert.Empty(await new TaxRateCodeLookup(db).CodesAsync([], Ct));
        var seeded = await SeedAsync(TestCompanies.Next(), "INNONE", 5m, true, false);
        await using var none = Context(null);
        var error = await Assert.ThrowsAsync<ForbiddenException>(() => new TaxRateCodeLookup(none).CodesAsync([seeded.Id], Ct));
        Assert.Equal("COMMON.COMPANY.ACCESS_DENIED", error.ErrorCode);
    }

    private async Task<TaxRate> SeedAsync(long company, string code, decimal percent, bool codeActive, bool rateDeleted)
    {
        await using var db = Context(company);
        var taxCode = new TaxCode { CompanyId = company, Code = code, Name = code + " name", TaxType = "Input", IsActive = codeActive };
        db.Add(taxCode);
        await db.SaveChangesAsync(Ct);
        var rate = new TaxRate
        {
            CompanyId = company, TaxCodeId = taxCode.Id, EffectiveFrom = new DateOnly(2026, 1, 1), RatePercent = percent,
            IsDeleted = rateDeleted
        };
        db.Add(rate);
        await db.SaveChangesAsync(Ct);
        return rate;
    }

    private MyErpDbContext Context(long? company) => new(
        new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
        [new TaxDbModel()], new FixedCompanyOrNone(company));

    private sealed class FixedCompanyOrNone(long? id) : MyERP.Shared.Security.ICurrentCompany
    {
        public long? CompanyId => id;
    }
}
