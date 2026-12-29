using ZZApp.Domain;

namespace ZZApp.Tests.Domain;

public class MarketScheduleTests
{
    private static readonly TimeSpan Open = new(13, 30, 0);
    private static readonly TimeSpan Close = new(20, 0, 0);
    private static readonly DateTime Now = new(2025, 1, 8, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_sets_both_times_and_no_update_date()
    {
        var schedule = MarketSchedule.Create(Open, Close);

        Assert.Equal(Open, schedule.OpenTimeUtc);
        Assert.Equal(Close, schedule.CloseTimeUtc);
        Assert.Null(schedule.UpdatedAt);
    }

    [Fact]
    public void Hours_follow_the_schedule()
    {
        var hours = MarketSchedule.Create(Open, Close).Hours;

        Assert.True(hours.IsOpenAt(new DateTime(2025, 1, 8, 13, 30, 0)));
        Assert.False(hours.IsOpenAt(new DateTime(2025, 1, 8, 20, 0, 0)));
    }

    [Theory]
    [InlineData("20:00", "13:30")]
    [InlineData("13:30", "13:30")]
    public void The_opening_must_be_before_the_closing(string open, string close)
    {
        var error = Assert.Throws<DomainException>(() => MarketSchedule.Create(TimeSpan.Parse(open), TimeSpan.Parse(close)));

        Assert.Equal("La hora de apertura debe ser anterior a la de cierre.", error.Message);
    }

    [Theory]
    [InlineData("-01:00", "20:00")]
    [InlineData("13:30", "1.00:00")]
    public void Both_times_must_be_a_time_of_day(string open, string close)
    {
        var error = Assert.Throws<DomainException>(() => MarketSchedule.Create(TimeSpan.Parse(open), TimeSpan.Parse(close)));

        Assert.Equal("Los horarios deben estar entre 00:00 y 23:59.", error.Message);
    }

    [Fact]
    public void Change_replaces_both_times_and_records_when()
    {
        var schedule = MarketSchedule.Create(Open, Close);

        schedule.Change(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0), Now);

        Assert.Equal(new TimeSpan(14, 30, 0), schedule.OpenTimeUtc);
        Assert.Equal(new TimeSpan(21, 0, 0), schedule.CloseTimeUtc);
        Assert.Equal(Now, schedule.UpdatedAt);
    }

    [Fact]
    public void A_change_that_breaks_the_rules_leaves_the_schedule_as_it_was()
    {
        var schedule = MarketSchedule.Create(Open, Close);

        Assert.Throws<DomainException>(() => schedule.Change(Close, Open, Now));

        Assert.Equal(Open, schedule.OpenTimeUtc);
        Assert.Equal(Close, schedule.CloseTimeUtc);
        Assert.Null(schedule.UpdatedAt);
    }

    [Fact]
    public void Schedule_describes_itself()
    {
        Assert.Equal("MarketSchedule(OpenTimeUtc=13:30:00, CloseTimeUtc=20:00:00)", MarketSchedule.Create(Open, Close).ToString());
    }
}
