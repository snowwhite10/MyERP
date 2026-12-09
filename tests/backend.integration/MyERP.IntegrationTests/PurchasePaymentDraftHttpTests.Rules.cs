using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Domain;

namespace MyERP.IntegrationTests;

/// <summary>FI-AP-PAY-DRAFT-003/004/005/006/007: posted-source conflicts, scope, MD relations, audit and rollback.</summary>
public sealed partial class PurchasePaymentDraftHttpTests
{
    private static readonly string[] AllPermissions =
        ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE", "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE"];

    [Fact]
    public async Task FI_AP_PAY_DRAFT_003_PostedSourceBlocksReferenceButOtherFundAndCompanyAreIndependent()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var otherBankId = await AddFundAsync(companyId, "BANK2", "TWD", active: true);
        await AddPostedSourceAsync(companyId, supplierId, bankId, "WD-POSTED");
        var writer = await LoginAsync(companyId, AllPermissions);

        using var posted = await writer.PostAsJsonAsync(Root, Body(supplierId, bankId, "wd-posted"), Ct);
        Assert.Equal(HttpStatusCode.Conflict, posted.StatusCode);
        Assert.Contains(PurchasePaymentDraftErrors.BankReferenceDuplicate, await posted.Content.ReadAsStringAsync(Ct));

        using var otherFund = await writer.PostAsJsonAsync(Root, Body(supplierId, otherBankId, "WD-POSTED"), Ct);
        Assert.Equal(HttpStatusCode.Created, otherFund.StatusCode);
        var id = (await otherFund.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();

        using var moveToPosted = await writer.PutAsJsonAsync($"{Root}/{id}",
            Replace(1, supplierId, bankId, "WD-POSTED", "1.0000"), Ct);
        Assert.Equal(HttpStatusCode.Conflict, moveToPosted.StatusCode);
        Assert.Contains(PurchasePaymentDraftErrors.BankReferenceDuplicate,
            await moveToPosted.Content.ReadAsStringAsync(Ct));
        using var unchanged = await writer.GetAsync($"{Root}/{id}", Ct);
        var detail = await unchanged.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(otherBankId, detail.GetProperty("bankAccountId").GetInt64());
        Assert.Equal(100m, detail.GetProperty("amount").GetDecimal());
        Assert.Equal(1, detail.GetProperty("version").GetInt32());

        var (otherCompany, otherSupplier, otherCompanyBank) = await SetupAsync();
        var otherWriter = await LoginAsync(otherCompany, AllPermissions);
        using var otherCompanyCreate = await otherWriter.PostAsJsonAsync(Root,
            Body(otherSupplier, otherCompanyBank, "WD-POSTED"), Ct);
        Assert.Equal(HttpStatusCode.Created, otherCompanyCreate.StatusCode);
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_005_ReadScopeForeignIdsAndForgedCompanyAreRejected()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, AllPermissions);
        var creator = await LoginAsync(companyId, ["AP.PAYMENT.CREATE"]);
        using var created = await creator.PostAsJsonAsync(Root, Body(supplierId, bankId, "WD-SCOPE"), Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();

        using var createOnlyRead = await creator.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, createOnlyRead.StatusCode);

        var (otherCompany, _, _) = await SetupAsync();
        var foreign = await LoginAsync(otherCompany, AllPermissions);
        using var foreignRead = await foreign.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, foreignRead.StatusCode);
        using var foreignEdit = await foreign.PutAsJsonAsync($"{Root}/{id}",
            Replace(1, supplierId, bankId, "WD-SCOPE", "9.0000"), Ct);
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);
        using var foreignDelete = await foreign.DeleteAsync($"{Root}/{id}?version=1", Ct);
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);

        foreign.DefaultRequestHeaders.Remove("X-Company-Id");
        foreign.DefaultRequestHeaders.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        using var forged = await foreign.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, forged.StatusCode);
        Assert.Contains("COMMON.COMPANY.ACCESS_DENIED", await forged.Content.ReadAsStringAsync(Ct));

        using var saved = await writer.GetAsync($"{Root}/{id}", Ct);
        var detail = await saved.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(100m, detail.GetProperty("amount").GetDecimal());
        Assert.Equal(1, detail.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_006_RejectedDeleteAndAuditTrailPerWrite()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, AllPermissions);
        using var created = await writer.PostAsJsonAsync(Root, Body(supplierId, bankId, "WD-AUDIT"), Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using var edited = await writer.PutAsJsonAsync($"{Root}/{id}",
            Replace(1, supplierId, bankId, "WD-AUDIT", "150.0000"), Ct);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        await SetStatusAsync(id, companyId, "Rejected");
        using var deleted = await writer.DeleteAsync($"{Root}/{id}?version=2", Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var hidden = await writer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        var actions = await AuditActionsAsync(companyId, id);
        Assert.Equal(["CREATE", "UPDATE", "DELETE"], actions.Select(x => x.Split('|')[0]));
        Assert.Contains("150", actions[1], StringComparison.Ordinal);
        await using var db = database.CreateRawContext();
        var row = await db.Database.SqlQueryRaw<string>(
            "SELECT CONCAT(document_no, '|', is_deleted, '|', status) AS [Value] FROM dbo.ap_purchase_payment_doc " +
            "WHERE id = {0}", id).SingleAsync(Ct);
        Assert.EndsWith("|1|Rejected", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_007_MasterDataRelationsRejectBeforeSavingAndSavedLabelsStayReadable()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var inactiveFund = await AddFundAsync(companyId, "BANK-OFF", "TWD", active: false);
        var foreignCurrencyFund = await AddFundAsync(companyId, "BANK-USD", "USD", active: true);
        var pendingSupplier = await AddSupplierAsync(companyId, "S-PEND", PartnerReviewStatus.Pending, active: true);
        var inactiveSupplier = await AddSupplierAsync(companyId, "S-OFF", PartnerReviewStatus.Approved, active: false);
        var (_, otherSupplier, otherBank) = await SetupAsync();
        var writer = await LoginAsync(companyId, AllPermissions);
        var auditBefore = await CompanyDataAuditCountAsync(companyId);

        (long Supplier, long Bank, HttpStatusCode Status, string Code)[] cases =
        [
            (pendingSupplier, bankId, HttpStatusCode.UnprocessableEntity, "NOT_APPROVED"),
            (inactiveSupplier, bankId, HttpStatusCode.UnprocessableEntity, "NOT_APPROVED"),
            (otherSupplier, bankId, HttpStatusCode.NotFound, "NOT_FOUND"),
            (supplierId, inactiveFund, HttpStatusCode.UnprocessableEntity, PurchasePaymentDraftErrors.FundAccountInactive),
            (supplierId, foreignCurrencyFund, HttpStatusCode.UnprocessableEntity,
                PurchasePaymentDraftErrors.FundAccountCurrencyMismatch),
            (supplierId, otherBank, HttpStatusCode.UnprocessableEntity, PurchasePaymentDraftErrors.FundAccountNotFound),
        ];
        foreach (var (supplier, bank, status, code) in cases)
        {
            using var response = await writer.PostAsJsonAsync(Root, Body(supplier, bank, "WD-MD"), Ct);
            Assert.Equal(status, response.StatusCode);
            Assert.Contains(code, await response.Content.ReadAsStringAsync(Ct));
        }
        Assert.Equal(0, await DocumentCountAsync(companyId));
        Assert.Equal(auditBefore, await CompanyDataAuditCountAsync(companyId));

        using var created = await writer.PostAsJsonAsync(Root, Body(supplierId, bankId, "WD-MD"), Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using var invalidEdit = await writer.PutAsJsonAsync($"{Root}/{id}",
            Replace(1, supplierId, inactiveFund, "WD-MD", "5.0000"), Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidEdit.StatusCode);

        await using (var db = CreateCompanyContext(companyId))
        {
            var supplier = await db.Set<Supplier>().SingleAsync(x => x.Id == supplierId, Ct);
            supplier.Name = "Supplier renamed";
            var fund = await db.Set<FundAccount>().SingleAsync(x => x.Id == bankId, Ct);
            fund.Name = "Bank renamed";
            fund.IsActive = false;
            await db.SaveChangesAsync(Ct);
        }
        using var read = await writer.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var detail = await read.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("S1", detail.GetProperty("supplierCode").GetString());
        Assert.Equal("BANK1", detail.GetProperty("bankAccountCode").GetString());
        Assert.Equal(100m, detail.GetProperty("amount").GetDecimal());
        Assert.Equal(1, detail.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_004_NumberOrSaveFailureRollsBackDocumentNumberAndAudit()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, AllPermissions);
        var auditBefore = await CompanyDataAuditCountAsync(companyId);

        await SetNumberRuleActiveAsync(companyId, false);
        using var noNumber = await writer.PostAsJsonAsync(Root, Body(supplierId, bankId, "WD-NUM"), Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noNumber.StatusCode);
        Assert.Contains("SYS.NUMBER_RULE.INACTIVE", await noNumber.Content.ReadAsStringAsync(Ct));
        await SetNumberRuleActiveAsync(companyId, true);

        // Only this test inserts the reference below, so the temporary trigger cannot affect parallel tests.
        const string failingReference = "WD-INJECTED-FAIL";
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER dbo.tr_test_ap_pay_injected_fail ON dbo.ap_purchase_payment_doc AFTER INSERT AS BEGIN " +
                "IF EXISTS (SELECT 1 FROM inserted WHERE bank_reference = 'WD-INJECTED-FAIL') " +
                "THROW 51999, 'Injected storage failure.', 1; END", Ct);
        try
        {
            using var storageFailure = await writer.PostAsJsonAsync(Root,
                Body(supplierId, bankId, failingReference), Ct);
            Assert.Equal(HttpStatusCode.InternalServerError, storageFailure.StatusCode);
            var problem = await storageFailure.Content.ReadAsStringAsync(Ct);
            Assert.Contains("traceId", problem, StringComparison.Ordinal);
            Assert.DoesNotContain("Injected", problem, StringComparison.Ordinal);
            Assert.DoesNotContain("ap_purchase_payment_doc", problem, StringComparison.Ordinal);
        }
        finally
        {
            await using var db = database.CreateRawContext();
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER dbo.tr_test_ap_pay_injected_fail", Ct);
        }

        Assert.Equal(0, await DocumentCountAsync(companyId));
        Assert.Equal(auditBefore, await CompanyDataAuditCountAsync(companyId));
        using var created = await writer.PostAsJsonAsync(Root, Body(supplierId, bankId, failingReference), Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var number = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("documentNo").GetString();
        Assert.EndsWith("0001", number, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FI_AP_PAY_DRAFT_002_BoundaryValuesSaveExactlyAndInvalidFieldsAreNamed()
    {
        var (companyId, supplierId, bankId) = await SetupAsync();
        var writer = await LoginAsync(companyId, AllPermissions);
        var reference = new string('R', 50);
        var remark = new string('備', 500);
        using var created = await writer.PostAsJsonAsync(Root, new { supplierId, bankAccountId = bankId,
            bankReference = "  " + reference + " ", businessDate = "2028-02-29", amount = "999999999999999.9999",
            remark }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = saved.GetProperty("id").GetInt64();
        Assert.Equal(reference, saved.GetProperty("bankReference").GetString());
        Assert.Equal("2028-02-29", saved.GetProperty("businessDate").GetString());
        Assert.Equal(999999999999999.9999m, saved.GetProperty("amount").GetDecimal());
        Assert.Equal(remark, saved.GetProperty("remark").GetString());

        foreach (var day in new[] { "2026-11-30", "2026-12-31" })
        {
            var version = (await (await writer.GetAsync($"{Root}/{id}", Ct)).Content
                .ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("version").GetInt32();
            using var edit = await writer.PutAsJsonAsync($"{Root}/{id}", new { version, supplierId,
                bankAccountId = bankId, bankReference = reference, businessDate = day, amount = "0.0001",
                remark = "   " }, Ct);
            Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
            var detail = await edit.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(day, detail.GetProperty("businessDate").GetString());
            Assert.Equal(0.0001m, detail.GetProperty("amount").GetDecimal());
            Assert.Equal(JsonValueKind.Null, detail.GetProperty("remark").ValueKind);
        }

        (string Field, object Request)[] invalid =
        [
            ("supplierId", new { supplierId = 0, bankAccountId = bankId, bankReference = "WD-B1",
                businessDate = "2026-11-30", amount = "1", remark = (string?)null }),
            ("bankAccountId", new { supplierId, bankAccountId = -1, bankReference = "WD-B2",
                businessDate = "2026-11-30", amount = "1", remark = (string?)null }),
            ("bankReference", new { supplierId, bankAccountId = bankId, bankReference = new string('R', 51),
                businessDate = "2026-11-30", amount = "1", remark = (string?)null }),
            ("bankReference", new { supplierId, bankAccountId = bankId, bankReference = "   ",
                businessDate = "2026-11-30", amount = "1", remark = (string?)null }),
            ("amount", new { supplierId, bankAccountId = bankId, bankReference = "WD-B3",
                businessDate = "2026-11-30", amount = "0", remark = (string?)null }),
            ("amount", new { supplierId, bankAccountId = bankId, bankReference = "WD-B4",
                businessDate = "2026-11-30", amount = "-5", remark = (string?)null }),
            ("amount", new { supplierId, bankAccountId = bankId, bankReference = "WD-B5",
                businessDate = "2026-11-30", amount = "1.00001", remark = (string?)null }),
            ("amount", new { supplierId, bankAccountId = bankId, bankReference = "WD-B6",
                businessDate = "2026-11-30", amount = "1000000000000000", remark = (string?)null }),
            ("remark", new { supplierId, bankAccountId = bankId, bankReference = "WD-B7",
                businessDate = "2026-11-30", amount = "1", remark = new string('x', 501) }),
            ("businessDate", new { supplierId, bankAccountId = bankId, bankReference = "WD-B8",
                businessDate = "0001-01-01", amount = "1", remark = (string?)null }),
        ];
        foreach (var (field, request) in invalid)
        {
            using var response = await writer.PostAsJsonAsync(Root, request, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
            Assert.Contains(errors.EnumerateObject(),
                x => string.Equals(x.Name, field, StringComparison.OrdinalIgnoreCase));
        }
        Assert.Equal(1, await DocumentCountAsync(companyId));
    }

    private static object Body(long supplierId, long bankAccountId, string bankReference) => new
    {
        supplierId, bankAccountId, bankReference, businessDate = "2026-11-30", amount = "100.0000",
        remark = (string?)null,
    };

    private static object Replace(int version, long supplierId, long bankAccountId, string bankReference,
        string amount) => new
    {
        version, supplierId, bankAccountId, bankReference, businessDate = "2026-11-30", amount,
        remark = (string?)null,
    };

    private async Task<long> AddFundAsync(long companyId, string code, string currencyCode, bool active)
    {
        await using var db = CreateCompanyContext(companyId);
        var currency = await db.Set<Currency>().SingleOrDefaultAsync(x => x.Code == currencyCode, Ct);
        if (currency is null)
        {
            currency = new Currency { CompanyId = companyId, Code = currencyCode, Name = currencyCode,
                DecimalPlaces = 2 };
            db.Add(currency);
            await db.SaveChangesAsync(Ct);
        }
        var fund = new FundAccount { CompanyId = companyId, Code = code, Name = code, CurrencyId = currency.Id,
            FundType = "Bank", BankName = "Bank", BankAccountNo = code, IsActive = active };
        db.Add(fund);
        await db.SaveChangesAsync(Ct);
        return fund.Id;
    }

    private async Task<long> AddSupplierAsync(long companyId, string code, PartnerReviewStatus review, bool active)
    {
        await using var db = CreateCompanyContext(companyId);
        var supplier = new Supplier { CompanyId = companyId, Code = code, Name = code, ReviewStatus = review,
            IsActive = active };
        db.Add(supplier);
        await db.SaveChangesAsync(Ct);
        return supplier.Id;
    }

    private async Task AddPostedSourceAsync(long companyId, long supplierId, long bankId, string reference)
    {
        await using var db = CreateCompanyContext(companyId);
        var day = new DateOnly(2026, 11, 30);
        var period = new GlPeriod { CompanyId = companyId, StartDate = new DateOnly(2026, 11, 1), EndDate = day };
        db.Add(period);
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = "AP", SourceType = "PurchasePayment",
            SourceId = 900_001, SourceVersion = 1, Fingerprint = "posted-" + reference };
        db.Add(key);
        await db.SaveChangesAsync(Ct);
        var journal = new GlJournal { CompanyId = companyId, PeriodId = period.Id, SourceKeyId = key.Id,
            BusinessDate = day, BaseCurrency = "TWD", TotalDebit = 50m, TotalCredit = 50m };
        db.Add(journal);
        await db.SaveChangesAsync(Ct);
        db.Add(new PurchasePaymentSource { CompanyId = companyId, SupplierId = supplierId, SourceId = 900_001,
            SourceVersion = 1, Fingerprint = key.Fingerprint, GlJournalId = journal.Id, BusinessDate = day,
            BankAccountId = bankId, BankReference = reference, BaseCurrency = "TWD", Amount = 50m,
            UnappliedAmount = 50m });
        await db.SaveChangesAsync(Ct);
    }

    private async Task SetNumberRuleActiveAsync(long companyId, bool active)
    {
        await using var db = database.CreateRawContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.sys_number_rule SET is_active = {0} WHERE company_id = {1} AND document_type = 'AP.PAYMENT'",
            [active, companyId], Ct);
    }

    private async Task<int> DocumentCountAsync(long companyId)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_payment_doc WHERE company_id = {0}", companyId)
            .SingleAsync(Ct);
    }

    private async Task<int> CompanyDataAuditCountAsync(long companyId)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.sys_audit_log WHERE company_id = {0} AND category = 'DATA'",
            companyId).SingleAsync(Ct);
    }

    private async Task<List<string>> AuditActionsAsync(long companyId, long id)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<string>(
            "SELECT CONCAT(action, '|', changes) AS [Value] FROM dbo.sys_audit_log " +
            "WHERE company_id = {0} AND table_name = 'ap_purchase_payment_doc' AND record_id = {1} ORDER BY id",
            companyId, id.ToString(CultureInfo.InvariantCulture)).ToListAsync(Ct);
    }
}
