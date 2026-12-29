using ZZApp.Domain;

namespace ZZApp.Application.MarketSchedules;

public interface IMarketScheduleRepository
{
    /// <summary>The schedule of the market; there is always exactly one.</summary>
    Task<MarketSchedule> GetAsync(CancellationToken ct);

    /// <summary>Saves the changes made to the schedule.</summary>
    Task UpdateAsync(MarketSchedule schedule, CancellationToken ct);
}
