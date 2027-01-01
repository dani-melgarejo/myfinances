using ZZApp.Application.Assets;
using ZZApp.Application.Common;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.MarketSchedules;
using ZZApp.Application.Movements;

namespace ZZApp.Application.Possessions;

/// <summary>What a scheduled refresh did: whether it refreshed, the market day the data is complete for (null when there is nothing to base it on) and how many users it refreshed.</summary>
public sealed record RefreshAllPortfoliosResult(bool Refreshed, DateTime? DataDate, int Users);

public sealed class RefreshAllPortfolios(
    IMovementRepository movements,
    IAssetRepository assets,
    IMarketDataRepository marketData,
    ImportHistoricPrices importHistoricPrices,
    RefreshUserPortfolio refreshUserPortfolio,
    IMarketScheduleRepository marketSchedules,
    IClock clock)
{
    /// <summary>How long after the close the day's prices are taken as final.</summary>
    public static readonly TimeSpan WaitAfterClose = TimeSpan.FromHours(1);

    /// <summary>
    /// Brings every user's portfolio up to date, once per market day and not before <see cref="WaitAfterClose"/> has passed since the close.
    /// It is meant to be called repeatedly by a scheduler: a call that comes too early, on a day without market (weekend or holiday)
    /// or after the day was already done does nothing. The day counts as done only when every user was refreshed, so a failed run is retried by the next call.
    /// </summary>
    public async Task<RefreshAllPortfoliosResult> ExecuteAsync(CancellationToken ct = default)
    {
        var userIds = await movements.GetUserIdsAsync(ct);
        if (userIds.Count == 0)
            return new RefreshAllPortfoliosResult(false, null, 0);

        var schedule = await marketSchedules.GetAsync(ct);
        var closedDay = schedule.Hours.EffectiveDataDateAt(clock.UtcNow - WaitAfterClose);

        // The market calendar is not known here, only weekends. Whether there was market on the closed day is read
        // from one asset's prices: on a holiday the source has nothing newer, and the day the data really reaches is an earlier one.
        var probeAssetId = await ProbeAssetIdAsync(userIds[0], ct);
        if (probeAssetId is null)
            return new RefreshAllPortfoliosResult(false, null, 0);

        var lastBefore = await marketData.GetLastForAssetAsync(probeAssetId.Value, ct);
        if (lastBefore is null || lastBefore.Date < closedDay)
        {
            var from = lastBefore is null ? RefreshUserPortfolio.FirstImportDate : lastBefore.Date.AddDays(1).Date;
            await importHistoricPrices.ExecuteAsync(probeAssetId.Value, from, closedDay, ct);
        }

        var last = await marketData.GetLastForAssetAsync(probeAssetId.Value, ct);
        if (last is null)
            return new RefreshAllPortfoliosResult(false, null, 0);

        var dataDate = last.Date < closedDay ? last.Date : closedDay;
        if (schedule.LastPortfolioRefreshDate >= dataDate)
            return new RefreshAllPortfoliosResult(false, dataDate, 0);

        foreach (var userId in userIds)
            // Up to the closed day, not to whatever the source has right now: today's price is not final until the wait is over.
            await refreshUserPortfolio.ExecuteAsync(userId, closedDay, ct);

        schedule.MarkPortfoliosRefreshed(dataDate);
        await marketSchedules.UpdateAsync(schedule, ct);

        return new RefreshAllPortfoliosResult(true, dataDate, userIds.Count);
    }

    /// <summary>The benchmark when it exists, since every refresh imports it anyway; otherwise any asset somebody holds.</summary>
    private async Task<int?> ProbeAssetIdAsync(Guid anyUserId, CancellationToken ct)
    {
        var benchmark = await assets.GetByTickerAsync(RefreshUserPortfolio.BenchmarkTicker, ct);
        if (benchmark != null)
            return benchmark.Id;

        var held = await movements.GetAssetIdsForUserAsync(anyUserId, ct);
        return held.Count > 0 ? held[0] : null;
    }
}
