using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// WU-BI-003a1（SD-KPI-APPROVAL-004～006）：<c>sal_order.first_approved_at</c> 的真實 SQL 不可改寫契約。
/// 觸發器拒絕時會回滾整個交易，所以各案例以獨立公司直接保存，不用外層交易。核准服務見 <c>SalesOrderSubmissionTransactionTests</c>。
/// </summary>
public sealed class SalesOrderFirstApprovalDataTests(TestDatabase database)
{
    private const int FirstApprovalImmutable = 51043;
    private const string First = "2026-01-31 23:59:59.999999";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null)]
    [InlineData("2026-01-31 23:59:59.999998")]
    [InlineData("2026-02-01 00:00:00.000000")]
    public async Task SavedFirstApprovalCannotBeClearedOrMovedByOneMicrosecond(string? changed)
    {
        // SD-KPI-APPROVAL-004
        await using var db = database.CreateRawContext();
        var company = NewCompany();
        await InsertAsync(db, company, "SO-1", "Approved", First);

        await AssertImmutableAsync(() => db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.sal_order SET first_approved_at = CAST({changed} AS datetime2(6)) WHERE company_id = {company}", Ct));

        Assert.Equal([$"SO-1|Approved|{First}|{First}"], await ReadAsync(db, company));
    }

    [Fact]
    public async Task FirstApprovalIsSetOnceAndLaterChangesOfTheOrderKeepIt()
    {
        // SD-KPI-APPROVAL-005：由空值寫入一次；之後同值保存、較晚的 approved_at 及取消都可以，首次時間不變。
        await using var db = database.CreateRawContext();
        var company = NewCompany();
        await InsertAsync(db, company, "SO-1", "Pending", null);
        Assert.Equal(1, await db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.sal_order SET status = 'Approved', approved_at = {First}, first_approved_at = {First} WHERE company_id = {company}", Ct));
        Assert.Equal(1, await db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.sal_order SET approved_at = '2026-03-01', first_approved_at = {First} WHERE company_id = {company}", Ct));
        Assert.Equal(1, await db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.sal_order SET status = 'Cancelled' WHERE company_id = {company}", Ct));

        Assert.Equal([$"SO-1|Cancelled|2026-03-01 00:00:00.000000|{First}"], await ReadAsync(db, company));
        await AssertImmutableAsync(() => db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.sal_order SET first_approved_at = approved_at WHERE company_id = {company}", Ct));
    }

    [Fact]
    public async Task OneProtectedRowRefusesTheWholeStatement()
    {
        // SD-KPI-APPROVAL-006：SO-1 沒有首次時間，單獨可以寫入；與已有時間的 SO-2 同句時兩列都不變。
        await using var db = database.CreateRawContext();
        var company = NewCompany();
        await InsertAsync(db, company, "SO-1", "Approved", null);
        await InsertAsync(db, company, "SO-2", "Approved", First);

        await AssertImmutableAsync(() => db.Database.ExecuteSqlAsync(
            $"UPDATE dbo.sal_order SET first_approved_at = '2026-02-28' WHERE company_id = {company}", Ct));

        Assert.Equal(["SO-1|Approved||", $"SO-2|Approved|{First}|{First}"], await ReadAsync(db, company));
    }

    private static long NewCompany() => Random.Shared.NextInt64(93_000_000, 94_000_000) * 10;

    private static async Task InsertAsync(DbContext db, long company, string number, string status, string? approvedAt) =>
        Assert.Equal(1, await db.Database.ExecuteSqlAsync($"""
            INSERT dbo.sal_order (document_no, customer_id, customer_code, customer_name, business_date, currency_code,
                base_currency_code, exchange_rate, status, original_net, original_tax, original_gross, base_net, base_tax,
                base_gross, approved_at, first_approved_at, is_deleted, company_id, created_at, created_by, version, owner_user_id)
            VALUES ({number}, 901, N'C-1', N'Customer', '2026-01-15', 'TWD', 'TWD', 1, {status}, 100, 5, 105, 100, 5, 105,
                {approvedAt}, {approvedAt}, 0, {company}, '2026-01-15', 1, 1, 1)
            """, Ct));

    private static Task<List<string>> ReadAsync(DbContext db, long company) =>
        db.Database.SqlQuery<string>($"""
            SELECT CONCAT(document_no, '|', status, '|', CONVERT(varchar(26), approved_at, 121), '|',
                CONVERT(varchar(26), first_approved_at, 121)) AS [Value]
            FROM dbo.sal_order WHERE company_id = {company} ORDER BY document_no OFFSET 0 ROWS
            """).ToListAsync(Ct);

    private static async Task AssertImmutableAsync(Func<Task> change) =>
        Assert.Equal(FirstApprovalImmutable, (await Assert.ThrowsAsync<SqlException>(change)).Number);
}
