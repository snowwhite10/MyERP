using MyERP.Modules.Purchasing.Contracts;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>One immutable, ordered PUR movement source set. Both summaries are derived from these exact rows.</summary>
public sealed class PurchaseMovementManifest
{
    private readonly PurchaseDetailRow[] rows;
    private readonly PurchaseProductSummaryRow[] products;
    private readonly PurchaseSupplierSummaryRow[] suppliers;

    private PurchaseMovementManifest(PurchaseDetailRow[] rows, PurchaseMovementTotals totals,
        PurchaseProductSummaryRow[] products, PurchaseSupplierSummaryRow[] suppliers)
    {
        this.rows = rows;
        Totals = totals;
        this.products = products;
        this.suppliers = suppliers;
    }

    public IReadOnlyList<PurchaseDetailRow> Rows => rows;
    public PurchaseMovementTotals Totals { get; }
    public int Count => rows.Length;

    public static PurchaseMovementManifest Create(IEnumerable<PurchaseDetailRow> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rows = source.OrderBy(x => x.BusinessDate)
            .ThenBy(x => KindOrder(x.SourceType)).ThenBy(x => x.DocumentId).ThenBy(x => x.LineNo).ToArray();
        if (rows.Any(x => x.LineId <= 0 || x.DocumentId <= 0 || x.OrderId <= 0 || x.OrderLineId <= 0
                || x.SupplierId <= 0 || x.MaterialId <= 0 || x.Quantity < 0m
                || x.SourceType is not (PurchaseMovementSourceTypes.Order or PurchaseMovementSourceTypes.Receipt
                    or PurchaseMovementSourceTypes.Return))
            || rows.Select(x => (x.SourceType, x.LineId)).Distinct().Count() != rows.Length)
            throw new ArgumentException("Invalid or duplicate purchase movement source.", nameof(source));
        var orders = rows.Where(x => x.SourceType == PurchaseMovementSourceTypes.Order).ToArray();
        var totals = new PurchaseMovementTotals(orders.Length,
            rows.Count(x => x.SourceType == PurchaseMovementSourceTypes.Receipt),
            rows.Count(x => x.SourceType == PurchaseMovementSourceTypes.Return),
            orders.GroupBy(x => x.Currency, StringComparer.Ordinal).OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(g => new PurchaseCurrencyTotal(g.Key, g.Sum(x => x.OriginalNet ?? 0m),
                    g.Sum(x => x.OriginalTax ?? 0m), g.Sum(x => x.OriginalGross ?? 0m))).ToArray());
        var products = rows.GroupBy(x => (x.MaterialId, x.Currency))
            .OrderBy(g => g.Key.MaterialId).ThenBy(g => g.Key.Currency, StringComparer.Ordinal)
            .Select(g => new PurchaseProductSummaryRow(g.Key.MaterialId, g.First().MaterialCode,
                g.First().MaterialName, g.Key.Currency, CountKind(g, PurchaseMovementSourceTypes.Order),
                CountKind(g, PurchaseMovementSourceTypes.Receipt), CountKind(g, PurchaseMovementSourceTypes.Return),
                Quantity(g, PurchaseMovementSourceTypes.Order), Quantity(g, PurchaseMovementSourceTypes.Receipt),
                Quantity(g, PurchaseMovementSourceTypes.Return), g.Sum(x => x.OriginalNet ?? 0m),
                g.Sum(x => x.OriginalTax ?? 0m), g.Sum(x => x.OriginalGross ?? 0m))).ToArray();
        var suppliers = rows.GroupBy(x => (x.SupplierId, x.Currency))
            .OrderBy(g => g.Key.SupplierId).ThenBy(g => g.Key.Currency, StringComparer.Ordinal)
            .Select(g => new PurchaseSupplierSummaryRow(g.Key.SupplierId, g.First().SupplierCode,
                g.First().SupplierName, g.Key.Currency, CountKind(g, PurchaseMovementSourceTypes.Order),
                CountKind(g, PurchaseMovementSourceTypes.Receipt), CountKind(g, PurchaseMovementSourceTypes.Return),
                g.Sum(x => x.OriginalNet ?? 0m), g.Sum(x => x.OriginalTax ?? 0m),
                g.Sum(x => x.OriginalGross ?? 0m))).ToArray();
        return new PurchaseMovementManifest(rows, totals, products, suppliers);
    }

    public PurchaseMovementManifestPage<PurchaseDetailRow> DetailPage(int page, int pageSize) =>
        Slice(rows, page, pageSize);
    public PurchaseMovementManifestPage<PurchaseProductSummaryRow> ProductPage(int page, int pageSize) =>
        Slice(products, page, pageSize);
    public PurchaseMovementManifestPage<PurchaseSupplierSummaryRow> SupplierPage(int page, int pageSize) =>
        Slice(suppliers, page, pageSize);

    private PurchaseMovementManifestPage<T> Slice<T>(T[] source, int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        if (pageSize is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(pageSize));
        var skip = ((long)page - 1) * pageSize;
        return new PurchaseMovementManifestPage<T>(source.Length, Totals,
            skip >= source.Length ? [] : source.Skip((int)skip).Take(pageSize).ToArray());
    }

    private static int KindOrder(string kind) => kind switch
    {
        PurchaseMovementSourceTypes.Order => 1,
        PurchaseMovementSourceTypes.Receipt => 2,
        PurchaseMovementSourceTypes.Return => 3,
        _ => 4
    };
    private static int CountKind(IEnumerable<PurchaseDetailRow> rows, string kind) =>
        rows.Count(x => x.SourceType == kind);
    private static decimal Quantity(IEnumerable<PurchaseDetailRow> rows, string kind) =>
        rows.Where(x => x.SourceType == kind).Sum(x => x.Quantity);
}

public sealed record PurchaseMovementManifestPage<T>(int TotalCount, PurchaseMovementTotals Totals,
    IReadOnlyList<T> Items);
