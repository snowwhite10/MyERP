using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using Moq;

namespace MyERP.IntegrationTests.Database;

/// <summary>WU-FI-009a3：供應商對帳單 FI owner（Posted 應付＋付款核銷分配；ADR-260）。</summary>
public sealed class FiSupplierStatementTests(TestDatabase database)
{
    private const long SupplierId = 42;
    private static readonly DateOnly Before = new(2026, 11, 28);
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly Through = new(2026, 12, 31);

    [Fact]
    public async Task FI_STMT_002_014_015_PostedPayableAndPartialAllocationReconcileWithoutUnappliedPayment()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = NewSourceDb(companyId);
        var openingPayable = await AddPayableAsync(db, companyId, SupplierId, 910001, Before, 100m, token);
        var periodPayable = await AddPayableAsync(db, companyId, SupplierId, 910002, new DateOnly(2026, 12, 5), 50m, token);
        // Another supplier and a date after the range must not enter this statement.
        await AddPayableAsync(db, companyId, 43, 910003, new DateOnly(2026, 12, 6), 70m, token);
        await AddPayableAsync(db, companyId, SupplierId, 910004, new DateOnly(2027, 1, 2), 9m, token);
        var payment = await AddPaymentAsync(db, companyId, SupplierId, 920001, new DateOnly(2026, 12, 8), 80m, token);
        // A Posted but still unapplied payment does not change AP.
        await AddPaymentAsync(db, companyId, SupplierId, 920002, new DateOnly(2026, 12, 9), 25m, token);
        var settlement = await AddWriteOffAsync(db, companyId, SupplierId, 930001,
            new DateOnly(2026, 12, 10), payment, [(openingPayable, 30m)], token);
        db.ChangeTracker.Clear();

        var owner = NewOwner(db, companyId);
        var capture = await owner.CaptureAsync(SupplierId, From, Through, token);

        Assert.Equal("CNY", capture.BaseCurrency);
        Assert.Equal(100m, capture.Opening);
        Assert.Equal(50m, capture.Charges);
        Assert.Equal(0m, capture.Credits);
        Assert.Equal(30m, capture.Allocations);
        Assert.Equal(120m, capture.Closing);
        Assert.Equal(2, capture.TotalLines);
        Assert.Collection(capture.Lines,
            line =>
            {
                Assert.Equal(FiStatementMovementKind.Charge, line.Movement.Kind);
                Assert.Equal(periodPayable, line.Movement.LineId);
                Assert.Equal("PUR", line.Movement.SourceModule);
                Assert.Equal(910002, line.Movement.SourceId);
                Assert.Equal(50m, line.SignedAmount);
                Assert.Equal(150m, line.RunningBalance);
            },
            line =>
            {
                Assert.Equal(FiStatementMovementKind.Allocation, line.Movement.Kind);
                Assert.Equal("FI", line.Movement.SourceModule);
                Assert.Equal(930001, line.Movement.SourceId);
                Assert.Equal(settlement.JournalId, line.Movement.JournalId);
                Assert.Equal(-30m, line.SignedAmount);
                Assert.Equal(120m, line.RunningBalance);
            });

        var saved = await owner.ReadAsync(capture.ManifestId, SupplierId, From, Through, 1, 1, token);
        Assert.Equal(120m, saved.Closing);
        Assert.Equal(2, saved.TotalLines);
        Assert.Equal(periodPayable, Assert.Single(saved.Lines).Movement.LineId);
        var manifest = await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.Id == capture.ManifestId, token);
        Assert.Equal(FiStatementPartnerKind.Supplier, manifest.PartnerKind);
    }

    [Fact]
    public async Task FI_STMT_014_DraftOrRolledBackWriteOffContributesNothing()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = NewSourceDb(companyId);
        var payable = await AddPayableAsync(db, companyId, SupplierId, 911001, From, 40m, token);
        var payment = await AddPaymentAsync(db, companyId, SupplierId, 921001, From, 40m, token);
        await using (var tx = await db.Database.BeginTransactionAsync(token))
        {
            await AddWriteOffAsync(db, companyId, SupplierId, 931001, From, payment, [(payable, 40m)], token);
            await tx.RollbackAsync(token);
        }
        db.ChangeTracker.Clear();

        var capture = await NewOwner(db, companyId).CaptureAsync(SupplierId, From, Through, token);

        Assert.Equal(40m, capture.Closing);
        Assert.Equal(0m, capture.Allocations);
        Assert.Equal(FiStatementMovementKind.Charge, Assert.Single(capture.Lines).Movement.Kind);
    }

    [Fact]
    public async Task FI_STMT_010_015_PostedPurchaseGlWithoutFiPayableRejectsWithoutManifest()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = NewSourceDb(companyId);
        await AddPayableAsync(db, companyId, SupplierId, 912001, From, 10m, token);
        // A Posted PUR invoice GL journal with no FI purchase source is incomplete evidence.
        var (period, now) = await PeriodAsync(db, companyId, From, token);
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = "PUR",
            SourceType = "PurchaseInvoice", SourceId = 912002, SourceVersion = 1,
            Fingerprint = "missing-912002", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = companyId, PeriodId = period,
            SourceKeyId = key.Id, BusinessDate = From, BaseCurrency = "CNY", TotalDebit = 5m,
            TotalCredit = 5m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        db.ChangeTracker.Clear();

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            NewOwner(db, companyId).CaptureAsync(SupplierId, From, Through, token));

        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", error.ErrorCode);
        Assert.Equal(0, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
    }

    [Fact]
    public async Task FI_STMT_009_013_CustomerAndSupplierManifestsWithSamePartnerIdAreNotInterchangeable()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = NewSourceDb(companyId);
        await AddPayableAsync(db, companyId, SupplierId, 913001, From, 12m, token);
        db.ChangeTracker.Clear();
        var supplierOwner = NewOwner(db, companyId);
        var customerOwner = NewCustomerOwner(db, companyId);

        var supplierCapture = await supplierOwner.CaptureAsync(SupplierId, From, Through, token);
        var customerCapture = await customerOwner.CaptureAsync(SupplierId, From, Through, token);

        Assert.Equal(12m, supplierCapture.Closing);
        Assert.Equal(0m, customerCapture.Closing);
        var asCustomer = await Assert.ThrowsAsync<ConflictException>(() => customerOwner.ReadAsync(
            supplierCapture.ManifestId, SupplierId, From, Through, 1, 50, token));
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", asCustomer.ErrorCode);
        var asSupplier = await Assert.ThrowsAsync<ConflictException>(() => supplierOwner.ReadAsync(
            customerCapture.ManifestId, SupplierId, From, Through, 1, 50, token));
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", asSupplier.ErrorCode);
        var kinds = await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .Where(x => x.CompanyId == companyId).OrderBy(x => x.Id)
            .Select(x => x.PartnerKind).ToArrayAsync(token);
        Assert.Equal([FiStatementPartnerKind.Supplier, FiStatementPartnerKind.Customer], kinds);
    }

    [Fact]
    public async Task FI_STMT_012_013_SupplierStatementNeedsApPermissionAndVisibleSupplier()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = NewSourceDb(companyId);

        // AR permission alone does not grant the AP statement.
        var arOnly = NewOwner(db, companyId, FiCustomerStatementOwner.ViewPermission, DataScope.Company);
        var denied = await Assert.ThrowsAsync<ForbiddenException>(() =>
            arOnly.CaptureAsync(SupplierId, From, Through, token));
        Assert.Equal("COMMON.PERMISSION.DENIED", denied.ErrorCode);
        var selfScope = NewOwner(db, companyId, FiSupplierStatementOwner.ViewPermission, DataScope.Self);
        await Assert.ThrowsAsync<ForbiddenException>(() => selfScope.CaptureAsync(SupplierId, From, Through, token));

        var missing = await Assert.ThrowsAsync<NotFoundException>(() =>
            NewOwner(db, companyId).CaptureAsync(99, From, Through, token));
        Assert.Equal("FI.STATEMENT.SUPPLIER_NOT_FOUND", missing.ErrorCode);
        var badRange = await Assert.ThrowsAsync<RequestValidationException>(() =>
            NewOwner(db, companyId).CaptureAsync(SupplierId, Through, From, token));
        Assert.Contains("through", badRange.Errors.Keys);
        var badSupplier = await Assert.ThrowsAsync<RequestValidationException>(() =>
            NewOwner(db, companyId).CaptureAsync(0, From, Through, token));
        Assert.Contains("supplierId", badSupplier.Errors.Keys);
        Assert.Equal(0, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
    }

    [Fact]
    public async Task FI_STMT_008_TwoConnectionsKeepSavedSupplierPageAfterBackdatedWriteOff()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        await using var db = NewSourceDb(companyId);
        var payable = await AddPayableAsync(db, companyId, SupplierId, 914001, From, 60m, token);
        var payment = await AddPaymentAsync(db, companyId, SupplierId, 924001, From, 60m, token);
        db.ChangeTracker.Clear();
        var owner = NewOwner(db, companyId);
        var first = await owner.CaptureAsync(SupplierId, From, Through, token);

        // A second connection commits a backdated write-off after the first capture.
        await using (var writer = NewSourceDb(companyId))
            await AddWriteOffAsync(writer, companyId, SupplierId, 934001, From, payment, [(payable, 60m)], token);

        var reread = await owner.ReadAsync(first.ManifestId, SupplierId, From, Through, 1, 50, token);
        Assert.Equal(60m, reread.Closing);
        Assert.Single(reread.Lines);
        var fresh = await owner.CaptureAsync(SupplierId, From, Through, token);
        Assert.Equal(0m, fresh.Closing);
        Assert.Equal(60m, fresh.Allocations);
        Assert.Equal(2, fresh.TotalLines);
    }

    private MyErpDbContext NewSourceDb(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
        [new FiStatementManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
            new CollectionDbModel(), new PurchaseSourceDbModel(), new PurchasePaymentDbModel(),
            new GlPeriodDbModel(), new GlJournalDbModel()],
        new FixedCompany(companyId));

    private static FiSupplierStatementOwner NewOwner(MyErpDbContext db, long companyId,
        string permission = FiSupplierStatementOwner.ViewPermission, DataScope scope = DataScope.Company)
    {
        var auth = new Mock<ICurrentAuthorization>();
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [permission] = scope }));
        var suppliers = new Mock<ISupplierSelectionOptions>();
        suppliers.Setup(x => x.SavedAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<long> ids, CancellationToken _) => ids.Contains(SupplierId)
                ? [new SupplierSelectionOption(SupplierId, "S42", "Supplier 42", false, true)]
                : []);
        return new FiSupplierStatementOwner(db, new FixedCompany(companyId), auth.Object,
            suppliers.Object, Currencies(), new FixedClock(new DateTime(2026, 12, 10, 8, 0, 0)));
    }

    private static FiCustomerStatementOwner NewCustomerOwner(MyErpDbContext db, long companyId)
    {
        var auth = new Mock<ICurrentAuthorization>();
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }));
        var labels = new Mock<ICustomerLabels>();
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel> { [SupplierId] = new(SupplierId, "C42", "Customer 42", true, false) });
        return new FiCustomerStatementOwner(db, new FixedCompany(companyId), auth.Object,
            labels.Object, Currencies(), new FixedClock(new DateTime(2026, 12, 10, 8, 0, 0)));
    }

    private static ICurrencyLookup Currencies()
    {
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        return currencies.Object;
    }

    private static async Task<(long PeriodId, DateTime Now)> PeriodAsync(MyErpDbContext db,
        long companyId, DateOnly day, CancellationToken token)
    {
        var now = day.ToDateTime(new TimeOnly(12, 0));
        var existing = await db.Set<GlPeriod>().Where(x => x.CompanyId == companyId
            && x.StartDate <= day && x.EndDate >= day).Select(x => (long?)x.Id).FirstOrDefaultAsync(token);
        if (existing is { } id) return (id, now);
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        await db.SaveChangesAsync(token);
        return (period.Id, now);
    }

    private static async Task<GlJournal> JournalAsync(MyErpDbContext db, long companyId,
        string module, string type, long sourceId, DateOnly day, decimal amount, CancellationToken token)
    {
        var (period, now) = await PeriodAsync(db, companyId, day, token);
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = module, SourceType = type,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = $"{type}-{sourceId}",
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(token);
        var journal = new GlJournal { CompanyId = companyId, PeriodId = period, SourceKeyId = key.Id,
            BusinessDate = day, BaseCurrency = "CNY", TotalDebit = amount, TotalCredit = amount,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().Add(journal);
        await db.SaveChangesAsync(token);
        return journal;
    }

    /// <summary>Posted PUR invoice source plus its FI payable; returns the payable ID.</summary>
    private static async Task<long> AddPayableAsync(MyErpDbContext db, long companyId, long supplierId,
        long sourceId, DateOnly day, decimal amount, CancellationToken token)
    {
        var journal = await JournalAsync(db, companyId, "PUR", "PurchaseInvoice", sourceId, day, amount, token);
        var now = day.ToDateTime(new TimeOnly(12, 0));
        var source = new PurchaseSource { CompanyId = companyId, SupplierId = supplierId,
            SourceType = PurchaseSourceType.PurchaseInvoice, SourceId = sourceId, SourceVersion = 1,
            Fingerprint = $"PurchaseInvoice-{sourceId}", GlJournalId = journal.Id, BusinessDate = day,
            Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m, NetAmount = amount,
            GrossAmount = amount, BaseNetAmount = amount, BaseGrossAmount = amount,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<PurchaseSource>().Add(source);
        await db.SaveChangesAsync(token);
        var payable = new PostedPayable { CompanyId = companyId, SupplierId = supplierId,
            PurchaseSourceId = source.Id, PostingDate = day, Currency = "CNY", BaseCurrency = "CNY",
            OriginalAmount = amount, OpenAmount = amount, OriginalBaseAmount = amount,
            OpenBaseAmount = amount, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<PostedPayable>().Add(payable);
        await db.SaveChangesAsync(token);
        return payable.Id;
    }

    /// <summary>Posted, fully unapplied purchase payment; returns the payment source ID.</summary>
    private static async Task<long> AddPaymentAsync(MyErpDbContext db, long companyId, long supplierId,
        long sourceId, DateOnly day, decimal amount, CancellationToken token)
    {
        var journal = await JournalAsync(db, companyId, "FI", PurchasePaymentSource.PaymentType,
            sourceId, day, amount, token);
        var payment = new PurchasePaymentSource { CompanyId = companyId, SupplierId = supplierId,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = $"PurchasePayment-{sourceId}",
            GlJournalId = journal.Id, BusinessDate = day, BankAccountId = 1,
            BankReference = $"STMT-AP-{companyId}-{sourceId}", BaseCurrency = "CNY",
            Amount = amount, UnappliedAmount = amount,
            CreatedAt = day.ToDateTime(new TimeOnly(12, 0)), CreatedBy = 7, Version = 1 };
        db.Set<PurchasePaymentSource>().Add(payment);
        await db.SaveChangesAsync(token);
        return payment.Id;
    }

    private static async Task<GlJournalRef> AddWriteOffAsync(MyErpDbContext db, long companyId,
        long supplierId, long sourceId, DateOnly day, long paymentId,
        IReadOnlyList<(long PayableId, decimal Amount)> lines, CancellationToken token)
    {
        var total = lines.Sum(x => x.Amount);
        var journal = await JournalAsync(db, companyId, "FI", PurchasePaymentSettlement.SettlementType,
            sourceId, day, total, token);
        var now = day.ToDateTime(new TimeOnly(12, 0));
        var settlement = new PurchasePaymentSettlement { CompanyId = companyId, SupplierId = supplierId,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = $"PaymentWriteOff-{sourceId}",
            GlJournalId = journal.Id, PaymentId = paymentId, BusinessDate = day, BaseCurrency = "CNY",
            TotalAmount = total, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<PurchasePaymentSettlement>().Add(settlement);
        await db.SaveChangesAsync(token);
        db.Set<PurchasePaymentAllocation>().AddRange(lines.Select(x => new PurchasePaymentAllocation {
            CompanyId = companyId, SettlementId = settlement.Id, PaymentId = paymentId,
            PayableId = x.PayableId, Amount = x.Amount, CreatedAt = now, CreatedBy = 7, Version = 1 }));
        await db.SaveChangesAsync(token);
        return new GlJournalRef(settlement.Id, journal.Id);
    }

    private sealed record GlJournalRef(long SettlementId, long JournalId);
}
