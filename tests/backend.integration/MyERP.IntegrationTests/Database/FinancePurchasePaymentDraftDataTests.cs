using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// 本檔的原始 SQL 片段全由測試常數與 Random 產生的數值組成，沒有外部輸入。
#pragma warning disable EF1002

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// WU-FI-006a1（FI-AP-PAY-DOC-001～007）：採購付款 Draft 表 <c>ap_purchase_payment_doc</c> 的真實 SQL 資料契約。
/// 每個拒絕情境同時核對錯誤碼與違反的約束名稱，避免由另一個約束擋下而誤判通過。服務與 API 見 <c>PurchasePaymentDraftHttpTests</c>。
/// </summary>
public sealed class FinancePurchasePaymentDraftDataTests(TestDatabase database)
{
    private const int Check = 547;
    private const int NullNotAllowed = 515;
    private const int Overflow = 8115;
    private const int Truncated = 2628;
    private const int UniqueIndex = 2601;
    private const string Table = "ap_purchase_payment_doc";
    private const string NumberKey = "ux_ap_purchase_payment_doc_company_id_document_no";
    private const string ReferenceKey = "ux_ap_purchase_payment_doc_company_id_bank_account_id_bank_reference";

    [Theory]
    [InlineData("amount", "0", "amount")]
    [InlineData("amount", "-0.0001", "amount")]
    [InlineData("amount", "0.00004", "amount")]
    [InlineData("supplier_id", "0", "refs")]
    [InlineData("supplier_id", "-1", "refs")]
    [InlineData("bank_account_id", "0", "refs")]
    [InlineData("bank_reference", "N''", "refs")]
    [InlineData("bank_reference", "N'   '", "refs")]
    [InlineData("document_no", "' '", "refs")]
    [InlineData("currency", "'twd'", "currency")]
    [InlineData("currency", "'T1D'", "currency")]
    [InlineData("currency", "'TW'", "currency")]
    [InlineData("status", "'Voided'", "status")]
    [InlineData("status", "''", "status")]
    [InlineData("custom_fields", "N'{{'", "custom_fields_json")]
    public async Task InvalidColumnIsRefusedByItsCheck(string column, string value, string check)
    {
        // FI-AP-PAY-DOC-001：0.00004 捨入為 0.0000 後仍須拒絕。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var values = Values(NewCompany(), "PP-1", "REF-1");
        values[column] = value;
        await AssertRejectedAsync(db, InsertSql(values), Check, $"ck_{Table}_{check}", token);
    }

    [Theory]
    [InlineData("bank_reference", "REPLICATE(N'R', 51)", Truncated)]
    [InlineData("remark", "REPLICATE(N'M', 501)", Truncated)]
    [InlineData("document_no", "REPLICATE('D', 31)", Truncated)]
    [InlineData("amount", "1000000000000000", Overflow)]
    [InlineData("business_date", "NULL", NullNotAllowed)]
    [InlineData("bank_reference", "NULL", NullNotAllowed)]
    public async Task ValueOutsideTheColumnTypeIsRefused(string column, string value, int expected)
    {
        // FI-AP-PAY-DOC-002
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var values = Values(NewCompany(), "PP-1", "REF-1");
        values[column] = value;
        await AssertRejectedAsync(db, InsertSql(values), expected, null, token);
    }

    [Fact]
    public async Task LongestAndSmallestValuesAreSavedExactly()
    {
        // FI-AP-PAY-DOC-003
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var company = NewCompany();
        var largest = Values(company, "PP-1", "REF-1");
        largest["amount"] = "999999999999999.9999";
        largest["bank_reference"] = "REPLICATE(N'銀', 50)";
        largest["remark"] = "REPLICATE(N'註', 500)";
        largest["document_no"] = "REPLICATE('D', 30)";
        largest["business_date"] = "'2028-02-29'";
        largest["custom_fields"] = "N'{{\"a\":1}}'";
        var smallest = Values(company, "PP-2", "REF-2");
        smallest["amount"] = "0.0001";
        smallest["business_date"] = "'2026-12-31'";
        await db.Database.ExecuteSqlRawAsync(InsertSql(largest), token);
        await db.Database.ExecuteSqlRawAsync(InsertSql(smallest), token);

        var saved = await db.Database.SqlQuery<string>(
            $"SELECT CONCAT(amount,'|',LEN(bank_reference),'|',LEN(remark),'|',LEN(document_no),'|',business_date) AS [Value] FROM dbo.ap_purchase_payment_doc WHERE company_id = {company}").ToListAsync(token);
        Assert.Equal(["0.0001|5||4|2026-12-31", "999999999999999.9999|50|500|30|2028-02-29"], saved.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Draft", true)]
    [InlineData("Rejected", true)]
    [InlineData("Pending", false)]
    [InlineData("Approved", false)]
    [InlineData("Posted", false)]
    public async Task OnlyDraftAndRejectedRowsCanBeSoftDeleted(string status, bool allowed)
    {
        // FI-AP-PAY-DOC-004：五種狀態都可存為未刪除；刪除旗標與刪除時間必須一致。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var company = NewCompany();
        var values = Values(company, "PP-1", "REF-1");
        values["status"] = $"'{status}'";
        await db.Database.ExecuteSqlRawAsync(InsertSql(values), token);

        const string deletedCheck = $"ck_{Table}_deleted";
        await AssertRejectedAsync(db, $"UPDATE dbo.{Table} SET is_deleted = 1 WHERE company_id = {company}", Check, deletedCheck, token);
        await AssertRejectedAsync(db, $"UPDATE dbo.{Table} SET deleted_at = '2026-01-02' WHERE company_id = {company}", Check, deletedCheck, token);
        var delete = $"UPDATE dbo.{Table} SET is_deleted = 1, deleted_at = '2026-01-02' WHERE company_id = {company}";
        if (allowed)
        {
            Assert.Equal(1, await db.Database.ExecuteSqlRawAsync(delete, token));
            // 已刪除的單據不可再進入審批或過帳狀態。
            await AssertRejectedAsync(db, $"UPDATE dbo.{Table} SET status = 'Pending' WHERE company_id = {company}", Check, deletedCheck, token);
        }
        else
        {
            await AssertRejectedAsync(db, delete, Check, deletedCheck, token);
        }

        Assert.Equal($"{status}|{(allowed ? 1 : 0)}", await db.Database.SqlQuery<string>(
            $"SELECT CONCAT(status,'|',is_deleted) AS [Value] FROM dbo.ap_purchase_payment_doc WHERE company_id = {company}").SingleAsync(token));
    }

    [Fact]
    public async Task DocumentNumberStaysUniqueWithinCompanyEvenAfterDelete()
    {
        // FI-AP-PAY-DOC-005
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var company = NewCompany();
        await db.Database.ExecuteSqlRawAsync(InsertSql(Values(company, "PP-1", "REF-1")), token);
        await AssertRejectedAsync(db, InsertSql(Values(company, "PP-1", "REF-2")), UniqueIndex, NumberKey, token);
        await SoftDeleteAsync(db, company, "PP-1", token);
        await AssertRejectedAsync(db, InsertSql(Values(company, "PP-1", "REF-2")), UniqueIndex, NumberKey, token);
        await db.Database.ExecuteSqlRawAsync(InsertSql(Values(company + 1, "PP-1", "REF-1")), token);
        Assert.Equal((1, 1), (await CountAsync(db, company, token), await CountAsync(db, company + 1, token)));
    }

    [Fact]
    public async Task LiveBankReferenceIsUniqueUntilItsDraftIsDeleted()
    {
        // FI-AP-PAY-DOC-006：不分大小寫；其他銀行帳戶、其他公司獨立；刪除釋放參考，但還原已被重用的參考須拒絕。
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var company = NewCompany();
        await db.Database.ExecuteSqlRawAsync(InsertSql(Values(company, "PP-1", "REF-1")), token);
        await AssertRejectedAsync(db, InsertSql(Values(company, "PP-2", "REF-1")), UniqueIndex, ReferenceKey, token);
        await AssertRejectedAsync(db, InsertSql(Values(company, "PP-2", "ref-1")), UniqueIndex, ReferenceKey, token);

        var otherBank = Values(company, "PP-2", "REF-1");
        otherBank["bank_account_id"] = "8";
        await db.Database.ExecuteSqlRawAsync(InsertSql(otherBank), token);
        await db.Database.ExecuteSqlRawAsync(InsertSql(Values(company + 1, "PP-1", "REF-1")), token);

        await SoftDeleteAsync(db, company, "PP-1", token);
        await db.Database.ExecuteSqlRawAsync(InsertSql(Values(company, "PP-3", "REF-1")), token);
        await AssertRejectedAsync(db,
            $"UPDATE dbo.{Table} SET is_deleted = 0, deleted_at = NULL WHERE company_id = {company} AND document_no = 'PP-1'",
            UniqueIndex, ReferenceKey, token);
        Assert.Equal((3, 1), (await CountAsync(db, company, token), await CountAsync(db, company + 1, token)));
    }

    [Fact]
    public async Task RefusedRowInAMultiRowInsertSavesNoRow()
    {
        // FI-AP-PAY-DOC-007
        await using var db = database.CreateRawContext();
        var token = TestContext.Current.CancellationToken;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var company = NewCompany();
        var good = Values(company, "PP-1", "REF-1");
        var bad = Values(company, "PP-2", "REF-2");
        bad["amount"] = "0";
        await AssertRejectedAsync(db, $"{InsertSql(good)}, ({string.Join(',', bad.Values)})", Check, $"ck_{Table}_amount", token);
        Assert.Equal(0, await CountAsync(db, company, token));
    }

    private static long NewCompany() => Random.Shared.NextInt64(92_000_000, 93_000_000) * 10;

    private static Dictionary<string, string> Values(long company, string number, string reference) =>
        new()
        {
            ["company_id"] = $"{company}", ["document_no"] = $"'{number}'", ["supplier_id"] = "901",
            ["business_date"] = "'2026-03-31'", ["currency"] = "'TWD'", ["amount"] = "100", ["bank_account_id"] = "7",
            ["bank_reference"] = $"N'{reference}'", ["remark"] = "NULL", ["status"] = "'Draft'", ["custom_fields"] = "NULL",
            ["is_deleted"] = "0", ["deleted_at"] = "NULL", ["created_at"] = "'2026-01-01'", ["created_by"] = "1", ["version"] = "1"
        };

    private static string InsertSql(Dictionary<string, string> values) =>
        $"INSERT dbo.{Table} ({string.Join(',', values.Keys)}) VALUES ({string.Join(',', values.Values)})";

    private static async Task SoftDeleteAsync(DbContext db, long company, string number, CancellationToken token) =>
        Assert.Equal(1, await db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.ap_purchase_payment_doc SET is_deleted = 1, deleted_at = '2026-01-02' WHERE company_id = {company} AND document_no = {number}", token));

    private static Task<int> CountAsync(DbContext db, long company, CancellationToken token) =>
        db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_payment_doc WHERE company_id = {company}").SingleAsync(token);

    private static async Task AssertRejectedAsync(DbContext db, string sql, int expected, string? constraint, CancellationToken token)
    {
        var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(sql, token));
        Assert.True(expected == error.Number, $"Expected {expected}, got {error.Number}: {error.Message}");
        if (constraint is not null)
            Assert.Contains(constraint, error.Message, StringComparison.Ordinal);
    }
}
