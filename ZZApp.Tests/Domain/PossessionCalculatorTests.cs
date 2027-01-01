using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Domain;

public class PossessionCalculatorTests
{
    private static DateTime Day(int day) => new(2025, 1, day);

    private static Movement Buy(int day, decimal quantity, decimal price) =>
        Movement.Create(1, MovementOperation.Buy, Day(day), quantity, price, MovementType.Stock, null, PortfolioSeed.UserId);

    private static Movement Sell(int day, decimal quantity, decimal price) =>
        Movement.Create(1, MovementOperation.Sell, Day(day), quantity, price, MovementType.Stock, null, PortfolioSeed.UserId);

    [Fact]
    public void Matches_the_characterized_figures_for_AAA()
    {
        var snapshots = PossessionCalculator.Calculate(
            [Buy(2, 10m, 10m), Buy(6, 5m, 11.5m), Sell(7, 3m, 12m)],
            [(Day(2), 10m), (Day(3), 11m), (Day(6), 12m), (Day(7), 12m)]);

        Assert.Equal(
            [
                new PossessionSnapshot(Day(2), 10m, 100m, 0m),
                new PossessionSnapshot(Day(3), 10m, 110m, 10m),
                new PossessionSnapshot(Day(6), 15m, 180m, 12.5m),
                new PossessionSnapshot(Day(7), 12m, 144m, 0m)
            ],
            snapshots);
    }

    [Fact]
    public void No_prices_gives_no_snapshots() =>
        Assert.Empty(PossessionCalculator.Calculate([Buy(2, 10m, 10m)], []));

    [Fact]
    public void No_movements_gives_zero_snapshots_per_price()
    {
        var snapshots = PossessionCalculator.Calculate([], [(Day(2), 10m), (Day(3), 11m)]);

        Assert.Equal(
            [new PossessionSnapshot(Day(2), 0m, 0m, 0m), new PossessionSnapshot(Day(3), 0m, 0m, 0m)],
            snapshots);
    }

    [Fact]
    public void Prices_before_first_movement_give_zero_quantity()
    {
        var snapshots = PossessionCalculator.Calculate([Buy(3, 10m, 10m)], [(Day(2), 9m), (Day(3), 11m)]);

        Assert.Equal(
            [new PossessionSnapshot(Day(2), 0m, 0m, 0m), new PossessionSnapshot(Day(3), 10m, 110m, 10m)],
            snapshots);
    }

    [Fact]
    public void Day_without_movements_worth_is_price_change_only()
    {
        var snapshots = PossessionCalculator.Calculate([Buy(2, 10m, 10m)], [(Day(2), 10m), (Day(3), 11m)]);

        Assert.Equal(10m, snapshots[1].Worth);
    }

    [Fact]
    public void Prices_are_processed_in_date_order_whatever_order_they_arrive_in()
    {
        var snapshots = PossessionCalculator.Calculate([Buy(2, 10m, 10m)], [(Day(3), 11m), (Day(2), 10m)]);

        Assert.Equal([Day(2), Day(3)], snapshots.Select(s => s.Date));
        Assert.Equal(10m, snapshots[1].Worth);
    }

    [Fact]
    public void Worth_counts_every_movement_of_the_calendar_day()
    {
        var morningBuy = Movement.Create(
            1, MovementOperation.Buy, Day(3).AddHours(10), 1m, 10m, MovementType.Stock, null, PortfolioSeed.UserId);
        var afternoonSell = Movement.Create(
            1, MovementOperation.Sell, Day(3).AddHours(15), 1m, 12m, MovementType.Stock, null, PortfolioSeed.UserId);

        var snapshots = PossessionCalculator.Calculate(
            [Buy(2, 10m, 10m), morningBuy, afternoonSell], [(Day(2), 10m), (Day(3), 10m)]);

        Assert.Equal(2m, snapshots[1].Worth);
    }

    [Fact]
    public void Movement_with_time_of_day_is_held_from_its_own_day()
    {
        // Rows loaded before movements.Date became a date column can still carry a time.
        var afternoonBuy = TestMovements.Loaded(1, 0, Day(3).AddHours(15), 2m, 10m);

        var snapshots = PossessionCalculator.Calculate([afternoonBuy], [(Day(2), 10m), (Day(3), 11m)]);

        Assert.Equal(new PossessionSnapshot(Day(3), 2m, 22m, 2m), snapshots[1]);
    }

    [Fact]
    public void Movement_on_a_day_without_price_counts_on_the_next_day_with_price()
    {
        // Sold on a Saturday: the next snapshot has no shares left, and what was received has to offset that.
        var weekendSell = TestMovements.Loaded(1, 1, Day(4), 10m, 12m);

        var snapshots = PossessionCalculator.Calculate([Buy(2, 10m, 10m), weekendSell], [(Day(2), 10m), (Day(3), 11m), (Day(6), 13m)]);

        Assert.Equal(new PossessionSnapshot(Day(6), 0m, 0m, 10m), snapshots[2]);
    }

    [Fact]
    public void Accepts_movements_that_break_the_new_rules()
    {
        var zeroQuantity = TestMovements.Loaded(1, 0, Day(2), 0m, 5m);
        var unknownOperation = TestMovements.Loaded(1, 2, Day(3), 4m, 10m);

        var snapshots = PossessionCalculator.Calculate(
            [Buy(2, 10m, 10m), zeroQuantity, unknownOperation], [(Day(2), 10m), (Day(3), 10m)]);

        Assert.Equal(
            [new PossessionSnapshot(Day(2), 10m, 100m, 0m), new PossessionSnapshot(Day(3), 6m, 60m, -40m)],
            snapshots);
    }

    [Fact]
    public void Does_not_round()
    {
        var snapshots = PossessionCalculator.Calculate([Buy(2, 1.2345m, 10m)], [(Day(2), 10.01m)]);

        Assert.Equal(12.357345m, snapshots[0].TotalPrice);
    }
}
