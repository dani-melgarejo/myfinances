using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.Possessions;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.Possessions;

public class RebuildPossessionsForAssetTests
{
    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryMarketDataRepository _marketData;
    private readonly InMemoryMovementRepository _movements = new();
    private readonly InMemoryPossessionRepository _possessions = new();
    private readonly Asset _bbb = Asset.Create("BBB", 2);

    public RebuildPossessionsForAssetTests()
    {
        _marketData = new InMemoryMarketDataRepository(_assets);
        _assets.AddAsync(_bbb, default).GetAwaiter().GetResult();
    }

    private static DateTime Day(int day) => new(2025, 1, day);

    private RebuildPossessionsForAsset UseCase() =>
        new(_assets, _marketData, _movements, _possessions, NullLogger<RebuildPossessionsForAsset>.Instance);

    private async Task SeedBbbAsync()
    {
        await _marketData.AddAsync(MarketData.Create(_bbb.Id, Day(2), 20m), default);
        await _marketData.AddAsync(MarketData.Create(_bbb.Id, Day(3), 21m), default);
        await _movements.AddAsync(
            Movement.Create(_bbb.Id, MovementOperation.Buy, Day(2), 2m, 20m, MovementType.Stock, 2, PortfolioSeed.UserId), default);
        await _movements.AddAsync(
            Movement.Create(_bbb.Id, MovementOperation.Buy, Day(2), 50m, 20m, MovementType.Stock, 2, PortfolioSeed.OtherUserId), default);
    }

    [Fact]
    public async Task Replaces_possessions_with_calculated_ones_and_asset_currency()
    {
        await SeedBbbAsync();
        _possessions.Items.Add(Possession.Create(Day(1), _bbb.Id, 99m, 99m, 99m, null, PortfolioSeed.UserId));

        await UseCase().ExecuteAsync(_bbb.Id, PortfolioSeed.UserId);

        Assert.Equal(
            [(Day(2), 2m, 40m, 0m), (Day(3), 2m, 42m, 2m)],
            _possessions.Items.Select(p => (p.Date, p.Quantity, p.TotalPrice, p.Worth)));
        Assert.All(_possessions.Items, p =>
        {
            Assert.Equal((byte?)2, p.CurrencyId);
            Assert.Equal(PortfolioSeed.UserId, p.UserId);
            Assert.Equal(_bbb.Id, p.AssetId);
        });
    }

    [Fact]
    public async Task Leaves_other_users_possessions_alone()
    {
        await SeedBbbAsync();
        _possessions.Items.Add(Possession.Create(Day(2), _bbb.Id, 50m, 1000m, 0m, 2, PortfolioSeed.OtherUserId));

        await UseCase().ExecuteAsync(_bbb.Id, PortfolioSeed.UserId);

        Assert.Single(_possessions.Items, p => p.UserId == PortfolioSeed.OtherUserId);
    }

    [Fact]
    public async Task Unknown_asset_does_nothing()
    {
        _possessions.Items.Add(Possession.Create(Day(1), 99, 1m, 1m, 0m, null, PortfolioSeed.UserId));

        await UseCase().ExecuteAsync(99, PortfolioSeed.UserId);

        Assert.Single(_possessions.Items);
        Assert.Empty(_possessions.Replacements);
    }

    [Fact]
    public async Task No_market_data_removes_existing_possessions()
    {
        _possessions.Items.Add(Possession.Create(Day(1), _bbb.Id, 1m, 1m, 0m, 2, PortfolioSeed.UserId));

        await UseCase().ExecuteAsync(_bbb.Id, PortfolioSeed.UserId);

        Assert.Empty(_possessions.Items);
    }

    [Fact]
    public async Task Sync_currencies_asks_the_repository_once()
    {
        _possessions.RowsChangedBySync = 3;

        await new SyncPossessionCurrencies(_possessions, NullLogger<SyncPossessionCurrencies>.Instance).ExecuteAsync();

        Assert.Equal(1, _possessions.SyncCalls);
    }
}
