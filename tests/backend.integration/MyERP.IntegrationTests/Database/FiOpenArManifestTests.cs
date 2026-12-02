using Microsoft.EntityFrameworkCore;
using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

public sealed class FiOpenArManifestTests(TestDatabase database)
{
    [Fact]
    public async Task BI_FI_AR_011_PostedGlWithoutArSourceFailsWholeCapture()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var current = new FixedCompany(companyId);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiOpenArManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
                new CollectionDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], current);
        var day = new DateOnly(2026, 12, 2);
        var now = new DateTime(2026, 12, 2, 16, 0, 0);
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        await db.SaveChangesAsync(token);
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = "SD", SourceType = "Invoice",
            SourceId = 101, SourceVersion = 1, Fingerprint = "invoice", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = key.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 100m, TotalCredit = 100m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var auth = new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
            new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Company }));
        var owner = new FinanceOpenArSource(db, current, auth, currencies.Object, new FixedClock(now));
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => owner.CaptureAsync(day, token));
        Assert.Equal("FI.OPEN_AR.SOURCE_INCOMPLETE", error.ErrorCode);
        Assert.Equal(0, await db.Set<FiOpenArManifestRecord>().CountAsync(x => x.CompanyId == companyId, token));
        var narrower = new FinanceOpenArSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Self })),
            currencies.Object, new FixedClock(now));
        await Assert.ThrowsAsync<ForbiddenException>(() => narrower.CaptureAsync(day, token));
    }

    [Fact]
    public async Task BI_FI_AR_010_PostedInvoiceCreditAndSettlementAreDatedAndFrozen()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var current = new FixedCompany(companyId);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiOpenArManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
                new CollectionDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], current);
        var date1 = new DateOnly(2026, 12, 1);
        var date2 = date1.AddDays(1);
        var date3 = date2.AddDays(1);
        var now = new DateTime(2026, 12, 3, 16, 0, 0);
        var period = new GlPeriod { CompanyId = companyId, StartDate = date1, EndDate = date3,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        db.Set<CreditKey>().Add(new CreditKey { CompanyId = companyId, CustomerId = 42,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);

        async Task<GlJournal> Journal(string module, string type, long sourceId, DateOnly date)
        {
            var key = new GlSourceKey { CompanyId = companyId, SourceModule = module, SourceType = type,
                SourceId = sourceId, SourceVersion = 1, Fingerprint = type + sourceId,
                CreatedAt = now, CreatedBy = 7, Version = 1 };
            db.Set<GlSourceKey>().Add(key);
            await db.SaveChangesAsync(token);
            var journal = new GlJournal { CompanyId = companyId, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = date, BaseCurrency = "CNY", TotalDebit = 100m, TotalCredit = 100m,
                CreatedAt = now, CreatedBy = 7, Version = 1 };
            db.Set<GlJournal>().Add(journal);
            await db.SaveChangesAsync(token);
            return journal;
        }

        var invoiceJournal = await Journal("SD", "Invoice", 101, date1);
        var invoice = new SalesSource { CompanyId = companyId, CustomerId = 42,
            SourceType = SalesSourceType.Invoice, SourceId = 101, SourceVersion = 1,
            Fingerprint = "Invoice101", GlJournalId = invoiceJournal.Id, BusinessDate = date1,
            Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
            NetAmount = 100m, TaxAmount = 5m, GrossAmount = 105m,
            BaseNetAmount = 100m, BaseTaxAmount = 5m, BaseGrossAmount = 105m,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        var receivable = new PostedReceivable { CompanyId = companyId, CustomerId = 42,
            SourceType = "Invoice", SourceId = 101, BaseCurrency = "CNY",
            OriginalBaseAmount = 105m, OpenBaseAmount = 105m, PostingDate = date1,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<SalesSource>().Add(invoice);
        db.Set<PostedReceivable>().Add(receivable);
        await db.SaveChangesAsync(token);

        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var auth = new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
            new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Company }));
        var owner = new FinanceOpenArSource(db, current, auth, currencies.Object, new FixedClock(now));
        var invoiceOnly = await owner.CaptureAsync(date1, token);
        Assert.Equal(105m, invoiceOnly.Amount);
        var beforeBackdatedCredit = await owner.CaptureAsync(date3, token);
        Assert.Equal(105m, beforeBackdatedCredit.Amount);

        var creditJournal = await Journal("SD", "Return", 102, date2);
        var credit = new SalesSource { CompanyId = companyId, CustomerId = 42,
            SourceType = SalesSourceType.Return, SourceId = 102, SourceVersion = 1,
            Fingerprint = "Return102", GlJournalId = creditJournal.Id, BusinessDate = date2,
            Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
            NetAmount = 20m, TaxAmount = 1m, GrossAmount = 21m,
            BaseNetAmount = 20m, BaseTaxAmount = 1m, BaseGrossAmount = 21m,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<SalesSource>().Add(credit);
        await db.SaveChangesAsync(token);
        db.Set<CreditAllocation>().Add(new CreditAllocation { CompanyId = companyId,
            CreditSourceId = credit.Id, ReceivableId = receivable.Id, InvoiceLineId = 501,
            Quantity = 1m, NetAmount = 20m, TaxAmount = 1m, GrossAmount = 21m,
            BaseNetAmount = 20m, BaseTaxAmount = 1m, BaseGrossAmount = 21m,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var afterCredit = await owner.CaptureAsync(date2, token);
        Assert.Equal(84m, afterCredit.Amount);
        Assert.Equal(105m, (await owner.ReadAsync(invoiceOnly.ManifestId, date1, token)).Amount);
        Assert.Equal(105m, (await owner.ReadAsync(beforeBackdatedCredit.ManifestId, date3, token)).Amount);
        Assert.Equal(84m, (await owner.CaptureAsync(date3, token)).Amount);

        var receiptJournal = await Journal("FI", "SalesCollection", 103, date2);
        var receipt = new CollectionReceipt { CompanyId = companyId, CustomerId = 42,
            SourceId = 103, SourceVersion = 1, Fingerprint = "SalesCollection103",
            GlJournalId = receiptJournal.Id, BusinessDate = date2, BankAccountId = 1,
            BankReference = "AR-TEST-103", BaseCurrency = "CNY", Amount = 50m,
            UnappliedAmount = 50m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<CollectionReceipt>().Add(receipt);
        await db.SaveChangesAsync(token);
        var settlementJournal = await Journal("FI", "CollectionWriteOff", 104, date3);
        var settlement = new CollectionSettlement { CompanyId = companyId, CustomerId = 42,
            SourceId = 104, SourceVersion = 1, Fingerprint = "CollectionWriteOff104",
            GlJournalId = settlementJournal.Id, ReceiptId = receipt.Id, BusinessDate = date3,
            BaseCurrency = "CNY", TotalAmount = 30m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<CollectionSettlement>().Add(settlement);
        await db.SaveChangesAsync(token);
        db.Set<CollectionAllocation>().Add(new CollectionAllocation { CompanyId = companyId,
            SettlementId = settlement.Id, ReceiptId = receipt.Id, ReceivableId = receivable.Id,
            Amount = 30m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var afterSettlement = await owner.CaptureAsync(date3, token);
        Assert.Equal(54m, afterSettlement.Amount);
        Assert.Equal(2, afterSettlement.AppliedCount);
        Assert.Equal(84m, (await owner.ReadAsync(afterCredit.ManifestId, date2, token)).Amount);
    }

    [Fact]
    public async Task BI_FI_AR_009_EmptySqlCaptureIsDurableAuthorisedAndImmutable()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var current = new FixedCompany(companyId);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiOpenArManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
                new CollectionDbModel(), new GlJournalDbModel()], current);
        var auth = new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
            new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Company }));
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var clock = new FixedClock(new DateTime(2026, 12, 2, 16, 0, 0));
        var owner = new FinanceOpenArSource(db, current, auth, currencies.Object, clock);
        var day = new DateOnly(2026, 12, 2);
        var captured = await owner.CaptureAsync(day, token);
        Assert.Equal(0m, captured.Amount);
        Assert.Equal(0, captured.PrincipalCount);
        Assert.Equal(captured, await owner.ReadAsync(captured.ManifestId, day, token));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.ar_open_manifest SET principal_count = 1 WHERE id = {captured.ManifestId}", token));
        var revoked = new FinanceOpenArSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope>())), currencies.Object, clock);
        await Assert.ThrowsAsync<ForbiddenException>(() => revoked.ReadAsync(captured.ManifestId, day, token));
        var changedActor = new FinanceOpenArSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(8, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Company })),
            currencies.Object, clock);
        await Assert.ThrowsAsync<ConflictException>(() => changedActor.ReadAsync(captured.ManifestId, day, token));
        var changedScope = new FinanceOpenArSource(db, current,
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Self })),
            currencies.Object, clock);
        await Assert.ThrowsAsync<ForbiddenException>(() => changedScope.ReadAsync(captured.ManifestId, day, token));
        await Assert.ThrowsAsync<ConflictException>(() => owner.ReadAsync(captured.ManifestId, day.AddDays(-1), token));
        var expired = new FinanceOpenArSource(db, current, auth, currencies.Object,
            new FixedClock(clock.LocalNow.AddMinutes(11)));
        await Assert.ThrowsAsync<ConflictException>(() => expired.ReadAsync(captured.ManifestId, day, token));
        var stored = await db.Set<FiOpenArManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.Id == captured.ManifestId, token);
        var tampered = new FiOpenArManifestRecord { CompanyId = companyId, CreatedBy = 7,
            CreatedAt = stored.CreatedAt, ActorScopeDigest = stored.ActorScopeDigest,
            AsOfDate = day, BaseCurrency = "CNY", ExpiresAt = stored.ExpiresAt,
            RowsJson = stored.RowsJson, RowsSha256 = new string('0', 64),
            PrincipalCount = 0, AllocationCount = 0 };
        db.Set<FiOpenArManifestRecord>().Add(tampered);
        await db.SaveChangesAsync(token);
        var integrity = await Assert.ThrowsAsync<BusinessRuleException>(() => owner.ReadAsync(tampered.Id, day, token));
        Assert.Equal("FI.OPEN_AR.SOURCE_INCOMPLETE", integrity.ErrorCode);
    }

    private sealed class FixedAuthorization(UserCompanyAuthorization? value) : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken token) => Task.FromResult(value);
    }
}
