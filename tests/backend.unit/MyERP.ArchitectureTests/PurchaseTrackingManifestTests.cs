using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing.Contracts;

namespace MyERP.ArchitectureTests;

public sealed class PurchaseTrackingManifestTests
{
    private static PurchaseOrderTrackingRow Row(long id, DateOnly day, int lineNo, string status = "Approved") =>
        new(100 + id, $"PO-{id}", day, status, 1, "S", "Supplier", "TWD", id, lineNo,
            2, "M", "Material", 10m, 4m, 1m, 2m, status == "Approved" ? 6m : 0m, 100m);

    [Fact]
    public void FrozenRowsStayOrderedAndTotalsCoverEveryPage()
    {
        var source = new List<PurchaseOrderTrackingRow>
        {
            Row(3, new DateOnly(2028, 2, 29), 2),
            Row(1, new DateOnly(2028, 2, 28), 1, "Cancelled"),
            Row(2, new DateOnly(2028, 2, 29), 1)
        };
        var manifest = PurchaseTrackingManifest.Create(source);
        source.Clear();

        Assert.Equal([1L, 2L], manifest.Page(1, 2).Items.Select(x => x.LineId));
        Assert.Equal([3L], manifest.Page(2, 2).Items.Select(x => x.LineId));
        Assert.Empty(manifest.Page(3, 2).Items);
        Assert.Equal(3, manifest.Page(2, 2).TotalCount);
        Assert.Equal(new PurchaseOrderTrackingTotals(3, 2, 1), manifest.Page(2, 2).Totals);
    }

    [Fact]
    public void DuplicateSourceAndInvalidPagingFailClosed()
    {
        Assert.Throws<ArgumentException>(() => PurchaseTrackingManifest.Create(
            [Row(1, new DateOnly(2028, 2, 29), 1), Row(1, new DateOnly(2028, 2, 29), 1)]));
        var empty = PurchaseTrackingManifest.Create([]);
        Assert.Equal(new PurchaseOrderTrackingTotals(0, 0, 0), empty.Page(1, 1).Totals);
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.Page(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.Page(1, 201));
    }

    [Fact]
    public void PersistedPayloadRoundTripsWholeSetAndRejectsCorruption()
    {
        var manifest = PurchaseTrackingManifest.Create([
            Row(2, new DateOnly(2028, 2, 29), 1),
            Row(1, new DateOnly(2028, 2, 28), 1, "Cancelled")]);
        var payload = PurchaseTrackingManifestPayload.Encode(manifest);
        var restored = PurchaseTrackingManifestPayload.Decode(payload.Json, payload.Sha256);

        Assert.Equal([1L, 2L], restored.Page(1, 1).Items.Concat(restored.Page(2, 1).Items)
            .Select(x => x.LineId));
        Assert.Equal(manifest.Totals, restored.Totals);
        Assert.Throws<ArgumentException>(() => PurchaseTrackingManifestPayload.Decode(payload.Json + " ", payload.Sha256));
        Assert.Throws<ArgumentException>(() => PurchaseTrackingManifestPayload.Decode(payload.Json, new string('0', 64)));
    }
}
