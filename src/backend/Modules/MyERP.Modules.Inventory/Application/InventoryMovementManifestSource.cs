using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using MyERP.Modules.Inventory.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Inventory.Application;

public sealed record InventoryMovementManifestQuery(DateOnly From, DateOnly Through, long? ItemId,
    long? WarehouseId, long? LocationId, int PageSize);

public sealed record InventoryMovementManifestRow(long Id, string SourceType, long SourceId, int SourceLineNo,
    StockMovementDirection Direction, long ItemId, long WarehouseId, long? LocationId,
    decimal Quantity, DateOnly BusinessDate, DateTime PostedAt);

public sealed record InventoryMovementManifest(long Id, IReadOnlyList<InventoryMovementManifestRow> Rows,
    DateTimeOffset ExpiresAt);

/// <summary>INV 擁有者在單一 SQL Snapshot 保存含期初的完整 Posted 流水集合；呼叫者須在續頁重驗授權。</summary>
public sealed class InventoryMovementManifestSource(MyErpDbContext db)
{
    public const int MaxRows = 100000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<InventoryMovementManifest> CaptureAsync(InventoryMovementManifestQuery query,
        string actorScopeDigest, long actorId, DateTimeOffset now, CancellationToken token)
    {
        Validate(query, actorScopeDigest, actorId);
        var companyId = db.CurrentCompanyId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var source = db.Set<StockMovement>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate <= query.Through);
        if (query.ItemId is { } item) source = source.Where(x => x.ItemId == item);
        if (query.WarehouseId is { } warehouse) source = source.Where(x => x.WarehouseId == warehouse);
        if (query.LocationId is { } location) source = source.Where(x => x.LocationId == location);
        var rows = await source.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id)
            .Select(x => new InventoryMovementManifestRow(x.Id, x.SourceType, x.SourceId, x.SourceLineNo,
                x.Direction, x.ItemId, x.WarehouseId, x.LocationId, x.Quantity, x.BusinessDate, x.PostedAt))
            .Take(MaxRows + 1).ToArrayAsync(token);
        if (rows.Length > MaxRows)
            throw new BusinessRuleException("INV.REPORT.SOURCE_LIMIT", "The report source has too many movements; narrow the filters.");
        var json = JsonSerializer.Serialize(rows, JsonOptions);
        var record = new InventoryReportManifestRecord
        {
            CompanyId = companyId, CreatedBy = actorId, CreatedAt = now.DateTime,
            ActorScopeDigest = actorScopeDigest, FromDate = query.From, ThroughDate = query.Through,
            ItemId = query.ItemId, WarehouseId = query.WarehouseId, LocationId = query.LocationId,
            PageSize = query.PageSize, ExpiresAt = now.AddMinutes(10), RowsJson = json,
            RowsSha256 = Hash(json), TotalCount = rows.Length
        };
        db.Set<InventoryReportManifestRecord>().Add(record);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new InventoryMovementManifest(record.Id, rows, record.ExpiresAt);
    }

    public async Task<InventoryMovementManifest?> LoadAsync(long id, InventoryMovementManifestQuery query,
        string actorScopeDigest, long actorId, DateTimeOffset now, CancellationToken token)
    {
        Validate(query, actorScopeDigest, actorId);
        if (id <= 0) return null;
        // 先只讀表頭（不含 rows_json），綁定不符即不讀大欄位。
        var record = await db.Set<InventoryReportManifestRecord>().AsNoTracking()
            .Where(x => x.Id == id && x.CompanyId == db.CurrentCompanyId)
            .Select(x => new
            {
                x.CreatedBy, x.ActorScopeDigest, x.ExpiresAt, x.FromDate, x.ThroughDate, x.ItemId, x.WarehouseId,
                x.LocationId, x.PageSize, x.RowsSha256, x.TotalCount
            }).SingleOrDefaultAsync(token);
        if (record is null || record.CreatedBy != actorId || record.ActorScopeDigest != actorScopeDigest
            || now >= record.ExpiresAt || record.FromDate != query.From || record.ThroughDate != query.Through
            || record.ItemId != query.ItemId || record.WarehouseId != query.WarehouseId
            || record.LocationId != query.LocationId || record.PageSize != query.PageSize)
            return null;
        var json = await ReadRowsJsonAsync(id, token)
            ?? throw new InvalidDataException("Saved inventory report source disappeared.");
        if (!string.Equals(record.RowsSha256, Hash(json), StringComparison.Ordinal))
            throw new InvalidDataException("Saved inventory report source SHA-256 does not match.");
        InventoryMovementManifestRow[] rows;
        try { rows = JsonSerializer.Deserialize<InventoryMovementManifestRow[]>(json, JsonOptions)
            ?? throw new InvalidDataException("Saved inventory report source is null."); }
        catch (JsonException ex) { throw new InvalidDataException("Saved inventory report source is invalid.", ex); }
        if (rows.Length != record.TotalCount || rows.Select(x => x.Id).Distinct().Count() != rows.Length
            || rows.Any(x => x is null || !IsComplete(x, query))
            || !rows.SequenceEqual(rows.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id)))
            throw new InvalidDataException("Saved inventory report source count, order, filter or reference is invalid.");
        return new InventoryMovementManifest(id, rows, record.ExpiresAt);
    }

    /// <summary>
    /// ADR-264：保存列必須保有原始異動的完整參照（來源類型／ID／行號、物料、倉庫、可空儲位、合法方向），
    /// 且仍符合保存時的物料／倉庫／儲位篩選與截止日；否則整份來源視為不完整，不以部分列回應。
    /// </summary>
    private static bool IsComplete(InventoryMovementManifestRow row, InventoryMovementManifestQuery query) =>
        row.Id > 0 && row.Quantity > 0 && row.BusinessDate <= query.Through && row.BusinessDate != default
        && !string.IsNullOrWhiteSpace(row.SourceType) && row.SourceId > 0 && row.SourceLineNo > 0
        && Enum.IsDefined(row.Direction) && row.ItemId > 0 && row.WarehouseId > 0 && row.LocationId is null or > 0
        && (query.ItemId is not { } item || row.ItemId == item)
        && (query.WarehouseId is not { } warehouse || row.WarehouseId == warehouse)
        && (query.LocationId is not { } location || row.LocationId == location);

    /// <summary>
    /// ADR-264：100,000 列的 rows_json 約 40 MB；一般非同步讀取大字串在 SqlClient 上逐封包重組，單次載入逾 40 秒。
    /// 以 SequentialAccess＋TextReader 分段串流讀取，避免續頁被高量來源拖慢。
    /// </summary>
    private async Task<string?> ReadRowsJsonAsync(long id, CancellationToken token)
    {
        var entity = db.Model.FindEntityType(typeof(InventoryReportManifestRecord))!;
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var rowsColumn = entity.FindProperty(nameof(InventoryReportManifestRecord.RowsJson))!.GetColumnName(table)!;
        var idColumn = entity.FindProperty(nameof(InventoryReportManifestRecord.Id))!.GetColumnName(table)!;
        var companyColumn = entity.FindProperty(nameof(InventoryReportManifestRecord.CompanyId))!.GetColumnName(table)!;
        var tableName = entity.GetSchema() is { } schema ? $"[{schema}].[{table.Name}]" : $"[{table.Name}]";
        var connection = db.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened) await db.Database.OpenConnectionAsync(token);
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = $"SELECT [{rowsColumn}] FROM {tableName} WHERE [{idColumn}] = @id AND [{companyColumn}] = @company";
            AddParameter(command, "@id", id);
            AddParameter(command, "@company", db.CurrentCompanyId!.Value);
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, token);
            if (!await reader.ReadAsync(token) || await reader.IsDBNullAsync(0, token)) return null;
            using var text = reader.GetTextReader(0);
            return await text.ReadToEndAsync(token);
        }
        finally
        {
            if (opened) await db.Database.CloseConnectionAsync();
        }
    }

    private static void AddParameter(DbCommand command, string name, long value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = DbType.Int64;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private void Validate(InventoryMovementManifestQuery query, string digest, long actorId)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (db.CurrentCompanyId is not > 0 || actorId <= 0 || digest is null || digest.Length != 64
            || digest.Any(c => c is not (>= '0' and <= '9' or >= 'a' and <= 'f')))
            throw new ArgumentException("A company actor and scope digest are required.");
        if (query.From == default || query.Through < query.From
            || query.Through.DayNumber - query.From.DayNumber >= 366 || query.PageSize is < 1 or > 200
            || query.ItemId is <= 0 || query.WarehouseId is <= 0 || query.LocationId is <= 0)
            throw new RequestValidationException("query", "Inventory report filters are invalid.");
    }

    private static string Hash(string json) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
}
