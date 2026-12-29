using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.Possessions;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.Possessions;

public class RefreshUserPortfolioTests
{
    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryMarketDataRepository _marketData;
    private readonly InMemoryMovementRepository _movements = new();
    private readonly InMemoryPossessionRepository _possessions = new();
    private readonly FakeMarketPriceProvider _provider = new();
    private readonly FakeClock _clock = new(new DateTime(2025, 1, 3, 22, 0, 0, DateTimeKind.Utc));
    private readonly InMemoryMarketScheduleRepository _hours = new();
    private readonly Asset _aaa = Asset.Create("AAA", null);
    private readonly Asset _bbb = Asset.Create("BBB", 2);

    public RefreshUserPortfolioTests()
    {
        _marketData = new InMemoryMarketDataRepository(_assets);
        _assets.AddAsync(_aaa, default).GetAwaiter().GetResult();
        _assets.AddAsync(_bbb, default).GetAwaiter().GetResult();
        AddMovement(_aaa);
        AddMovement(_bbb);
        _provider.Prices.Add(new DailyPrice(Day(3), 11m, null, null, null, null));
    }

    private static DateTime Day(int day) => new(2025, 1, day);

    private void AddMovement(Asset asset, Guid? userId = null) =>
        _movements.AddAsync(
            Movement.Create(asset.Id, MovementOperation.Buy, Day(2), 1m, 10m, MovementType.Stock, asset.CurrencyId, userId ?? PortfolioSeed.UserId),
            default).GetAwaiter().GetResult();

    private void AddPrice(Asset asset, int day) =>
        _marketData.AddAsync(MarketData.Create(asset.Id, Day(day), 10m), default).GetAwaiter().GetResult();

    private RefreshUserPortfolio UseCase() => new(
        _movements,
        _assets,
        _marketData,
        new ImportHistoricPrices(_assets, _marketData, _provider, _hours, _clock, NullLogger<ImportHistoricPrices>.Instance),
        new RebuildPossessionsForAsset(
            _assets, _marketData, _movements, _possessions, NullLogger<RebuildPossessionsForAsset>.Instance),
        new SyncPossessionCurrencies(_possessions, NullLogger<SyncPossessionCurrencies>.Instance),
        _hours,
        _clock);

    [Fact]
    public async Task Imports_from_day_after_last_price()
    {
        AddPrice(_aaa, 1);
        AddPrice(_aaa, 2);

        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.Contains(("AAA", Day(3)), _provider.Requests);
        Assert.Contains(_marketData.Items, m => m.AssetId == _aaa.Id && m.Date == Day(3));
    }

    [Fact]
    public async Task Imports_from_2020_when_asset_has_no_prices()
    {
        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.Contains(("AAA", new DateTime(2020, 1, 1)), _provider.Requests);
    }

    [Fact]
    public async Task Skips_import_when_prices_are_current()
    {
        AddPrice(_aaa, 3);

        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.DoesNotContain(_provider.Requests, r => r.Ticker == "AAA");
        Assert.Contains(_provider.Requests, r => r.Ticker == "BBB");
    }

    [Fact]
    public async Task Includes_sp500_even_without_movements()
    {
        var sp500 = Asset.Create("^GSPC", null);
        await _assets.AddAsync(sp500, default);

        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.Contains(_provider.Requests, r => r.Ticker == "^GSPC");
        Assert.Contains((sp500.Id, PortfolioSeed.UserId), _possessions.Replacements);
    }

    [Fact]
    public async Task Does_not_repeat_sp500_when_the_user_already_has_movements_on_it()
    {
        var sp500 = Asset.Create("^GSPC", null);
        await _assets.AddAsync(sp500, default);
        AddMovement(sp500);

        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.Single(_provider.Requests, r => r.Ticker == "^GSPC");
        Assert.Single(_possessions.Replacements, r => r.AssetId == sp500.Id);
    }

    [Fact]
    public async Task Rebuilds_every_asset_then_syncs_currencies()
    {
        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.Equal(
            new[] { (_aaa.Id, PortfolioSeed.UserId), (_bbb.Id, PortfolioSeed.UserId) }.Order(),
            _possessions.Replacements.Order());
        Assert.Equal(1, _possessions.SyncCalls);
        Assert.Equal(2, _possessions.Items.Count);
    }

    [Fact]
    public async Task Ignores_assets_of_other_users()
    {
        var other = Asset.Create("CCC", null);
        await _assets.AddAsync(other, default);
        AddMovement(other, PortfolioSeed.OtherUserId);

        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.DoesNotContain(_provider.Requests, r => r.Ticker == "CCC");
        Assert.DoesNotContain(_possessions.Replacements, r => r.AssetId == other.Id);
    }

    [Fact]
    public async Task Continues_when_one_ticker_has_no_data()
    {
        _provider.UnavailableTickers.Add("AAA");

        await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.Contains(_marketData.Items, m => m.AssetId == _bbb.Id);
        Assert.DoesNotContain(_marketData.Items, m => m.AssetId == _aaa.Id);
        Assert.Equal(2, _possessions.Replacements.Count);
    }

    [Fact]
    public async Task User_without_movements_and_no_sp500_succeeds_with_nothing_to_do()
    {
        var result = await UseCase().ExecuteAsync(Guid.NewGuid());

        Assert.Empty(_provider.Requests);
        Assert.Empty(_possessions.Replacements);
        Assert.Equal(1, _possessions.SyncCalls);
        Assert.Equal(Day(3), result.EffectiveDate);
    }

    [Fact]
    public async Task Returns_market_state()
    {
        var closed = await UseCase().ExecuteAsync(PortfolioSeed.UserId);
        _clock.UtcNow = new DateTime(2025, 1, 3, 15, 0, 0, DateTimeKind.Utc);
        var open = await UseCase().ExecuteAsync(PortfolioSeed.UserId);

        Assert.False(closed.IsMarketOpen);
        Assert.Equal(Day(3), closed.EffectiveDate);
        Assert.True(open.IsMarketOpen);
        Assert.Equal(Day(2), open.EffectiveDate);
    }
}
