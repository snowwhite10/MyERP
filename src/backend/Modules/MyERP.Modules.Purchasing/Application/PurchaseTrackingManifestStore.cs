using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>Durable PUR owner store for the complete tracking source set. Callers issue a cursor only after SaveAsync commits.</summary>
public sealed class PurchaseTrackingManifestStore(MyErpDbContext db)
{
    public async Task<long> SaveAsync(OperationalReportBinding binding, PurchaseTrackingManifest manifest,
        long actorId, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(manifest);
        if (binding.Kind != OperationalReportKind.PurchaseOrderTracking || binding.CompanyId <= 0 || actorId <= 0
            || binding.ActorScopeDigest.Length != 64 || binding.PageSize is < 1 or > 200
            || binding.From == default || binding.Through < binding.From || expiresAt <= now)
            throw new ArgumentException("Invalid purchase tracking manifest binding.", nameof(binding));
        var (json, sha256) = PurchaseTrackingManifestPayload.Encode(manifest);
        var record = new PurchaseReportManifestRecord
        {
            CompanyId = binding.CompanyId, CreatedBy = actorId, CreatedAt = now.DateTime, Version = 1,
            ActorScopeDigest = binding.ActorScopeDigest, ReportKind = binding.Kind.ToString(),
            FromDate = binding.From, ThroughDate = binding.Through, PartnerId = binding.PartnerId,
            ItemId = binding.ItemId, OpenOnly = binding.OpenOnly, PageSize = binding.PageSize,
            ExpiresAt = expiresAt, RowsJson = json, RowsSha256 = sha256,
            TotalCount = manifest.Count, OpenCount = manifest.Totals.OpenLineCount,
            CancelledCount = manifest.Totals.CancelledLineCount
        };
        db.Set<PurchaseReportManifestRecord>().Add(record);
        await db.SaveChangesAsync(token);
        return record.Id;
    }

    /// <summary>Returns null for a missing, expired or differently bound set; rejects corrupt saved content.</summary>
    public async Task<PurchaseTrackingManifest?> LoadAsync(OperationalReportBinding binding, long id,
        DateTimeOffset now, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (id <= 0) return null;
        var record = await db.Set<PurchaseReportManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == binding.CompanyId, token);
        if (record is null || now >= record.ExpiresAt || record.ReportKind != binding.Kind.ToString()
            || record.ActorScopeDigest != binding.ActorScopeDigest || record.FromDate != binding.From
            || record.ThroughDate != binding.Through || record.PartnerId != binding.PartnerId
            || record.ItemId != binding.ItemId || record.OpenOnly != binding.OpenOnly
            || record.PageSize != binding.PageSize)
            return null;
        PurchaseTrackingManifest manifest;
        try { manifest = PurchaseTrackingManifestPayload.Decode(record.RowsJson, record.RowsSha256); }
        catch (ArgumentException ex) { throw new InvalidDataException("Saved purchase tracking manifest is corrupt.", ex); }
        if (manifest.Count != record.TotalCount || manifest.Totals.OpenLineCount != record.OpenCount
            || manifest.Totals.CancelledLineCount != record.CancelledCount)
            throw new InvalidDataException("Saved purchase tracking manifest totals disagree with its rows.");
        return manifest;
    }
}
