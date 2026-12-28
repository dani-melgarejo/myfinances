using ZZApp.Domain;

namespace ZZApp.Application.Assets;

public sealed class GetAsset(IAssetRepository assets)
{
    /// <summary>Returns the asset with its currency, or null.</summary>
    public Task<Asset?> ExecuteAsync(int id, CancellationToken ct = default) => assets.GetByIdAsync(id, ct);
}
