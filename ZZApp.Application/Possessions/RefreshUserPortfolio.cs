using ZZApp.Application.Assets;
using ZZApp.Application.Common;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.MarketSchedules;
using ZZApp.Application.Movements;
using ZZApp.Domain;

namespace ZZApp.Application.Possessions;

public sealed record RefreshUserPortfolioResult(bool IsMarketOpen, DateTime EffectiveDate);

public sealed class RefreshUserPortfolio(
    IMovementRepository movements,
    IAssetRepository assets,
    IMarketDataRepository marketData,
    ImportHistoricPrices importHistoricPrices,
    RebuildPossessionsForAsset rebuildPossessions,
    SyncPossessionCurrencies syncPossessionCurrencies,
    IMarketScheduleRepository marketSchedules,
    IClock clock)
{
    private const string BenchmarkTicker = "^GSPC";

    private static readonly DateTime FirstImportDate = new(2020, 1, 1);

    /// <summary>Brings the prices of the user's assets and of the S&amp;P 500 benchmark up to the last day with a final closing price, then recalculates the user's possessions. Returns the market state the refresh was based on.</summary>
    public async Task<RefreshUserPortfolioResult> ExecuteAsync(string userId, CancellationToken ct = default)
    {
        var assetIds = (await movements.GetAssetIdsForUserAsync(userId, ct)).ToList();

        var benchmark = await assets.GetByTickerAsync(BenchmarkTicker, ct);
        if (benchmark != null && !assetIds.Contains(benchmark.Id))
            assetIds.Add(benchmark.Id);

        var portfolioAssets = await assets.GetByIdsAsync(assetIds, ct);

        var marketHours = (await marketSchedules.GetAsync(ct)).Hours;
        var now = clock.UtcNow;
        var effectiveDate = marketHours.EffectiveDataDateAt(now);

        foreach (var asset in portfolioAssets)
        {
            var last = await marketData.GetLastForAssetAsync(asset.Id, ct);
            if (last != null && last.Date >= effectiveDate)
                continue;

            var dateFrom = last != null ? last.Date.AddDays(1).Date : FirstImportDate;
            await importHistoricPrices.ExecuteAsync(asset.Id, dateFrom, null, ct);
        }

        foreach (var asset in portfolioAssets)
            await rebuildPossessions.ExecuteAsync(asset.Id, userId, ct);

        await syncPossessionCurrencies.ExecuteAsync(ct);

        return new RefreshUserPortfolioResult(marketHours.IsOpenAt(now), effectiveDate);
    }
}
