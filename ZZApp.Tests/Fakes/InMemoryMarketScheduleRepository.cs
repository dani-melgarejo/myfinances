using ZZApp.Application.MarketSchedules;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>Holds one schedule in memory, for use-case tests.</summary>
public sealed class InMemoryMarketScheduleRepository(MarketSchedule schedule) : IMarketScheduleRepository
{
    public InMemoryMarketScheduleRepository()
        : this(MarketSchedule.Create(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0)))
    {
    }

    public MarketSchedule Schedule { get; } = schedule;

    public int Saves { get; private set; }

    public Task<MarketSchedule> GetAsync(CancellationToken ct) => Task.FromResult(Schedule);

    public Task UpdateAsync(MarketSchedule changed, CancellationToken ct)
    {
        Saves++;
        return Task.CompletedTask;
    }
}
