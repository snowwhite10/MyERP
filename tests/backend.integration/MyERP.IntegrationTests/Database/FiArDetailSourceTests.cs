using Microsoft.EntityFrameworkCore;
using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// WU-BI-001a13 (ADR-270): FI AR detail as-of read over committed SQL evidence (BR-FI-124～128, FI-RPT-001～004).
/// </summary>
public sealed partial class FiArDetailSourceTests(TestDatabase database)
{
    private static readonly DateOnly Day1 = new(2026, 12, 1);
    private static readonly DateOnly Day2 = Day1.AddDays(1);
    private static readonly DateOnly Day3 = Day1.AddDays(2);
    private static readonly DateTime Now = new(2026, 12, 3, 16, 0, 0);

    [Fact]
    public async Task FI_RPT_001_AsOfDetailSubtractsOnlyDatedPostedCreditsAndSettlements()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var invoice = await fx.InvoiceAsync(42, 101, Day1, 105m, "USD", Now.AddMinutes(1));
        var credit = await fx.CreditAsync(42, 102, Day2, invoice.Receivable, 21m);
        var settled = await fx.SettlementAsync(42, 104, Day3, invoice.Receivable, 30m);
        var owner = fx.Owner();

        var day1 = await owner.ReadReceivablesAsOfAsync(Day1, null, false, token);
        var row1 = Assert.Single(day1.Rows);
        Assert.Equal((105m, 0m, 0m, 105m), (row1.OriginalBase, row1.CreditBase, row1.SettlementBase, row1.OpenBase));
        Assert.Empty(row1.AllocationIds);
        // Later-dated FI facts are filtered by the SQL date predicate before the as-of rules see them.
        Assert.Equal(0, day1.ExcludedAllocationCount);

        var day3 = await owner.ReadReceivablesAsOfAsync(Day3, null, false, token);
        var row = Assert.Single(day3.Rows);
        Assert.Equal(ArApDirection.Receivable, row.Direction);
        Assert.Equal(invoice.Receivable.Id, row.PrincipalId);
        Assert.Equal(42, row.PartnerId);
        Assert.Equal("C042 Customer 42", row.PartnerLabel);
        Assert.Equal(("SD", "Invoice", 101L), (row.SourceModule, row.SourceType, row.SourceId));
        Assert.Equal("SD/Invoice/101", row.DocumentReference);
        Assert.Equal(invoice.Journal.Id, row.JournalId);
        Assert.Equal(("CNY", "USD"), (row.BaseCurrency, row.DocumentCurrency));
        Assert.Equal(new DateTimeOffset(Now.AddMinutes(1), TimeSpan.FromHours(8)), row.PostingTime);
        Assert.Equal((105m, 21m, 30m, 54m), (row.OriginalBase, row.CreditBase, row.SettlementBase, row.OpenBase));
        Assert.Equal(new[]
        {
            FiArApDetailSource.AllocationKey(ArApAllocationKind.Credit, credit.Id),
            FiArApDetailSource.AllocationKey(ArApAllocationKind.Settlement, settled.Id)
        }.Order(), row.AllocationIds);
        Assert.Equal((ArApAllocationKind.Settlement, settled.Id),
            FiArApDetailSource.DecodeAllocationKey(FiArApDetailSource.AllocationKey(ArApAllocationKind.Settlement, settled.Id)));
        Assert.Equal(2, row.AllocationCount);
        Assert.True(row.IsOutstanding);
        Assert.Equal(new ArApDetailTotals(105m, 21m, 30m, 54m, 1, 1), day3.Totals);
        Assert.Equal(Day3, day3.AsOf);
        Assert.Equal("CNY", day3.BaseCurrency);
    }

    [Fact]
    public async Task FI_RPT_002_PartnerFilterZeroOpenHistoryOrderAndFullSetTotals()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var late = await fx.InvoiceAsync(42, 201, Day2, 50m, "CNY", Now.AddMinutes(1));
        var early = await fx.InvoiceAsync(43, 202, Day1, 70m, "CNY", Now.AddMinutes(2));
        var sameDayEarlierPost = await fx.InvoiceAsync(42, 203, Day2, 10m, "CNY", Now);
        await fx.SettlementAsync(42, 204, Day2, sameDayEarlierPost.Receivable, 10m);
        var owner = fx.Owner();

        var all = await owner.ReadReceivablesAsOfAsync(Day3, null, true, token);
        Assert.Equal(new[] { early.Receivable.Id, sameDayEarlierPost.Receivable.Id, late.Receivable.Id },
            all.Rows.Select(x => x.PrincipalId));
        Assert.False(all.Rows[1].IsOutstanding);
        Assert.Equal(new ArApDetailTotals(130m, 0m, 10m, 120m, 3, 2), all.Totals);

        var outstanding = await owner.ReadReceivablesAsOfAsync(Day3, null, false, token);
        Assert.Equal(2, outstanding.Rows.Count);
        Assert.Equal(1, outstanding.ExcludedZeroOpenCount);

        var only42 = await owner.ReadReceivablesAsOfAsync(Day3, 42, true, token);
        Assert.All(only42.Rows, x => Assert.Equal(42, x.PartnerId));
        Assert.Equal(new ArApDetailTotals(60m, 0m, 10m, 50m, 2, 1), only42.Totals);
        Assert.Equal(42, only42.PartnerId);
    }

    [Fact]
    public async Task FI_RPT_003_BackdatedPostAppearsOnlyInAFreshRead()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var invoice = await fx.InvoiceAsync(42, 301, Day1, 100m, "CNY", Now);
        var owner = fx.Owner();
        var before = await owner.ReadReceivablesAsOfAsync(Day3, null, false, token);
        await fx.CreditAsync(42, 302, Day2, invoice.Receivable, 40m);
        var after = await owner.ReadReceivablesAsOfAsync(Day3, null, false, token);

        Assert.Equal(100m, before.Totals.Open);
        Assert.Equal(60m, after.Totals.Open);
        Assert.Equal(0, (await owner.ReadReceivablesAsOfAsync(Day1, null, false, token)).Totals.Credit);
        var none = await owner.ReadReceivablesAsOfAsync(Day1.AddDays(-1), null, true, token);
        Assert.Empty(none.Rows);
        Assert.Equal(0, none.ExcludedAfterAsOfCount);
        Assert.Equal(new ArApDetailTotals(0m, 0m, 0m, 0m, 0, 0), none.Totals);
    }

    [Fact]
    public async Task FI_RPT_004_MissingEvidenceFailsWholeReadWithNamedIncomplete()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.InvoiceAsync(42, 401, Day1, 100m, "CNY", Now);
        await fx.JournalAsync("SD", "Invoice", 402, Day1, Now);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            fx.Owner().ReadReceivablesAsOfAsync(Day3, null, false, token));
        Assert.Equal(FiArApDetailSource.IncompleteCode, error.ErrorCode);
        Assert.Contains("402", error.Message);
        // The unmatched journal is dated after this as-of date, so it is outside the requested view.
        var earlier = await fx.Owner().ReadReceivablesAsOfAsync(Day1.AddDays(-1), null, true, token);
        Assert.Empty(earlier.Rows);
    }

    [Theory]
    [InlineData("negativeOpen")]
    [InlineData("creditTotal")]
    [InlineData("unlabelled")]
    public async Task FI_RPT_004_InconsistentCommittedEvidenceIsNamed422WithSourceIds(string variant)
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var customer = variant == "unlabelled" ? 44 : 42;
        var invoice = await fx.InvoiceAsync(customer, 601, Day1, 100m, "CNY", Now);
        if (variant == "negativeOpen")
        {
            await fx.CreditAsync(42, 602, Day2, invoice.Receivable, 60m);
            await fx.SettlementAsync(42, 603, Day2, invoice.Receivable, 50m);
        }
        else if (variant == "creditTotal")
        {
            await fx.CreditAsync(42, 602, Day2, invoice.Receivable, 60m, sourceGross: 61m);
        }

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            fx.Owner().ReadReceivablesAsOfAsync(Day3, null, true, token));
        Assert.Equal(FiArApDetailSource.IncompleteCode, error.ErrorCode);
        Assert.Contains(variant == "creditTotal" ? "602" : "601", error.Message);
        if (variant == "negativeOpen") Assert.Contains("NegativeOpen", error.Message);
        // The earlier as-of view without the offending facts is still complete, except for an unlabelled principal.
        if (variant != "unlabelled")
            Assert.Equal(100m, (await fx.Owner().ReadReceivablesAsOfAsync(Day1, null, true, token)).Totals.Open);
    }

    [Fact]
    public async Task FI_RPT_013_PermissionScopePartnerAndInputAreCheckedBeforeReading()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.InvoiceAsync(42, 501, Day1, 100m, "CNY", Now);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Owner(new Dictionary<string, DataScope>()).ReadReceivablesAsOfAsync(Day1, null, false, token));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Owner(new Dictionary<string, DataScope> { [FiArApDetailSource.ReceivableViewPermission] = DataScope.Self })
                .ReadReceivablesAsOfAsync(Day1, null, false, token));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Owner(new Dictionary<string, DataScope> { [FinanceOpenArSource.ViewPermission] = DataScope.Company })
                .ReadReceivablesAsOfAsync(Day1, null, false, token));
        var hidden = await Assert.ThrowsAsync<NotFoundException>(() =>
            fx.Owner().ReadReceivablesAsOfAsync(Day1, 99, false, token));
        Assert.Equal(FiArApDetailSource.PartnerNotFoundCode, hidden.ErrorCode);
        var badPartner = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Owner().ReadReceivablesAsOfAsync(Day1, 0, false, token));
        Assert.Contains("customerId", badPartner.Errors.Keys);
        var badDate = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Owner().ReadReceivablesAsOfAsync(default, null, false, token));
        Assert.Contains("asOf", badDate.Errors.Keys);
        // Reading is side-effect free: no transaction remains open and nothing is tracked.
        Assert.Null(fx.Db.Database.CurrentTransaction);
        Assert.Empty(fx.Db.ChangeTracker.Entries());
    }

    private sealed partial class Fixture : IAsyncDisposable
    {
        private readonly long companyId;
        private readonly FixedCompany current;
        private GlPeriod period = null!;
        private readonly Mock<ICurrencyLookup> currencies = new();
        private readonly Mock<ICustomerLabels> labels = new();
        private readonly Mock<ISupplierSelectionOptions> suppliers = new();

        private Fixture(TestDatabase database, long companyId)
        {
            this.companyId = companyId;
            current = new FixedCompany(companyId);
            Db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
                    .UseMyErpSqlServer(database.ConnectionString).Options,
                [new CustomerCreditDbModel(), new SalesSourceDbModel(), new CollectionDbModel(),
                    new PurchaseSourceDbModel(), new PurchasePaymentDbModel(), new PurchaseCreditSourceDbModel(),
                    new GlPeriodDbModel(), new GlJournalDbModel(), new FiReportManifestDbModel()], current);
            currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
            labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyCollection<long> ids, CancellationToken _) =>
                    ids.Where(x => x is 42 or 43).ToDictionary(x => x,
                        x => new CustomerLabel(x, $"C{x:000}", $"Customer {x}", true, false)));
            suppliers.Setup(x => x.SavedAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyCollection<long> ids, CancellationToken _) =>
                    ids.Where(x => x is 52 or 53).Select(x =>
                        new SupplierSelectionOption(x, $"S{x:000}", $"Supplier {x}", true, true)).ToArray());
        }

        public MyErpDbContext Db { get; }

        public static async Task<Fixture> CreateAsync(TestDatabase database, CancellationToken token)
        {
            var fx = new Fixture(database, TestCompanies.Next());
            fx.period = new GlPeriod { CompanyId = fx.companyId, StartDate = Day1.AddDays(-1), EndDate = Day3,
                CreatedAt = Now, CreatedBy = 7, Version = 1 };
            fx.Db.Set<GlPeriod>().Add(fx.period);
            foreach (var customerId in new long[] { 42, 43, 44 })
                fx.Db.Set<CreditKey>().Add(new CreditKey { CompanyId = fx.companyId, CustomerId = customerId,
                    CreatedAt = Now, CreatedBy = 7, Version = 1 });
            await fx.Db.SaveChangesAsync(token);
            fx.Db.ChangeTracker.Clear();
            return fx;
        }

        public FiArApDetailSource Owner(Dictionary<string, DataScope>? permissions = null) =>
            new(Db, current, new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
                    permissions ?? new Dictionary<string, DataScope>
                        { [FiArApDetailSource.ReceivableViewPermission] = DataScope.Company,
                          [FiArApDetailSource.PayableViewPermission] = DataScope.Company })),
                currencies.Object, labels.Object, new FixedClock(Now), suppliers.Object);

        public async Task<GlJournal> JournalAsync(string module, string type, long sourceId, DateOnly date,
            DateTime postedAt)
        {
            var key = new GlSourceKey { CompanyId = companyId, SourceModule = module, SourceType = type,
                SourceId = sourceId, SourceVersion = 1, Fingerprint = type + sourceId,
                CreatedAt = postedAt, CreatedBy = 7, Version = 1 };
            Db.Set<GlSourceKey>().Add(key);
            await Db.SaveChangesAsync();
            var journal = new GlJournal { CompanyId = companyId, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = date, BaseCurrency = "CNY", TotalDebit = 100m, TotalCredit = 100m,
                CreatedAt = postedAt, CreatedBy = 7, Version = 1 };
            Db.Set<GlJournal>().Add(journal);
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return journal;
        }

        public async Task<(PostedReceivable Receivable, GlJournal Journal)> InvoiceAsync(long customerId,
            long sourceId, DateOnly date, decimal amount, string documentCurrency, DateTime postedAt)
        {
            var journal = await JournalAsync("SD", "Invoice", sourceId, date, postedAt);
            Db.Set<SalesSource>().Add(new SalesSource { CompanyId = companyId, CustomerId = customerId,
                SourceType = SalesSourceType.Invoice, SourceId = sourceId, SourceVersion = 1,
                Fingerprint = "Invoice" + sourceId, GlJournalId = journal.Id, BusinessDate = date,
                Currency = documentCurrency, BaseCurrency = "CNY", ExchangeRate = 1m,
                NetAmount = amount, TaxAmount = 0m, GrossAmount = amount,
                BaseNetAmount = amount, BaseTaxAmount = 0m, BaseGrossAmount = amount,
                CreatedAt = postedAt, CreatedBy = 7, Version = 1 });
            var receivable = new PostedReceivable { CompanyId = companyId, CustomerId = customerId,
                SourceType = "Invoice", SourceId = sourceId, BaseCurrency = "CNY",
                OriginalBaseAmount = amount, OpenBaseAmount = amount, PostingDate = date,
                CreatedAt = postedAt, CreatedBy = 7, Version = 1 };
            Db.Set<PostedReceivable>().Add(receivable);
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return (receivable, journal);
        }

        public async Task<CreditAllocation> CreditAsync(long customerId, long sourceId, DateOnly date,
            PostedReceivable receivable, decimal amount, decimal? sourceGross = null)
        {
            var journal = await JournalAsync("SD", "Return", sourceId, date, Now);
            var source = new SalesSource { CompanyId = companyId, CustomerId = customerId,
                SourceType = SalesSourceType.Return, SourceId = sourceId, SourceVersion = 1,
                Fingerprint = "Return" + sourceId, GlJournalId = journal.Id, BusinessDate = date,
                Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
                NetAmount = sourceGross ?? amount, TaxAmount = 0m, GrossAmount = sourceGross ?? amount,
                BaseNetAmount = sourceGross ?? amount, BaseTaxAmount = 0m, BaseGrossAmount = sourceGross ?? amount,
                CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<SalesSource>().Add(source);
            await Db.SaveChangesAsync();
            var allocation = new CreditAllocation { CompanyId = companyId, CreditSourceId = source.Id,
                ReceivableId = receivable.Id, InvoiceLineId = 501, Quantity = 1m,
                NetAmount = amount, TaxAmount = 0m, GrossAmount = amount,
                BaseNetAmount = amount, BaseTaxAmount = 0m, BaseGrossAmount = amount,
                CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<CreditAllocation>().Add(allocation);
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return allocation;
        }

        public async Task<CollectionAllocation> SettlementAsync(long customerId, long sourceId, DateOnly date,
            PostedReceivable receivable, decimal amount)
        {
            var receiptJournal = await JournalAsync("FI", "SalesCollection", sourceId + 10_000, date, Now);
            var receipt = new CollectionReceipt { CompanyId = companyId, CustomerId = customerId,
                SourceId = sourceId + 10_000, SourceVersion = 1, Fingerprint = "SalesCollection" + sourceId,
                GlJournalId = receiptJournal.Id, BusinessDate = date, BankAccountId = 1,
                BankReference = "AR-DETAIL-" + sourceId, BaseCurrency = "CNY", Amount = amount,
                UnappliedAmount = amount, CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<CollectionReceipt>().Add(receipt);
            await Db.SaveChangesAsync();
            var journal = await JournalAsync("FI", CollectionSettlement.CollectionWriteOffType, sourceId, date, Now);
            var settlement = new CollectionSettlement { CompanyId = companyId, CustomerId = customerId,
                SourceId = sourceId, SourceVersion = 1, Fingerprint = CollectionSettlement.CollectionWriteOffType + sourceId,
                GlJournalId = journal.Id, ReceiptId = receipt.Id, BusinessDate = date,
                BaseCurrency = "CNY", TotalAmount = amount, CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<CollectionSettlement>().Add(settlement);
            await Db.SaveChangesAsync();
            var allocation = new CollectionAllocation { CompanyId = companyId, SettlementId = settlement.Id,
                ReceiptId = receipt.Id, ReceivableId = receivable.Id, Amount = amount,
                CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<CollectionAllocation>().Add(allocation);
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return allocation;
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private sealed class FixedAuthorization(UserCompanyAuthorization? value) : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken token) => Task.FromResult(value);
    }
}
