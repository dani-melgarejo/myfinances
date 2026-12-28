using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.MarketPrices;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;

namespace ZZApp.Tests.Application.MarketPrices;

public class MarketDataUseCaseTests
{
    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryMarketDataRepository _marketData;
    private readonly Asset _aaa = Asset.Create("AAA", 1);
    private readonly Asset _bbb = Asset.Create("BBB", 2);

    public MarketDataUseCaseTests()
    {
        _marketData = new InMemoryMarketDataRepository(_assets);
        _assets.AddAsync(_aaa, default).GetAwaiter().GetResult();
        _assets.AddAsync(_bbb, default).GetAwaiter().GetResult();
    }

    private static DateTime Day(int day) => new(2025, 1, day);

    private MarketData Seed(Asset asset, int day, decimal close)
    {
        var item = MarketData.Create(asset.Id, Day(day), close);
        _marketData.AddAsync(item, default).GetAwaiter().GetResult();
        return item;
    }

    private CreateMarketData Create() => new(_marketData, NullLogger<CreateMarketData>.Instance);

    private UpdateMarketData Update() => new(_marketData, NullLogger<UpdateMarketData>.Instance);

    private DeleteMarketData Delete() => new(_marketData, NullLogger<DeleteMarketData>.Instance);

    [Fact]
    public async Task Create_rejects_duplicate_asset_and_day()
    {
        Seed(_aaa, 2, 10m);
        var model = new EditMarketDataViewModel
        {
            AssetId = _aaa.Id, Ticker = "AAA", Date = new DateTime(2025, 1, 2, 15, 30, 0), Close = 11m
        };

        var error = await Assert.ThrowsAsync<ArgumentException>(() => Create().ExecuteAsync(model));

        Assert.Equal("Ya existe un registro para el asset AAA en la fecha 2025-01-02", error.Message);
        Assert.Single(_marketData.Items);
    }

    [Fact]
    public async Task Create_rejects_a_day_whose_stored_row_has_a_time_of_day()
    {
        var legacy = Seed(_aaa, 2, 10m);
        typeof(MarketData).GetProperty(nameof(MarketData.Date))!.SetValue(legacy, new DateTime(2025, 1, 2, 10, 0, 0));
        var model = new EditMarketDataViewModel { AssetId = _aaa.Id, Ticker = "AAA", Date = Day(2), Close = 11m };

        await Assert.ThrowsAsync<ArgumentException>(() => Create().ExecuteAsync(model));

        Assert.Single(_marketData.Items);
    }

    [Fact]
    public async Task Create_stores_date_without_time_and_returns_view_model()
    {
        var model = new EditMarketDataViewModel
        {
            AssetId = _aaa.Id, Date = new DateTime(2025, 1, 3, 15, 30, 0), Close = 11.5m
        };

        var created = await Create().ExecuteAsync(model);

        var stored = Assert.Single(_marketData.Items);
        Assert.Equal(Day(3), stored.Date);
        Assert.Equal(11.5m, stored.Close);
        Assert.Null(stored.CurrencyId);
        Assert.Equal(stored.Id, created.Id);
        Assert.Equal(_aaa.Id, created.AssetId);
        Assert.Equal("AAA", created.Ticker);
        Assert.Equal(Day(3), created.Date);
        Assert.Equal(11.5m, created.Close);
    }

    [Fact]
    public async Task Create_allows_same_day_for_another_asset()
    {
        Seed(_aaa, 2, 10m);

        await Create().ExecuteAsync(new EditMarketDataViewModel { AssetId = _bbb.Id, Date = Day(2), Close = 20m });

        Assert.Equal(2, _marketData.Items.Count);
    }

    [Fact]
    public async Task Update_changes_only_close()
    {
        var existing = Seed(_aaa, 2, 10m);
        var model = new EditMarketDataViewModel { Id = existing.Id, AssetId = _bbb.Id, Date = Day(9), Close = 12.34m };

        var updated = await Update().ExecuteAsync(model);

        Assert.True(updated);
        Assert.Equal(12.34m, existing.Close);
        Assert.Equal(Day(2), existing.Date);
        Assert.Equal(_aaa.Id, existing.AssetId);
    }

    [Fact]
    public async Task Update_returns_false_when_missing()
    {
        Assert.False(await Update().ExecuteAsync(new EditMarketDataViewModel { Id = 99, Close = 1m }));
    }

    [Fact]
    public async Task Delete_removes_the_row()
    {
        var existing = Seed(_aaa, 2, 10m);

        Assert.True(await Delete().ExecuteAsync(existing.Id));
        Assert.Empty(_marketData.Items);
    }

    [Fact]
    public async Task Delete_returns_false_when_missing()
    {
        Assert.False(await Delete().ExecuteAsync(99));
    }

    [Fact]
    public async Task GetById_maps_the_row_with_its_ticker_and_returns_null_when_missing()
    {
        var existing = Seed(_bbb, 3, 21m);
        var useCase = new GetMarketData(_marketData, NullLogger<GetMarketData>.Instance);

        var found = await useCase.ExecuteAsync(existing.Id);
        var missing = await useCase.ExecuteAsync(99);

        Assert.Equal("BBB", found?.Ticker);
        Assert.Equal(21m, found?.Close);
        Assert.Equal(Day(3), found?.Date);
        Assert.Null(missing);
    }

    [Fact]
    public async Task GetByAsset_filters_by_date_range_inclusive_and_orders_descending()
    {
        Seed(_aaa, 2, 10m);
        Seed(_aaa, 3, 11m);
        Seed(_aaa, 6, 12m);
        Seed(_aaa, 7, 12m);
        Seed(_bbb, 3, 21m);
        var useCase = new GetMarketDataByAsset(_marketData);

        var result = await useCase.ExecuteAsync(_aaa.Id, new DateTime(2025, 1, 3, 18, 0, 0), new DateTime(2025, 1, 6, 9, 0, 0));

        Assert.Equal([Day(6), Day(3)], result.Select(r => r.Date));
        Assert.All(result, r => Assert.Equal("AAA", r.Ticker));
    }

    [Fact]
    public async Task GetPage_returns_what_the_repository_pages()
    {
        Seed(_aaa, 2, 10m);
        Seed(_aaa, 3, 11m);
        var useCase = new GetMarketDataPage(_marketData, NullLogger<GetMarketDataPage>.Instance);

        var page = await useCase.ExecuteAsync(new MarketDataFilterViewModel { AssetId = _aaa.Id, PageSize = 1 });

        Assert.Equal(2, page.Total);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(Day(3), Assert.Single(page.Data).Date);
    }
}
