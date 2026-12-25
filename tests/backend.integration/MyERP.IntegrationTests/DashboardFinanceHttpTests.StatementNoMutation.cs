using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.System.Domain;
using MyERP.Modules.System.Infrastructure;
using MyERP.Shared.Approvals;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests;

/// <summary>FI-STMT-019: saved statement reads leave FI, GL, workflow and audit rows unchanged.</summary>
public sealed partial class DashboardFinanceHttpTests
{
    private static readonly string[] StatementEvidenceTables =
    [
        "ar_statement_manifest", "ar_sales_source", "ar_posted_receivable", "ar_credit_allocation",
        "ar_collection_receipt", "ar_collection_settlement", "ar_collection_allocation",
        "gl_source_key", "gl_journal", "gl_journal_line",
        "sys_approval_flow", "sys_approval_flow_step", "sys_approval_instance",
        "sys_approval_instance_step", "sys_audit_log",
    ];

    [Fact]
    public async Task FI_STMT_019_HTTP_SavedAndRejectedReadsLeaveFifteenTablesUnchanged()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var otherCompany = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(otherId, company, "AR.STATEMENT.VIEW");
        var customerId = await AddStatementCustomerAsync(company);
        await AddPostedStatementInvoiceAsync(company, customerId, 9201, 100m, viewerId);
        await AddStatementSettlementEvidenceAsync(company, customerId, 9201, viewerId);

        const string path = "/api/v1/ar/customer-statement-sources";
        var captured = await PostStatementAsync(http, path,
            new { customerId, from = "2026-12-01", through = "2026-12-01" }, token, company);
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        var saved = await captured.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(3, saved.GetProperty("totalLines").GetInt32());
        Assert.Equal(60m, saved.GetProperty("closing").GetDecimal());
        var manifest = $"{path}/{saved.GetProperty("manifestId").GetInt64()}";
        var readPath = $"{manifest}?customerId={customerId}&from=2026-12-01&through=2026-12-01";

        var before = await StatementEvidenceAsync(company);
        // An empty table would make the comparison meaningless.
        Assert.All(before, x => Assert.True(x.Value.Rows > 0, $"{x.Key} has no baseline row"));

        Assert.Equal(saved.GetRawText(), (await ReadAsync(http, readPath, token, company)).GetRawText());
        await AssertStatementEvidenceAsync(before, company, "full read");
        var paged = new List<string>();
        foreach (var number in new[] { 1, 2 })
        {
            var page = await ReadAsync(http, $"{readPath}&page={number}&pageSize=2", token, company);
            foreach (var name in new[] { "manifestId", "opening", "charges", "credits", "allocations", "closing", "totalLines" })
                Assert.Equal(saved.GetProperty(name).GetRawText(), page.GetProperty(name).GetRawText());
            paged.AddRange(page.GetProperty("lines").EnumerateArray().Select(x => x.GetRawText()));
        }
        Assert.Equal(saved.GetProperty("lines").EnumerateArray().Select(x => x.GetRawText()), paged);
        await AssertStatementEvidenceAsync(before, company, "paged read");

        async Task RejectAsync(string name, string url, string? bearer, long scope, HttpStatusCode status, string? code)
        {
            if (bearer is null)
                Assert.Equal(status, (await http.GetAsync(url, Ct)).StatusCode);
            else
            {
                var problem = await AssertProblemAsync(await SendAsync(http, url, bearer, scope), status);
                if (code is not null) Assert.Equal(code, problem.GetProperty("errorCode").GetString());
            }
            await AssertStatementEvidenceAsync(before, company, name);
        }

        await RejectAsync("invalid page size", readPath + "&pageSize=201", token, company,
            HttpStatusCode.BadRequest, "COMMON.REQUEST.VALIDATION_FAILED");
        await RejectAsync("changed range", $"{manifest}?customerId={customerId}&from=2026-12-01&through=2026-12-02",
            token, company, HttpStatusCode.Conflict, "FI.STATEMENT.MANIFEST_INVALID");
        await RejectAsync("unknown customer",
            $"{manifest}?customerId={customerId + 100000}&from=2026-12-01&through=2026-12-01",
            token, company, HttpStatusCode.NotFound, "FI.STATEMENT.CUSTOMER_NOT_FOUND");
        await RejectAsync("another actor", readPath, otherToken, company,
            HttpStatusCode.Conflict, "FI.STATEMENT.MANIFEST_INVALID");
        await RejectAsync("another company", readPath, token, otherCompany, HttpStatusCode.Forbidden, null);
        await RejectAsync("anonymous", readPath, null, company, HttpStatusCode.Unauthorized, null);

        // Revoking the grant is itself audited, so the comparison restarts after it.
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW");
        var beforeRevocation = before;
        before = await StatementEvidenceAsync(company);
        Assert.Equal(["sys_audit_log"], ChangedTables(beforeRevocation, before));
        await RejectAsync("revoked grant", readPath, token, company,
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");

        // Control: the digest must see a change to one column when the row count stays the same.
        await using (var db = EvidenceContext(company))
            Assert.Equal(1, await db.Set<PostedReceivable>().ExecuteUpdateAsync(
                x => x.SetProperty(r => r.UpdatedBy, viewerId), Ct));
        var after = await StatementEvidenceAsync(company);
        Assert.Equal(["ar_posted_receivable"], ChangedTables(before, after));
        Assert.Equal(before["ar_posted_receivable"].Rows, after["ar_posted_receivable"].Rows);
    }

    private async Task<long> AddStatementCustomerAsync(long company)
    {
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CustomerDbModel()], new FixedCompany(company));
        var customer = new Customer { CompanyId = company,
            Code = "C" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            Name = "Unchanged statement customer", ReviewStatus = PartnerReviewStatus.Approved };
        db.Add(customer);
        await db.SaveChangesAsync(Ct);
        return customer.Id;
    }

    /// <summary>Posted credit 30 and settled receipt 10 on the invoice, GL lines and one approved workflow.</summary>
    private async Task AddStatementSettlementEvidenceAsync(long company, long customerId, long invoiceId, long actorId)
    {
        var day = new DateOnly(2026, 12, 1);
        var now = day.ToDateTime(new TimeOnly(13, 0));
        await using (var db = EvidenceContext(company))
        {
            var periodId = await db.Set<GlPeriod>().Select(x => x.Id).SingleAsync(Ct);
            var receivable = await db.Set<PostedReceivable>().SingleAsync(x => x.SourceId == invoiceId, Ct);

            async Task<GlJournal> PostAsync(string module, string type, long sourceId, decimal amount)
            {
                var key = new GlSourceKey { CompanyId = company, SourceModule = module, SourceType = type,
                    SourceId = sourceId, SourceVersion = 1, Fingerprint = $"statement-{sourceId}",
                    CreatedAt = now, CreatedBy = actorId, Version = 1 };
                db.Set<GlSourceKey>().Add(key);
                await db.SaveChangesAsync(Ct);
                var journal = new GlJournal { CompanyId = company, PeriodId = periodId, SourceKeyId = key.Id,
                    BusinessDate = day, BaseCurrency = "TWD", TotalDebit = amount, TotalCredit = amount,
                    CreatedAt = now, CreatedBy = actorId, Version = 1 };
                db.Set<GlJournal>().Add(journal);
                await db.SaveChangesAsync(Ct);
                db.Set<GlJournalLine>().AddRange(
                    new GlJournalLine { CompanyId = company, JournalId = journal.Id, Sequence = 1, AccountId = 1,
                        AccountCode = "1100", AccountName = "Debit side", AccountVersion = 1, MappingVersion = 1,
                        Debit = amount, CreatedAt = now, CreatedBy = actorId, Version = 1 },
                    new GlJournalLine { CompanyId = company, JournalId = journal.Id, Sequence = 2, AccountId = 2,
                        AccountCode = "1200", AccountName = "Credit side", AccountVersion = 1, MappingVersion = 1,
                        Credit = amount, CreatedAt = now, CreatedBy = actorId, Version = 1 });
                await db.SaveChangesAsync(Ct);
                return journal;
            }

            var creditJournal = await PostAsync("SD", "Return", 9301, 30m);
            var receiptJournal = await PostAsync("FI", "SalesCollection", 9401, 25m);
            var settlementJournal = await PostAsync("FI", CollectionSettlement.CollectionWriteOffType, 9501, 10m);
            var credit = new SalesSource { CompanyId = company, CustomerId = customerId,
                SourceType = SalesSourceType.Return, SourceId = 9301, SourceVersion = 1,
                Fingerprint = "statement-9301", GlJournalId = creditJournal.Id, BusinessDate = day,
                Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m, NetAmount = 30m, GrossAmount = 30m,
                BaseNetAmount = 30m, BaseGrossAmount = 30m, CreatedAt = now, CreatedBy = actorId, Version = 1 };
            var receipt = new CollectionReceipt { CompanyId = company, CustomerId = customerId,
                SourceId = 9401, SourceVersion = 1, Fingerprint = "statement-9401", GlJournalId = receiptJournal.Id,
                BusinessDate = day, BankAccountId = 1, BankReference = $"STMT-{company}", BaseCurrency = "TWD",
                Amount = 25m, UnappliedAmount = 25m, CreatedAt = now, CreatedBy = actorId, Version = 1 };
            db.Set<SalesSource>().Add(credit);
            db.Set<CollectionReceipt>().Add(receipt);
            await db.SaveChangesAsync(Ct);
            var settlement = new CollectionSettlement { CompanyId = company, CustomerId = customerId,
                SourceId = 9501, SourceVersion = 1, Fingerprint = "statement-9501",
                GlJournalId = settlementJournal.Id, ReceiptId = receipt.Id, BusinessDate = day,
                BaseCurrency = "TWD", TotalAmount = 10m, CreatedAt = now, CreatedBy = actorId, Version = 1 };
            db.Set<CollectionSettlement>().Add(settlement);
            await db.SaveChangesAsync(Ct);
            db.Set<CreditAllocation>().Add(new CreditAllocation { CompanyId = company, CreditSourceId = credit.Id,
                ReceivableId = receivable.Id, InvoiceLineId = 1, Quantity = 1m, NetAmount = 30m, GrossAmount = 30m,
                BaseNetAmount = 30m, BaseGrossAmount = 30m, CreatedAt = now, CreatedBy = actorId, Version = 1 });
            db.Set<CollectionAllocation>().Add(new CollectionAllocation { CompanyId = company,
                SettlementId = settlement.Id, ReceiptId = receipt.Id, ReceivableId = receivable.Id, Amount = 10m,
                CreatedAt = now, CreatedBy = actorId, Version = 1 });
            receipt.UnappliedAmount = 15m;
            receivable.OpenBaseAmount = 60m;
            await db.SaveChangesAsync(Ct);
        }

        await using var workflow = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new SystemOrganizationDbModel()], new FixedCompany(company));
        var flow = new ApprovalFlow { CompanyId = company, DocumentType = "FI.STATEMENT.TEST", Name = "Statement evidence",
            CreatedAt = now, CreatedBy = actorId, Version = 1 };
        flow.Steps.Add(new ApprovalFlowStep { CompanyId = company, StepNo = 1, Name = "Review",
            ApproverType = ApproverType.User, UserId = actorId, CreatedAt = now, CreatedBy = actorId, Version = 1 });
        workflow.Add(flow);
        await workflow.SaveChangesAsync(Ct);
        var instance = new ApprovalInstance { CompanyId = company, FlowId = flow.Id, DocumentType = flow.DocumentType,
            DocumentId = invoiceId, DocumentNo = "STMT-9201", Amount = 100m, Status = ApprovalStatus.Approved,
            SubmittedBy = actorId, SubmittedAt = now, CompletedAt = now, CreatedAt = now, CreatedBy = actorId, Version = 1 };
        instance.Steps.Add(new ApprovalInstanceStep { CompanyId = company, StepNo = 1, Name = "Review",
            ApproverType = ApproverType.User, UserId = actorId, Status = ApprovalStepStatus.Approved, ActedBy = actorId,
            ActedAt = now, Comment = "Approved", CreatedAt = now, CreatedBy = actorId, Version = 1 });
        workflow.Add(instance);
        await workflow.SaveChangesAsync(Ct);
    }

    /// <summary>Row count and SHA-256 over every physical column, in primary key order, for one company.</summary>
    private async Task<Dictionary<string, (int Rows, string Digest)>> StatementEvidenceAsync(long company)
    {
        var result = new Dictionary<string, (int, string)>();
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Ct);
        foreach (var table in StatementEvidenceTables)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM dbo.{table} WHERE company_id = @company ORDER BY id";
            command.Parameters.AddWithValue("@company", company);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var rows = 0;
            await using var reader = await command.ExecuteReaderAsync(Ct);
            while (await reader.ReadAsync(Ct))
            {
                rows++;
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var value = reader.GetValue(i) switch
                    {
                        DBNull => null,
                        byte[] bytes => Convert.ToHexString(bytes),
                        DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
                        var other => Convert.ToString(other, CultureInfo.InvariantCulture),
                    };
                    // The length prefix keeps neighbouring values and NULL distinct.
                    hash.AppendData(Encoding.UTF8.GetBytes($"{reader.GetName(i)}:{value?.Length ?? -1}:{value};"));
                }
            }
            result.Add(table, (rows, Convert.ToHexString(hash.GetHashAndReset())));
        }
        return result;
    }

    private static string[] ChangedTables(Dictionary<string, (int Rows, string Digest)> before,
        Dictionary<string, (int Rows, string Digest)> after) =>
        StatementEvidenceTables.Where(x => before[x] != after[x]).ToArray();

    private async Task AssertStatementEvidenceAsync(Dictionary<string, (int Rows, string Digest)> before,
        long company, string read)
    {
        var changed = ChangedTables(before, await StatementEvidenceAsync(company));
        Assert.True(changed.Length == 0, $"{read} changed {string.Join(", ", changed)}");
    }
}
