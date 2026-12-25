using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Inventory.Application;

/// <summary>INV owner of the durable, reauthorised Posted low-stock as-of source.</summary>
public sealed class InventoryLowStockSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IClock clock) : IInventoryLowStockSource
{
    public const string ViewPermission = "INV.SAFETY_STOCK.VIEW";
    private const int MaxSourceRows = 100000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private sealed record Threshold(long Id, long ItemId, long WarehouseId, decimal Minimum);
    private sealed record Movement(long Id, long ItemId, long WarehouseId, StockMovementDirection Direction,
        decimal Quantity, DateOnly BusinessDate);
    private sealed record Payload(Threshold[] Thresholds, Movement[] Movements);

    public async Task<InventoryLowStockSnapshot> CaptureAsync(DateOnly asOf, long? warehouseId,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        Validate(asOf, warehouseId);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);
        var thresholdsQuery = db.Set<SafetyStockThreshold>().AsNoTracking()
            .Where(x => x.CompanyId == actor.CompanyId);
        var movementsQuery = db.Set<StockMovement>().AsNoTracking()
            .Where(x => x.CompanyId == actor.CompanyId && x.BusinessDate <= asOf);
        if (warehouseId is long warehouse)
        {
            thresholdsQuery = thresholdsQuery.Where(x => x.WarehouseId == warehouse);
            movementsQuery = movementsQuery.Where(x => x.WarehouseId == warehouse);
        }
        // Only movements for live threshold keys contribute; an unconfigured warehouse is excluded.
        movementsQuery = movementsQuery.Where(m => thresholdsQuery.Any(t => t.ItemId == m.ItemId
            && t.WarehouseId == m.WarehouseId));
        var thresholds = await thresholdsQuery.OrderBy(x => x.Id)
            .Select(x => new Threshold(x.Id, x.ItemId, x.WarehouseId, x.MinimumQuantity))
            .Take(MaxSourceRows + 1).ToArrayAsync(cancellationToken);
        var movements = await movementsQuery.OrderBy(x => x.Id)
            .Select(x => new Movement(x.Id, x.ItemId, x.WarehouseId, x.Direction, x.Quantity, x.BusinessDate))
            .Take(MaxSourceRows + 1).ToArrayAsync(cancellationToken);
        if (thresholds.Length > MaxSourceRows || movements.Length > MaxSourceRows) throw SourceLimit();
        var lowCount = Calculate(actor.CompanyId, asOf, warehouseId, thresholds, movements);
        var json = JsonSerializer.Serialize(new Payload(thresholds, movements), JsonOptions);
        // Use the persisted datetime2(6) value for both the initial response and later reads.
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = new InventoryLowStockManifestRecord
        {
            CompanyId = actor.CompanyId, CreatedBy = actor.UserId, CreatedAt = capturedAt.DateTime,
            ActorScopeDigest = ActorDigest(actor), AsOfDate = asOf, WarehouseId = warehouseId,
            ExpiresAt = capturedAt.AddMinutes(10), RowsJson = json, RowsSha256 = Digest(json),
            ThresholdCount = thresholds.Length, MovementCount = movements.Length, LowCount = lowCount
        };
        db.Set<InventoryLowStockManifestRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new InventoryLowStockSnapshot(record.Id, asOf, warehouseId, capturedAt,
            record.ExpiresAt, lowCount, thresholds.Length);
    }

    public async Task<InventoryLowStockSnapshot> ReadAsync(long manifestId, DateOnly asOf, long? warehouseId,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        Validate(asOf, warehouseId);
        if (manifestId <= 0) throw InvalidManifest();
        var record = await db.Set<InventoryLowStockManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == manifestId && x.CompanyId == actor.CompanyId, cancellationToken);
        if (record is null || record.CreatedBy != actor.UserId || record.ActorScopeDigest != ActorDigest(actor)
            || record.AsOfDate != asOf || record.WarehouseId != warehouseId || clock.Now >= record.ExpiresAt)
            throw InvalidManifest();
        if (record.RowsSha256.Length != 64 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(record.RowsSha256), Encoding.ASCII.GetBytes(Digest(record.RowsJson))))
            throw Incomplete();
        Payload payload;
        try { payload = JsonSerializer.Deserialize<Payload>(record.RowsJson, JsonOptions) ?? throw Incomplete(); }
        catch (JsonException) { throw Incomplete(); }
        if (payload.Thresholds is null || payload.Movements is null
            || payload.Thresholds.Length != record.ThresholdCount || payload.Movements.Length != record.MovementCount
            || Calculate(actor.CompanyId, asOf, warehouseId, payload.Thresholds, payload.Movements) != record.LowCount)
            throw Incomplete();
        return new InventoryLowStockSnapshot(record.Id, asOf, warehouseId,
            new DateTimeOffset(record.CreatedAt, clock.Offset), record.ExpiresAt,
            record.LowCount, record.ThresholdCount);
    }

    private static int Calculate(long companyId, DateOnly asOf, long? warehouseId,
        Threshold[] thresholds, Movement[] movements)
    {
        if (companyId <= 0 || thresholds.Any(x => x.Id <= 0 || x.ItemId <= 0 || x.WarehouseId <= 0
                || x.Minimum <= 0 || decimal.Round(x.Minimum, 6) != x.Minimum
                || warehouseId is not null && x.WarehouseId != warehouseId)
            || movements.Any(x => x.Id <= 0 || x.ItemId <= 0 || x.WarehouseId <= 0
                || x.Quantity <= 0 || decimal.Round(x.Quantity, 6) != x.Quantity
                || x.BusinessDate > asOf || !Enum.IsDefined(x.Direction)
                || warehouseId is not null && x.WarehouseId != warehouseId)
            || thresholds.Select(x => x.Id).Distinct().Count() != thresholds.Length
            || movements.Select(x => x.Id).Distinct().Count() != movements.Length
            || thresholds.Select(x => (x.ItemId, x.WarehouseId)).Distinct().Count() != thresholds.Length)
            throw Incomplete();
        try
        {
            var balances = new Dictionary<(long, long), decimal>();
            foreach (var movement in movements)
            {
                var key = (movement.ItemId, movement.WarehouseId);
                balances[key] = checked(balances.GetValueOrDefault(key) +
                    (movement.Direction == StockMovementDirection.In ? movement.Quantity : -movement.Quantity));
            }
            return thresholds.Count(x => balances.GetValueOrDefault((x.ItemId, x.WarehouseId)) < x.Minimum);
        }
        catch (OverflowException) { throw Incomplete(); }
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId || actor.UserId <= 0
            || actor.FilterFor(ViewPermission) is null)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "INV safety stock view permission is required.");
        // Thresholds and movements do not persist an owning branch or actor. Narrow scopes fail closed.
        if (actor.FilterFor(ViewPermission)!.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company scope is required for aggregate low stock.");
        return actor;
    }

    private static void Validate(DateOnly asOf, long? warehouseId)
    {
        if (asOf == default) throw new RequestValidationException("asOf", "Choose an as-of date.");
        if (warehouseId is <= 0) throw new RequestValidationException("warehouseId", "Warehouse id must be positive.");
    }

    private static string ActorDigest(UserCompanyAuthorization actor)
    {
        var scope = actor.FilterFor(ViewPermission)!;
        var canonical = string.Join('|', "v1", actor.UserId.ToString(CultureInfo.InvariantCulture),
            actor.CompanyId.ToString(CultureInfo.InvariantCulture), actor.IsFullAccess ? "1" : "0",
            scope.EffectiveScope.ToString(), actor.BranchId?.ToString(CultureInfo.InvariantCulture) ?? "",
            actor.DepartmentId?.ToString(CultureInfo.InvariantCulture) ?? "",
            string.Join(',', actor.RoleIds.OrderBy(x => x)),
            string.Join(',', actor.Permissions.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => x.Key + ":" + x.Value)));
        return Digest("MyERP.INV.LowStockActor.v1\n" + canonical);
    }

    private static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static BusinessRuleException Incomplete() => new("INV.LOW_STOCK.SOURCE_INCOMPLETE", "Saved low-stock evidence is incomplete.");
    private static BusinessRuleException SourceLimit() => new("INV.LOW_STOCK.SOURCE_LIMIT", "Low-stock source exceeds the capture limit.");
    private static ConflictException InvalidManifest() => new("INV.LOW_STOCK.MANIFEST_INVALID", "Low-stock capture is unavailable or expired.");
}
