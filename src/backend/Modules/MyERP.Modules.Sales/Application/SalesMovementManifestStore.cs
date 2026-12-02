using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Data;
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
    private sealed record RowStorageHeader(string Storage, string Digest);

    /// <summary>Writes at most 200 rows per EF batch. The caller's snapshot transaction is reused.</summary>
    public async Task<long> SaveBoundedAsync(OperationalReportBinding binding,
        IAsyncEnumerable<SalesDetailRow> source, long actorId, DateTimeOffset now,
        DateTimeOffset expiresAt, CancellationToken token)
    {
        ValidateBinding(binding, actorId, now, expiresAt);
        await using var ownTransaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token) : null;
        try
        {
            var record = NewRecord(binding, actorId, now, expiresAt, "[]", Digest("[]"), 0);
            db.Set<SalesReportManifestRecord>().Add(record);
            await db.SaveChangesAsync(token);
            db.Entry(record).State = EntityState.Detached;
            using var aggregate = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var batch = new List<SalesReportMovementRowRecord>(200);
            var count = 0;
            await foreach (var row in source.WithCancellation(token))
            {
                ValidateRow(row);
                var json = JsonSerializer.Serialize(row, JsonOptions);
                var bytes = Encoding.UTF8.GetBytes(json);
                aggregate.AppendData(BitConverter.GetBytes(bytes.Length));
                aggregate.AppendData(bytes);
                count = checked(count + 1);
                batch.Add(new SalesReportMovementRowRecord
                {
                    CompanyId = binding.CompanyId, ManifestId = record.Id, CreatedBy = actorId,
                    CreatedAt = now.DateTime, Ordinal = count, SourceType = row.SourceType,
                    SourceLineId = row.LineId, ItemId = row.ItemId, CustomerId = row.CustomerId,
                    Currency = row.Currency, Quantity = row.Quantity, OriginalNet = row.OriginalNet,
                    OriginalTax = row.OriginalTax, OriginalGross = row.OriginalGross,
                    RowJson = json, RowSha256 = Digest(json)
                });
                if (batch.Count == 200) await FlushAsync(batch, token);
            }
            await FlushAsync(batch, token);
            var header = JsonSerializer.Serialize(new RowStorageHeader("rows-v1",
                Convert.ToHexStringLower(aggregate.GetHashAndReset())), JsonOptions);
            var changed = await db.Set<SalesReportManifestRecord>()
                .Where(x => x.Id == record.Id && x.CompanyId == binding.CompanyId)
                .ExecuteUpdateAsync(x => x.SetProperty(m => m.RowsJson, header)
                    .SetProperty(m => m.RowsSha256, Digest(header))
                    .SetProperty(m => m.TotalCount, count), token);
            if (changed != 1) throw new InvalidDataException("Saved sales movement header disappeared.");
            if (ownTransaction is not null) await ownTransaction.CommitAsync(token);
            return record.Id;
        }
        catch
        {
            if (ownTransaction is not null) await ownTransaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task FlushAsync(List<SalesReportMovementRowRecord> batch, CancellationToken token)
    {
        if (batch.Count == 0) return;
        db.Set<SalesReportMovementRowRecord>().AddRange(batch);
        await db.SaveChangesAsync(token);
        db.ChangeTracker.Clear();
        batch.Clear();
    }

    public async Task<long> SaveAsync(OperationalReportBinding binding, IReadOnlyList<SalesDetailRow> rows,
        long actorId, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken token)
    {
        ValidateBinding(binding, actorId, now, expiresAt);
        ValidateRows(rows);
        var json = JsonSerializer.Serialize(rows, JsonOptions);
        var record = NewRecord(binding, actorId, now, expiresAt, json, Digest(json), rows.Count);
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
        if (record.RowsJson.StartsWith("{\"storage\":\"rows-v1\"", StringComparison.Ordinal))
            return await LoadBoundedRowsAsync(record, token);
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

    private async Task<SalesDetailRow[]> LoadBoundedRowsAsync(SalesReportManifestRecord record,
        CancellationToken token)
    {
        RowStorageHeader? header;
        try { header = JsonSerializer.Deserialize<RowStorageHeader>(record.RowsJson, JsonOptions); }
        catch (JsonException ex) { throw new InvalidDataException("Saved sales movement header is invalid.", ex); }
        if (header is null || header.Storage != "rows-v1" || header.Digest.Length != 64
            || record.OpenCount != 0 || record.CancelledCount != 0)
            throw new InvalidDataException("Saved sales movement header is invalid.");
        using var aggregate = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var rows = new List<SalesDetailRow>();
        var expectedOrdinal = 1;
        await foreach (var saved in db.Set<SalesReportMovementRowRecord>().AsNoTracking()
            .Where(x => x.CompanyId == record.CompanyId && x.ManifestId == record.Id)
            .OrderBy(x => x.Ordinal).AsAsyncEnumerable().WithCancellation(token))
        {
            if (saved.Ordinal != expectedOrdinal++ || saved.RowSha256 != Digest(saved.RowJson))
                throw new InvalidDataException("Saved sales movement row digest or sequence is invalid.");
            var bytes = Encoding.UTF8.GetBytes(saved.RowJson);
            aggregate.AppendData(BitConverter.GetBytes(bytes.Length));
            aggregate.AppendData(bytes);
            SalesDetailRow row;
            try { row = JsonSerializer.Deserialize<SalesDetailRow>(saved.RowJson, JsonOptions)
                ?? throw new JsonException("Saved sales movement row is missing."); }
            catch (JsonException ex) { throw new InvalidDataException("Saved sales movement row is invalid.", ex); }
            if (row.SourceType != saved.SourceType || row.LineId != saved.SourceLineId || row.ItemId != saved.ItemId
                || row.CustomerId != saved.CustomerId || row.Currency != saved.Currency
                || row.Quantity != saved.Quantity || row.OriginalNet != saved.OriginalNet
                || row.OriginalTax != saved.OriginalTax || row.OriginalGross != saved.OriginalGross)
                throw new InvalidDataException("Saved sales movement row columns disagree with JSON.");
            rows.Add(row);
        }
        if (rows.Count != record.TotalCount || header.Digest != Convert.ToHexStringLower(aggregate.GetHashAndReset()))
            throw new InvalidDataException("Saved sales movement row count or digest is invalid.");
        return rows.ToArray();
    }

    private static SalesReportManifestRecord NewRecord(OperationalReportBinding binding, long actorId,
        DateTimeOffset now, DateTimeOffset expiresAt, string json, string sha, int count) => new()
    {
        CompanyId = binding.CompanyId, CreatedBy = actorId, CreatedAt = now.DateTime, Version = 1,
        ActorScopeDigest = binding.ActorScopeDigest, ReportKind = binding.Kind.ToString(),
        FromDate = binding.From, ThroughDate = binding.Through, PartnerId = binding.PartnerId,
        ItemId = binding.ItemId, OpenOnly = false, PageSize = binding.PageSize,
        ExpiresAt = expiresAt, RowsJson = json, RowsSha256 = sha,
        TotalCount = count, OpenCount = 0, CancelledCount = 0
    };

    private static void ValidateBinding(OperationalReportBinding binding, long actorId,
        DateTimeOffset now, DateTimeOffset expiresAt)
    {
        if (binding.Kind != OperationalReportKind.SalesDetail || binding.CompanyId <= 0 || actorId <= 0
            || expiresAt <= now || binding.OpenOnly || binding.PageSize is < 1 or > 200)
            throw new ArgumentException("Invalid sales movement binding.", nameof(binding));
    }

    private static void ValidateRow(SalesDetailRow row)
    {
        if (row.LineId <= 0 || row.DocumentId <= 0 || row.OrderId <= 0 || row.OrderLineId <= 0
            || row.CustomerId <= 0 || row.ItemId <= 0 || row.Quantity < 0m
            || row.SourceType is not ("Order" or "Delivery" or "Return" or "Invoice"))
            throw new ArgumentException("Invalid sales movement source.", nameof(row));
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
