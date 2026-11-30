using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing.Contracts;

namespace MyERP.ArchitectureTests;

public sealed class PurchaseMovementManifestTests
{
    private static PurchaseDetailRow Row(string kind, long line, long supplier, long material,
        string currency, decimal quantity, decimal? net = null) =>
        new(kind, line + 100, $"DOC-{line}", new DateOnly(2028, 2, 29),
            kind == "Order" ? "Approved" : "Posted", line, 1, 10, 11,
            kind == "Order" ? null : 12, supplier, $"S{supplier}", "Saved supplier", currency,
            material, $"M{material}", "Saved material", quantity, 10m, net, net is null ? null : 1m,
            net is null ? null : net + 1m);

    [Fact]
    public void OneFrozenSetPagesAndGroupsReconcileByCurrency()
    {
        var source = new List<PurchaseDetailRow>
        {
            Row("Return", 5, 2, 3, "USD", 1m),
            Row("Order", 1, 1, 3, "TWD", 4m, 40m),
            Row("Receipt", 4, 2, 3, "USD", 2m),
            Row("Order", 2, 2, 3, "USD", 3m, 30m),
            Row("Receipt", 3, 1, 3, "TWD", 4m)
        };
        var manifest = PurchaseMovementManifest.Create(source);
        source.Clear();
        Assert.Equal([1L, 2L, 3L, 4L, 5L],
            manifest.DetailPage(1, 2).Items.Concat(manifest.DetailPage(2, 2).Items)
                .Concat(manifest.DetailPage(3, 2).Items).Select(x => x.LineId));
        Assert.Equal(5, manifest.DetailPage(3, 2).TotalCount);
        Assert.Equal(new[] { ("TWD", 40m), ("USD", 30m) },
            manifest.Totals.Currencies.Select(x => (x.Currency, x.OrderedNet)).OrderBy(x => x.Currency));
        Assert.Equal(2, manifest.ProductPage(1, 1).TotalCount);
        Assert.Equal(2, manifest.SupplierPage(1, 1).TotalCount);
        Assert.Equal(manifest.Totals, manifest.ProductPage(2, 1).Totals);
        Assert.Equal(manifest.Totals, manifest.SupplierPage(2, 1).Totals);
        Assert.Equal(70m, manifest.ProductPage(1, 1).Items.Concat(manifest.ProductPage(2, 1).Items)
            .Sum(x => x.OrderedNet));
        Assert.Equal(70m, manifest.SupplierPage(1, 1).Items.Concat(manifest.SupplierPage(2, 1).Items)
            .Sum(x => x.OrderedNet));
    }

    [Fact]
    public void InvalidOrDuplicateSourceAndInvalidPagesFailClosed()
    {
        var row = Row("Order", 1, 1, 1, "TWD", 1m, 10m);
        Assert.Throws<ArgumentException>(() => PurchaseMovementManifest.Create([row, row]));
        Assert.Throws<ArgumentException>(() => PurchaseMovementManifest.Create([row with { SourceType = "Unknown" }]));
        var empty = PurchaseMovementManifest.Create([]);
        Assert.Equal(0, empty.DetailPage(1, 1).TotalCount);
        Assert.Empty(empty.DetailPage(1, 200).Items);
        Assert.Empty(empty.ProductPage(2, 1).Items);
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.SupplierPage(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.DetailPage(1, 201));
    }
}
