using ZZApp.Application.MarketSchedules;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.MarketSchedules;

public class MarketScheduleUseCaseTests
{
    private static readonly DateTime WednesdayAt15 = new(2025, 1, 8, 15, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryMarketScheduleRepository _schedules = new();
    private readonly FakeClock _clock = new(WednesdayAt15);

    [Fact]
    public async Task Get_returns_the_stored_times()
    {
        var schedule = await new GetMarketSchedule(_schedules).ExecuteAsync();

        Assert.Equal(new MarketScheduleViewModel(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0), null), schedule);
    }

    [Fact]
    public async Task Update_changes_the_times_stamps_them_and_saves()
    {
        await new UpdateMarketSchedule(_schedules, _clock).ExecuteAsync(new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0));

        Assert.Equal(new TimeSpan(9, 0, 0), _schedules.Schedule.OpenTimeUtc);
        Assert.Equal(new TimeSpan(17, 0, 0), _schedules.Schedule.CloseTimeUtc);
        Assert.Equal(WednesdayAt15, _schedules.Schedule.UpdatedAt);
        Assert.Equal(1, _schedules.Saves);
    }

    [Fact]
    public async Task Update_with_times_that_break_the_rules_saves_nothing()
    {
        var useCase = new UpdateMarketSchedule(_schedules, _clock);

        await Assert.ThrowsAsync<DomainException>(() => useCase.ExecuteAsync(new TimeSpan(17, 0, 0), new TimeSpan(9, 0, 0)));

        Assert.Equal(new TimeSpan(14, 30, 0), _schedules.Schedule.OpenTimeUtc);
        Assert.Equal(0, _schedules.Saves);
    }

    [Fact]
    public async Task Status_while_the_market_is_open_points_to_the_previous_business_day()
    {
        var status = await new GetMarketStatus(_schedules, _clock).ExecuteAsync();

        Assert.Equal(
            new MarketStatusViewModel(true, new DateTime(2025, 1, 7), new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0), WednesdayAt15),
            status);
    }

    [Fact]
    public async Task Status_follows_a_changed_schedule()
    {
        await new UpdateMarketSchedule(_schedules, _clock).ExecuteAsync(new TimeSpan(16, 0, 0), new TimeSpan(21, 0, 0));

        var status = await new GetMarketStatus(_schedules, _clock).ExecuteAsync();

        Assert.False(status.IsOpen);
        Assert.Equal(new DateTime(2025, 1, 8), status.EffectiveDataDate);
    }
}
