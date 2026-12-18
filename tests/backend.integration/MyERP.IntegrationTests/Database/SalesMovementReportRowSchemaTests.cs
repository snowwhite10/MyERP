using Microsoft.Data.SqlClient;

namespace MyERP.IntegrationTests.Database;

public sealed class SalesMovementReportRowSchemaTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task BI_SD_PERF_008_RowStoreHasCompanyBoundParentAndAggregateColumns()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*) FROM sys.columns
            WHERE object_id = OBJECT_ID('dbo.sal_report_movement_row')
              AND name IN ('company_id','manifest_id','ordinal','source_type','source_line_id',
                           'item_id','customer_id','currency','quantity','original_net',
                           'original_tax','original_gross','row_json','row_sha256')
            """;
        Assert.Equal(14, Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
            System.Globalization.CultureInfo.InvariantCulture));

        command.CommandText = """
            SELECT COUNT(*) FROM sys.foreign_keys
            WHERE parent_object_id = OBJECT_ID('dbo.sal_report_movement_row')
              AND referenced_object_id = OBJECT_ID('dbo.sal_report_manifest')
            """;
        Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
            System.Globalization.CultureInfo.InvariantCulture));

        command.CommandText = """
            SELECT COUNT(*) FROM sys.indexes
            WHERE object_id = OBJECT_ID('dbo.sal_report_movement_row')
              AND is_unique = 1 AND name IN ('ux_sal_report_movement_row_company_manifest_ordinal',
                                             'ux_sal_report_movement_row_company_manifest_source')
            """;
        Assert.Equal(2, Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
            System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task BI_SD_PERF_009_RowStoreRejectsDuplicateForeignCompanyAndInvalidAmounts()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqlTransaction)transaction;
        command.CommandText = """
            INSERT dbo.sal_report_manifest
                (company_id, created_at, created_by, version, actor_scope_digest, report_kind, from_date, through_date,
                 open_only, page_size, expires_at, rows_json, rows_sha256,
                 total_count, open_count, cancelled_count)
            OUTPUT INSERTED.id
            VALUES (1, '2028-02-29T08:00:00', 7, 1, REPLICATE('a', 64), 'SalesDetail', '2028-02-29', '2028-02-29',
                    0, 2, '2028-03-01T00:00:00+08:00', '[]', REPLICATE('b', 64), 0, 0, 0)
            """;
        var manifestId = Convert.ToInt64(await command.ExecuteScalarAsync(Ct),
            System.Globalization.CultureInfo.InvariantCulture);
        command.Parameters.Add(new SqlParameter("@manifestId", manifestId));
        command.CommandText = """
            INSERT dbo.sal_report_movement_row
                (company_id, created_at, created_by, version, manifest_id, ordinal, source_type,
                 source_line_id, item_id, customer_id, currency, quantity, row_json, row_sha256)
            VALUES (1, '2028-02-29T08:00:00', 7, 1, @manifestId, 1, 'Order',
                    101, 201, 301, 'TWD', 1.000000, '{}', REPLICATE('c', 64))
            """;
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Ct));
        await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync(Ct));
        command.CommandText = """
            INSERT dbo.sal_report_movement_row
                (company_id, created_at, created_by, version, manifest_id, ordinal, source_type,
                 source_line_id, item_id, customer_id, currency, quantity, row_json, row_sha256)
            VALUES (2, '2028-02-29T08:00:00', 7, 1, @manifestId, 2, 'Order',
                    102, 201, 301, 'TWD', 1.000000, '{}', REPLICATE('c', 64))
            """;
        await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync(Ct));
        command.CommandText = """
            INSERT dbo.sal_report_movement_row
                (company_id, created_at, created_by, version, manifest_id, ordinal, source_type,
                 source_line_id, item_id, customer_id, currency, quantity, original_net, row_json, row_sha256)
            VALUES (1, '2028-02-29T08:00:00', 7, 1, @manifestId, 2, 'Order',
                    102, 201, 301, 'TWD', 1.000000, -1.0000, '{}', REPLICATE('c', 64))
            """;
        await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync(Ct));
        await transaction.RollbackAsync(Ct);
    }
}
