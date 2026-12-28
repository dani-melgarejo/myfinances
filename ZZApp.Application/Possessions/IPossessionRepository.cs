using ZZApp.Domain;

namespace ZZApp.Application.Possessions;

public interface IPossessionRepository
{
    /// <summary>Deletes the possessions of that asset and user and stores the given ones, in a single save.</summary>
    Task ReplaceForAssetAsync(int assetId, string userId, IReadOnlyCollection<Possession> possessions, CancellationToken ct);

    /// <summary>Sets each possession's currency to its asset's where they differ. Returns the number of rows changed.</summary>
    Task<int> SyncCurrencyWithAssetsAsync(CancellationToken ct);
}
