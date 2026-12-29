using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.System.Contracts;
using MyERP.Shared.Paging;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// For PUR read-service tests that assert display labels: fixed MD supplier／item references (absent IDs behave like
/// deleted records, so labels stay null), fixed MD tax-rate codes and fixed SYS user names, without an MD／SYS model in the
/// DbContext.
/// Every call is counted so tests can prove one batch per page (no N+1).
/// </summary>
internal sealed class PurchaseFixedReferenceNames(IReadOnlyDictionary<long, (string Code, string Name)>? suppliers = null,
    IReadOnlyDictionary<long, (string Code, string Name)>? items = null, IReadOnlyDictionary<long, string>? users = null,
    IReadOnlyDictionary<long, string>? taxCodes = null)
    : ISupplierSelectionOptions, IInventorySelectionOptions, IUserNameLookup, ITaxRateCodeLookup
{
    public int SupplierCalls { get; private set; }
    public int UserCalls { get; private set; }
    public int TaxCodeCalls { get; private set; }

    public Task<IReadOnlyDictionary<long, TaxRateCodeReference>> CodesAsync(IReadOnlyCollection<long> rateIds,
        CancellationToken token = default)
    {
        TaxCodeCalls++;
        return Task.FromResult<IReadOnlyDictionary<long, TaxRateCodeReference>>(rateIds.Distinct()
            .Where(id => taxCodes?.ContainsKey(id) == true)
            .ToDictionary(id => id, id => new TaxRateCodeReference(id, taxCodes![id], taxCodes[id] + " name", 5m)));
    }

    public PurchaseReferenceNames Names => new(this, this);

    public Task<PagedResult<SupplierSelectionOption>> ApprovedAsync(PagedRequest request, CancellationToken token = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<SupplierSelectionOption>> SavedAsync(IReadOnlyCollection<long> ids,
        CancellationToken token = default)
    {
        SupplierCalls++;
        return Task.FromResult<IReadOnlyList<SupplierSelectionOption>>([.. ids
            .Where(id => suppliers?.ContainsKey(id) == true)
            .Select(id => new SupplierSelectionOption(id, suppliers![id].Code, suppliers[id].Name, true, true))]);
    }

    public Task<PagedResult<InventorySelectionOption>> ItemsAsync(PagedRequest request, CancellationToken token = default) =>
        throw new NotSupportedException();

    public Task<PagedResult<InventorySelectionOption>> WarehousesAsync(PagedRequest request,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<PagedResult<InventorySelectionOption>> LocationsAsync(long warehouseId, PagedRequest request,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<InventorySavedReferences> SavedAsync(IReadOnlyCollection<long> itemIds,
        IReadOnlyCollection<long> warehouseIds, IReadOnlyCollection<long> locationIds, CancellationToken token = default) =>
        Task.FromResult(new InventorySavedReferences([.. itemIds.Where(id => items?.ContainsKey(id) == true)
            .Select(id => new InventorySelectionOption(id, items![id].Code, items[id].Name))], [], []));

    public Task<IReadOnlyList<InventorySelectionOption>> SavedItemsByCodeAsync(int page, int pageSize, bool descending,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<long>> SearchSavedItemIdsAsync(string keyword, int page, int pageSize,
        CancellationToken token = default) => throw new NotSupportedException();

    public Task<IReadOnlyDictionary<long, string>> UsernamesAsync(IReadOnlyCollection<long> userIds,
        CancellationToken cancellationToken = default)
    {
        UserCalls++;
        return Task.FromResult<IReadOnlyDictionary<long, string>>(userIds.Where(id => users?.ContainsKey(id) == true)
            .ToDictionary(id => id, id => users![id]));
    }
}
