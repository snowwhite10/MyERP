using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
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
        var record = await db.Set<InventoryReportManifestRecord>().AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == id && x.CompanyId == db.CurrentCompanyId, token);
        if (record is null || record.CreatedBy != actorId || record.ActorScopeDigest != actorScopeDigest
            || now >= record.ExpiresAt || record.FromDate != query.From || record.ThroughDate != query.Through
            || record.ItemId != query.ItemId || record.WarehouseId != query.WarehouseId
            || record.LocationId != query.LocationId || record.PageSize != query.PageSize)
            return null;
        if (!string.Equals(record.RowsSha256, Hash(record.RowsJson), StringComparison.Ordinal))
            throw new InvalidDataException("Saved inventory report source SHA-256 does not match.");
        InventoryMovementManifestRow[] rows;
        try { rows = JsonSerializer.Deserialize<InventoryMovementManifestRow[]>(record.RowsJson, JsonOptions)
            ?? throw new InvalidDataException("Saved inventory report source is null."); }
        catch (JsonException ex) { throw new InvalidDataException("Saved inventory report source is invalid.", ex); }
        if (rows.Length != record.TotalCount || rows.Select(x => x.Id).Distinct().Count() != rows.Length
            || rows.Any(x => x.Id <= 0 || x.Quantity <= 0 || x.BusinessDate > query.Through)
            || !rows.SequenceEqual(rows.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id)))
            throw new InvalidDataException("Saved inventory report source count or order is invalid.");
        return new InventoryMovementManifest(id, rows, record.ExpiresAt);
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
