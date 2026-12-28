namespace ZZApp.Application.Possessions;

public interface IPossessionRebuilder
{
    /// <summary>Recalculates every possession of one user for one asset from its prices and movements.</summary>
    Task RebuildForAssetAsync(int assetId, string userId, CancellationToken ct);
}
