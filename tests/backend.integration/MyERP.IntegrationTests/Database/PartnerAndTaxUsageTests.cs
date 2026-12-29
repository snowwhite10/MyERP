using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Modules.Sales.Application;
using MyERP.Modules.Sales.Domain;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// MD-USAGE-005～012 (ADR-309): the SD, PUR and FI implementations of the MD usage contracts keep customers, suppliers,
/// tax codes and tax rates that saved documents refer to from being deleted. Real SQL; each test checks the stored row.
/// </summary>
public sealed class PartnerAndTaxUsageTests(TestDatabase database)
{
    private static readonly DateOnly Day = new(2026, 3, 15);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MyErpDbContext Context(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2026, 12, 30)), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new CustomerDbModel(), new SupplierDbModel(), new PaymentSetupDbModel(), new TaxDbModel(),
                new SalesQuotationDbModel(), new SalesOrderDbModel(), new SalesPriceRuleDbModel(),
                new RequisitionDbModel(), new RfqDbModel(), new QuotationDbModel(), new RfqAwardDbModel(),
                new PurchaseInvoiceSourceDbModel(), new PurchaseInvoiceDraftDbModel(), new PurchaseInvoiceNumberDbModel(),
                new CustomerCreditDbModel(), new CollectionDbModel(), new CollectionReceiptDocumentDbModel(),
                new GlJournalDbModel(), new PurchaseSourceDbModel(), new PurchaseCreditDocumentDbModel(),
                new PurchaseCreditSourceDbModel(), new PurchasePaymentDbModel(), new PurchasePaymentDocumentDbModel()],
            company);
    }

    private static string NewCode(string prefix) => (prefix + Guid.NewGuid().ToString("N")[..10]).ToUpperInvariant();

    private static CustomerService Customers(MyErpDbContext db) =>
        new(db, [new SalesCustomerUsage(db), new FinanceCustomerUsage(db)]);
    private static SupplierService Suppliers(MyErpDbContext db) =>
        new(db, [new PurchasingSupplierUsage(db), new FinanceSupplierUsage(db)]);
    private static TaxCodeService TaxCodes(MyErpDbContext db) =>
        new(db, [new SalesTaxCodeUsage(db, new TaxRateCodeLookup(db)), new PurchasingTaxCodeUsage(db, new TaxRateCodeLookup(db))]);
    private static TaxRateService TaxRates(MyErpDbContext db) =>
        new(db, [new SalesTaxCodeUsage(db, new TaxRateCodeLookup(db)), new PurchasingTaxCodeUsage(db, new TaxRateCodeLookup(db))]);

    private static async Task<long> AddAsync<T>(MyErpDbContext db, T entity) where T : MyERP.Shared.Domain.BusinessEntity
    {
        db.Add(entity);
        await db.SaveChangesAsync(Ct);
        db.ChangeTracker.Clear();
        return entity.Id;
    }

    private static Task<long> CustomerAsync(MyErpDbContext db, long company) => AddAsync(db, new Customer
        { CompanyId = company, Code = NewCode("C"), Name = "Customer", ReviewStatus = PartnerReviewStatus.Approved });
    private static Task<long> SupplierAsync(MyErpDbContext db, long company) => AddAsync(db, new Supplier
        { CompanyId = company, Code = NewCode("S"), Name = "Supplier", ReviewStatus = PartnerReviewStatus.Approved });

    private static SalesQuotation Quotation(long company, long customer, long taxRate = 701)
    {
        var quotation = new SalesQuotation { CompanyId = company, OwnerUserId = 7, DocumentNo = NewCode("Q"), CustomerId = customer,
            CustomerCode = "C", CustomerName = "Customer", BusinessDate = Day, ExpiryDate = Day.AddDays(30),
            CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m };
        quotation.Lines.Add(new SalesQuotationLine { CompanyId = company, LineNo = 1, ItemId = 601, ItemCode = "I", ItemName = "Item",
            Quantity = 1m, UnitPrice = 1m, TaxRateId = taxRate, OriginalNet = 1m, OriginalGross = 1m, BaseNet = 1m, BaseGross = 1m });
        (quotation.OriginalNet, quotation.OriginalGross, quotation.BaseNet, quotation.BaseGross) = (1m, 1m, 1m, 1m);
        return quotation;
    }

    private static SalesOrder Order(long company, long customer, long taxRate = 701)
    {
        var order = new SalesOrder { CompanyId = company, OwnerUserId = 7, DocumentNo = NewCode("O"), CustomerId = customer,
            CustomerCode = "C", CustomerName = "Customer", BusinessDate = Day,
            CurrencyCode = "TWD", BaseCurrencyCode = "TWD", ExchangeRate = 1m };
        order.Lines.Add(new SalesOrderLine { CompanyId = company, LineNo = 1, ItemId = 601, ItemCode = "I", ItemName = "Item",
            Quantity = 1m, UnitPrice = 1m, TaxRateId = taxRate });
        return order;
    }

    private static Rfq NewRfq(long company, long supplier)
    {
        var rfq = new Rfq { CompanyId = company, DocumentNo = NewCode("R"), BusinessDate = Day, ReplyDeadline = Day.AddDays(7), OwnerId = 7 };
        rfq.Lines.Add(new RfqLine { CompanyId = company, LineNo = 1, ItemId = 11, RequiredDate = Day.AddDays(20), Quantity = 1m });
        rfq.Invitations.Add(new RfqInvitation { CompanyId = company, SupplierId = supplier });
        return rfq;
    }

    private static PurchaseOrderSource PurchaseOrder(long company, long supplier) => new()
    {
        CompanyId = company, SupplierId = supplier, DocumentNo = NewCode("P"), BusinessDate = Day, Currency = "TWD",
        BaseCurrencyCode = "TWD", ExchangeRate = 1m, Status = "Draft", OwnerId = 7, BaseNet = 1m, BaseTax = 0m, BaseGross = 1m
    };

    private static async Task AssertCustomerKeptAsync(MyErpDbContext db, long id)
    {
        db.ChangeTracker.Clear();
        var before = await db.Set<Customer>().AsNoTracking().SingleAsync(x => x.Id == id, Ct);
        Assert.Equal("MD.CUSTOMER.IN_USE", (await Assert.ThrowsAsync<ConflictException>(() =>
            Customers(db).DeleteAsync(id, before.Version, Ct))).ErrorCode);
        db.ChangeTracker.Clear();
        var after = await db.Set<Customer>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id, Ct);
        Assert.False(after.IsDeleted);
        Assert.Equal(before.Version, after.Version);
    }

    private static async Task AssertCustomerDeletableAsync(MyErpDbContext db, long id)
    {
        db.ChangeTracker.Clear();
        var version = (await db.Set<Customer>().AsNoTracking().SingleAsync(x => x.Id == id, Ct)).Version;
        await Customers(db).DeleteAsync(id, version, Ct);
        db.ChangeTracker.Clear();
        Assert.True((await db.Set<Customer>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id, Ct)).IsDeleted);
    }

    private static async Task AssertSupplierKeptAsync(MyErpDbContext db, long id)
    {
        db.ChangeTracker.Clear();
        var before = await db.Set<Supplier>().AsNoTracking().SingleAsync(x => x.Id == id, Ct);
        Assert.Equal("MD.SUPPLIER.IN_USE", (await Assert.ThrowsAsync<ConflictException>(() =>
            Suppliers(db).DeleteAsync(id, before.Version, Ct))).ErrorCode);
        db.ChangeTracker.Clear();
        var after = await db.Set<Supplier>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id, Ct);
        Assert.False(after.IsDeleted);
        Assert.Equal(before.Version, after.Version);
    }

    private static async Task AssertSupplierDeletableAsync(MyErpDbContext db, long id)
    {
        db.ChangeTracker.Clear();
        var version = (await db.Set<Supplier>().AsNoTracking().SingleAsync(x => x.Id == id, Ct)).Version;
        await Suppliers(db).DeleteAsync(id, version, Ct);
        db.ChangeTracker.Clear();
        Assert.True((await db.Set<Supplier>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id, Ct)).IsDeleted);
    }

    [Theory]
    [InlineData("quotation")]
    [InlineData("order")]
    [InlineData("priceRule")]
    [InlineData("creditLimit")]
    [InlineData("collection")]
    [InlineData("receivable")]
    public async Task CustomerReferencedBySalesOrFinanceCannotBeDeleted(string source)
    {
        // MD-USAGE-005: one reference of each kind blocks its own customer only; another customer stays deletable.
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var used = await CustomerAsync(db, company);
        var unused = await CustomerAsync(db, company);
        // The FI lock row exists for both customers and is not a reference by itself.
        await AddAsync(db, new CreditKey { CompanyId = company, CustomerId = used });
        await AddAsync(db, new CreditKey { CompanyId = company, CustomerId = unused });
        await (source switch
        {
            "quotation" => AddAsync(db, Quotation(company, used)),
            "order" => AddAsync(db, Order(company, used)),
            "priceRule" => AddAsync(db, new SalesPriceRule { CompanyId = company, ItemId = 601,
                CustomerId = used, CurrencyCode = "TWD", ValidFrom = Day, ValidTo = Day.AddDays(1), UnitPrice = 1m }),
            "creditLimit" => AddAsync(db, new CreditLimit { CompanyId = company, CustomerId = used, BaseCurrency = "TWD",
                EffectiveFrom = Day, EffectiveTo = Day.AddDays(1), Amount = 1m }),
            "collection" => AddAsync(db, new CollectionReceiptDocument { CompanyId = company, DocumentNo = NewCode("CR"), CustomerId = used,
                BusinessDate = Day, Currency = "TWD", Amount = 1m, BankAccountId = 9, BankReference = NewCode("B") }),
            "receivable" => AddAsync(db, new PostedReceivable { CompanyId = company, CustomerId = used, SourceType = "Invoice",
                SourceId = 1, BaseCurrency = "TWD", OriginalBaseAmount = 1m, OpenBaseAmount = 1m, PostingDate = Day }),
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        });

        await AssertCustomerKeptAsync(db, used);
        await AssertCustomerDeletableAsync(db, unused);
    }

    [Fact]
    public async Task DeletedDocumentsAndDeactivatedCreditLimitsDoNotKeepACustomer()
    {
        // MD-USAGE-006: soft-deleted SD documents and history-only credit limits release the customer.
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var customer = await CustomerAsync(db, company);
        await AddAsync(db, new CreditKey { CompanyId = company, CustomerId = customer });
        var quotationId = await AddAsync(db, Quotation(company, customer));
        var orderId = await AddAsync(db, Order(company, customer));
        await AddAsync(db, new CreditLimit { CompanyId = company, CustomerId = customer, BaseCurrency = "TWD",
            EffectiveFrom = Day, EffectiveTo = Day.AddDays(1), Amount = 1m, Status = CreditLimitStatus.Deactivated });
        await AssertCustomerKeptAsync(db, customer);

        var clock = new FixedClock(new DateTime(2026, 12, 30));
        await using (var transaction = await db.Database.BeginTransactionAsync(Ct))
        {
            await new SalesQuotationDraftStore(db, clock).SoftDeleteAsync(quotationId, 1, Ct);
            await transaction.CommitAsync(Ct);
        }
        await AssertCustomerKeptAsync(db, customer);
        await using (var transaction = await db.Database.BeginTransactionAsync(Ct))
        {
            await new SalesOrderDraftStore(db, clock).SoftDeleteAsync(orderId, 1, Ct);
            await transaction.CommitAsync(Ct);
        }
        await AssertCustomerDeletableAsync(db, customer);
    }

    [Theory]
    [InlineData("rfq")]
    [InlineData("order")]
    [InlineData("payment")]
    [InlineData("credit")]
    public async Task SupplierReferencedByPurchasingOrFinanceCannotBeDeleted(string source)
    {
        // MD-USAGE-007
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var used = await SupplierAsync(db, company);
        var unused = await SupplierAsync(db, company);
        await (source switch
        {
            "rfq" => AddAsync(db, NewRfq(company, used)),
            "order" => AddAsync(db, PurchaseOrder(company, used)),
            "payment" => AddAsync(db, new PurchasePaymentDocument { CompanyId = company, DocumentNo = NewCode("PP"), SupplierId = used,
                BusinessDate = Day, Currency = "TWD", Amount = 1m, BankAccountId = 9, BankReference = NewCode("B") }),
            "credit" => AddAsync(db, new PurchaseCreditDocument { CompanyId = company, DocumentNo = NewCode("PC"), SupplierId = used,
                BusinessDate = Day, Currency = "TWD", TotalAmount = 1m }),
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        });

        await AssertSupplierKeptAsync(db, used);
        await AssertSupplierDeletableAsync(db, unused);
    }

    [Fact]
    public async Task DeletedRfqReleasesItsSupplier()
    {
        // MD-USAGE-008
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var supplier = await SupplierAsync(db, company);
        var rfqId = await AddAsync(db, NewRfq(company, supplier));
        await AssertSupplierKeptAsync(db, supplier);
        var rfq = await db.Set<Rfq>().SingleAsync(x => x.Id == rfqId, Ct);
        (rfq.IsDeleted, rfq.DeletedAt) = (true, new DateTime(2026, 12, 30));
        await db.SaveChangesAsync(Ct);
        await AssertSupplierDeletableAsync(db, supplier);
    }

    [Fact]
    public async Task ReferencesOfAnotherCompanyDoNotCount()
    {
        // MD-USAGE-009: IDs are numeric only, so the company filter must scope every usage lookup.
        var company = TestCompanies.Next();
        var other = TestCompanies.Next();
        await using var db = Context(company);
        await using var otherDb = Context(other);
        var customer = await CustomerAsync(db, company);
        var supplier = await SupplierAsync(db, company);
        await AddAsync(otherDb, Quotation(other, customer));
        await AddAsync(otherDb, NewRfq(other, supplier));
        await AddAsync(otherDb, PurchaseOrder(other, supplier));

        await AssertCustomerDeletableAsync(db, customer);
        await AssertSupplierDeletableAsync(db, supplier);
    }

    private static async Task<(TaxCode Code, TaxRate Rate, TaxRate Later)> TaxAsync(MyErpDbContext db)
    {
        var code = await TaxCodes(db).CreateAsync(NewCode("T"), "VAT", "Both", Ct);
        var rate = await TaxRates(db).CreateAsync(code.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30), 5m, Ct);
        var later = await TaxRates(db).CreateAsync(code.Id, new DateOnly(2026, 7, 1), null, 5m, Ct);
        db.ChangeTracker.Clear();
        return (code, rate, later);
    }

    [Theory]
    [InlineData("quotation")]
    [InlineData("order")]
    [InlineData("supplierQuotation")]
    [InlineData("purchaseOrder")]
    [InlineData("undatedPurchaseOrder")]
    public async Task TaxRatePeriodUsedByADocumentCannotBeDeletedOrChanged(string source)
    {
        // MD-USAGE-010: the used period is locked, a period without documents is free, and the code cannot be deleted.
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var (code, rate, later) = await TaxAsync(db);
        if (source == "quotation") await AddAsync(db, Quotation(company, 501, rate.Id));
        else if (source == "order") await AddAsync(db, Order(company, 501, rate.Id));
        else if (source == "supplierQuotation")
        {
            var rfq = NewRfq(company, 101);
            (rfq.Status, rfq.SentAt) = (RfqStatus.Sent, new DateTime(2026, 3, 15));
            await AddAsync(db, rfq);
            var revision = new QuotationRevision { CompanyId = company, RevisionNo = 1, QuoteDate = Day, ValidUntil = Day.AddDays(5) };
            revision.Lines.Add(new QuotationLine { CompanyId = company, RfqLineId = rfq.Lines[0].Id, UnitPrice = 1m,
                CurrencyCode = "TWD", TaxRateId = rate.Id });
            var quotation = new SupplierQuotation { CompanyId = company, RfqId = rfq.Id, SupplierId = 101, CurrentRevisionNo = 1 };
            quotation.Revisions.Add(revision);
            await AddAsync(db, quotation);
        }
        else
        {
            var order = PurchaseOrder(company, 101);
            if (source == "undatedPurchaseOrder") (order.BusinessDate, order.DocumentNo) = (null, null);
            var orderId = await AddAsync(db, order);
            await AddAsync(db, new PurchaseOrderSourceLine { CompanyId = company, PurchaseOrderId = orderId, LineNo = 1, MaterialId = 11,
                Quantity = 1m, UnitPrice = 1m, TaxRateId = rate.Id, ExchangeRate = 1m, BaseNet = 1m, BaseTax = 0m, BaseGross = 1m });
        }

        Assert.Equal("MD.TAX_RATE.IN_USE", (await Assert.ThrowsAsync<ConflictException>(() =>
            TaxRates(db).DeleteAsync(code.Id, rate.Id, rate.Version, Ct))).ErrorCode);
        db.ChangeTracker.Clear();
        Assert.Equal("MD.TAX_RATE.IN_USE", (await Assert.ThrowsAsync<ConflictException>(() => TaxRates(db).UpdateAsync(
            code.Id, rate.Id, rate.EffectiveFrom, rate.EffectiveTo, 6m, rate.Version, Ct))).ErrorCode);
        db.ChangeTracker.Clear();
        Assert.Equal("MD.TAX_CODE.IN_USE", (await Assert.ThrowsAsync<ConflictException>(() =>
            TaxCodes(db).DeleteAsync(code.Id, code.Version, Ct))).ErrorCode);
        db.ChangeTracker.Clear();
        var saved = await db.Set<TaxRate>().AsNoTracking().SingleAsync(x => x.Id == rate.Id, Ct);
        Assert.Equal((5m, rate.Version), (saved.RatePercent, saved.Version));

        if (source == "undatedPurchaseOrder")
            Assert.Equal("MD.TAX_RATE.IN_USE", (await Assert.ThrowsAsync<ConflictException>(() =>
                TaxRates(db).DeleteAsync(code.Id, later.Id, later.Version, Ct))).ErrorCode);
        else
            await TaxRates(db).DeleteAsync(code.Id, later.Id, later.Version, Ct);
    }

    [Fact]
    public async Task OtherTaxCodesAndDeletedDocumentsDoNotLockATaxRate()
    {
        // MD-USAGE-011
        var company = TestCompanies.Next();
        await using var db = Context(company);
        var (used, usedRate, _) = await TaxAsync(db);
        var (free, freeRate, freeLater) = await TaxAsync(db);
        var quotationId = await AddAsync(db, Quotation(company, 501, usedRate.Id));

        await TaxRates(db).DeleteAsync(free.Id, freeRate.Id, freeRate.Version, Ct);
        await TaxRates(db).DeleteAsync(free.Id, freeLater.Id, freeLater.Version, Ct);
        await TaxCodes(db).DeleteAsync(free.Id, free.Version, Ct);
        db.ChangeTracker.Clear();
        Assert.True((await db.Set<TaxCode>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == free.Id, Ct)).IsDeleted);

        await using (var transaction = await db.Database.BeginTransactionAsync(Ct))
        {
            await new SalesQuotationDraftStore(db, new FixedClock(new DateTime(2026, 12, 30))).SoftDeleteAsync(quotationId, 1, Ct);
            await transaction.CommitAsync(Ct);
        }
        db.ChangeTracker.Clear();
        await TaxRates(db).DeleteAsync(used.Id, usedRate.Id, usedRate.Version, Ct);
    }
}
