using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.ExchangeRates;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.ExchangeRates;

public class UpdateExchangeRatesTests
{
    private static readonly DateTime Now = new(2025, 1, 3, 12, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryCurrencyRepository _currencies = new();
    private readonly InMemoryExchangeRateRepository _rates = new();
    private readonly FakeClock _clock = new(Now);
    private readonly FakeExchangeRateProvider _provider = new()
    {
        Rates = new Dictionary<string, decimal> { ["USD"] = 1m, ["EUR"] = 0.9m, ["ARS"] = 1000m, ["XXX"] = 5m }
    };

    public UpdateExchangeRatesTests()
    {
        _currencies.Items.Add(new Currency { Id = 1, Code = "USD", IsActive = true });
        _currencies.Items.Add(new Currency { Id = 2, Code = "EUR", IsActive = true });
        _currencies.Items.Add(new Currency { Id = 9, Code = "ARS", IsActive = true });
    }

    private UpdateExchangeRates UseCase() =>
        new(_provider, _currencies, _rates, _clock, NullLogger<UpdateExchangeRates>.Instance);

    [Fact]
    public async Task New_pair_counts_as_new()
    {
        var response = await UseCase().ExecuteAsync(null);

        Assert.True(response.Success);
        Assert.Equal(2, response.NewRatesAdded);
        Assert.Equal(0, response.RatesUpdated);
        Assert.Equal(2, response.TotalRatesProcessed);
        Assert.Equal(["EUR", "ARS"], response.ProcessedCurrencies);
        Assert.Equal("USD", _provider.RequestedBase);
    }

    [Fact]
    public async Task Stores_each_rate_as_latest_from_usd_dated_today()
    {
        await UseCase().ExecuteAsync(null);

        var euro = Assert.Single(_rates.Items, r => r.ToCurrencyId == 2);
        Assert.Equal(1, euro.FromCurrencyId);
        Assert.Equal(0.9m, euro.Rate);
        Assert.True(euro.IsLatest);
        Assert.Equal(Now.Date, euro.Date);
        Assert.Equal("ExchangeRate-API", euro.Source);
    }

    [Fact]
    public async Task Existing_pair_counts_as_updated()
    {
        _rates.Items.Add(CurrencyExchangeRate.CreateLatest(1, 2, 0.8m, "Old", Now.AddDays(-1)));

        var response = await UseCase().ExecuteAsync(null);

        Assert.Equal(1, response.RatesUpdated);
        Assert.Equal(1, response.NewRatesAdded);
        var latest = Assert.Single(_rates.Items, r => r.ToCurrencyId == 2 && r.IsLatest);
        Assert.Equal(0.9m, latest.Rate);
    }

    [Fact]
    public async Task Skips_usd_and_unknown_currencies()
    {
        var response = await UseCase().ExecuteAsync(null);

        Assert.Contains("USD (base currency)", response.SkippedCurrencies);
        Assert.Contains("XXX (not in database)", response.SkippedCurrencies);
        Assert.Equal(2, response.RatesSkipped);
    }

    [Fact]
    public async Task Specific_currencies_filter()
    {
        var response = await UseCase().ExecuteAsync(new ExchangeRateUpdateRequest { SpecificCurrencies = ["EUR"] });

        Assert.Contains("ARS (not in filter)", response.SkippedCurrencies);
        Assert.Equal(["EUR"], response.ProcessedCurrencies);
    }

    [Fact]
    public async Task Same_day_same_rate_skipped_when_not_overwriting()
    {
        _rates.Items.Add(CurrencyExchangeRate.CreateLatest(1, 2, 0.9m, "Old", Now.AddHours(-3)));

        var response = await UseCase().ExecuteAsync(new ExchangeRateUpdateRequest { OverwriteExisting = false });

        Assert.Contains("EUR (already up to date)", response.SkippedCurrencies);
        Assert.Equal(["ARS"], response.ProcessedCurrencies);
        Assert.Single(_rates.Items, r => r.ToCurrencyId == 2);
    }

    [Fact]
    public async Task Same_day_same_rate_is_replaced_when_overwriting()
    {
        _rates.Items.Add(CurrencyExchangeRate.CreateLatest(1, 2, 0.9m, "Old", Now.AddHours(-3)));

        var response = await UseCase().ExecuteAsync(new ExchangeRateUpdateRequest { OverwriteExisting = true });

        Assert.Equal(1, response.RatesUpdated);
        Assert.Equal(2, _rates.Items.Count(r => r.ToCurrencyId == 2));
    }

    [Fact]
    public async Task Provider_failure_sets_error()
    {
        _provider.Rates = null;

        var response = await UseCase().ExecuteAsync(null);

        Assert.False(response.Success);
        Assert.Equal("Failed to fetch exchange rates from API", response.Error);
    }

    [Fact]
    public async Task Provider_exception_sets_error_and_does_not_throw()
    {
        _provider.FailWith = new HttpRequestException("boom");

        var response = await UseCase().ExecuteAsync(null);

        Assert.False(response.Success);
        Assert.Equal("boom", response.Error);
    }

    [Fact]
    public async Task Missing_usd_sets_error()
    {
        _currencies.Items.RemoveAll(c => c.Code == "USD");

        var response = await UseCase().ExecuteAsync(null);

        Assert.False(response.Success);
        Assert.Equal("USD currency not found in database", response.Error);
    }

    [Fact]
    public async Task Response_carries_source_and_time()
    {
        var response = await UseCase().ExecuteAsync(new ExchangeRateUpdateRequest { Source = "Manual" });

        Assert.Equal("Manual", response.Source);
        Assert.Equal(Now, response.UpdatedAt);
    }
}
