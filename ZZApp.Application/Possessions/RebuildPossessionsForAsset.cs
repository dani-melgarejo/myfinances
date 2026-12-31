using Microsoft.Extensions.Logging;
using ZZApp.Application.Assets;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.Movements;
using ZZApp.Domain;

namespace ZZApp.Application.Possessions;

public sealed class RebuildPossessionsForAsset(
    IAssetRepository assets,
    IMarketDataRepository marketData,
    IMovementRepository movements,
    IPossessionRepository possessions,
    ILogger<RebuildPossessionsForAsset> logger)
{
    /// <summary>Recalculates every possession of one user for one asset from its prices and movements. An unknown asset is ignored; an asset without prices ends with no possessions.</summary>
    public async Task ExecuteAsync(int assetId, string userId, CancellationToken ct = default)
    {
        try
        {
            var asset = await assets.GetByIdAsync(assetId, ct);
            if (asset == null)
                return;

            var prices = await marketData.GetForAssetAsync(assetId, null, null, ct);
            var userMovements = await movements.GetForAssetAsync(assetId, userId, ct);

            var snapshots = PossessionCalculator.Calculate(
                userMovements, prices.Select(p => (p.Date, p.Close)).ToList());

            var rebuilt = snapshots
                .Select(s => Possession.Create(s.Date, assetId, s.Quantity, s.TotalPrice, s.Worth, asset.CurrencyId, userId))
                .ToList();

            await possessions.ReplaceForAssetAsync(assetId, userId, rebuilt, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error actualizando posesiones para asset {AssetId}", assetId);
            throw;
        }
    }
}
