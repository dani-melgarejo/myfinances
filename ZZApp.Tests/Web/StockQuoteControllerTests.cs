using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.MarketPrices;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class StockQuoteControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;
    private readonly FakeMarketPriceProvider _prices = new();
    private readonly HttpClient _client;

    public StockQuoteControllerTests()
    {
        using (var db = _fixture.CreateContext())
        {
            _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
            builder.ConfigureTestServices(services => services.AddSingleton<IMarketPriceProvider>(_prices));
        });
        _client = TestClients.Create(_factory);
        _client.RegisterAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static StringContent UnreadableBody() => new("not json", Encoding.UTF8, "application/json");

    private static object Quote(string date, decimal close) => new { ticker = "BBB", date, close };

    private async Task<List<(DateTime Date, decimal Close)>> PricesOfAsync(string ticker)
    {
        using var db = _fixture.CreateContext();
        var rows = await db.MarketData.Where(md => md.Asset!.Ticker == ticker).OrderBy(md => md.Date).ToListAsync();
        return rows.Select(md => (md.Date, md.Close)).ToList();
    }

    [Fact]
    public async Task Index_shows_the_page()
    {
        var response = await _client.GetAsync("/StockQuote");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetQuotes_returns_the_quotes_of_the_ticker_newest_first()
    {
        _prices.Prices.Add(new DailyPrice(new DateTime(2025, 1, 2, 14, 30, 0), 10m, 9m, 11m, 8m, 1000));
        _prices.Prices.Add(new DailyPrice(PortfolioSeed.Day(3), 12m, null, null, null, null));

        var json = await JsonAsync(await _client.PostAsJsonAsync(
            "/StockQuote/GetQuotes", new { ticker = "aaa", fechaDesde = "2025-01-02", fechaHasta = "2025-01-07" }));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal(2, json.GetProperty("total").GetInt32());
        var rows = json.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal([PortfolioSeed.Day(3), PortfolioSeed.Day(2)], rows.Select(row => row.GetProperty("date").GetDateTime()));
        Assert.All(rows, row => Assert.Equal("AAA", row.GetProperty("ticker").GetString()));
        Assert.Equal(
            (10m, 9m, 11m, 8m, 1000L),
            (rows[1].GetProperty("close").GetDecimal(), rows[1].GetProperty("open").GetDecimal(), rows[1].GetProperty("high").GetDecimal(),
                rows[1].GetProperty("low").GetDecimal(), rows[1].GetProperty("volume").GetInt64()));
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("open").ValueKind);
        Assert.Equal([("AAA", PortfolioSeed.Day(2))], _prices.Requests);
    }

    [Fact]
    public async Task GetQuotes_without_ticker_is_refused_without_asking_the_price_source()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync(
            "/StockQuote/GetQuotes", new { ticker = "", fechaDesde = "2025-01-02", fechaHasta = "2025-01-07" }));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("El ticker es requerido", json.GetProperty("error").GetString());
        Assert.Empty(_prices.Requests);
    }

    [Fact]
    public async Task GetQuotes_with_the_dates_reversed_is_refused()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync(
            "/StockQuote/GetQuotes", new { ticker = "AAA", fechaDesde = "2025-01-07", fechaHasta = "2025-01-02" }));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("La fecha desde no puede ser mayor a la fecha hasta", json.GetProperty("error").GetString());
        Assert.Empty(_prices.Requests);
    }

    [Fact]
    public async Task GetQuotes_reports_the_error_when_the_price_source_fails()
    {
        _prices.FailWith = new InvalidOperationException("source down");

        var json = await JsonAsync(await _client.PostAsJsonAsync(
            "/StockQuote/GetQuotes", new { ticker = "AAA", fechaDesde = "2025-01-02", fechaHasta = "2025-01-07" }));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("Error al obtener cotizaciones: source down", json.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("/StockQuote/GetQuotes")]
    [InlineData("/StockQuote/SaveQuotes")]
    public async Task A_request_that_cannot_be_read_is_answered_with_an_error_instead_of_failing(string url)
    {
        var response = await _client.PostAsync(url, UnreadableBody());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await JsonAsync(response)).GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task SaveQuotes_stores_only_the_days_that_were_missing()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/StockQuote/SaveQuotes", new
        {
            ticker = "bbb",
            quotes = new[] { Quote("2025-01-03", 99m), Quote("2025-01-08T15:30:00", 22m) }
        }));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("Cotizaciones guardadas correctamente en la base de datos", json.GetProperty("message").GetString());
        Assert.Equal(
            [(PortfolioSeed.Day(2), 20m), (PortfolioSeed.Day(3), 21m), (PortfolioSeed.Day(8), 22m)],
            await PricesOfAsync("BBB"));
    }

    [Fact]
    public async Task SaveQuotes_creates_the_asset_when_the_ticker_is_new()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/StockQuote/SaveQuotes", new
        {
            ticker = "NEW",
            quotes = new[] { Quote("2025-01-08", 5m) }
        }));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal([(PortfolioSeed.Day(8), 5m)], await PricesOfAsync("NEW"));
        using var db = _fixture.CreateContext();
        Assert.Null((await db.Assets.SingleAsync(a => a.Ticker == "NEW")).CurrencyId);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("BBB", false)]
    public async Task SaveQuotes_without_ticker_or_without_quotes_is_refused(string ticker, bool withQuotes)
    {
        var quotes = withQuotes ? new[] { Quote("2025-01-08", 22m) } : [];

        var json = await JsonAsync(await _client.PostAsJsonAsync("/StockQuote/SaveQuotes", new { ticker, quotes }));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("Datos incompletos para guardar", json.GetProperty("error").GetString());
        Assert.Equal(2, (await PricesOfAsync("BBB")).Count);
    }

    [Fact]
    public async Task SaveQuotes_reports_an_error_when_the_database_refuses_them()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/StockQuote/SaveQuotes", new
        {
            ticker = "TICKER-TOO-LONG",
            quotes = new[] { Quote("2025-01-08", 5m) }
        }));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("Error al guardar las cotizaciones", json.GetProperty("error").GetString());
        using var db = _fixture.CreateContext();
        Assert.Equal(3, await db.Assets.CountAsync());
    }
}
