using System.Data.Common;
using System.Transactions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MyERP.Shared.Infrastructure.Persistence;

/// <summary>Pool reuse can retain the isolation level of a completed transaction.</summary>
public sealed class SqlServerIsolationResetInterceptor : DbConnectionInterceptor
{
    private const string ResetSql = "SET TRANSACTION ISOLATION LEVEL READ COMMITTED";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (Transaction.Current is not null) return;
        using var command = connection.CreateCommand();
        command.CommandText = ResetSql;
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (Transaction.Current is not null) return;
        await using var command = connection.CreateCommand();
        command.CommandText = ResetSql;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
