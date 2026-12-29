using ZZApp.Application.Common;

namespace ZZApp.Application.MarketSchedules;

public sealed class UpdateMarketSchedule(IMarketScheduleRepository schedules, IClock clock)
{
    /// <summary>Changes the opening and closing time of the market. Throws <see cref="ZZApp.Domain.DomainException"/> when the times are not valid.</summary>
    public async Task ExecuteAsync(TimeSpan openTimeUtc, TimeSpan closeTimeUtc, CancellationToken ct = default)
    {
        var schedule = await schedules.GetAsync(ct);

        schedule.Change(openTimeUtc, closeTimeUtc, clock.UtcNow);

        await schedules.UpdateAsync(schedule, ct);
    }
}
