using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.MarketPrices;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.MarketPrices;

public class ImportHistoricPricesTests
{
    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryMarketDataRepository _marketData;
    private readonly FakeMarketPriceProvider _provider = new();
    private readonly FakeClock _clock = new(new DateTime(2025, 1, 6, 15, 0, 0, DateTimeKind.Utc));
    private readonly Asset _aaa = Asset.Create("AAA", 1);

    public ImportHistoricPricesTests()
    {
        _marketData = new InMemoryMarketDataRepository(_assets);
        _assets.AddAsync(_aaa, default).GetAwaiter().GetResult();
        _marketData.AddAsync(MarketData.Create(_aaa.Id, Day(2), 10m), default).GetAwaiter().GetResult();
        _provider.Prices.Add(Price(2, 10m));
        _provider.Prices.Add(Price(3, 11m));
        _provider.Prices.Add(Price(6, 12m));
    }

    private static DateTime Day(int day) => new(2025, 1, day);

    private static DailyPrice Price(int day, decimal close) => new(Day(day), close, null, null, null, null);

    private ImportHistoricPrices UseCase() => new(
        _assets,
        _marketData,
        _provider,
        new MarketHours(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0)),
        _clock,
        NullLogger<ImportHistoricPrices>.Instance);

    [Fact]
    public async Task Import_adds_only_missing_days_up_to_effective_date()
    {
        await UseCase().ExecuteAsync(_aaa.Id, Day(3), null);

        Assert.Equal([Day(2), Day(3)], _marketData.Items.Select(m => m.Date).Order());
        var added = _marketData.Items.Single(m => m.Date == Day(3));
        Assert.Equal(11m, added.Close);
        Assert.Equal(_aaa.Id, added.AssetId);
        Assert.Null(added.CurrencyId);
        Assert.Equal("AAA", _provider.RequestedTicker);
        Assert.Equal(Day(3), _provider.RequestedFrom);
    }

    [Fact]
    public async Task Import_includes_today_when_market_is_closed()
    {
        _clock.UtcNow = new DateTime(2025, 1, 6, 22, 0, 0, DateTimeKind.Utc);

        await UseCase().ExecuteAsync(_aaa.Id, Day(3), null);

        Assert.Equal([Day(2), Day(3), Day(6)], _marketData.Items.Select(m => m.Date).Order());
    }

    [Fact]
    public async Task Import_uses_explicit_date_to_when_given()
    {
        await UseCase().ExecuteAsync(_aaa.Id, Day(1), Day(6));

        Assert.Equal([Day(2), Day(3), Day(6)], _marketData.Items.Select(m => m.Date).Order());
    }

    [Fact]
    public async Task Import_skips_asset_when_provider_has_no_data()
    {
        _provider.FailWith = new MarketDataUnavailableException(
            "Requested Information Not Available On Yahoo Finance", new InvalidOperationException());

        await UseCase().ExecuteAsync(_aaa.Id, Day(3), null);

        Assert.Single(_marketData.Items);
    }

    [Fact]
    public async Task Import_rethrows_other_provider_errors()
    {
        _provider.FailWith = new HttpRequestException("network down");

        await Assert.ThrowsAsync<HttpRequestException>(() => UseCase().ExecuteAsync(_aaa.Id, Day(3), null));
    }

    [Fact]
    public async Task Import_throws_for_unknown_asset()
    {
        var error = await Assert.ThrowsAsync<Exception>(() => UseCase().ExecuteAsync(99, Day(3), null));

        Assert.Equal("Asset con ID 99 no encontrado", error.Message);
    }
}
