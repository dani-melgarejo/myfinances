namespace ZZApp.Application.MarketSchedules;

public sealed class GetMarketSchedule(IMarketScheduleRepository schedules)
{
    /// <summary>Returns the opening and closing time of the market.</summary>
    public async Task<MarketScheduleViewModel> ExecuteAsync(CancellationToken ct = default)
    {
        var schedule = await schedules.GetAsync(ct);

        return new MarketScheduleViewModel(schedule.OpenTimeUtc, schedule.CloseTimeUtc, schedule.UpdatedAt);
    }
}
