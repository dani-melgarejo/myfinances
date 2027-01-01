using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.Possessions;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.Possessions;

/// <summary>The market in these tests closes at 21:00 UTC; 3 January 2025 is a Friday.</summary>
public class RefreshAllPortfoliosTests
{
    private static readonly DateTime FridayAnHourAfterClose = new(2025, 1, 3, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FridayHalfAnHourAfterClose = new(2025, 1, 3, 21, 30, 0, DateTimeKind.Utc);

    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryMarketDataRepository _marketData;
    private readonly InMemoryMovementRepository _movements = new();
    private readonly InMemoryPossessionRepository _possessions = new();
    private readonly FakeMarketPriceProvider _provider = new();
    private readonly FakeClock _clock = new(FridayAnHourAfterClose);
    private readonly InMemoryMarketScheduleRepository _hours = new();
    private readonly Asset _aaa = Asset.Create("AAA", null);

    public RefreshAllPortfoliosTests()
    {
        _marketData = new InMemoryMarketDataRepository(_assets);
        _assets.AddAsync(_aaa, default).GetAwaiter().GetResult();
        _marketData.AddAsync(MarketData.Create(_aaa.Id, Day(2), 10m), default).GetAwaiter().GetResult();
        AddMovement(PortfolioSeed.UserId);
        AddMovement(PortfolioSeed.OtherUserId);
        _provider.Prices.Add(new DailyPrice(Day(3), 11m, null, null, null, null));
    }

    private static DateTime Day(int day) => new(2025, 1, day);

    private void AddMovement(Guid userId) =>
        _movements.AddAsync(
            Movement.Create(_aaa.Id, MovementOperation.Buy, Day(2), 1m, 10m, MovementType.Stock, null, userId),
            default).GetAwaiter().GetResult();

    private RefreshAllPortfolios UseCase()
    {
        var import = new ImportHistoricPrices(_assets, _marketData, _provider, _hours, _clock, NullLogger<ImportHistoricPrices>.Instance);
        var refreshUser = new RefreshUserPortfolio(
            _movements,
            _assets,
            _marketData,
            import,
            new RebuildPossessionsForAsset(
                _assets, _marketData, _movements, _possessions, NullLogger<RebuildPossessionsForAsset>.Instance),
            new SyncPossessionCurrencies(_possessions, NullLogger<SyncPossessionCurrencies>.Instance),
            _hours,
            _clock);
        return new RefreshAllPortfolios(_movements, _assets, _marketData, import, refreshUser, _hours, _clock);
    }

    private IEnumerable<DateTime> PossessionDaysOf(Guid userId) =>
        _possessions.Items.Where(p => p.UserId == userId).Select(p => p.Date).OrderBy(date => date);

    [Fact]
    public async Task An_hour_after_the_close_every_user_is_refreshed_with_the_days_prices()
    {
        var result = await UseCase().ExecuteAsync();

        Assert.Equal(new RefreshAllPortfoliosResult(true, Day(3), 2), result);
        Assert.Equal([Day(2), Day(3)], PossessionDaysOf(PortfolioSeed.UserId));
        Assert.Equal([Day(2), Day(3)], PossessionDaysOf(PortfolioSeed.OtherUserId));
        Assert.Equal(Day(3), _hours.Schedule.LastPortfolioRefreshDate);
    }

    [Fact]
    public async Task Before_the_wait_is_over_the_days_prices_are_not_asked_for()
    {
        _hours.Schedule.MarkPortfoliosRefreshed(Day(2));
        _clock.UtcNow = FridayHalfAnHourAfterClose;

        var result = await UseCase().ExecuteAsync();

        Assert.Equal(new RefreshAllPortfoliosResult(false, Day(2), 0), result);
        Assert.Empty(_provider.Requests);
        Assert.Empty(_possessions.Items);
    }

    [Fact]
    public async Task A_day_that_was_not_refreshed_is_caught_up_without_taking_prices_that_are_not_final_yet()
    {
        _clock.UtcNow = FridayHalfAnHourAfterClose;

        var result = await UseCase().ExecuteAsync();

        Assert.Equal(new RefreshAllPortfoliosResult(true, Day(2), 2), result);
        Assert.DoesNotContain(_marketData.Items, price => price.Date == Day(3));
        Assert.Equal([Day(2)], PossessionDaysOf(PortfolioSeed.UserId));
    }

    [Fact]
    public async Task A_second_call_for_the_same_day_does_nothing()
    {
        await UseCase().ExecuteAsync();
        _possessions.Items.Clear();
        var requests = _provider.Requests.Count;

        var result = await UseCase().ExecuteAsync();

        Assert.Equal(new RefreshAllPortfoliosResult(false, Day(3), 0), result);
        Assert.Equal(requests, _provider.Requests.Count);
        Assert.Empty(_possessions.Items);
    }

    [Fact]
    public async Task A_day_without_market_is_not_refreshed()
    {
        // A holiday: the source has nothing newer than the last day that was already refreshed.
        _hours.Schedule.MarkPortfoliosRefreshed(Day(2));
        _provider.Prices.Clear();

        var result = await UseCase().ExecuteAsync();

        Assert.Equal(new RefreshAllPortfoliosResult(false, Day(2), 0), result);
        Assert.Single(_provider.Requests);
        Assert.Empty(_possessions.Items);
        Assert.Equal(Day(2), _hours.Schedule.LastPortfolioRefreshDate);
    }

    [Fact]
    public async Task A_failed_run_leaves_the_day_pending()
    {
        _provider.FailWith = new InvalidOperationException("source down");

        await Assert.ThrowsAsync<InvalidOperationException>(() => UseCase().ExecuteAsync());

        Assert.Null(_hours.Schedule.LastPortfolioRefreshDate);
    }

    [Fact]
    public async Task Without_users_there_is_nothing_to_do()
    {
        _movements.Items.Clear();

        var result = await UseCase().ExecuteAsync();

        Assert.Equal(new RefreshAllPortfoliosResult(false, null, 0), result);
        Assert.Empty(_provider.Requests);
    }
}
