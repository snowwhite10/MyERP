using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

/// <summary>WU-BI-001a15: committed AP as-of evidence, including unapplied-payment exclusion.</summary>
public sealed partial class FiArDetailSourceTests
{
    [Fact]
    public async Task FI_RPT_002_PayableAsOfUsesPostedInvoiceAndOnlyDatedPaymentAllocations()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var payable = await fx.PayableAsync(52, 901, Day1, 100m);
        var allocation = await fx.PaymentAllocationAsync(52, 902, Day2, payable, 35m);

        var before = await fx.Owner().ReadPayablesAsOfAsync(Day1, null, false, token);
        Assert.Equal((100m, 0m, 100m),
            (before.Totals.Original, before.Totals.Settled, before.Totals.Open));
        var after = await fx.Owner().ReadPayablesAsOfAsync(Day3, 52, false, token);
        var row = Assert.Single(after.Rows);
        Assert.Equal(ArApDirection.Payable, row.Direction);
        Assert.Equal(("PUR", "PurchaseInvoice", 901L), (row.SourceModule, row.SourceType, row.SourceId));
        Assert.Equal("S052 Supplier 52", row.PartnerLabel);
        Assert.Equal((100m, 0m, 35m, 65m),
            (row.OriginalBase, row.CreditBase, row.SettlementBase, row.OpenBase));
        Assert.Equal([FiArApDetailSource.AllocationKey(ArApAllocationKind.Settlement, allocation.Id)],
            row.AllocationIds);
        Assert.Equal(0, after.Totals.Credit);
        Assert.Equal(65m, after.Totals.Open);
        Assert.Empty(fx.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task FI_RPT_009_PayablePermissionAndHiddenSupplierAreEnforced()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.PayableAsync(52, 911, Day1, 100m);
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Owner(new Dictionary<string, DataScope>
            { [FiArApDetailSource.ReceivableViewPermission] = DataScope.Company })
            .ReadPayablesAsOfAsync(Day3, null, false, token));
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Owner(new Dictionary<string, DataScope>
            { [FiArApDetailSource.PayableViewPermission] = DataScope.Self })
            .ReadPayablesAsOfAsync(Day3, null, false, token));
        var missing = await Assert.ThrowsAsync<NotFoundException>(() =>
            fx.Owner().ReadPayablesAsOfAsync(Day3, 99, false, token));
        Assert.Equal(FiArApDetailSource.PayablePartnerNotFoundCode, missing.ErrorCode);
    }

    [Fact]
    public async Task FI_RPT_006_PayablePagesAndExportKeepTheSavedAsOfSet()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var firstPayable = await fx.PayableAsync(52, 921, Day1, 100m);
        await fx.PayableAsync(53, 922, Day2, 50m);
        var service = fx.ApReports();
        var first = await service.ReadAsync(new FiApDetailReportQuery(Day3, null, false, 1, null), token);
        Assert.NotNull(first.NextToken);
        Assert.NotNull(first.ExportToken);
        await fx.PaymentAllocationAsync(52, 923, Day2, firstPayable, 20m);
        var second = await service.ReadAsync(new FiApDetailReportQuery(Day3, null, false, 1, first.NextToken), token);
        Assert.Null(second.NextToken);
        Assert.Equal(150m, second.Page.Totals.Open);
        Assert.Equal(new long[] { firstPayable.Id, second.Page.Rows[0].PrincipalId },
            first.Page.Rows.Concat(second.Page.Rows).Select(x => x.PrincipalId));
        var export = await service.ExportAsync(new FiApDetailReportQuery(Day3, null, false, 1,
            first.ExportToken), Headers, token);
        Assert.Equal(2, export.RowCount);
        var fresh = await service.ReadAsync(new FiApDetailReportQuery(Day3, null, false, 2, null), token);
        Assert.Equal(130m, fresh.Page.Totals.Open);
        Assert.Equal(FiReportKind.ApDetail,
            (await fx.Db.Set<FiReportManifestRecord>().AsNoTracking().OrderBy(x => x.Id).FirstAsync(token)).ReportKind);
    }

    [Fact]
    public async Task FI_RPT_004_PayableZeroOpenHistoryAndMissingPostedSource()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var payable = await fx.PayableAsync(52, 931, Day1, 40m);
        await fx.PaymentAllocationAsync(52, 932, Day2, payable, 40m);
        var owner = fx.Owner();
        Assert.Empty((await owner.ReadPayablesAsOfAsync(Day3, null, false, token)).Rows);
        var historical = await owner.ReadPayablesAsOfAsync(Day3, null, true, token);
        Assert.False(Assert.Single(historical.Rows).IsOutstanding);
        Assert.Equal((40m, 40m, 0m),
            (historical.Totals.Original, historical.Totals.Settled, historical.Totals.Open));
        await fx.JournalAsync(PurchaseInvoiceAccountMapStore.PurchaseSourceModule,
            PurchaseInvoiceAccountMapStore.PurchaseInvoiceType, 933, Day2, Now);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            owner.ReadPayablesAsOfAsync(Day3, 52, true, token));
        Assert.Equal(FiArApDetailSource.PayableIncompleteCode, error.ErrorCode);
        Assert.Contains("933", error.Message);
    }

    [Fact]
    public async Task FI_RPT_006_PayableTokenMismatchAndRevokedGrantDoNotReadSavedRows()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.PayableAsync(52, 941, Day1, 10m);
        await fx.PayableAsync(53, 942, Day2, 20m);
        var first = await fx.ApReports().ReadAsync(new FiApDetailReportQuery(Day3, null, false, 1, null), token);
        Assert.NotNull(first.NextToken);
        var mismatch = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.ApReports().ReadAsync(new FiApDetailReportQuery(Day2, null, false, 1, first.NextToken), token));
        Assert.Contains(FiApDetailReportService.TokenField, mismatch.Errors.Keys);
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.ApReports(new Dictionary<string, DataScope>())
            .ReadAsync(new FiApDetailReportQuery(Day3, null, false, 1, first.NextToken), token));
        Assert.Equal(1, await fx.Db.Set<FiReportManifestRecord>().CountAsync(token));
    }

    [Fact]
    public async Task FI_RPT_007_PayableWrongBaseCurrencyFailsWholeReadWithSourceId()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.PayableAsync(52, 951, Day1, 10m, "USD");
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            fx.Owner().ReadPayablesAsOfAsync(Day3, null, false, token));
        Assert.Equal(FiArApDetailSource.PayableIncompleteCode, error.ErrorCode);
        Assert.Contains("951", error.Message);
    }

    private sealed partial class Fixture
    {
        public FiApDetailReportService ApReports(Dictionary<string, DataScope>? permissions = null)
        {
            var auth = new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
                permissions ?? new Dictionary<string, DataScope>
                    { [FiArApDetailSource.PayableViewPermission] = DataScope.Company }, [11]));
            var clock = new FixedClock(Now);
            var source = new FiArApDetailSource(Db, current, auth, currencies.Object, labels.Object, clock,
                suppliers.Object);
            return new FiApDetailReportService(Db, source, current, auth, currencies.Object,
                new TestCursorKey(), clock);
        }

        public async Task<PostedPayable> PayableAsync(long supplierId, long sourceId, DateOnly date,
            decimal amount, string baseCurrency = "CNY")
        {
            var journal = await JournalAsync(PurchaseInvoiceAccountMapStore.PurchaseSourceModule,
                PurchaseInvoiceAccountMapStore.PurchaseInvoiceType, sourceId, date, Now);
            var source = new PurchaseSource { CompanyId = companyId, SupplierId = supplierId,
                SourceType = PurchaseSourceType.PurchaseInvoice, SourceId = sourceId, SourceVersion = 1,
                Fingerprint = PurchaseInvoiceAccountMapStore.PurchaseInvoiceType + sourceId,
                GlJournalId = journal.Id, BusinessDate = date, Currency = baseCurrency, BaseCurrency = baseCurrency,
                ExchangeRate = 1m, NetAmount = amount, GrossAmount = amount,
                BaseNetAmount = amount, BaseGrossAmount = amount, CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<PurchaseSource>().Add(source);
            await Db.SaveChangesAsync();
            var payable = new PostedPayable { CompanyId = companyId, SupplierId = supplierId,
                PurchaseSourceId = source.Id, PostingDate = date, Currency = baseCurrency, BaseCurrency = baseCurrency,
                OriginalAmount = amount, OpenAmount = amount, OriginalBaseAmount = amount, OpenBaseAmount = amount,
                CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<PostedPayable>().Add(payable);
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return payable;
        }

        public async Task<PurchasePaymentAllocation> PaymentAllocationAsync(long supplierId, long sourceId,
            DateOnly date, PostedPayable payable, decimal amount)
        {
            var paymentJournal = await JournalAsync("FI", PurchasePaymentSource.PaymentType,
                sourceId + 10_000, date, Now);
            var payment = new PurchasePaymentSource { CompanyId = companyId, SupplierId = supplierId,
                SourceId = sourceId + 10_000, SourceVersion = 1,
                Fingerprint = PurchasePaymentSource.PaymentType + (sourceId + 10_000),
                GlJournalId = paymentJournal.Id, BusinessDate = date, BankAccountId = 1,
                BankReference = "AP-DETAIL-" + sourceId, BaseCurrency = "CNY", Amount = amount + 5m,
                UnappliedAmount = amount + 5m, CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<PurchasePaymentSource>().Add(payment);
            await Db.SaveChangesAsync();
            var journal = await JournalAsync("FI", PurchasePaymentSettlement.SettlementType,
                sourceId, date, Now);
            var settlement = new PurchasePaymentSettlement { CompanyId = companyId, SupplierId = supplierId,
                SourceId = sourceId, SourceVersion = 1,
                Fingerprint = PurchasePaymentSettlement.SettlementType + sourceId,
                GlJournalId = journal.Id, PaymentId = payment.Id, BusinessDate = date,
                BaseCurrency = "CNY", TotalAmount = amount, CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<PurchasePaymentSettlement>().Add(settlement);
            await Db.SaveChangesAsync();
            var allocation = new PurchasePaymentAllocation { CompanyId = companyId,
                SettlementId = settlement.Id, PaymentId = payment.Id, PayableId = payable.Id,
                Amount = amount, CreatedAt = Now, CreatedBy = 7, Version = 1 };
            Db.Set<PurchasePaymentAllocation>().Add(allocation);
            payment.UnappliedAmount = 5m;
            var currentPayable = await Db.Set<PostedPayable>().SingleAsync(x => x.Id == payable.Id);
            currentPayable.OpenBaseAmount -= amount;
            currentPayable.OpenAmount -= amount;
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
            return allocation;
        }
    }
}
