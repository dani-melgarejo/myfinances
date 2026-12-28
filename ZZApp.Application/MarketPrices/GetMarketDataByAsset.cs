namespace ZZApp.Application.MarketPrices;

public sealed class GetMarketDataByAsset(IMarketDataRepository marketData)
{
    /// <summary>Returns the asset's prices, newest first; both dates are inclusive and optional.</summary>
    public async Task<IEnumerable<MarketDataViewModel>> ExecuteAsync(
        int assetId, DateTime? fechaDesde = null, DateTime? fechaHasta = null, CancellationToken ct = default)
    {
        var rows = await marketData.GetForAssetAsync(assetId, fechaDesde, fechaHasta, ct);
        return rows.Select(r => r.ToViewModel()).ToList();
    }
}
