namespace MyERP.Modules.MasterData.Contracts;

/// <summary>Company scoped asset class snapshot for FI acquisition validation.</summary>
public sealed record AssetClassInfo(long Id, long CompanyId, int Version, string Code, string Name, bool IsActive);

/// <summary>Public MD read boundary. Missing, deleted, foreign and nonpositive IDs return null.</summary>
public interface IAssetClassLookup
{
    Task<AssetClassInfo?> FindByIdAsync(long id, CancellationToken token = default);
}
