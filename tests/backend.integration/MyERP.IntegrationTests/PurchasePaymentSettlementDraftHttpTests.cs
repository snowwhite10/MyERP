using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Modules.System.Domain;
using MyERP.Modules.System.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

/// <summary>WU-FI-006a3 real HTTP/SQL: purchase payment write-off Draft (FI-AP-SETTLE-DRAFT-001～008).</summary>
public sealed partial class PurchasePaymentSettlementDraftHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Root = "/api/v1/ap/payment-settlements";
    private static readonly string[] All =
        ["AP.SETTLEMENT.VIEW", "AP.SETTLEMENT.CREATE", "AP.SETTLEMENT.EDIT", "AP.SETTLEMENT.DELETE"];
    private static readonly string Password = "T!9" + Guid.NewGuid().ToString("N") + "a";
    private static readonly DateOnly Nov10 = new(2026, 11, 10);
    private static readonly DateOnly Nov20 = new(2026, 11, 20);
    private static readonly DateOnly Nov30 = new(2026, 11, 30);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly List<HttpClient> clients = [];
    private ApiFactory factory = null!;
    private long nextSourceId = Random.Shared.NextInt64(10_000_000, 90_000_000);

    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients) client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_001_CreateReadReplaceDeleteWithoutBalanceChanges()
    {
        var f = await SetupAsync();
        var (paymentId, paymentNo) = await AddPaymentAsync(f, f.Supplier, Nov10, 300m);
        var high = await AddPayableAsync(f, f.Supplier, Nov10, 200m);
        var low = await AddPayableAsync(f, f.Supplier, Nov10, 150m);
        var writer = await LoginAsync(f.Company, All);
        var before = await SnapshotAsync(f.Company);

        using var create = await writer.PostAsJsonAsync(Root, new
        {
            paymentId, businessDate = "2026-11-25", remark = "  first  ",
            lines = new object[] { new { payableId = low, amount = "30" }, new { payableId = high, amount = "120.5000" } },
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = created.GetProperty("id").GetInt64();
        Assert.Equal("PS2026110001", created.GetProperty("documentNo").GetString());
        Assert.Equal(f.Supplier, created.GetProperty("supplierId").GetInt64());
        Assert.Equal("S1", created.GetProperty("supplierCode").GetString());
        Assert.Equal("TWD", created.GetProperty("currency").GetString());
        Assert.Equal(paymentNo, created.GetProperty("paymentDocumentNo").GetString());
        Assert.Equal(300m, created.GetProperty("paymentUnappliedAmount").GetDecimal());
        Assert.Equal(150.5m, created.GetProperty("totalAmount").GetDecimal());
        Assert.Equal("first", created.GetProperty("remark").GetString());
        Assert.Equal("Draft", created.GetProperty("status").GetString());
        Assert.Equal(1, created.GetProperty("version").GetInt32());
        var lines = created.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal([Math.Min(low, high), Math.Max(low, high)], lines.Select(x => x.GetProperty("payableId").GetInt64()));
        Assert.Equal([1, 2], lines.Select(x => x.GetProperty("lineNo").GetInt32()));

        using var read = await writer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        using var replace = await writer.PutAsJsonAsync($"{Root}/{id}", new
        {
            version = 1, paymentId, businessDate = "2026-11-30", remark = (string?)null,
            lines = new object[] { new { payableId = high, amount = "200" }, new { payableId = low, amount = "100" } },
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, replace.StatusCode);
        var replaced = await replace.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, replaced.GetProperty("version").GetInt32());
        Assert.Equal(300m, replaced.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("remark").ValueKind);
        Assert.Equal(2, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement_doc_line WHERE company_id = {0} AND settlement_doc_id = {1}",
            f.Company, id));

        using var delete = await writer.DeleteAsync($"{Root}/{id}?version=2", Ct);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var hidden = await writer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement_doc WHERE company_id = {0} AND id = {1} " +
            "AND is_deleted = 1 AND document_no = 'PS2026110001'", f.Company, id));
        Assert.Equal(2, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement_doc_line WHERE company_id = {0} AND settlement_doc_id = {1}",
            f.Company, id));
        Assert.Equal(before, await SnapshotAsync(f.Company));
        Assert.Equal(["CREATE", "UPDATE", "DELETE"], await AuditActionsAsync(f.Company, id));
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_002_InvalidShapeReturnsNamedFieldsWithoutRows()
    {
        var f = await SetupAsync();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 100m);
        var payable = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, All);
        foreach (var (body, field) in new (object Body, string Field)[]
                 {
                     (new { paymentId, businessDate = "2026-11-25", lines = Array.Empty<object>() }, "lines"),
                     (new { paymentId = 0, businessDate = "2026-11-25", lines = new[] { new { payableId = payable, amount = "1" } } }, "paymentId"),
                     (new { paymentId, businessDate = "2026-11-25", lines = new[] { new { payableId = payable, amount = "1" }, new { payableId = payable, amount = "1" } } }, "lines[1].payableId"),
                     (new { paymentId, businessDate = "2026-11-25", lines = new[] { new { payableId = payable, amount = "0.00001" } } }, "lines[0].amount"),
                     (new { paymentId, businessDate = "2026-11-25", lines = new[] { new { payableId = payable, amount = "0" } } }, "lines[0].amount"),
                     (new { paymentId, businessDate = "2026-11-25", remark = new string('r', 501), lines = new[] { new { payableId = payable, amount = "1" } } }, "remark"),
                 })
        {
            using var response = await writer.PostAsJsonAsync(Root, body, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), field);
        }
        Assert.Equal(0, await DocumentCountAsync(f.Company));
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_003_PaymentMustBePostedSameCompanyEarlierAndSufficient()
    {
        var f = await SetupAsync();
        var other = await SetupAsync();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov20, 100m);
        var (foreignPayment, _) = await AddPaymentAsync(other, other.Supplier, Nov10, 100m);
        var draftPayment = await AddDraftPaymentAsync(f);
        var payable = await AddPayableAsync(f, f.Supplier, Nov10, 500m);
        var writer = await LoginAsync(f.Company, All);
        foreach (var (pay, date, amount, code) in new[]
                 {
                     (draftPayment, "2026-11-25", "1", PurchasePaymentSettlementErrors.PaymentNotPosted),
                     (foreignPayment, "2026-11-25", "1", PurchasePaymentSettlementErrors.PaymentNotPosted),
                     (paymentId, "2026-11-19", "1", PurchasePaymentSettlementErrors.PaymentMismatch),
                     (paymentId, "2026-11-25", "100.0001", PurchasePaymentSettlementErrors.PaymentInsufficient),
                 })
        {
            using var response = await writer.PostAsJsonAsync(Root, new
            {
                paymentId = pay, businessDate = date, lines = new[] { new { payableId = payable, amount } },
            }, Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains(code, await response.Content.ReadAsStringAsync(Ct));
        }
        Assert.Equal(0, await DocumentCountAsync(f.Company));

        using var exact = await writer.PostAsJsonAsync(Root, new
        {
            paymentId, businessDate = "2026-11-20", lines = new[] { new { payableId = payable, amount = "100" } },
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, exact.StatusCode);
        Assert.Equal("PS2026110001",
            (await exact.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("documentNo").GetString());
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_004_EveryBadLineIsNamedAndNothingIsSaved()
    {
        var f = await SetupAsync();
        var other = await SetupAsync();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 1000m);
        var valid = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var otherSupplier = await AddPayableAsync(f, f.Supplier2, Nov10, 100m);
        var later = await AddPayableAsync(f, f.Supplier, Nov30, 100m);
        var small = await AddPayableAsync(f, f.Supplier, Nov10, 10m);
        var foreign = await AddPayableAsync(other, other.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, All);
        var before = await SnapshotAsync(f.Company);

        using var response = await writer.PostAsJsonAsync(Root, new
        {
            paymentId, businessDate = "2026-11-25",
            lines = new object[]
            {
                new { payableId = foreign, amount = "1" }, new { payableId = small, amount = "10.0001" },
                new { payableId = later, amount = "1" }, new { payableId = otherSupplier, amount = "1" },
                new { payableId = valid, amount = "100" },
            },
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Contains(PurchasePaymentSettlementErrors.AllocationInvalid, problem.ToString());
        var expected = new Dictionary<long, string>
        {
            [foreign] = PurchasePaymentSettlementLineReasons.PayableNotFound,
            [small] = PurchasePaymentSettlementLineReasons.ExceedsOpen,
            [later] = PurchasePaymentSettlementLineReasons.PayableAfterSettlement,
            [otherSupplier] = PurchasePaymentSettlementLineReasons.PayableMismatch,
        };
        var ordered = new[] { foreign, small, later, otherSupplier, valid }.Order().ToArray();
        var lineErrors = problem.GetProperty("lineErrors").EnumerateArray().ToArray();
        Assert.Equal(4, lineErrors.Length);
        foreach (var error in lineErrors)
        {
            var payableId = error.GetProperty("payableId").GetInt64();
            Assert.Equal(expected[payableId], error.GetProperty("reason").GetString());
            Assert.Equal(Array.IndexOf(ordered, payableId) + 1, error.GetProperty("line").GetInt32());
        }
        Assert.Equal(0, await DocumentCountAsync(f.Company));
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement_doc_line WHERE company_id = {0}", f.Company));
        Assert.Equal(before, await SnapshotAsync(f.Company));
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_005_PermissionsScopeAndStates()
    {
        var f = await SetupAsync();
        var other = await SetupAsync();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 100m);
        var payable = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, All);
        var viewer = await LoginAsync(f.Company, ["AP.SETTLEMENT.VIEW"]);
        var paymentOnly = await LoginAsync(f.Company,
            ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE", "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE"]);
        var outsider = await LoginAsync(other.Company, All);
        var body = new { paymentId, businessDate = "2026-11-25", lines = new[] { new { payableId = payable, amount = "40" } } };

        using (var anonymous = await factory.CreateClient().PostAsJsonAsync(Root, body, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using (var denied = await viewer.PostAsJsonAsync(Root, body, Ct))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var denied = await paymentOnly.PostAsJsonAsync(Root, body, Ct))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var created = await writer.PostAsJsonAsync(Root, body, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using (var read = await viewer.GetAsync($"{Root}/{id}", Ct)) Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using (var denied = await paymentOnly.GetAsync($"{Root}/{id}", Ct))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var foreignRead = await outsider.GetAsync($"{Root}/{id}", Ct))
            Assert.Equal(HttpStatusCode.NotFound, foreignRead.StatusCode);
        using (var foreignEdit = await outsider.PutAsJsonAsync($"{Root}/{id}", Update(1, body.paymentId, payable, "41"), Ct))
            Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);
        using (var foreignDelete = await outsider.DeleteAsync($"{Root}/{id}?version=1", Ct))
            Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);
        using (var stale = await writer.PutAsJsonAsync($"{Root}/{id}", Update(0, paymentId, payable, "41"), Ct))
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        await SetStatusAsync(f.Company, id, "Rejected");
        using (var reopened = await writer.PutAsJsonAsync($"{Root}/{id}", Update(1, paymentId, payable, "45"), Ct))
        {
            Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
            var saved = await reopened.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal("Draft", saved.GetProperty("status").GetString());
            Assert.Equal(2, saved.GetProperty("version").GetInt32());
        }
        foreach (var status in new[] { "Pending", "Approved", "Posted" })
        {
            await SetStatusAsync(f.Company, id, status);
            using var edit = await writer.PutAsJsonAsync($"{Root}/{id}", Update(2, paymentId, payable, "50"), Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, edit.StatusCode);
            Assert.Contains(PurchasePaymentSettlementErrors.InvalidStatus, await edit.Content.ReadAsStringAsync(Ct));
            using var delete = await writer.DeleteAsync($"{Root}/{id}?version=2", Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, delete.StatusCode);
            using var still = await viewer.GetAsync($"{Root}/{id}", Ct);
            Assert.Equal(45m, (await still.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalAmount").GetDecimal());
        }
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_006_ConcurrentEditsKeepOneWinnerAndSeparateDraftsDoNotReserve()
    {
        var f = await SetupAsync();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 100m);
        var payable = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, All);
        var body = new { paymentId, businessDate = "2026-11-25", lines = new[] { new { payableId = payable, amount = "100" } } };
        using var first = await writer.PostAsJsonAsync(Root, body, Ct);
        using var second = await writer.PostAsJsonAsync(Root, body, Ct);
        // Drafts do not reserve balance (BR-FI-043); final approval re-checks under locks.
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var id = (await first.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();

        var responses = await Task.WhenAll(
            writer.PutAsJsonAsync($"{Root}/{id}", Update(1, paymentId, payable, "60"), Ct),
            writer.PutAsJsonAsync($"{Root}/{id}", Update(1, paymentId, payable, "70"), Ct));
        try
        {
            Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement_doc_line WHERE company_id = {0} AND settlement_doc_id = {1}",
            f.Company, id));
        Assert.Equal(2, await ScalarAsync(
            "SELECT version AS [Value] FROM dbo.ap_payment_settlement_doc WHERE company_id = {0} AND id = {1}", f.Company, id));
    }

    [Fact]
    public async Task FI_AP_SETTLE_DRAFT_007_DetailLinesCarryPayablePostingDateAndPurchaseInvoice()
    {
        var f = await SetupAsync();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 300m);
        var early = await AddPayableWithInvoiceAsync(f, f.Supplier, Nov10, 200m);
        var late = await AddPayableWithInvoiceAsync(f, f.Supplier, Nov20, 150m);
        var writer = await LoginAsync(f.Company, All);

        using var create = await writer.PostAsJsonAsync(Root, new
        {
            paymentId, businessDate = "2026-11-25", remark = (string?)null,
            lines = new object[] { new { payableId = late.PayableId, amount = "50" },
                new { payableId = early.PayableId, amount = "80" } },
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();

        using var read = await writer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var lines = (await read.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("lines").EnumerateArray()
            .ToDictionary(x => x.GetProperty("payableId").GetInt64());
        Assert.Equal("2026-11-10", lines[early.PayableId].GetProperty("postingDate").GetString());
        Assert.Equal(early.InvoiceId, lines[early.PayableId].GetProperty("purchaseInvoiceId").GetInt64());
        Assert.Equal("2026-11-20", lines[late.PayableId].GetProperty("postingDate").GetString());
        Assert.Equal(late.InvoiceId, lines[late.PayableId].GetProperty("purchaseInvoiceId").GetInt64());
    }

    private static object Update(int version, long paymentId, long payableId, string amount) => new
    {
        version, paymentId, businessDate = "2026-11-25", remark = (string?)null,
        lines = new[] { new { payableId, amount } },
    };

    private sealed record Fixture(long Company, long Supplier, long Supplier2, long Bank, long Period);

    private async Task<Fixture> SetupAsync()
    {
        long companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
            companyId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
                "PS" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "Payment write-off HTTP", Ct)).Id;
        await using var db = CreateCompanyContext(companyId);
        var currency = new Currency { CompanyId = companyId, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 4,
            IsBase = true };
        db.Add(currency);
        // 幣別與期間分開提交：過帳以 serializable 先讀幣別再讀期間，同一交易反序寫入會令並行測試死結。
        await db.SaveChangesAsync(Ct);
        db.Add(new NumberRule { CompanyId = companyId, DocumentType = "AP.SETTLEMENT", Name = "Payment write-off",
            Prefix = "PS", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
            ResetPeriod = NumberResetPeriod.Monthly });
        var period = new GlPeriod { CompanyId = companyId, StartDate = new DateOnly(2026, 11, 1), EndDate = Nov30 };
        db.Add(period);
        await db.SaveChangesAsync(Ct);
        var bank = new FundAccount { CompanyId = companyId, Code = "BANK1", Name = "Bank", CurrencyId = currency.Id,
            FundType = "Bank", BankName = "Bank", BankAccountNo = "123" };
        var supplier = new Supplier { CompanyId = companyId, Code = "S1", Name = "Supplier",
            ReviewStatus = PartnerReviewStatus.Approved };
        var supplier2 = new Supplier { CompanyId = companyId, Code = "S2", Name = "Supplier 2",
            ReviewStatus = PartnerReviewStatus.Approved };
        db.AddRange(bank, supplier, supplier2);
        await db.SaveChangesAsync(Ct);
        return new(companyId, supplier.Id, supplier2.Id, bank.Id, period.Id);
    }

    private static async Task<long> AddJournalAsync(MyErpDbContext db, Fixture f, string module, string type, long sourceId,
        DateOnly date, decimal amount)
    {
        var key = new GlSourceKey { CompanyId = f.Company, SourceModule = module, SourceType = type,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = $"test-{type}-{sourceId}" };
        db.Add(key);
        await db.SaveChangesAsync(Ct);
        var journal = new GlJournal { CompanyId = f.Company, PeriodId = f.Period, SourceKeyId = key.Id,
            BusinessDate = date, BaseCurrency = "TWD", TotalDebit = amount, TotalCredit = amount };
        db.Add(journal);
        await db.SaveChangesAsync(Ct);
        return journal.Id;
    }

    /// <summary>Posted payment: a Posted FI payment document plus its permanent source (source_id = document ID).</summary>
    private async Task<(long Id, string DocumentNo)> AddPaymentAsync(Fixture f, long supplierId, DateOnly date,
        decimal amount)
    {
        await using var db = CreateCompanyContext(f.Company);
        var reference = "WD-" + Interlocked.Increment(ref nextSourceId).ToString(CultureInfo.InvariantCulture);
        var document = new PurchasePaymentDocument { CompanyId = f.Company, DocumentNo = "PY-" + reference,
            SupplierId = supplierId, BusinessDate = date, Currency = "TWD", Amount = amount,
            BankAccountId = f.Bank, BankReference = reference, Status = PurchasePaymentDocumentStatus.Posted };
        db.Add(document);
        await db.SaveChangesAsync(Ct);
        var journalId = await AddJournalAsync(db, f, "AP", "PurchasePayment", document.Id, date, amount);
        db.Add(new PurchasePaymentSource { CompanyId = f.Company, SupplierId = supplierId, SourceId = document.Id,
            SourceVersion = 1, Fingerprint = "test-payment", GlJournalId = journalId, BusinessDate = date,
            BankAccountId = f.Bank, BankReference = reference, BaseCurrency = "TWD", Amount = amount,
            UnappliedAmount = amount });
        await db.SaveChangesAsync(Ct);
        return (document.Id, document.DocumentNo);
    }

    private async Task<long> AddDraftPaymentAsync(Fixture f)
    {
        await using var db = CreateCompanyContext(f.Company);
        var reference = "WD-" + Interlocked.Increment(ref nextSourceId).ToString(CultureInfo.InvariantCulture);
        var document = new PurchasePaymentDocument { CompanyId = f.Company, DocumentNo = "PY-" + reference,
            SupplierId = f.Supplier, BusinessDate = Nov10, Currency = "TWD", Amount = 100m, BankAccountId = f.Bank,
            BankReference = reference };
        db.Add(document);
        await db.SaveChangesAsync(Ct);
        return document.Id;
    }

    private async Task<long> AddPayableAsync(Fixture f, long supplierId, DateOnly date, decimal amount) =>
        (await AddPayableWithInvoiceAsync(f, supplierId, date, amount)).PayableId;

    /// <summary>Posted payable and the PUR purchase invoice ID (FI source ID) it came from.</summary>
    private async Task<(long PayableId, long InvoiceId)> AddPayableWithInvoiceAsync(Fixture f, long supplierId,
        DateOnly date, decimal amount, string currency = "TWD", string? baseCurrency = null, long? invoiceId = null)
    {
        await using var db = CreateCompanyContext(f.Company);
        var sourceId = invoiceId ?? Interlocked.Increment(ref nextSourceId);
        var journalId = await AddJournalAsync(db, f, "AP", "PurchaseInvoice", sourceId, date, amount);
        var source = new PurchaseSource { CompanyId = f.Company, SupplierId = supplierId,
            SourceType = PurchaseSourceType.PurchaseInvoice, SourceId = sourceId, SourceVersion = 1,
            Fingerprint = "test-purchase", GlJournalId = journalId, BusinessDate = date, Currency = currency,
            BaseCurrency = baseCurrency ?? currency, ExchangeRate = 1m, NetAmount = amount, TaxAmount = 0m, GrossAmount = amount,
            BaseNetAmount = amount, BaseTaxAmount = 0m, BaseGrossAmount = amount };
        db.Add(source);
        await db.SaveChangesAsync(Ct);
        var payable = new PostedPayable { CompanyId = f.Company, SupplierId = supplierId, PurchaseSourceId = source.Id,
            PostingDate = date, Currency = currency, BaseCurrency = baseCurrency ?? currency, OriginalAmount = amount, OpenAmount = amount,
            OriginalBaseAmount = amount, OpenBaseAmount = amount };
        db.Add(payable);
        await db.SaveChangesAsync(Ct);
        return (payable.Id, sourceId);
    }

    /// <summary>GL, posted payment unapplied, payable open and permanent settlement/allocation fingerprint.</summary>
    private async Task<string> SnapshotAsync(long companyId)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<string>(
            "SELECT CONCAT(" +
            "(SELECT COUNT(*) FROM dbo.gl_journal WHERE company_id = {0}), '|', " +
            "(SELECT COUNT(*) FROM dbo.gl_journal_line WHERE company_id = {0}), '|', " +
            "(SELECT SUM(unapplied_amount) FROM dbo.ap_payment_source WHERE company_id = {0}), '|', " +
            "(SELECT SUM(open_base_amount) FROM dbo.ap_posted_payable WHERE company_id = {0}), '|', " +
            "(SELECT COUNT(*) FROM dbo.ap_payment_settlement WHERE company_id = {0}), '|', " +
            "(SELECT COUNT(*) FROM dbo.ap_payment_allocation WHERE company_id = {0}), '|', " +
            "(SELECT COUNT(*) FROM dbo.fi_cash_book_line WHERE company_id = {0})) AS [Value]", companyId)
            .SingleAsync(Ct);
    }

    private async Task<int> ScalarAsync(string sql, params object[] args)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<int>(sql, args).SingleAsync(Ct);
    }

    private Task<int> DocumentCountAsync(long companyId) => ScalarAsync(
        "SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement_doc WHERE company_id = {0}", companyId);

    private async Task SetStatusAsync(long companyId, long id, string status)
    {
        await using var db = database.CreateRawContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.ap_payment_settlement_doc SET status = {0} WHERE id = {1} AND company_id = {2}",
            [status, id, companyId], Ct);
    }

    private async Task<List<string>> AuditActionsAsync(long companyId, long id)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<string>(
            "SELECT action AS [Value] FROM dbo.sys_audit_log WHERE company_id = {0} " +
            "AND table_name = 'ap_payment_settlement_doc' AND record_id = {1} ORDER BY id",
            companyId, id.ToString(CultureInfo.InvariantCulture)).ToListAsync(Ct);
    }

    /// <summary>Test-only setup context: stamps audit columns but writes no sys_audit_log rows.</summary>
    private MyErpDbContext CreateCompanyContext(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2026, 11, 9)), new FixedUser(7), company);
        return new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new SystemOrganizationDbModel(), new CurrencyDbModel(), new FundSetupDbModel(),
                new SupplierDbModel(), new SupplierCategoryDbModel(), new AccountDbModel(),
                new GlPeriodDbModel(), new GlJournalDbModel(), new PurchaseSourceDbModel(),
                new PurchasePaymentDbModel(), new PurchasePaymentDocumentDbModel()], company);
    }

    private async Task<HttpClient> LoginAsync(long companyId, string[] permissions) =>
        (await LoginWithIdAsync(companyId, permissions)).Client;

    private async Task<(long UserId, HttpClient Client)> LoginWithIdAsync(long companyId, string[] permissions)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var role = await services.GetRequiredService<RoleService>().CreateAsync(
            new RoleInput("PS" + Guid.NewGuid().ToString("N")[..12], "Payment write-off role", null,
                DataScope.Company, false, permissions), Ct);
        var username = "ps" + Guid.NewGuid().ToString("N")[..20];
        var user = await services.GetRequiredService<SystemUserService>().CreateAsync(username, Password, Ct);
        await services.GetRequiredService<RoleService>().AssignAsync(user.Id, companyId,
            new UserCompanyAssignment(null, null, true, true, [role.Id]), Ct);
        var challenge = await services.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var client = factory.CreateClient();
        clients.Add(client);
        using var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
        client.DefaultRequestHeaders.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        return (user.Id, client);
    }

    private sealed class ApiFactory(TestDatabase database, InvoiceNumberPortRecorder? recorder = null)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
            if (recorder is not null) builder.ConfigureTestServices(recorder.Wrap);
        }
    }
}
