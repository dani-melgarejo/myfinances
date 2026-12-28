using ZZApp.Domain;

namespace ZZApp.Application.Assets;

public sealed class GetAssetsPage(IAssetRepository assets)
{
    /// <summary>Returns one page of assets and the total count.</summary>
    public async Task<PagedAssetsResult<Asset>> ExecuteAsync(int page, int perPage, CancellationToken ct = default)
    {
        var (items, total) = await assets.GetPageAsync(page, perPage, ct);
        return new PagedAssetsResult<Asset>(items) { Total = total };
    }
}
