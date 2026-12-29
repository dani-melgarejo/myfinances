using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.Common;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketPrices;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class ToolsControllerTests : IDisposable
{
    private static readonly DateTime WednesdayMarketOpen = new(2025, 1, 8, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime WednesdayMarketClosed = new(2025, 1, 8, 22, 0, 0, DateTimeKind.Utc);

    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;
    private readonly FakeClock _clock = new(WednesdayMarketOpen);
    private readonly FakeExchangeRateProvider _rates = new();
    private readonly FakeMarketPriceProvider _prices = new();
    private readonly HttpClient _client;
    private readonly string _userId;

    public ToolsControllerTests()
    {
        using (var db = _fixture.CreateContext())
        {
            _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IClock>(_clock);
                services.AddSingleton<IExchangeRateProvider>(_rates);
                services.AddSingleton<IMarketPriceProvider>(_prices);
            });
        });
        _client = TestClients.Create(_factory);
        _client.RegisterAsync().GetAwaiter().GetResult();

        using var owner = _fixture.CreateContext();
        _userId = owner.Users.Single(u => u.UserName == "ana").Id;
        owner.Movements.ExecuteUpdate(set => set.SetProperty(m => m.UserId, _userId));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private static readonly FormUrlEncodedContent EmptyForm = new(new Dictionary<string, string>());

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static DailyPrice Price(int day, decimal close) => new(PortfolioSeed.Day(day), close, null, null, null, null);

    private void RatesFromTheApi() => _rates.Rates = new Dictionary<string, decimal>
    {
        ["USD"] = 1m, ["EUR"] = 0.9m, ["GBP"] = 0.8m, ["XXX"] = 5m
    };

    private async Task<decimal?> LatestRateFromUsdToAsync(int currencyId)
    {
        using var db = _fixture.CreateContext();
        return (await db.CurrencyExchangeRates.SingleOrDefaultAsync(r => r.FromCurrencyId == 1 && r.ToCurrencyId == currencyId && r.IsLatest))?.Rate;
    }

    [Fact]
    public async Task Completing_while_the_market_is_open_imports_only_what_is_behind_the_previous_business_day()
    {
        _prices.Prices.AddRange([Price(6, 22m), Price(7, 23m)]);

        var response = await _client.PostAsync("/Tools/CompleteAllAssets", EmptyForm);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal(
            "Datos históricos completados para todos los assets y posesiones actualizadas. "
            + "Mercado ABIERTO - Trayendo datos hasta: 2025-01-07 (día hábil anterior)",
            json.GetProperty("message").GetString());
        var status = json.GetProperty("marketStatus");
        Assert.True(status.GetProperty("isOpen").GetBoolean());
        Assert.Equal("2025-01-07", status.GetProperty("effectiveDate").GetString());
        Assert.Equal("2025-01-08 15:00:00", status.GetProperty("currentTimeUtc").GetString());
        Assert.Equal("13:30", status.GetProperty("openTimeUtc").GetString());
        Assert.Equal("20:00", status.GetProperty("closeTimeUtc").GetString());
        Assert.Equal([("BBB", PortfolioSeed.Day(4))], _prices.Requests);
        using var db = _fixture.CreateContext();
        Assert.Equal(
            [20m, 21m, 22m, 23m],
            await db.MarketData.Where(md => md.AssetId == _ids.BbbId).OrderBy(md => md.Date).Select(md => md.Close).ToListAsync());
    }

    [Fact]
    public async Task Completing_recalculates_the_signed_in_users_possessions()
    {
        _prices.Prices.AddRange([Price(6, 22m), Price(7, 23m)]);

        await _client.PostAsync("/Tools/CompleteAllAssets", EmptyForm);

        using var db = _fixture.CreateContext();
        var possessions = await db.Possessions.OrderBy(p => p.Date).ToListAsync();
        Assert.All(possessions, p => Assert.Equal(_userId, p.UserId));
        Assert.Equal(4, possessions.Count(p => p.AssetId == _ids.AaaId));
        Assert.Equal(
            [40m, 42m, 44m, 46m],
            possessions.Where(p => p.AssetId == _ids.BbbId).Select(p => p.TotalPrice));
    }

    [Fact]
    public async Task Completing_after_the_close_imports_up_to_today_for_every_asset_and_the_benchmark()
    {
        _clock.UtcNow = WednesdayMarketClosed;

        var json = await JsonAsync(await _client.PostAsync("/Tools/CompleteAllAssets", EmptyForm));

        Assert.EndsWith("Mercado CERRADO - Trayendo datos hasta: 2025-01-08 (incluye día actual)", json.GetProperty("message").GetString());
        Assert.False(json.GetProperty("marketStatus").GetProperty("isOpen").GetBoolean());
        Assert.Equal("2025-01-08", json.GetProperty("marketStatus").GetProperty("effectiveDate").GetString());
        Assert.Equal(
            [("AAA", PortfolioSeed.Day(8)), ("BBB", PortfolioSeed.Day(4)), ("^GSPC", PortfolioSeed.Day(8))],
            _prices.Requests.OrderBy(request => request.Ticker, StringComparer.Ordinal));
    }

    [Fact]
    public async Task Completing_skips_a_ticker_the_price_source_has_no_data_for()
    {
        _clock.UtcNow = WednesdayMarketClosed;
        _prices.UnavailableTickers.Add("BBB");
        _prices.Prices.Add(Price(8, 13m));

        var response = await _client.PostAsync("/Tools/CompleteAllAssets", EmptyForm);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var db = _fixture.CreateContext();
        Assert.True(await db.MarketData.AnyAsync(md => md.AssetId == _ids.AaaId && md.Date == PortfolioSeed.Day(8)));
        Assert.Equal(2, await db.MarketData.CountAsync(md => md.AssetId == _ids.BbbId));
    }

    [Fact]
    public async Task Completing_reports_an_error_when_the_price_source_fails()
    {
        _prices.FailWith = new InvalidOperationException("source down");

        var response = await _client.PostAsync("/Tools/CompleteAllAssets", EmptyForm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("source down", (await JsonAsync(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Updating_exchange_rates_stores_them_and_reports_the_counts()
    {
        RatesFromTheApi();

        var response = await _client.PostAsync("/Tools/UpdateExchangeRates", EmptyForm);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal(
            "Cotizaciones actualizadas correctamente. Procesadas: 2, Nuevas: 1, Actualizadas: 1, Omitidas: 2",
            json.GetProperty("message").GetString());
        var details = json.GetProperty("details");
        Assert.Equal(
            (2, 1, 1, 2, 0),
            (details.GetProperty("totalProcessed").GetInt32(), details.GetProperty("newRates").GetInt32(),
                details.GetProperty("updatedRates").GetInt32(), details.GetProperty("skippedRates").GetInt32(),
                details.GetProperty("errors").GetInt32()));
        Assert.Equal(["EUR", "GBP"], details.GetProperty("processedCurrencies").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("ExchangeRate-API", details.GetProperty("source").GetString());
        Assert.Equal(WednesdayMarketOpen, details.GetProperty("updatedAt").GetDateTime().ToUniversalTime());
        Assert.Equal("USD", _rates.RequestedBase);
        Assert.Equal(0.9m, await LatestRateFromUsdToAsync(2));
        Assert.Equal(0.8m, await LatestRateFromUsdToAsync(3));
    }

    [Fact]
    public async Task Updating_exchange_rates_reports_an_error_when_the_api_gives_nothing()
    {
        var response = await _client.PostAsync("/Tools/UpdateExchangeRates", EmptyForm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Error actualizando cotizaciones: Failed to fetch exchange rates from API",
            (await JsonAsync(response)).GetProperty("error").GetString());
        Assert.Equal(0.5m, await LatestRateFromUsdToAsync(2));
    }

    [Fact]
    public async Task Updating_exchange_rates_reports_an_error_when_the_api_is_down()
    {
        _rates.FailWith = new HttpRequestException("api down");

        var response = await _client.PostAsync("/Tools/UpdateExchangeRates", EmptyForm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Error actualizando cotizaciones: api down", (await JsonAsync(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Completing_with_an_account_that_no_longer_exists_is_unauthorized()
    {
        using (var db = _fixture.CreateContext())
        {
            await db.Movements.ExecuteDeleteAsync();
            await db.Users.ExecuteDeleteAsync();
        }

        var response = await _client.PostAsync("/Tools/CompleteAllAssets", EmptyForm);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_prices.Requests);
    }

    [Fact]
    public async Task The_historic_page_and_its_menu_link_are_gone_while_the_tools_stay_in_the_menu()
    {
        var response = await _client.GetAsync("/Historic");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var home = await _client.GetStringAsync("/");
        Assert.DoesNotContain("/Historic", home);
        Assert.DoesNotContain("Ver Histórico", home);
        Assert.Contains("$.post('/Tools/CompleteAllAssets')", home);
        Assert.Contains("$.post('/Tools/UpdateExchangeRates')", home);
        Assert.DoesNotContain("Actualizar Posesiones", home);
        Assert.DoesNotContain("menu-update-possessions", home);
    }

    [Theory]
    [InlineData("/Historic/CompleteAllAssets")]
    [InlineData("/Historic/UpdateExchangeRates")]
    [InlineData("/Tools/UpdateSpecificExchangeRates")]
    [InlineData("/Tools/UpdatePossessionsCurrency")]
    public async Task The_actions_that_only_the_historic_page_used_are_gone(string url)
    {
        var response = await _client.PostAsync(url, EmptyForm);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Each_menu_tool_removes_its_loading_message_when_the_request_ends()
    {
        var home = await _client.GetStringAsync("/");

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(home, @"const loading = showMenuAlert\('info'").Count);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(home, @"\.always\(function\s*\(\)\s*\{\s*closeMenuAlert\(loading\);").Count);
    }
}
