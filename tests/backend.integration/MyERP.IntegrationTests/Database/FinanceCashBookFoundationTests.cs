using Microsoft.Data.SqlClient;

namespace MyERP.IntegrationTests.Database;

public sealed class FinanceCashBookFoundationTests(TestDatabase database)
{
    private static readonly string[] RequiredColumns =
    [
        "id", "company_id", "fund_account_id", "gl_account_id", "journal_id", "journal_line_id",
        "source_key_id", "business_date", "posted_at", "debit", "credit", "base_currency"
    ];

    [Fact]
    public async Task CashLegProjectionHasSavedPostingIdentityAndNoMutableBalance()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'fi_cash_book_line'
            """;
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
                columns.Add(reader.GetString(0));

        Assert.True(columns.IsSupersetOf(RequiredColumns),
            "FI cash book must persist the original fund and GL posting identity.");
        Assert.DoesNotContain("current_balance", columns);
        Assert.DoesNotContain("opening_balance", columns);

        command.CommandText = """
            SELECT name FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.fi_cash_book_line')
            """;
        var indexes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
                indexes.Add(reader.GetString(0));
        Assert.Contains("ux_fi_cash_book_line_company_journal_line", indexes);
        Assert.Contains("ix_fi_cash_book_line_company_fund_date_posted", indexes);

        command.CommandText = """
            SELECT name FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID('dbo.fi_cash_book_line')
            UNION ALL
            SELECT name FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('dbo.fi_cash_book_line')
            """;
        var guards = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
                guards.Add(reader.GetString(0));
        Assert.Contains("ck_fi_cash_book_line_side", guards);
        Assert.Contains("ck_fi_cash_book_line_currency", guards);
        Assert.Contains("fk_fi_cash_book_line_gl_journal_company_id_source_key_id_journal_id", guards);
        Assert.Contains("fk_fi_cash_book_line_gl_journal_line_company_id_journal_id_journal_line_id_gl_account_id", guards);
    }
}
