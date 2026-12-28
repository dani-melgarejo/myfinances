using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.MarketPrices;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;

namespace ZZApp.Tests.Application.MarketPrices;

public class StockQuoteUseCaseTests
{
    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryMarketDataRepository _marketData;
    private readonly FakeMarketPriceProvider _provider = new();

    public StockQuoteUseCaseTests()
    {
        _marketData = new InMemoryMarketDataRepository(_assets);
    }

    private static DateTime Day(int day) => new(2025, 1, day);

    private GetStockQuotes Get() => new(_provider, NullLogger<GetStockQuotes>.Instance);

    private SaveStockQuotes Save() => new(_assets, _marketData, NullLogger<SaveStockQuotes>.Instance);

    private static StockQuoteResultViewModel Quote(int day, decimal close) =>
        new() { Ticker = "AAA", Date = Day(day).AddHours(16), Close = close };

    [Fact]
    public async Task GetStockQuotes_requires_ticker()
    {
        var response = await Get().ExecuteAsync("", Day(1), Day(5));

        Assert.False(response.Success);
        Assert.Equal("El ticker es requerido", response.Error);
    }

    [Fact]
    public async Task GetStockQuotes_rejects_inverted_dates()
    {
        var response = await Get().ExecuteAsync("aaa", Day(5), Day(1));

        Assert.False(response.Success);
        Assert.Equal("La fecha desde no puede ser mayor a la fecha hasta", response.Error);
    }

    [Fact]
    public async Task GetStockQuotes_returns_all_provider_rows_newest_first_with_upper_ticker()
    {
        _provider.Prices.Add(new DailyPrice(Day(2), 10m, 9m, 11m, 8m, 1000));
        _provider.Prices.Add(new DailyPrice(Day(6), 12m, null, null, null, null));
        _provider.Prices.Add(new DailyPrice(Day(3), 11m, null, null, null, null));

        var response = await Get().ExecuteAsync("aaa", Day(1), Day(3));

        Assert.True(response.Success);
        Assert.Equal(3, response.Total);
        Assert.Equal([Day(6), Day(3), Day(2)], response.Data.Select(q => q.Date));
        Assert.All(response.Data, q => Assert.Equal("AAA", q.Ticker));
        var oldest = response.Data[2];
        Assert.Equal(10m, oldest.Close);
        Assert.Equal(9m, oldest.Open);
        Assert.Equal(11m, oldest.High);
        Assert.Equal(8m, oldest.Low);
        Assert.Equal(1000, oldest.Volume);
        Assert.Equal("AAA", _provider.RequestedTicker);
        Assert.Equal(Day(1), _provider.RequestedFrom);
    }

    [Fact]
    public async Task GetStockQuotes_wraps_provider_error()
    {
        _provider.FailWith = new InvalidOperationException("x");

        var response = await Get().ExecuteAsync("AAA", Day(1), Day(3));

        Assert.False(response.Success);
        Assert.Equal("Error al obtener cotizaciones: x", response.Error);
    }

    [Fact]
    public async Task SaveStockQuotes_creates_missing_asset_and_skips_existing_days()
    {
        var saved = await Save().ExecuteAsync("aaa", [Quote(2, 10m), Quote(3, 11m)]);
        var savedAgain = await Save().ExecuteAsync("aaa", [Quote(3, 99m), Quote(6, 12m)]);

        Assert.True(saved);
        Assert.True(savedAgain);
        var asset = Assert.Single(_assets.Items);
        Assert.Equal("AAA", asset.Ticker);
        Assert.Null(asset.CurrencyId);
        Assert.Equal([Day(2), Day(3), Day(6)], _marketData.Items.Select(m => m.Date).Order());
        Assert.Equal(11m, _marketData.Items.Single(m => m.Date == Day(3)).Close);
        Assert.All(_marketData.Items, m => Assert.Equal(asset.Id, m.AssetId));
    }

    [Fact]
    public async Task SaveStockQuotes_returns_false_for_empty_list()
    {
        Assert.False(await Save().ExecuteAsync("AAA", []));
        Assert.Empty(_assets.Items);
    }

    [Fact]
    public async Task SaveStockQuotes_returns_true_when_nothing_new()
    {
        await Save().ExecuteAsync("AAA", [Quote(2, 10m)]);

        Assert.True(await Save().ExecuteAsync("AAA", [Quote(2, 10m)]));
        Assert.Single(_marketData.Items);
    }
}
