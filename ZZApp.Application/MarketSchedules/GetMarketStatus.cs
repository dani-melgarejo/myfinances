using ZZApp.Application.Common;

namespace ZZApp.Application.MarketSchedules;

public sealed class GetMarketStatus(IMarketScheduleRepository schedules, IClock clock)
{
    /// <summary>Tells whether the market is open right now and which is the last day with a final closing price.</summary>
    public async Task<MarketStatusViewModel> ExecuteAsync(CancellationToken ct = default)
    {
        var schedule = await schedules.GetAsync(ct);
        var now = clock.UtcNow;

        return new MarketStatusViewModel(
            schedule.Hours.IsOpenAt(now),
            schedule.Hours.EffectiveDataDateAt(now),
            schedule.OpenTimeUtc,
            schedule.CloseTimeUtc,
            now);
    }
}
