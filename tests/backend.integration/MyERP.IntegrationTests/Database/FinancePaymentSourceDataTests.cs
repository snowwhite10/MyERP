using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// 本檔的原始 SQL 片段全由測試常數與 Random 產生的數值組成，沒有外部輸入。
#pragma warning disable EF1002

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// WU-FI-006a（FI-AP-PAY-SCH-001～010）：採購付款來源、核銷與分配三表的真實 SQL 資料契約。
/// CHECK 547、外鍵 547、唯一鍵 2601／2627、觸發器 51032 逐一以資料變更驗證；過帳服務與競態見
/// <c>FinancePostingServiceTests.PurchasePayment*</c>。觸發器 THROW 會中止交易，所以每個拒絕情境都是該交易最後一句。
/// </summary>
public sealed class FinancePaymentSourceDataTests(TestDatabase database)
{
    private const int CheckOrForeignKey = 547;
    private const int UniqueIndex = 2601;
    private const int Guard = 51032;

    [Theory]
    [InlineData("amount", "0")]
    [InlineData("amount", "-1")]
    [InlineData("unapplied_amount", "-0.0001")]
    [InlineData("unapplied_amount", "100.0001")]
    [InlineData("bank_account_id", "0")]
    [InlineData("bank_reference", "N'   '")]
    [InlineData("base_currency", "'twd'")]
    [InlineData("base_currency", "'T1D'")]
    [InlineData("supplier_id", "0")]
    [InlineData("source_id", "0")]
    [InlineData("source_version", "0")]
    [InlineData("fingerprint", "' '")]
    [InlineData("source_type", "'OtherPayment'")]
    public async Task PaymentSourceRejectsInvalidColumn(string column, string value)
    {
        // FI-AP-PAY-SCH-001
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var values = PaymentValues(f, f.Journals[0], 1, "REF-1");
        values[column] = value;
        await AssertRejectedAsync(db, InsertSql("ap_payment_source", values), CheckOrForeignKey, token);
    }

    [Fact]
    public async Task PaymentSourceMustStartFullyUnapplied()
    {
        // FI-AP-PAY-SCH-002：未核銷少於金額符合 CHECK，但新來源必須全數未核銷。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var values = PaymentValues(f, f.Journals[0], 1, "REF-1");
        values["unapplied_amount"] = "99.9999";
        await AssertRejectedAsync(db, InsertSql("ap_payment_source", values), Guard, token);
    }

    [Fact]
    public async Task PaymentKeysStayUniqueWithinCompanyAndBank()
    {
        // FI-AP-PAY-SCH-003：同來源、同銀行參考（不分大小寫）、同傳票都拒絕；其他銀行與其他公司互不影響。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var other = await SeedAsync(db, token);
        await InsertPaymentAsync(db, f, f.Journals[0], 1, "REF-1", token);

        // 唯一鍵錯誤只終止該句，交易仍可繼續。
        await AssertRejectedAsync(db, InsertSql("ap_payment_source", PaymentValues(f, f.Journals[1], 1, "REF-2")), UniqueIndex, token);
        await AssertRejectedAsync(db, InsertSql("ap_payment_source", PaymentValues(f, f.Journals[1], 2, "ref-1")), UniqueIndex, token);
        await AssertRejectedAsync(db, InsertSql("ap_payment_source", PaymentValues(f, f.Journals[0], 2, "REF-2")), UniqueIndex, token);

        var otherBank = PaymentValues(f, f.Journals[1], 2, "REF-1");
        otherBank["bank_account_id"] = "8";
        await db.Database.ExecuteSqlRawAsync(InsertSql("ap_payment_source", otherBank), token);
        await InsertPaymentAsync(db, other, other.Journals[0], 1, "REF-1", token);
        Assert.Equal((2, 1), (await CountAsync(db, "ap_payment_source", f.Company, token),
            await CountAsync(db, "ap_payment_source", other.Company, token)));
    }

    [Theory]
    [InlineData("amount = 101")]
    [InlineData("amount = 99, unapplied_amount = 99")]
    [InlineData("supplier_id = supplier_id + 1")]
    [InlineData("source_id = source_id + 1")]
    [InlineData("source_version = 2")]
    [InlineData("fingerprint = 'FP'")]
    [InlineData("bank_account_id = 8")]
    [InlineData("bank_reference = N'ref-1'")]
    [InlineData("base_currency = 'USD'")]
    [InlineData("business_date = '2026-03-30'")]
    [InlineData("gl_journal_id = {0}")]
    [InlineData("unapplied_amount = 60.0001")]
    public async Task PostedPaymentOriginIsImmutableAndUnappliedOnlyDecreases(string change)
    {
        // FI-AP-PAY-SCH-004：未核銷 100 → 60 可以；之後任何來源欄位變更或回升都拒絕。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var payment = await InsertPaymentAsync(db, f, f.Journals[0], 1, "REF-1", token);
        await db.Database.ExecuteSqlAsync($"UPDATE dbo.ap_payment_source SET unapplied_amount = 60 WHERE id = {payment}", token);
        Assert.Equal("100.0000|60.0000", await db.Database.SqlQuery<string>(
            $"SELECT CONCAT(amount, '|', unapplied_amount) AS [Value] FROM dbo.ap_payment_source WHERE id = {payment}").SingleAsync(token));

        var set = change.Replace("{0}", $"{f.Journals[1]}", StringComparison.Ordinal);
        await AssertRejectedAsync(db, $"UPDATE dbo.ap_payment_source SET {set} WHERE id = {payment}", Guard, token);
    }

    [Theory]
    [InlineData("DELETE dbo.ap_payment_allocation WHERE company_id = {0}")]
    [InlineData("UPDATE dbo.ap_payment_allocation SET amount = 1 WHERE company_id = {0}")]
    [InlineData("UPDATE dbo.ap_payment_settlement SET total_amount = 1 WHERE company_id = {0}")]
    [InlineData("UPDATE dbo.ap_payment_settlement SET updated_by = 2 WHERE company_id = {0}")]
    public async Task PostedSettlementAndAllocationCannotChange(string mutation)
    {
        // FI-AP-PAY-SCH-005
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var payment = await InsertPaymentAsync(db, f, f.Journals[0], 1, "REF-1", token);
        var settlement = await InsertSettlementAsync(db, f, f.Journals[1], payment, 1, token);
        await InsertAllocationAsync(db, f, settlement, payment, f.Payables[0], token);
        await AssertRejectedAsync(db, mutation.Replace("{0}", $"{f.Company}", StringComparison.Ordinal), Guard, token);
    }

    [Theory]
    [InlineData("ap_payment_source")]
    [InlineData("ap_payment_settlement")]
    public async Task PostedPaymentAndSettlementCannotBeDeletedEvenWithoutChildren(string table)
    {
        // FI-AP-PAY-SCH-006：沒有子列時外鍵不會擋，必須由觸發器拒絕。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var payment = await InsertPaymentAsync(db, f, f.Journals[0], 1, "REF-1", token);
        if (table == "ap_payment_settlement")
            await InsertSettlementAsync(db, f, f.Journals[1], payment, 1, token);
        await AssertRejectedAsync(db, $"DELETE dbo.{table} WHERE company_id = {f.Company}", Guard, token);
    }

    [Theory]
    [InlineData("total_amount", "0", CheckOrForeignKey)]
    [InlineData("source_type", "'PurchasePayment'", CheckOrForeignKey)]
    [InlineData("base_currency", "'twd'", CheckOrForeignKey)]
    [InlineData("source_version", "0", CheckOrForeignKey)]
    [InlineData("fingerprint", "''", CheckOrForeignKey)]
    [InlineData("payment_id", "other", CheckOrForeignKey)]
    [InlineData("gl_journal_id", "other", CheckOrForeignKey)]
    [InlineData("supplier_id", "902", Guard)]
    [InlineData("base_currency", "'USD'", Guard)]
    public async Task SettlementMustBeValidAndMatchItsPayment(string column, string value, int expected)
    {
        // FI-AP-PAY-SCH-007：other 代表另一公司的付款或傳票。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var other = await SeedAsync(db, token);
        var payment = await InsertPaymentAsync(db, f, f.Journals[0], 1, "REF-1", token);
        var foreignPayment = await InsertPaymentAsync(db, other, other.Journals[0], 1, "REF-1", token);
        var values = SettlementValues(f, f.Journals[1], payment, 1);
        values[column] = value != "other" ? value : column == "payment_id" ? $"{foreignPayment}" : $"{other.Journals[1]}";
        await AssertRejectedAsync(db, InsertSql("ap_payment_settlement", values), expected, token);
    }

    [Theory]
    [InlineData("zero amount", CheckOrForeignKey)]
    [InlineData("payable of another company", CheckOrForeignKey)]
    [InlineData("payment other than the settled one", Guard)]
    [InlineData("payable of another supplier", Guard)]
    [InlineData("payable in another base currency", Guard)]
    public async Task AllocationMustMatchItsSettlementAndPayable(string scenario, int expected)
    {
        // FI-AP-PAY-SCH-008
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var other = await SeedAsync(db, token);
        // 應付屬供應商 901、本位幣 TWD；後兩個情境改由另一供應商或 USD 的付款核銷它。
        var payer = scenario switch
        {
            "payable of another supplier" => f with { Supplier = 902 },
            "payable in another base currency" => f with { Currency = "USD" },
            _ => f
        };
        var payment = await InsertPaymentAsync(db, payer, f.Journals[0], 1, "REF-1", token);
        var secondPayment = await InsertPaymentAsync(db, payer, f.Journals[2], 2, "REF-2", token);
        var settlement = await InsertSettlementAsync(db, payer, f.Journals[1], payment, 1, token);
        var values = AllocationValues(f, settlement, payment, f.Payables[0]);
        if (scenario == "zero amount") values["amount"] = "0";
        if (scenario == "payable of another company") values["payable_id"] = $"{other.Payables[0]}";
        if (scenario == "payment other than the settled one") values["payment_id"] = $"{secondPayment}";
        await AssertRejectedAsync(db, InsertSql("ap_payment_allocation", values), expected, token);
    }

    [Fact]
    public async Task OnePayableAppearsOncePerSettlementButAgainInALaterSettlement()
    {
        // FI-AP-PAY-SCH-009：同一核銷重複應付、重複核銷來源或傳票都拒絕；同付款後續核銷可再分配同一應付。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var f = await SeedAsync(db, token);
        var payment = await InsertPaymentAsync(db, f, f.Journals[0], 1, "REF-1", token);
        var first = await InsertSettlementAsync(db, f, f.Journals[1], payment, 1, token);
        await InsertAllocationAsync(db, f, first, payment, f.Payables[0], token);
        await InsertAllocationAsync(db, f, first, payment, f.Payables[1], token);
        await AssertRejectedAsync(db, InsertSql("ap_payment_allocation", AllocationValues(f, first, payment, f.Payables[0])), UniqueIndex, token);
        await AssertRejectedAsync(db, InsertSql("ap_payment_settlement", SettlementValues(f, f.Journals[2], payment, 1)), UniqueIndex, token);
        await AssertRejectedAsync(db, InsertSql("ap_payment_settlement", SettlementValues(f, f.Journals[1], payment, 2)), UniqueIndex, token);

        var second = await InsertSettlementAsync(db, f, f.Journals[2], payment, 2, token);
        await InsertAllocationAsync(db, f, second, payment, f.Payables[0], token);
        Assert.Equal((2, 3), (await CountAsync(db, "ap_payment_settlement", f.Company, token),
            await CountAsync(db, "ap_payment_allocation", f.Company, token)));
    }

    [Fact]
    public async Task RejectedAllocationRollsBackTheBalanceAndSettlementOfItsTransaction()
    {
        // FI-AP-PAY-SCH-010：先提交付款；第二個交易扣未核銷、寫核銷，再寫一筆錯誤分配 → 整個交易不留任何變更。
        var token = TestContext.Current.CancellationToken;
        Fixture f;
        long payment;
        await using (var seed = database.CreateRawContext())
        {
            await using var transaction = await seed.Database.BeginTransactionAsync(token);
            f = await SeedAsync(seed, token);
            payment = await InsertPaymentAsync(seed, f, f.Journals[0], 1, "REF-1", token);
            await transaction.CommitAsync(token);
        }

        await using (var db = database.CreateRawContext())
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            await db.Database.ExecuteSqlAsync($"UPDATE dbo.ap_payment_source SET unapplied_amount = 90 WHERE id = {payment}", token);
            var settlement = await InsertSettlementAsync(db, f, f.Journals[1], payment, 1, token);
            await InsertAllocationAsync(db, f, settlement, payment, f.Payables[0], token);
            await AssertRejectedAsync(db, $"UPDATE dbo.ap_payment_allocation SET amount = 11 WHERE settlement_id = {settlement}", Guard, token);
        }

        await using var fresh = database.CreateRawContext();
        Assert.Equal(100m, await fresh.Database.SqlQuery<decimal>(
            $"SELECT unapplied_amount AS [Value] FROM dbo.ap_payment_source WHERE id = {payment}").SingleAsync(token));
        Assert.Equal((0, 0), (await CountAsync(fresh, "ap_payment_settlement", f.Company, token),
            await CountAsync(fresh, "ap_payment_allocation", f.Company, token)));
    }

    private sealed record Fixture(long Company, long Supplier, string Currency, long[] Journals, long[] Payables);

    /// <summary>一間新公司：三張付款／核銷傳票，以及供應商 901 的兩筆 TWD 應付（各有自己的發票傳票與來源）。</summary>
    private static async Task<Fixture> SeedAsync(DbContext db, CancellationToken token)
    {
        const long supplier = 901;
        var company = Random.Shared.NextInt64(91_000_000, 92_000_000);
        await db.Database.ExecuteSqlAsync(
            $"INSERT dbo.gl_period (company_id,start_date,end_date,status,created_at,created_by,version) VALUES ({company},'2026-03-01','2026-03-31','Open','2026-01-01',1,1)", token);
        var journals = new List<long>();
        for (var id = 1; id <= 3; id++)
            journals.Add(await InsertJournalAsync(db, company, "FI", "PurchasePayment", id, token));

        var payables = new List<long>();
        for (var id = 1; id <= 2; id++)
        {
            var journal = await InsertJournalAsync(db, company, "PUR", "PurchaseInvoice", id, token);
            await db.Database.ExecuteSqlAsync(
                $"INSERT dbo.ap_purchase_source (company_id,supplier_id,source_type,source_id,source_version,fingerprint,gl_journal_id,business_date,currency,base_currency,exchange_rate,net_amount,tax_amount,gross_amount,base_net_amount,base_tax_amount,base_gross_amount,created_at,created_by,version) VALUES ({company},{supplier},'PurchaseInvoice',{id},1,'fp',{journal},'2026-03-31','TWD','TWD',1,50,0,50,50,0,50,'2026-01-01',1,1)", token);
            var source = await db.Database.SqlQuery<long>(
                $"SELECT id AS [Value] FROM dbo.ap_purchase_source WHERE gl_journal_id = {journal}").SingleAsync(token);
            await db.Database.ExecuteSqlAsync(
                $"INSERT dbo.ap_posted_payable (company_id,supplier_id,purchase_source_id,posting_date,currency,base_currency,original_amount,open_amount,original_base_amount,open_base_amount,created_at,created_by,version) VALUES ({company},{supplier},{source},'2026-03-31','TWD','TWD',50,50,50,50,'2026-01-01',1,1)", token);
            payables.Add(await db.Database.SqlQuery<long>(
                $"SELECT id AS [Value] FROM dbo.ap_posted_payable WHERE purchase_source_id = {source}").SingleAsync(token));
        }

        return new Fixture(company, supplier, "TWD", [.. journals], [.. payables]);
    }

    private static async Task<long> InsertJournalAsync(DbContext db, long company, string module, string type, long id, CancellationToken token)
    {
        await db.Database.ExecuteSqlAsync(
            $"INSERT dbo.gl_source_key (company_id,source_module,source_type,source_id,source_version,fingerprint,created_at,created_by,version) VALUES ({company},{module},{type},{id},1,'fp','2026-01-01',1,1)", token);
        await db.Database.ExecuteSqlAsync(
            $"INSERT dbo.gl_journal (company_id,period_id,source_key_id,business_date,base_currency,status,total_debit,total_credit,created_at,created_by,version) SELECT k.company_id,p.id,k.id,'2026-03-31','TWD','Posted',100,100,'2026-01-01',1,1 FROM dbo.gl_source_key k JOIN dbo.gl_period p ON p.company_id = k.company_id WHERE k.company_id = {company} AND k.source_type = {type} AND k.source_id = {id}", token);
        return await db.Database.SqlQuery<long>(
            $"SELECT j.id AS [Value] FROM dbo.gl_journal j JOIN dbo.gl_source_key k ON k.id = j.source_key_id WHERE k.company_id = {company} AND k.source_type = {type} AND k.source_id = {id}")
            .SingleAsync(token);
    }

    private static Dictionary<string, string> PaymentValues(Fixture f, long journal, long sourceId, string reference) =>
        new()
        {
            ["company_id"] = $"{f.Company}", ["supplier_id"] = $"{f.Supplier}", ["source_type"] = "'PurchasePayment'",
            ["source_id"] = $"{sourceId}", ["source_version"] = "1", ["fingerprint"] = "'fp'", ["gl_journal_id"] = $"{journal}",
            ["business_date"] = "'2026-03-31'", ["bank_account_id"] = "7", ["bank_reference"] = $"N'{reference}'",
            ["base_currency"] = $"'{f.Currency}'", ["amount"] = "100", ["unapplied_amount"] = "100",
            ["created_at"] = "'2026-01-01'", ["created_by"] = "1", ["version"] = "1"
        };

    private static Dictionary<string, string> SettlementValues(Fixture f, long journal, long payment, long sourceId) =>
        new()
        {
            ["company_id"] = $"{f.Company}", ["supplier_id"] = $"{f.Supplier}", ["source_type"] = "'PaymentWriteOff'",
            ["source_id"] = $"{sourceId}", ["source_version"] = "1", ["fingerprint"] = "'fp'", ["gl_journal_id"] = $"{journal}",
            ["payment_id"] = $"{payment}", ["business_date"] = "'2026-03-31'", ["base_currency"] = $"'{f.Currency}'",
            ["total_amount"] = "10", ["created_at"] = "'2026-01-01'", ["created_by"] = "1", ["version"] = "1"
        };

    private static Dictionary<string, string> AllocationValues(Fixture f, long settlement, long payment, long payable) =>
        new()
        {
            ["company_id"] = $"{f.Company}", ["settlement_id"] = $"{settlement}", ["payment_id"] = $"{payment}",
            ["payable_id"] = $"{payable}", ["amount"] = "10", ["created_at"] = "'2026-01-01'", ["created_by"] = "1", ["version"] = "1"
        };

    private static string InsertSql(string table, Dictionary<string, string> values) =>
        $"INSERT dbo.{table} ({string.Join(',', values.Keys)}) VALUES ({string.Join(',', values.Values)})";

    private static async Task<long> InsertPaymentAsync(DbContext db, Fixture f, long journal, long sourceId, string reference, CancellationToken token)
    {
        await db.Database.ExecuteSqlRawAsync(InsertSql("ap_payment_source", PaymentValues(f, journal, sourceId, reference)), token);
        return await db.Database.SqlQuery<long>($"SELECT id AS [Value] FROM dbo.ap_payment_source WHERE gl_journal_id = {journal}").SingleAsync(token);
    }

    private static async Task<long> InsertSettlementAsync(DbContext db, Fixture f, long journal, long payment, long sourceId, CancellationToken token)
    {
        await db.Database.ExecuteSqlRawAsync(InsertSql("ap_payment_settlement", SettlementValues(f, journal, payment, sourceId)), token);
        return await db.Database.SqlQuery<long>($"SELECT id AS [Value] FROM dbo.ap_payment_settlement WHERE gl_journal_id = {journal}").SingleAsync(token);
    }

    private static Task<int> InsertAllocationAsync(DbContext db, Fixture f, long settlement, long payment, long payable, CancellationToken token) =>
        db.Database.ExecuteSqlRawAsync(InsertSql("ap_payment_allocation", AllocationValues(f, settlement, payment, payable)), token);

    private static Task<int> CountAsync(DbContext db, string table, long company, CancellationToken token) =>
        db.Database.SqlQueryRaw<int>($"SELECT COUNT(*) AS [Value] FROM dbo.{table} WHERE company_id = {company}").SingleAsync(token);

    private static async Task AssertRejectedAsync(DbContext db, string sql, int expected, CancellationToken token)
    {
        var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(sql, token));
        Assert.True(expected == error.Number, $"Expected {expected}, got {error.Number}: {error.Message}");
    }
}
