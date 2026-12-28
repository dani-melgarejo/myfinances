using ZZApp.Domain;

namespace ZZApp.Application.Assets;

public sealed class SearchAssets(IAssetRepository assets)
{
    /// <summary>Returns assets whose ticker contains the text.</summary>
    public Task<IReadOnlyList<Asset>> ExecuteAsync(string query, int limit, CancellationToken ct = default) =>
        assets.SearchAsync(query, limit, ct);
}
