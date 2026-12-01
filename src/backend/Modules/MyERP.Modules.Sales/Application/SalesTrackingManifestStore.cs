using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.Modules.Sales.Application;

/// <summary>Durable SD owner store for the complete tracking source set. Callers issue a cursor only after SaveAsync commits.</summary>
public sealed class SalesTrackingManifestStore(MyErpDbContext db)
{
    public async Task<long> SaveAsync(OperationalReportBinding binding, SalesTrackingManifest manifest,
        long actorId, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(manifest);
        if (binding.Kind != OperationalReportKind.SalesOrderTracking || binding.CompanyId <= 0 || actorId <= 0
            || binding.ActorScopeDigest is null || binding.ActorScopeDigest.Length != 64
            || binding.ActorScopeDigest.Any(c => c is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
            || binding.PageSize is < 1 or > 200 || binding.PartnerId is <= 0 || binding.ItemId is <= 0
            || binding.From == default || binding.Through < binding.From
            || binding.Through.DayNumber - binding.From.DayNumber >= 366 || expiresAt <= now)
            throw new ArgumentException("Invalid sales tracking manifest binding.", nameof(binding));
        var (json, sha256) = SalesTrackingManifestPayload.Encode(manifest);
        var record = new SalesReportManifestRecord
        {
            CompanyId = binding.CompanyId, CreatedBy = actorId, CreatedAt = now.DateTime, Version = 1,
            ActorScopeDigest = binding.ActorScopeDigest, ReportKind = binding.Kind.ToString(),
            FromDate = binding.From, ThroughDate = binding.Through, PartnerId = binding.PartnerId,
            ItemId = binding.ItemId, OpenOnly = binding.OpenOnly, PageSize = binding.PageSize,
            ExpiresAt = expiresAt, RowsJson = json, RowsSha256 = sha256,
            TotalCount = manifest.Count, OpenCount = manifest.Totals.OpenLineCount,
            CancelledCount = manifest.Totals.CancelledLineCount
        };
        db.Set<SalesReportManifestRecord>().Add(record);
        await db.SaveChangesAsync(token);
        return record.Id;
    }

    /// <summary>Returns null for a missing, expired or differently bound set; rejects corrupt saved content.</summary>
    public async Task<SalesTrackingManifest?> LoadAsync(OperationalReportBinding binding, long id,
        DateTimeOffset now, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (id <= 0) return null;
        var record = await db.Set<SalesReportManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == binding.CompanyId, token);
        if (record is null || now >= record.ExpiresAt || record.ReportKind != binding.Kind.ToString()
            || record.ActorScopeDigest != binding.ActorScopeDigest || record.FromDate != binding.From
            || record.ThroughDate != binding.Through || record.PartnerId != binding.PartnerId
            || record.ItemId != binding.ItemId || record.OpenOnly != binding.OpenOnly
            || record.PageSize != binding.PageSize)
            return null;
        SalesTrackingManifest manifest;
        try { manifest = SalesTrackingManifestPayload.Decode(record.RowsJson, record.RowsSha256); }
        catch (ArgumentException ex) { throw new InvalidDataException("Saved sales tracking manifest is corrupt.", ex); }
        if (manifest.Count != record.TotalCount || manifest.Totals.OpenLineCount != record.OpenCount
            || manifest.Totals.CancelledLineCount != record.CancelledCount)
            throw new InvalidDataException("Saved sales tracking manifest totals disagree with its rows.");
        return manifest;
    }
}
