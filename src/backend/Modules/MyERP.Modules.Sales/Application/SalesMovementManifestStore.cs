using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Data;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.Data.SqlClient;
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

    public sealed record SavedDetailPage(int TotalCount, SalesMovementTotals Totals,
        SalesDetailRow[] DetailRows, SalesProductSummaryRow[] ProductRows,
        SalesClientSummaryRow[] ClientRows);

    private sealed class GroupSqlRow
    {
        [Column("GroupId")] public long GroupId { get; set; }
        [Column("Currency")] public string Currency { get; set; } = "";
        [Column("FirstJson")] public string FirstJson { get; set; } = "";
        [Column("OrderCount")] public int OrderCount { get; set; }
        [Column("DeliveryCount")] public int DeliveryCount { get; set; }
        [Column("ReturnCount")] public int ReturnCount { get; set; }
        [Column("InvoiceCount")] public int InvoiceCount { get; set; }
        [Column("OrderQuantity")] public decimal OrderQuantity { get; set; }
        [Column("DeliveryQuantity")] public decimal DeliveryQuantity { get; set; }
        [Column("ReturnQuantity")] public decimal ReturnQuantity { get; set; }
        [Column("InvoiceQuantity")] public decimal InvoiceQuantity { get; set; }
        [Column("OrderNet")] public decimal OrderNet { get; set; }
        [Column("OrderTax")] public decimal OrderTax { get; set; }
        [Column("OrderGross")] public decimal OrderGross { get; set; }
        [Column("ReturnNet")] public decimal ReturnNet { get; set; }
        [Column("ReturnTax")] public decimal ReturnTax { get; set; }
        [Column("ReturnGross")] public decimal ReturnGross { get; set; }
        [Column("InvoiceNet")] public decimal InvoiceNet { get; set; }
        [Column("InvoiceTax")] public decimal InvoiceTax { get; set; }
        [Column("InvoiceGross")] public decimal InvoiceGross { get; set; }
    }

    /// <summary>Checks the complete saved set, then obtains totals and one detail page from saved SQL rows.</summary>
    public async Task<SavedDetailPage?> ReadPageAsync(OperationalReportBinding binding, long id,
        DateTimeOffset now, OperationalReportKind kind, int page, CancellationToken token)
    {
        await using var ownTransaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token) : null;
        var result = await ReadPageCoreAsync(binding, id, now, kind, page, token);
        if (ownTransaction is not null) await ownTransaction.CommitAsync(token);
        return result;
    }

    private async Task<SavedDetailPage?> ReadPageCoreAsync(OperationalReportBinding binding, long id,
        DateTimeOffset now, OperationalReportKind kind, int page, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        var record = await FindBoundAsync(binding, id, now, token);
        if (record is null) return null;
        if (!record.RowsJson.StartsWith("{\"storage\":\"rows-v1\"", StringComparison.Ordinal))
        {
            var legacy = await LoadAsync(binding, id, now, token);
            if (legacy is null) return null;
            return LegacyPage(legacy, kind, page, binding.PageSize);
        }
        await VerifyBoundedRowsAsync(record, token);
        var rows = db.Set<SalesReportMovementRowRecord>().AsNoTracking()
            .Where(x => x.CompanyId == binding.CompanyId && x.ManifestId == id);
        var counts = await rows.GroupBy(x => x.ManifestId).Select(g => new
        {
            Orders = g.Count(x => x.SourceType == "Order"),
            Deliveries = g.Count(x => x.SourceType == "Delivery"),
            Returns = g.Count(x => x.SourceType == "Return"),
            Invoices = g.Count(x => x.SourceType == "Invoice")
        }).SingleOrDefaultAsync(token);
        var currencies = await rows.GroupBy(x => EF.Functions.Collate(x.Currency, "Latin1_General_100_BIN2"))
            .OrderBy(g => g.Key).Select(g => new SalesCurrencyTotal(
            g.Key,
            g.Sum(x => x.SourceType == "Order" ? x.OriginalNet ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Order" ? x.OriginalTax ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Order" ? x.OriginalGross ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Return" ? x.OriginalNet ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Return" ? x.OriginalTax ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Return" ? x.OriginalGross ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Invoice" ? x.OriginalNet ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Invoice" ? x.OriginalTax ?? 0m : 0m),
            g.Sum(x => x.SourceType == "Invoice" ? x.OriginalGross ?? 0m : 0m))).ToArrayAsync(token);
        var totals = new SalesMovementTotals(counts?.Orders ?? 0,
            counts?.Deliveries ?? 0, counts?.Returns ?? 0, counts?.Invoices ?? 0, currencies);
        var offset = (long)(page - 1) * binding.PageSize;
        if (kind == OperationalReportKind.SalesDetail)
        {
            var savedPage = offset > int.MaxValue ? [] : await rows.OrderBy(x => x.Ordinal)
                .Skip((int)offset).Take(binding.PageSize).Select(x => x.RowJson).ToArrayAsync(token);
            var detail = savedPage.Select(DecodePageRow).ToArray();
            return new SavedDetailPage(record.TotalCount, totals, detail, [], []);
        }
        if (kind is not (OperationalReportKind.SalesByProduct or OperationalReportKind.SalesByClient))
            throw new ArgumentOutOfRangeException(nameof(kind));
        var byProduct = kind == OperationalReportKind.SalesByProduct;
        var groupCount = byProduct
            ? await rows.GroupBy(x => new { x.ItemId, Currency = EF.Functions.Collate(x.Currency, "Latin1_General_100_BIN2") }).CountAsync(token)
            : await rows.GroupBy(x => new { x.CustomerId, Currency = EF.Functions.Collate(x.Currency, "Latin1_General_100_BIN2") }).CountAsync(token);
        if (offset >= groupCount) return new SavedDetailPage(groupCount, totals, [], [], []);
        var groups = await ReadGroupsAsync(binding.CompanyId, id, byProduct, (int)offset,
            binding.PageSize, token);
        if (byProduct)
            return new SavedDetailPage(groupCount, totals, [], groups.Select(g =>
            {
                var first = DecodePageRow(g.FirstJson);
                return new SalesProductSummaryRow(g.GroupId, first.ItemCode, first.ItemName, g.Currency,
                    g.OrderCount, g.DeliveryCount, g.ReturnCount, g.InvoiceCount,
                    g.OrderQuantity, g.DeliveryQuantity, g.ReturnQuantity, g.InvoiceQuantity,
                    g.OrderNet, g.OrderTax, g.OrderGross, g.ReturnNet, g.ReturnTax, g.ReturnGross,
                    g.InvoiceNet, g.InvoiceTax, g.InvoiceGross);
            }).ToArray(), []);
        return new SavedDetailPage(groupCount, totals, [], [], groups.Select(g =>
        {
            var first = DecodePageRow(g.FirstJson);
            return new SalesClientSummaryRow(g.GroupId, first.CustomerCode, first.CustomerName, g.Currency,
                g.OrderCount, g.DeliveryCount, g.ReturnCount, g.InvoiceCount,
                g.OrderNet, g.OrderTax, g.OrderGross, g.ReturnNet, g.ReturnTax, g.ReturnGross,
                g.InvoiceNet, g.InvoiceTax, g.InvoiceGross);
        }).ToArray());
    }

    private static SalesDetailRow DecodePageRow(string json) =>
        JsonSerializer.Deserialize<SalesDetailRow>(json, JsonOptions)
        ?? throw new InvalidDataException("Saved sales movement page row is missing.");

    private async Task<GroupSqlRow[]> ReadGroupsAsync(long companyId, long manifestId, bool byProduct,
        int offset, int pageSize, CancellationToken token)
    {
        // The selected identifier is fixed by the report kind; every value is a SQL parameter.
        var groupColumn = byProduct ? "item_id" : "customer_id";
        var sql = $"""
            WITH grouped AS (
                SELECT {groupColumn} AS GroupId, currency COLLATE Latin1_General_100_BIN2 AS Currency,
                    MIN(ordinal) AS FirstOrdinal,
                    COUNT(CASE WHEN source_type = 'Order' THEN 1 END) AS OrderCount,
                    COUNT(CASE WHEN source_type = 'Delivery' THEN 1 END) AS DeliveryCount,
                    COUNT(CASE WHEN source_type = 'Return' THEN 1 END) AS ReturnCount,
                    COUNT(CASE WHEN source_type = 'Invoice' THEN 1 END) AS InvoiceCount,
                    SUM(CASE WHEN source_type = 'Order' THEN quantity ELSE 0 END) AS OrderQuantity,
                    SUM(CASE WHEN source_type = 'Delivery' THEN quantity ELSE 0 END) AS DeliveryQuantity,
                    SUM(CASE WHEN source_type = 'Return' THEN quantity ELSE 0 END) AS ReturnQuantity,
                    SUM(CASE WHEN source_type = 'Invoice' THEN quantity ELSE 0 END) AS InvoiceQuantity,
                    SUM(CASE WHEN source_type = 'Order' THEN COALESCE(original_net, 0) ELSE 0 END) AS OrderNet,
                    SUM(CASE WHEN source_type = 'Order' THEN COALESCE(original_tax, 0) ELSE 0 END) AS OrderTax,
                    SUM(CASE WHEN source_type = 'Order' THEN COALESCE(original_gross, 0) ELSE 0 END) AS OrderGross,
                    SUM(CASE WHEN source_type = 'Return' THEN COALESCE(original_net, 0) ELSE 0 END) AS ReturnNet,
                    SUM(CASE WHEN source_type = 'Return' THEN COALESCE(original_tax, 0) ELSE 0 END) AS ReturnTax,
                    SUM(CASE WHEN source_type = 'Return' THEN COALESCE(original_gross, 0) ELSE 0 END) AS ReturnGross,
                    SUM(CASE WHEN source_type = 'Invoice' THEN COALESCE(original_net, 0) ELSE 0 END) AS InvoiceNet,
                    SUM(CASE WHEN source_type = 'Invoice' THEN COALESCE(original_tax, 0) ELSE 0 END) AS InvoiceTax,
                    SUM(CASE WHEN source_type = 'Invoice' THEN COALESCE(original_gross, 0) ELSE 0 END) AS InvoiceGross
                FROM dbo.sal_report_movement_row
                WHERE company_id = @companyId AND manifest_id = @manifestId
                GROUP BY {groupColumn}, currency COLLATE Latin1_General_100_BIN2
            )
            SELECT grouped.GroupId, grouped.Currency, first_row.row_json AS FirstJson,
                grouped.OrderCount, grouped.DeliveryCount, grouped.ReturnCount, grouped.InvoiceCount,
                grouped.OrderQuantity, grouped.DeliveryQuantity, grouped.ReturnQuantity, grouped.InvoiceQuantity,
                grouped.OrderNet, grouped.OrderTax, grouped.OrderGross,
                grouped.ReturnNet, grouped.ReturnTax, grouped.ReturnGross,
                grouped.InvoiceNet, grouped.InvoiceTax, grouped.InvoiceGross
            FROM grouped
            JOIN dbo.sal_report_movement_row AS first_row
                ON first_row.company_id = @companyId AND first_row.manifest_id = @manifestId
                AND first_row.ordinal = grouped.FirstOrdinal
            ORDER BY grouped.GroupId, grouped.Currency COLLATE Latin1_General_100_BIN2
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """;
        return await db.Database.SqlQueryRaw<GroupSqlRow>(sql,
            new SqlParameter("@companyId", companyId), new SqlParameter("@manifestId", manifestId),
            new SqlParameter("@offset", offset), new SqlParameter("@pageSize", pageSize)).ToArrayAsync(token);
    }

    private static SavedDetailPage LegacyPage(SalesDetailRow[] rows, OperationalReportKind kind,
        int page, int pageSize)
    {
        var totals = ComputeTotals(rows);
        var skip = (long)(page - 1) * pageSize;
        if (kind == OperationalReportKind.SalesDetail)
            return new SavedDetailPage(rows.Length, totals,
                skip >= rows.Length ? [] : rows.Skip((int)skip).Take(pageSize).ToArray(), [], []);
        if (kind == OperationalReportKind.SalesByProduct)
        {
            var groups = rows.GroupBy(x => (x.ItemId, x.Currency)).OrderBy(x => x.Key.ItemId)
                .ThenBy(x => x.Key.Currency, StringComparer.Ordinal).ToArray();
            var items = skip >= groups.Length ? [] : groups.Skip((int)skip).Take(pageSize).Select(g =>
            {
                var first = g.First();
                return new SalesProductSummaryRow(g.Key.ItemId, first.ItemCode, first.ItemName, g.Key.Currency,
                    g.Count(x => x.SourceType == "Order"), g.Count(x => x.SourceType == "Delivery"),
                    g.Count(x => x.SourceType == "Return"), g.Count(x => x.SourceType == "Invoice"),
                    g.Where(x => x.SourceType == "Order").Sum(x => x.Quantity),
                    g.Where(x => x.SourceType == "Delivery").Sum(x => x.Quantity),
                    g.Where(x => x.SourceType == "Return").Sum(x => x.Quantity),
                    g.Where(x => x.SourceType == "Invoice").Sum(x => x.Quantity),
                    g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalNet ?? 0m),
                    g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalTax ?? 0m),
                    g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalGross ?? 0m),
                    g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalNet ?? 0m),
                    g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalTax ?? 0m),
                    g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalGross ?? 0m),
                    g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalNet ?? 0m),
                    g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalTax ?? 0m),
                    g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalGross ?? 0m));
            }).ToArray();
            return new SavedDetailPage(groups.Length, totals, [], items, []);
        }
        if (kind != OperationalReportKind.SalesByClient) throw new ArgumentOutOfRangeException(nameof(kind));
        var clients = rows.GroupBy(x => (x.CustomerId, x.Currency)).OrderBy(x => x.Key.CustomerId)
            .ThenBy(x => x.Key.Currency, StringComparer.Ordinal).ToArray();
        var clientItems = skip >= clients.Length ? [] : clients.Skip((int)skip).Take(pageSize).Select(g =>
        {
            var first = g.First();
            return new SalesClientSummaryRow(g.Key.CustomerId, first.CustomerCode, first.CustomerName, g.Key.Currency,
                g.Count(x => x.SourceType == "Order"), g.Count(x => x.SourceType == "Delivery"),
                g.Count(x => x.SourceType == "Return"), g.Count(x => x.SourceType == "Invoice"),
                g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalNet ?? 0m),
                g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalTax ?? 0m),
                g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalGross ?? 0m),
                g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalNet ?? 0m),
                g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalTax ?? 0m),
                g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalGross ?? 0m),
                g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalNet ?? 0m),
                g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalTax ?? 0m),
                g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalGross ?? 0m));
        }).ToArray();
        return new SavedDetailPage(clients.Length, totals, [], [], clientItems);
    }

    private static SalesMovementTotals ComputeTotals(SalesDetailRow[] rows) => new(
        rows.Count(x => x.SourceType == "Order"), rows.Count(x => x.SourceType == "Delivery"),
        rows.Count(x => x.SourceType == "Return"), rows.Count(x => x.SourceType == "Invoice"),
        rows.GroupBy(x => x.Currency).OrderBy(x => x.Key, StringComparer.Ordinal).Select(g =>
            new SalesCurrencyTotal(g.Key,
                g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalNet ?? 0m),
                g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalTax ?? 0m),
                g.Where(x => x.SourceType == "Order").Sum(x => x.OriginalGross ?? 0m),
                g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalNet ?? 0m),
                g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalTax ?? 0m),
                g.Where(x => x.SourceType == "Return").Sum(x => x.OriginalGross ?? 0m),
                g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalNet ?? 0m),
                g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalTax ?? 0m),
                g.Where(x => x.SourceType == "Invoice").Sum(x => x.OriginalGross ?? 0m))).ToArray());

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
        var record = await FindBoundAsync(binding, id, now, token);
        if (record is null) return null;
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

    private async Task<SalesReportManifestRecord?> FindBoundAsync(OperationalReportBinding binding, long id,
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
        return record;
    }

    private async Task VerifyBoundedRowsAsync(SalesReportManifestRecord record, CancellationToken token)
    {
        RowStorageHeader? header;
        try { header = JsonSerializer.Deserialize<RowStorageHeader>(record.RowsJson, JsonOptions); }
        catch (JsonException ex) { throw new InvalidDataException("Saved sales movement header is invalid.", ex); }
        if (header is null || header.Storage != "rows-v1" || header.Digest.Length != 64
            || record.OpenCount != 0 || record.CancelledCount != 0)
            throw new InvalidDataException("Saved sales movement header is invalid.");
        using var aggregate = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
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
        }
        if (expectedOrdinal - 1 != record.TotalCount
            || header.Digest != Convert.ToHexStringLower(aggregate.GetHashAndReset()))
            throw new InvalidDataException("Saved sales movement row count or digest is invalid.");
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
