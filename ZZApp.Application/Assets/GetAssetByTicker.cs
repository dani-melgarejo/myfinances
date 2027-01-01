using ZZApp.Domain;

namespace ZZApp.Application.Assets;

public sealed class GetAssetByTicker(IAssetRepository assets)
{
    /// <summary>Returns the asset with exactly that ticker, ignoring surrounding spaces, or null.</summary>
    public Task<Asset?> ExecuteAsync(string ticker, CancellationToken ct = default) =>
        assets.GetByTickerAsync(ticker.Trim(), ct);
}
