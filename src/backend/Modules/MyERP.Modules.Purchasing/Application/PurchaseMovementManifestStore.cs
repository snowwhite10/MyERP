using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>Persists the same complete movement source rows for detail and both summary views.</summary>
public sealed class PurchaseMovementManifestStore(MyErpDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<long> SaveAsync(OperationalReportBinding binding, PurchaseMovementManifest manifest,
        long actorId, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken token)
    {
        if (!MovementKind(binding.Kind) || binding.CompanyId <= 0 || actorId <= 0 || expiresAt <= now)
            throw new ArgumentException("Invalid purchase movement manifest binding.", nameof(binding));
        var json = JsonSerializer.Serialize(manifest.Rows, JsonOptions);
        var record = new PurchaseReportManifestRecord
        {
            CompanyId = binding.CompanyId, CreatedBy = actorId, CreatedAt = now.DateTime, Version = 1,
            ActorScopeDigest = binding.ActorScopeDigest, ReportKind = binding.Kind.ToString(),
            FromDate = binding.From, ThroughDate = binding.Through, PartnerId = binding.PartnerId,
            ItemId = binding.ItemId, OpenOnly = false, PageSize = binding.PageSize,
            ExpiresAt = expiresAt, RowsJson = json, RowsSha256 = Digest(json),
            TotalCount = manifest.Count, OpenCount = 0, CancelledCount = 0
        };
        db.Set<PurchaseReportManifestRecord>().Add(record);
        await db.SaveChangesAsync(token);
        return record.Id;
    }

    public async Task<PurchaseMovementManifest?> LoadAsync(OperationalReportBinding binding, long id,
        DateTimeOffset now, CancellationToken token)
    {
        if (id <= 0 || !MovementKind(binding.Kind)) return null;
        var record = await db.Set<PurchaseReportManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == binding.CompanyId, token);
        if (record is null || now >= record.ExpiresAt || record.ReportKind != binding.Kind.ToString()
            || record.ActorScopeDigest != binding.ActorScopeDigest || record.FromDate != binding.From
            || record.ThroughDate != binding.Through || record.PartnerId != binding.PartnerId
            || record.ItemId != binding.ItemId || record.OpenOnly || record.PageSize != binding.PageSize)
            return null;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Digest(record.RowsJson)),
                Encoding.ASCII.GetBytes(record.RowsSha256)))
            throw new InvalidDataException("Saved purchase movement manifest digest is invalid.");
        try
        {
            var rows = JsonSerializer.Deserialize<PurchaseDetailRow[]>(record.RowsJson, JsonOptions)
                ?? throw new JsonException("Manifest rows are missing.");
            var manifest = PurchaseMovementManifest.Create(rows);
            if (manifest.Count != record.TotalCount || record.OpenCount != 0 || record.CancelledCount != 0)
                throw new InvalidDataException("Saved purchase movement manifest count disagrees with its rows.");
            return manifest;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Saved purchase movement manifest rows are invalid.", ex);
        }
    }

    private static bool MovementKind(OperationalReportKind kind) => kind is OperationalReportKind.PurchaseDetail
        or OperationalReportKind.PurchaseByProduct or OperationalReportKind.PurchaseBySupplier;
    private static string Digest(string json) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
}
