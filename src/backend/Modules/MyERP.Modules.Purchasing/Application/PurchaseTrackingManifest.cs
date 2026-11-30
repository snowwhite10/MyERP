using MyERP.Modules.Purchasing.Contracts;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>
/// Immutable, complete PUR tracking source set captured under one SQL snapshot. The owner persists this value before
/// issuing a continuation token; pages are slices of this set and never re-query live purchase rows.
/// </summary>
public sealed class PurchaseTrackingManifest
{
    private readonly PurchaseOrderTrackingRow[] rows;

    private PurchaseTrackingManifest(PurchaseOrderTrackingRow[] rows, PurchaseOrderTrackingTotals totals)
    {
        this.rows = rows;
        Totals = totals;
    }

    public PurchaseOrderTrackingTotals Totals { get; }
    public int Count => rows.Length;
    internal IReadOnlyList<PurchaseOrderTrackingRow> Rows => rows;

    public static PurchaseTrackingManifest Create(IEnumerable<PurchaseOrderTrackingRow> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rows = source.OrderBy(x => x.BusinessDate).ThenBy(x => x.OrderId).ThenBy(x => x.LineNo).ToArray();
        if (rows.Any(x => x.LineId <= 0) || rows.Select(x => x.LineId).Distinct().Count() != rows.Length)
            throw new ArgumentException("A source line must have one unique positive ID.", nameof(source));
        var totals = new PurchaseOrderTrackingTotals(rows.Length,
            rows.Count(x => x.Status == "Approved" && x.OpenQuantity > 0m),
            rows.Count(x => x.Status == "Cancelled"));
        return new PurchaseTrackingManifest(rows, totals);
    }

    public PurchaseTrackingManifestPage Page(int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        if (pageSize is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(pageSize));
        var skip = ((long)page - 1) * pageSize;
        var items = skip >= rows.Length ? Array.Empty<PurchaseOrderTrackingRow>() : rows.Skip((int)skip).Take(pageSize).ToArray();
        return new PurchaseTrackingManifestPage(rows.Length, Totals, items);
    }
}

public sealed record PurchaseTrackingManifestPage(int TotalCount, PurchaseOrderTrackingTotals Totals,
    IReadOnlyList<PurchaseOrderTrackingRow> Items);
