using MyERP.Modules.Sales.Contracts;

namespace MyERP.Modules.Sales.Application;

/// <summary>
/// Immutable, complete SD tracking source set captured under one SQL snapshot. The owner persists this value before
/// issuing a continuation token; pages are slices of this set and never re-query live sales rows.
/// </summary>
public sealed class SalesTrackingManifest
{
    private readonly SalesOrderTrackingRow[] rows;

    private SalesTrackingManifest(SalesOrderTrackingRow[] rows, SalesOrderTrackingTotals totals)
    {
        this.rows = rows;
        Totals = totals;
    }

    public SalesOrderTrackingTotals Totals { get; }
    public int Count => rows.Length;
    internal IReadOnlyList<SalesOrderTrackingRow> Rows => rows;

    public static SalesTrackingManifest Create(IEnumerable<SalesOrderTrackingRow> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rows = source.OrderBy(x => x.BusinessDate).ThenBy(x => x.OrderId).ThenBy(x => x.LineNo).ToArray();
        if (rows.Any(x => x.LineId <= 0) || rows.Select(x => x.LineId).Distinct().Count() != rows.Length)
            throw new ArgumentException("A source line must have one unique positive ID.", nameof(source));
        var totals = new SalesOrderTrackingTotals(rows.Length,
            rows.Count(x => x.Status == "Approved" && x.OpenQuantity > 0m),
            rows.Count(x => x.Status == "Cancelled"));
        return new SalesTrackingManifest(rows, totals);
    }

    public SalesTrackingManifestPage Page(int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        if (pageSize is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(pageSize));
        var skip = ((long)page - 1) * pageSize;
        var items = skip >= rows.Length ? Array.Empty<SalesOrderTrackingRow>() : rows.Skip((int)skip).Take(pageSize).ToArray();
        return new SalesTrackingManifestPage(rows.Length, Totals, items);
    }
}

public sealed record SalesTrackingManifestPage(int TotalCount, SalesOrderTrackingTotals Totals,
    IReadOnlyList<SalesOrderTrackingRow> Items);
