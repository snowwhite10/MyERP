using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Application;
using MyERP.Shared.Paging;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// For PUR service tests whose DbContext has no MD model: every saved MD reference is treated as missing, so display
/// code／name fields stay null (ADR-233). Name resolution itself is covered by the receipt／return options HTTP tests.
/// </summary>
internal sealed class PurchaseNoReferenceNames : ISupplierSelectionOptions, IInventorySelectionOptions
{
    public static PurchaseReferenceNames Instance { get; } =
        new(new PurchaseNoReferenceNames(), new PurchaseNoReferenceNames());

    public Task<PagedResult<SupplierSelectionOption>> ApprovedAsync(PagedRequest request, CancellationToken token = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<SupplierSelectionOption>> SavedAsync(IReadOnlyCollection<long> ids,
        CancellationToken token = default) => Task.FromResult<IReadOnlyList<SupplierSelectionOption>>([]);

    public Task<PagedResult<InventorySelectionOption>> ItemsAsync(PagedRequest request, CancellationToken token = default) =>
        throw new NotSupportedException();

    public Task<PagedResult<InventorySelectionOption>> WarehousesAsync(PagedRequest request,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<PagedResult<InventorySelectionOption>> LocationsAsync(long warehouseId, PagedRequest request,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<InventorySavedReferences> SavedAsync(IReadOnlyCollection<long> itemIds,
        IReadOnlyCollection<long> warehouseIds, IReadOnlyCollection<long> locationIds, CancellationToken token = default) =>
        Task.FromResult(new InventorySavedReferences([], [], []));

    public Task<IReadOnlyList<InventorySelectionOption>> SavedItemsByCodeAsync(int page, int pageSize, bool descending,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<long>> SearchSavedItemIdsAsync(string keyword, int page, int pageSize,
        CancellationToken token = default) => throw new NotSupportedException();
}
