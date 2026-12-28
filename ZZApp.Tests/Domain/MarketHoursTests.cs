using ZZApp.Domain;

namespace ZZApp.Tests.Domain;

public class MarketHoursTests
{
    private readonly MarketHours _hours = new(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0));

    private static DateTime Utc(int day, int hour, int minute) => new(2025, 1, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void Open_on_weekday_inside_hours() => Assert.True(_hours.IsOpenAt(Utc(3, 15, 0)));

    [Fact]
    public void Open_at_open_time() => Assert.True(_hours.IsOpenAt(Utc(3, 14, 30)));

    [Fact]
    public void Closed_before_open() => Assert.False(_hours.IsOpenAt(Utc(3, 14, 29)));

    [Fact]
    public void Closed_at_close_time() => Assert.False(_hours.IsOpenAt(Utc(3, 21, 0)));

    [Fact]
    public void Closed_on_weekend() => Assert.False(_hours.IsOpenAt(Utc(4, 15, 0)));

    [Fact]
    public void Effective_date_is_previous_business_day_while_open()
    {
        Assert.Equal(new DateTime(2025, 1, 2), _hours.EffectiveDataDateAt(Utc(3, 15, 0)));
        Assert.Equal(new DateTime(2025, 1, 3), _hours.EffectiveDataDateAt(Utc(6, 15, 0)));
    }

    [Fact]
    public void Effective_date_is_today_after_close() =>
        Assert.Equal(new DateTime(2025, 1, 3), _hours.EffectiveDataDateAt(Utc(3, 22, 0)));

    [Fact]
    public void Effective_date_is_today_before_open() =>
        Assert.Equal(new DateTime(2025, 1, 3), _hours.EffectiveDataDateAt(Utc(3, 9, 0)));

    [Fact]
    public void Effective_date_on_weekend_is_friday()
    {
        Assert.Equal(new DateTime(2025, 1, 3), _hours.EffectiveDataDateAt(Utc(5, 10, 0)));
        Assert.Equal(new DateTime(2025, 1, 3), _hours.EffectiveDataDateAt(Utc(4, 15, 0)));
    }
}
