using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Reporting;

namespace MyERP.Modules.Sales.Application;

/// <summary>Persists complete SD movement rows shared by detail and both summaries.</summary>
public sealed class SalesMovementManifestStore(MyErpDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<long> SaveAsync(OperationalReportBinding binding, IReadOnlyList<SalesDetailRow> rows,
        long actorId, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken token)
    {
        if (binding.Kind != OperationalReportKind.SalesDetail || binding.CompanyId <= 0 || actorId <= 0
            || expiresAt <= now || binding.OpenOnly || binding.PageSize is < 1 or > 200)
            throw new ArgumentException("Invalid sales movement binding.", nameof(binding));
        ValidateRows(rows);
        var json = JsonSerializer.Serialize(rows, JsonOptions);
        var record = new SalesReportManifestRecord
        {
            CompanyId = binding.CompanyId, CreatedBy = actorId, CreatedAt = now.DateTime, Version = 1,
            ActorScopeDigest = binding.ActorScopeDigest, ReportKind = binding.Kind.ToString(),
            FromDate = binding.From, ThroughDate = binding.Through, PartnerId = binding.PartnerId,
            ItemId = binding.ItemId, OpenOnly = false, PageSize = binding.PageSize,
            ExpiresAt = expiresAt, RowsJson = json, RowsSha256 = Digest(json),
            TotalCount = rows.Count, OpenCount = 0, CancelledCount = 0
        };
        db.Set<SalesReportManifestRecord>().Add(record);
        await db.SaveChangesAsync(token);
        return record.Id;
    }

    public async Task<SalesDetailRow[]?> LoadAsync(OperationalReportBinding binding, long id,
        DateTimeOffset now, CancellationToken token)
    {
        if (id <= 0 || binding.Kind != OperationalReportKind.SalesDetail) return null;
        var record = await db.Set<SalesReportManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == binding.CompanyId, token);
        if (record is null || now >= record.ExpiresAt || record.ReportKind != binding.Kind.ToString()
            || record.ActorScopeDigest != binding.ActorScopeDigest || record.FromDate != binding.From
            || record.ThroughDate != binding.Through || record.PartnerId != binding.PartnerId
            || record.ItemId != binding.ItemId || record.OpenOnly || record.PageSize != binding.PageSize)
            return null;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Digest(record.RowsJson)),
                Encoding.ASCII.GetBytes(record.RowsSha256)))
            throw new InvalidDataException("Saved sales movement digest is invalid.");
        try
        {
            var rows = JsonSerializer.Deserialize<SalesDetailRow[]>(record.RowsJson, JsonOptions)
                ?? throw new JsonException("Saved rows are missing.");
            ValidateRows(rows);
            if (rows.Length != record.TotalCount || record.OpenCount != 0 || record.CancelledCount != 0)
                throw new InvalidDataException("Saved sales movement count disagrees with rows.");
            return rows;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new InvalidDataException("Saved sales movement rows are invalid.", ex);
        }
    }

    private static void ValidateRows(IReadOnlyList<SalesDetailRow> rows)
    {
        if (rows.Any(x => x.LineId <= 0 || x.DocumentId <= 0 || x.OrderId <= 0 || x.OrderLineId <= 0
                || x.CustomerId <= 0 || x.ItemId <= 0 || x.Quantity < 0m
                || x.SourceType is not ("Order" or "Delivery" or "Return" or "Invoice"))
            || rows.Select(x => (x.SourceType, x.LineId)).Distinct().Count() != rows.Count)
            throw new ArgumentException("Invalid or duplicate sales movement source.", nameof(rows));
    }

    private static string Digest(string json) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
}
