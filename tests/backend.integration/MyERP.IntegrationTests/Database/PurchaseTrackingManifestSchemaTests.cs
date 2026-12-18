using Microsoft.Data.SqlClient;

namespace MyERP.IntegrationTests.Database;

public sealed class PurchaseTrackingManifestSchemaTests(TestDatabase database)
{
    [Fact]
    public async Task ManifestPersistsCompletePayloadAndRejectsInvalidRanges()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*) FROM sys.columns
            WHERE object_id = OBJECT_ID('dbo.pur_report_manifest')
              AND name IN ('company_id','actor_scope_digest','report_kind','from_date','through_date',
                           'partner_id','item_id','open_only','page_size','expires_at','rows_json',
                           'rows_sha256','total_count','open_count','cancelled_count')
            """;
        Assert.Equal(15, Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
            System.Globalization.CultureInfo.InvariantCulture));

        command.CommandText = """
            INSERT dbo.pur_report_manifest
                (company_id, created_at, created_by, version, actor_scope_digest, report_kind, from_date, through_date,
                 open_only, page_size, expires_at, rows_json, rows_sha256,
                 total_count, open_count, cancelled_count)
            OUTPUT INSERTED.id
            VALUES (1, '2028-02-29T08:00:00', 7, 1, REPLICATE('a', 64), 'PurchaseOrderTracking', '2028-02-28', '2028-02-29',
                    0, 2, '2028-03-01T00:00:00+08:00', '[]', REPLICATE('b', 64), 0, 0, 0)
            """;
        var id = Convert.ToInt64(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
            System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(id > 0);
        command.CommandText = "SELECT rows_json FROM dbo.pur_report_manifest WHERE id = @id";
        command.Parameters.AddWithValue("@id", id);
        Assert.Equal("[]", await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));

        command.Parameters.Clear();
        command.CommandText = """
            INSERT dbo.pur_report_manifest
                (company_id, created_at, created_by, version, actor_scope_digest, report_kind, from_date, through_date,
                 open_only, page_size, expires_at, rows_json, rows_sha256,
                 total_count, open_count, cancelled_count)
            VALUES (1, '2028-02-29T08:00:00', 7, 1, REPLICATE('a', 64), 'PurchaseOrderTracking', '2028-03-01', '2028-02-29',
                    0, 2, '2028-03-01T00:00:00+08:00', '[]', REPLICATE('b', 64), 0, 0, 0)
            """;
        await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
    }
}
