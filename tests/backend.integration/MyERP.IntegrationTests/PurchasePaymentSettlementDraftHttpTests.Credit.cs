using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.System.Domain;

namespace MyERP.IntegrationTests;

public sealed partial class PurchasePaymentSettlementDraftHttpTests
{
    [Fact]
    public async Task FI_AP_CREDIT_029_ZeroStepPostingFailureRollsBackSysAndCredit()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE", "AP.CREDIT.VIEW", "AP.CREDIT.SUBMIT"]);
        using var create = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits", new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "25.0000",
            lines = new[] { new { payableId, amount = "25.0000" } }
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using var submit = await writer.PostAsJsonAsync($"/api/v1/ap/purchase-credits/{id}/submit",
            new { version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, submit.StatusCode);
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.sys_approval_instance WHERE company_id = {0} AND document_type = 'AP.CREDIT' AND document_id = {1}",
            f.Company, id));
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_source WHERE company_id = {0} AND document_id = {1}",
            f.Company, id));
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
        using var read = await writer.GetAsync($"/api/v1/ap/purchase-credits/{id}", Ct);
        var saved = await read.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Draft", saved.GetProperty("status").GetString());
        Assert.Equal(1, saved.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task FI_AP_CREDIT_030_ZeroStepPostsBalancedJournalSourceAndPayableReduction()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var operatorClient = await LoginAsync(f.Company, ["AP.CREDIT.CREATE", "AP.CREDIT.VIEW",
            "AP.CREDIT.SUBMIT", "MD.ACCOUNT.CREATE", "GL.PURCHASE_MAP.EDIT"]);
        await ConfigureCreditAccountsAsync(operatorClient);

        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        using var created = await operatorClient.PostAsJsonAsync("/api/v1/ap/purchase-credits", new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "25.0000",
            lines = new[] { new { payableId, amount = "25.0000" } }
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using var submit = await operatorClient.PostAsJsonAsync($"/api/v1/ap/purchase-credits/{id}/submit",
            new { version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        var result = await submit.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Posted", result.GetProperty("status").GetString());
        Assert.Equal(75m, await ScalarPayableAsync(payableId));
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_source WHERE company_id = {0} AND document_id = {1}",
            f.Company, id));
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_allocation WHERE company_id = {0} AND payable_id = {1}",
            f.Company, payableId));
    }

    [Fact]
    public async Task FI_AP_CREDIT_031_MultiStepSubmitWithdrawAndFailedFinalApprovalAreAtomic()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var (approverId, approver) = await LoginWithIdAsync(f.Company, ["SYS.APPROVAL.PROCESS"]);
        var writer = await LoginAsync(f.Company,
            ["AP.CREDIT.CREATE", "AP.CREDIT.VIEW", "AP.CREDIT.SUBMIT", "SYS.APPROVAL_FLOW.CREATE",
                "MD.ACCOUNT.CREATE", "GL.PURCHASE_MAP.EDIT"]);
        using (var flow = await writer.PostAsJsonAsync("/api/v1/sys/approval-flows", new
               {
                   documentType = "AP.CREDIT", name = "Purchase credit", allowSelfApproval = false,
                   steps = new[] { new { name = "Manager", approverType = "User", userId = approverId } }
               }, Ct))
            Assert.Equal(HttpStatusCode.Created, flow.StatusCode);
        using var created = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits", new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "25.0000",
            lines = new[] { new { payableId, amount = "25.0000" } }
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using (var submitted = await writer.PostAsJsonAsync($"/api/v1/ap/purchase-credits/{id}/submit",
                   new { version = 1 }, Ct))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
            var result = await submitted.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal("Pending", result.GetProperty("status").GetString());
            Assert.Equal(2, result.GetProperty("version").GetInt32());
        }
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_source WHERE company_id = {0} AND document_id = {1}",
            f.Company, id));
        using (var withdrawn = await writer.PostAsJsonAsync($"/api/v1/ap/purchase-credits/{id}/withdraw",
                   new { version = 2 }, Ct))
        {
            Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
            Assert.Equal("Draft", (await withdrawn.Content.ReadFromJsonAsync<JsonElement>(Ct))
                .GetProperty("status").GetString());
        }
        using var again = await writer.PostAsJsonAsync($"/api/v1/ap/purchase-credits/{id}/submit",
            new { version = 3 }, Ct);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var instanceId = (await again.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("approval").GetProperty("instanceId").GetInt64();
        using var approval = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instanceId}/approve",
            new { comment = "approve", version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, approval.StatusCode);
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_source WHERE company_id = {0} AND document_id = {1}",
            f.Company, id));
        using var read = await writer.GetAsync($"/api/v1/ap/purchase-credits/{id}", Ct);
        Assert.Equal("Pending", (await read.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("status").GetString());
        // Configure the missing ledger map, then retry the still-pending SYS decision.
        await ConfigureCreditAccountsAsync(writer);
        using var retry = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instanceId}/approve",
            new { comment = "approve after map", version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(75m, await ScalarPayableAsync(payableId));
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_source WHERE company_id = {0} AND document_id = {1}",
            f.Company, id));
        using var postedRead = await writer.GetAsync($"/api/v1/ap/purchase-credits/{id}", Ct);
        Assert.Equal("Posted", (await postedRead.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("status").GetString());
    }

    private static async Task ConfigureCreditAccountsAsync(HttpClient client)
    {
        long liability;
        using (var root = await client.PostAsJsonAsync("/api/v1/md/accounts",
                   new { code = "2", name = "Liabilities", accountType = "Liability" }, Ct))
        {
            Assert.Equal(HttpStatusCode.Created, root.StatusCode);
            liability = (await root.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        using (var ap = await client.PostAsJsonAsync("/api/v1/md/accounts",
                   new { code = "2141", name = "Payable", parentId = liability }, Ct))
            Assert.Equal(HttpStatusCode.Created, ap.StatusCode);
        long expense;
        using (var root = await client.PostAsJsonAsync("/api/v1/md/accounts",
                   new { code = "5", name = "Expenses", accountType = "Expense" }, Ct))
        {
            Assert.Equal(HttpStatusCode.Created, root.StatusCode);
            expense = (await root.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        using (var purchase = await client.PostAsJsonAsync("/api/v1/md/accounts",
                   new { code = "5101", name = "Purchase adjustment", parentId = expense }, Ct))
            Assert.Equal(HttpStatusCode.Created, purchase.StatusCode);
        using (var tax = await client.PostAsJsonAsync("/api/v1/md/accounts",
                   new { code = "5102", name = "Input tax", parentId = expense }, Ct))
            Assert.Equal(HttpStatusCode.Created, tax.StatusCode);
        using (var map = await client.PutAsJsonAsync("/api/v1/gl/purchase-invoice-account-map",
                   new { version = 0, payableAccountCode = "2141", purchaseAccountCode = "5101",
                       inputTaxAccountCode = "5102" }, Ct))
            Assert.Equal(HttpStatusCode.OK, map.StatusCode);
    }

    [Fact]
    public async Task FI_AP_CREDIT_014_ThousandDistinctPostedPayablesPersistExactlyThousandLines()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableIds = await AddThousandPayablesAsync(f);
        var before = await SnapshotAsync(f.Company);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE", "AP.CREDIT.VIEW"]);
        using var response = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits", new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1000.0000",
            lines = payableIds.Select(payableId => new { payableId, amount = "1.0000" }).ToArray(),
            remark = "maximum valid lines"
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = saved.GetProperty("id").GetInt64();
        Assert.Equal("PC2026110001", saved.GetProperty("documentNo").GetString());
        Assert.Equal("Draft", saved.GetProperty("status").GetString());
        Assert.Equal(1000m, saved.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(1000, saved.GetProperty("lines").GetArrayLength());
        Assert.Equal(1000, saved.GetProperty("lines").EnumerateArray()
            .Select(line => line.GetProperty("payableId").GetInt64()).Distinct().Count());
        Assert.Equal(1000, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc_line WHERE company_id = {0} AND credit_document_id = {1}",
            f.Company, id));
        await using var check = database.CreateRawContext();
        Assert.Equal(1000m, await check.Database.SqlQueryRaw<decimal>(
            "SELECT SUM(amount) AS [Value] FROM dbo.ap_purchase_credit_doc_line WHERE company_id = {0} AND credit_document_id = {1}",
            f.Company, id).SingleAsync(Ct));
        Assert.Equal(1000m, await check.Database.SqlQueryRaw<decimal>(
            "SELECT SUM(open_base_amount) AS [Value] FROM dbo.ap_posted_payable WHERE company_id = {0}",
            f.Company).SingleAsync(Ct));
        Assert.Equal(before, await SnapshotAsync(f.Company));
    }

    [Fact]
    public async Task FI_AP_CREDIT_019_LostCreateResponseIsResolvedByPermanentNumberBeforeRetry()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var before = await SnapshotAsync(f.Company);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE", "AP.CREDIT.VIEW"]);
        const string route = "/api/v1/ap/purchase-credits";
        const string expectedNumber = "PC2026110001";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "10.0000",
            lines = new[] { new { payableId, amount = "10.0000" } }, remark = "lost response" };

        // The server completes and commits; the transport loses the response before the caller can read it.
        await Assert.ThrowsAsync<TimeoutException>(async () =>
        {
            using var committed = await writer.PostAsJsonAsync(route, body, Ct);
            Assert.Equal(HttpStatusCode.Created, committed.StatusCode);
            throw new TimeoutException("Simulated lost HTTP response after commit.");
        });
        await using var check = database.CreateRawContext();
        var id = await check.Database.SqlQueryRaw<long>(
            "SELECT id AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0} AND document_no = {1} AND is_deleted = 0",
            f.Company, expectedNumber).SingleAsync(Ct);
        using var read = await writer.GetAsync($"{route}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var saved = await read.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(expectedNumber, saved.GetProperty("documentNo").GetString());
        Assert.Equal("lost response", saved.GetProperty("remark").GetString());
        Assert.Single(saved.GetProperty("lines").EnumerateArray());
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", f.Company));
        Assert.Equal(1, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc_line WHERE company_id = {0}", f.Company));
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
        Assert.Equal(before, await SnapshotAsync(f.Company));
    }

    private async Task<long[]> AddThousandPayablesAsync(Fixture f, long[]? invoiceIds = null)
    {
        await using var db = CreateCompanyContext(f.Company);
        var keys = Enumerable.Range(0, 1000).Select(i => new GlSourceKey
        {
            CompanyId = f.Company, SourceModule = "AP", SourceType = "PurchaseInvoice",
            SourceId = invoiceIds?[i] ?? Interlocked.Increment(ref nextSourceId), SourceVersion = 1,
            Fingerprint = "test-purchase-credit-thousand"
        }).ToArray();
        db.AddRange(keys);
        await db.SaveChangesAsync(Ct);
        var journals = keys.Select(key => new GlJournal
        {
            CompanyId = f.Company, PeriodId = f.Period, SourceKeyId = key.Id,
            BusinessDate = Nov10, BaseCurrency = "TWD", TotalDebit = 1m, TotalCredit = 1m
        }).ToArray();
        db.AddRange(journals);
        await db.SaveChangesAsync(Ct);
        var sources = keys.Zip(journals, (key, journal) => new PurchaseSource
        {
            CompanyId = f.Company, SupplierId = f.Supplier, SourceType = PurchaseSourceType.PurchaseInvoice,
            SourceId = key.SourceId, SourceVersion = 1, Fingerprint = "test-purchase-credit-thousand",
            GlJournalId = journal.Id, BusinessDate = Nov10, Currency = "TWD", BaseCurrency = "TWD",
            ExchangeRate = 1m, NetAmount = 1m, TaxAmount = 0m, GrossAmount = 1m,
            BaseNetAmount = 1m, BaseTaxAmount = 0m, BaseGrossAmount = 1m
        }).ToArray();
        db.AddRange(sources);
        await db.SaveChangesAsync(Ct);
        var payables = sources.Select(source => new PostedPayable
        {
            CompanyId = f.Company, SupplierId = f.Supplier, PurchaseSourceId = source.Id,
            PostingDate = Nov10, Currency = "TWD", BaseCurrency = "TWD",
            OriginalAmount = 1m, OpenAmount = 1m, OriginalBaseAmount = 1m, OpenBaseAmount = 1m
        }).ToArray();
        db.AddRange(payables);
        await db.SaveChangesAsync(Ct);
        return payables.Select(payable => payable.Id).ToArray();
    }

    [Fact]
    public async Task FI_AP_CREDIT_013_015_CreateReplaceDeleteLeavesPayableAndGlUnchanged()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var before = await SnapshotAsync(f.Company);
        var writer = await LoginAsync(f.Company,
            ["AP.CREDIT.VIEW", "AP.CREDIT.CREATE", "AP.CREDIT.EDIT", "AP.CREDIT.DELETE"]);
        const string route = "/api/v1/ap/purchase-credits";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "25.0000",
            lines = new[] { new { payableId, amount = "25.0000" } }, remark = "first" };
        using var created = await writer.PostAsJsonAsync(route, body, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var result = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = result.GetProperty("id").GetInt64();
        var reservedNumber = result.GetProperty("documentNo").GetString();
        Assert.Equal("Draft", result.GetProperty("status").GetString());
        Assert.Equal(1, result.GetProperty("version").GetInt32());
        Assert.Single(result.GetProperty("lines").EnumerateArray());
        using var stale = await writer.PutAsJsonAsync($"{route}/{id}", new { version = 0,
            body.supplierId, body.businessDate, body.totalAmount, body.lines, body.remark }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var edited = await writer.PutAsJsonAsync($"{route}/{id}", new { version = 1,
            body.supplierId, body.businessDate, totalAmount = "30.0000",
            lines = new[] { new { payableId, amount = "30.0000" } }, remark = "second" }, Ct);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(2, (await edited.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("version").GetInt32());
        using var deleted = await writer.DeleteAsync($"{route}/{id}?version=2", Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var hidden = await writer.GetAsync($"{route}/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var next = await writer.PostAsJsonAsync(route, body, Ct);
        Assert.Equal(HttpStatusCode.Created, next.StatusCode);
        var nextResult = await next.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.NotEqual(reservedNumber, nextResult.GetProperty("documentNo").GetString());
        await using var check = database.CreateRawContext();
        Assert.Equal(100m, await check.Database.SqlQueryRaw<decimal>(
            "SELECT open_base_amount AS [Value] FROM dbo.ap_posted_payable WHERE id = {0}", payableId).SingleAsync(Ct));
        Assert.Equal(1, await check.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE id = {0} AND is_deleted = 1", id).SingleAsync(Ct));
        Assert.Equal(1, await check.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc_line WHERE credit_document_id = {0}", id).SingleAsync(Ct));
        Assert.Equal(1, await check.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.gl_journal WHERE company_id = {0}", f.Company).SingleAsync(Ct));
        Assert.Equal(before, await SnapshotAsync(f.Company));
        var audit = await check.Database.SqlQueryRaw<string>(
            "SELECT action AS [Value] FROM dbo.sys_audit_log WHERE company_id = {0} " +
            "AND table_name = 'ap_purchase_credit_doc' AND record_id = {1} ORDER BY id",
            f.Company, id.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToListAsync(Ct);
        Assert.Equal(["CREATE", "UPDATE", "DELETE"], audit);
    }

    [Fact]
    public async Task FI_AP_CREDIT_017_018_CrossCompanyAndNonDraftOperationsAreRejected()
    {
        var f = await SetupAsync();
        var other = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company,
            ["AP.CREDIT.VIEW", "AP.CREDIT.CREATE", "AP.CREDIT.EDIT", "AP.CREDIT.DELETE"]);
        var foreign = await LoginAsync(other.Company,
            ["AP.CREDIT.VIEW", "AP.CREDIT.CREATE", "AP.CREDIT.EDIT", "AP.CREDIT.DELETE"]);
        const string route = "/api/v1/ap/purchase-credits";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "25.0000",
            lines = new[] { new { payableId, amount = "25.0000" } }, remark = "first" };
        using var create = await writer.PostAsJsonAsync(route, body, Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        using var foreignRead = await foreign.GetAsync($"{route}/{id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, foreignRead.StatusCode);
        using var foreignEdit = await foreign.PutAsJsonAsync($"{route}/{id}", new
        {
            version = 1, body.supplierId, body.businessDate, body.totalAmount, body.lines, body.remark
        }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);
        using var foreignDelete = await foreign.DeleteAsync($"{route}/{id}?version=1", Ct);
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.ap_purchase_credit_doc SET status = 'Pending' WHERE id = {0} AND company_id = {1}",
                [id, f.Company], Ct);
        using var editPending = await writer.PutAsJsonAsync($"{route}/{id}", new
        {
            version = 1, body.supplierId, body.businessDate, body.totalAmount, body.lines, body.remark
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, editPending.StatusCode);
        using var deletePending = await writer.DeleteAsync($"{route}/{id}?version=1", Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, deletePending.StatusCode);
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
    }

    [Fact]
    public async Task FI_AP_CREDIT_016_018_IneligibleAllocationRejectsWholeDraft()
    {
        var f = await SetupAsync();
        var other = await SetupAsync();
        var valid = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var wrongSupplier = await AddPayableAsync(f, f.Supplier2, Nov10, 100m);
        var later = await AddPayableAsync(f, f.Supplier, Nov30, 100m);
        var foreign = await AddPayableAsync(other, other.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE"]);
        var before = await SnapshotAsync(f.Company);
        foreach (var target in new[] { wrongSupplier, later, foreign, long.MaxValue })
        {
            using var response = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits", new
            {
                supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "30.0000",
                lines = new object[] { new { payableId = valid, amount = "10.0000" },
                    new { payableId = target, amount = "20.0000" } }, remark = "reject"
            }, Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains("lines[1].payableId", await response.Content.ReadAsStringAsync(Ct));
        }
        using var over = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits", new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "101.0000",
            lines = new[] { new { payableId = valid, amount = "101.0000" } }, remark = "reject"
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
        Assert.Contains("lines[0].amount", await over.Content.ReadAsStringAsync(Ct));
        await using var db = database.CreateRawContext();
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}",
            f.Company).SingleAsync(Ct));
        Assert.Equal(before, await SnapshotAsync(f.Company));
    }

    [Fact]
    public async Task FI_AP_CREDIT_017_018_SeparatePermissionsAndFinalStatusesPreserveDraft()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var owner = await LoginAsync(f.Company,
            ["AP.CREDIT.VIEW", "AP.CREDIT.CREATE", "AP.CREDIT.EDIT", "AP.CREDIT.DELETE"]);
        const string route = "/api/v1/ap/purchase-credits";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "25.0000",
            lines = new[] { new { payableId, amount = "25.0000" } }, remark = "saved" };
        using var created = await owner.PostAsJsonAsync(route, body, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        var before = await SnapshotAsync(f.Company);

        var createOnly = await LoginAsync(f.Company, ["AP.CREDIT.CREATE"]);
        var viewOnly = await LoginAsync(f.Company, ["AP.CREDIT.VIEW"]);
        var editOnly = await LoginAsync(f.Company, ["AP.CREDIT.EDIT"]);
        var deleteOnly = await LoginAsync(f.Company, ["AP.CREDIT.DELETE"]);
        using var noView = await createOnly.GetAsync($"{route}/{id}", Ct);
        using var noCreate = await viewOnly.PostAsJsonAsync(route, body, Ct);
        using var noEdit = await viewOnly.PutAsJsonAsync($"{route}/{id}", new
        {
            version = 1, body.supplierId, body.businessDate, body.totalAmount, body.lines, body.remark
        }, Ct);
        using var noDelete = await viewOnly.DeleteAsync($"{route}/{id}?version=1", Ct);
        using var editCannotRead = await editOnly.GetAsync($"{route}/{id}", Ct);
        using var deleteCannotRead = await deleteOnly.GetAsync($"{route}/{id}", Ct);
        Assert.All(new[] { noView, noCreate, noEdit, noDelete, editCannotRead, deleteCannotRead },
            response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));

        foreach (var status in new[] { "Pending", "Approved", "Posted" })
        {
            await using (var db = database.CreateRawContext())
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE dbo.ap_purchase_credit_doc SET status = {0} WHERE id = {1} AND company_id = {2}",
                    [status, id, f.Company], Ct);
            using var edit = await owner.PutAsJsonAsync($"{route}/{id}", new
            {
                version = 1, body.supplierId, body.businessDate, body.totalAmount, body.lines, body.remark
            }, Ct);
            using var delete = await owner.DeleteAsync($"{route}/{id}?version=1", Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, edit.StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, delete.StatusCode);
            using var read = await owner.GetAsync($"{route}/{id}", Ct);
            Assert.Equal(status, (await read.Content.ReadFromJsonAsync<JsonElement>(Ct))
                .GetProperty("status").GetString());
        }
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.ap_purchase_credit_doc SET status = 'Rejected' WHERE id = {0} AND company_id = {1}",
                [id, f.Company], Ct);
        using var retry = await owner.PutAsJsonAsync($"{route}/{id}", new
        {
            version = 1, body.supplierId, body.businessDate, body.totalAmount, body.lines, remark = "reworked"
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var retried = await retry.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Draft", retried.GetProperty("status").GetString());
        Assert.Equal(2, retried.GetProperty("version").GetInt32());
        using var remove = await owner.DeleteAsync($"{route}/{id}?version=2", Ct);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(before, await SnapshotAsync(f.Company));
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
    }

    [Fact]
    public async Task FI_AP_CREDIT_014_InvalidBoundariesRejectWholeCreateAndMaximumRemarkIsSaved()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE"]);
        const string route = "/api/v1/ap/purchase-credits";
        var before = await SnapshotAsync(f.Company);
        var cases = new (object Body, string Field)[]
        {
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1", lines = Array.Empty<object>(), remark = "x" }, "lines"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1", lines = Enumerable.Repeat(new { payableId, amount = "1" }, 1001).ToArray(), remark = "x" }, "lines"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "0", lines = new[] { new { payableId, amount = "0" } }, remark = "x" }, "totalAmount"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "-1", lines = new[] { new { payableId, amount = "-1" } }, remark = "x" }, "totalAmount"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1.00001", lines = new[] { new { payableId, amount = "1.00001" } }, remark = "x" }, "totalAmount"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1000000000000000", lines = new[] { new { payableId, amount = "1000000000000000" } }, remark = "x" }, "totalAmount"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "2", lines = new[] { new { payableId, amount = "1" } }, remark = "x" }, "totalAmount"),
            (new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1", lines = new[] { new { payableId, amount = "1" } }, remark = new string('x', 501) }, "remark"),
            (new { supplierId = f.Supplier, businessDate = default(DateOnly), totalAmount = "1", lines = new[] { new { payableId, amount = "1" } }, remark = "x" }, "businessDate"),
        };
        foreach (var (body, field) in cases)
        {
            using var response = await writer.PostAsJsonAsync(route, body, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(field, await response.Content.ReadAsStringAsync(Ct), StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", f.Company));
        Assert.Equal(before, await SnapshotAsync(f.Company));
        using var valid = await writer.PostAsJsonAsync(route, new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "1.0000",
            lines = new[] { new { payableId, amount = "1.0000" } }, remark = new string('x', 500)
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
        Assert.Equal(500, (await valid.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("remark").GetString()!.Length);
    }

    [Fact]
    public async Task FI_AP_CREDIT_015_016_DuplicateAndInvalidReplacementLeaveSavedDraftIntact()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE", "AP.CREDIT.EDIT", "AP.CREDIT.VIEW"]);
        const string route = "/api/v1/ap/purchase-credits";
        var before = await SnapshotAsync(f.Company);
        using var duplicate = await writer.PostAsJsonAsync(route, new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "20.0000",
            lines = new[] { new { payableId, amount = "10.0000" }, new { payableId, amount = "10.0000" } }, remark = "duplicate"
        }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Contains("lines[1].payableId", await duplicate.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", f.Company));

        using var created = await writer.PostAsJsonAsync(route, new
        {
            supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "10.0000",
            lines = new[] { new { payableId, amount = "10.0000" } }, remark = "original"
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = saved.GetProperty("id").GetInt64();
        using var rejected = await writer.PutAsJsonAsync($"{route}/{id}", new
        {
            version = 1, supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "30.0000",
            lines = new object[] { new { payableId, amount = "10.0000" },
                new { payableId = long.MaxValue, amount = "20.0000" } }, remark = "bad replacement"
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Contains("lines[1].payableId", await rejected.Content.ReadAsStringAsync(Ct));
        using var reread = await writer.GetAsync($"{route}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, reread.StatusCode);
        var unchanged = await reread.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(saved.GetProperty("version").GetInt32(), unchanged.GetProperty("version").GetInt32());
        Assert.Equal("original", unchanged.GetProperty("remark").GetString());
        Assert.Single(unchanged.GetProperty("lines").EnumerateArray());
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
        Assert.Equal(before, await SnapshotAsync(f.Company));
    }

    [Fact]
    public async Task FI_AP_CREDIT_019_LineSaveFailureRollsBackNumberHeaderAuditAndRetrySucceeds()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE"]);
        var before = await SnapshotAsync(f.Company);
        var auditBefore = await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.sys_audit_log WHERE company_id = {0} AND table_name = 'ap_purchase_credit_doc'", f.Company);
        const string route = "/api/v1/ap/purchase-credits";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "10.0000",
            lines = new[] { new { payableId, amount = "10.0000" } }, remark = "credit-line-fault" };
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER dbo.tr_test_ap_credit_line_fail ON dbo.ap_purchase_credit_doc_line AFTER INSERT AS BEGIN " +
                "IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.ap_purchase_credit_doc d ON d.id = i.credit_document_id " +
                "WHERE d.remark = 'credit-line-fault') THROW 51998, 'Injected line failure.', 1; END", Ct);
        try
        {
            using var failed = await writer.PostAsJsonAsync(route, body, Ct);
            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            var problem = await failed.Content.ReadAsStringAsync(Ct);
            Assert.Contains("traceId", problem, StringComparison.Ordinal);
            Assert.DoesNotContain("Injected", problem, StringComparison.Ordinal);
        }
        finally
        {
            await using var db = database.CreateRawContext();
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER dbo.tr_test_ap_credit_line_fail", Ct);
        }
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", f.Company));
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc_line WHERE company_id = {0}", f.Company));
        Assert.Equal(auditBefore, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.sys_audit_log WHERE company_id = {0} AND table_name = 'ap_purchase_credit_doc'", f.Company));
        Assert.Equal(before, await SnapshotAsync(f.Company));
        Assert.Equal(100m, await ScalarPayableAsync(payableId));
        using var retried = await writer.PostAsJsonAsync(route, body, Ct);
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
        Assert.EndsWith("0001", (await retried.Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("documentNo").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FI_AP_CREDIT_015_ConcurrentClientsGetDistinctNumbersAndStaleDeletePreservesDraft()
    {
        var f = await SetupAsync();
        await using (var db = CreateCompanyContext(f.Company))
        {
            db.Add(new NumberRule { CompanyId = f.Company, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var first = await LoginAsync(f.Company, ["AP.CREDIT.VIEW", "AP.CREDIT.CREATE", "AP.CREDIT.EDIT", "AP.CREDIT.DELETE"]);
        var second = await LoginAsync(f.Company, ["AP.CREDIT.CREATE"]);
        const string route = "/api/v1/ap/purchase-credits";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "10.0000",
            lines = new[] { new { payableId, amount = "10.0000" } }, remark = "same request" };
        var requests = await Task.WhenAll(first.PostAsJsonAsync(route, body, Ct), second.PostAsJsonAsync(route, body, Ct));
        try
        {
            Assert.All(requests, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
            var saved = await Task.WhenAll(requests.Select(x => x.Content.ReadFromJsonAsync<JsonElement>(Ct)));
            Assert.NotEqual(saved[0].GetProperty("documentNo").GetString(), saved[1].GetProperty("documentNo").GetString());
            Assert.Equal(2, await ScalarAsync(
                "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", f.Company));
            var id = saved[0].GetProperty("id").GetInt64();
            using var edit = await first.PutAsJsonAsync($"{route}/{id}", new
            {
                version = 1, body.supplierId, body.businessDate, body.totalAmount, body.lines, remark = "new version"
            }, Ct);
            Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
            using var staleDelete = await first.DeleteAsync($"{route}/{id}?version=1", Ct);
            Assert.Equal(HttpStatusCode.Conflict, staleDelete.StatusCode);
            using var read = await first.GetAsync($"{route}/{id}", Ct);
            var unchanged = await read.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(2, unchanged.GetProperty("version").GetInt32());
            Assert.Equal("new version", unchanged.GetProperty("remark").GetString());
            Assert.Equal(0, await ScalarAsync(
                "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0} AND is_deleted = 1", f.Company));
            Assert.Equal(100m, await ScalarPayableAsync(payableId));
        }
        finally
        {
            foreach (var response in requests) response.Dispose();
        }
    }

    [Fact]
    public async Task FI_AP_CREDIT_018_InactiveSupplierAndForeignCurrencyPayableRejectWholeDraft()
    {
        var f = await SetupAsync();
        var payableId = await AddPayableAsync(f, f.Supplier, Nov10, 100m);
        var foreignCurrencyPayableId = (await AddPayableWithInvoiceAsync(f, f.Supplier, Nov10, 100m, "USD")).PayableId;
        var foreignInBasePayableId = (await AddPayableWithInvoiceAsync(f, f.Supplier, Nov10, 100m, "USD", "TWD")).PayableId;
        var writer = await LoginAsync(f.Company, ["AP.CREDIT.CREATE"]);
        const string route = "/api/v1/ap/purchase-credits";
        var body = new { supplierId = f.Supplier, businessDate = "2026-11-20", totalAmount = "10.0000",
            lines = new[] { new { payableId, amount = "10.0000" } }, remark = "ineligible" };
        var before = await SnapshotAsync(f.Company);
        await using (var db = database.CreateRawContext())
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.md_supplier SET is_active = 0 WHERE id = {0} AND company_id = {1}", [f.Supplier, f.Company], Ct);
        using (var inactive = await writer.PostAsJsonAsync(route, body, Ct))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
        await using (var db = database.CreateRawContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.md_supplier SET is_active = 1 WHERE id = {0} AND company_id = {1}", [f.Supplier, f.Company], Ct);
        }
        using (var currency = await writer.PostAsJsonAsync(route, new
        {
            body.supplierId, body.businessDate, body.totalAmount,
            lines = new[] { new { payableId = foreignCurrencyPayableId, amount = "10.0000" } }, body.remark
        }, Ct))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, currency.StatusCode);
            Assert.Contains("lines[0].payableId", await currency.Content.ReadAsStringAsync(Ct));
        }
        using (var currency = await writer.PostAsJsonAsync(route, new
        {
            body.supplierId, body.businessDate, body.totalAmount,
            lines = new[] { new { payableId = foreignInBasePayableId, amount = "10.0000" } }, body.remark
        }, Ct))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, currency.StatusCode);
            Assert.Contains("lines[0].payableId", await currency.Content.ReadAsStringAsync(Ct));
        }
        Assert.Equal(0, await ScalarAsync(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", f.Company));
        Assert.Equal(before, await SnapshotAsync(f.Company));
    }

    private async Task<decimal> ScalarPayableAsync(long payableId)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<decimal>(
            "SELECT open_base_amount AS [Value] FROM dbo.ap_posted_payable WHERE id = {0}",
            payableId).SingleAsync(Ct);
    }
}
