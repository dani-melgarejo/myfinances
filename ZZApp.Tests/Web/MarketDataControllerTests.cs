using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class MarketDataControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;
    private readonly HttpClient _client;

    public MarketDataControllerTests()
    {
        using (var db = _fixture.CreateContext())
        {
            _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
        });
        _client = TestClients.Create(_factory);
        _client.RegisterAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.ToDictionary(field => field.Key, field => field.Value));

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<string> HtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private async Task<string> TokenAsync(string page)
    {
        var html = await _client.GetStringAsync(page);
        return Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    private async Task<List<MarketData>> PricesAsync(int assetId)
    {
        using var db = _fixture.CreateContext();
        return await db.MarketData.Where(md => md.AssetId == assetId).OrderBy(md => md.Date).ToListAsync();
    }

    private async Task<int> TotalPricesAsync()
    {
        using var db = _fixture.CreateContext();
        return await db.MarketData.CountAsync();
    }

    private async Task<MarketData> BbbPriceOfDayAsync(int day) =>
        (await PricesAsync(_ids.BbbId)).Single(md => md.Date == PortfolioSeed.Day(day));

    private Task<HttpResponseMessage> PostCreateAsync(string token, int assetId, string date, string close) =>
        _client.PostAsync("/MarketData/Create", Form(
            ("AssetId", assetId.ToString()), ("Ticker", "BBB"), ("Date", date), ("Close", close), ("__RequestVerificationToken", token)));

    private Task<HttpResponseMessage> PostEditAsync(string token, int id, string close) =>
        _client.PostAsync("/MarketData/Edit", Form(
            ("Id", id.ToString()), ("AssetId", _ids.AaaId.ToString()), ("Ticker", "BBB"), ("Date", "2030-12-31"), ("Close", close),
            ("__RequestVerificationToken", token)));

    [Fact]
    public async Task Index_shows_the_page()
    {
        var response = await _client.GetAsync("/MarketData");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetData_returns_every_price_newest_first()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/MarketData/GetData", new { }));

        Assert.True(json.GetProperty("success").GetBoolean());
        var data = json.GetProperty("data");
        Assert.Equal(11, data.GetProperty("total").GetInt32());
        Assert.Equal(1, data.GetProperty("totalPages").GetInt32());
        var rows = data.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(11, rows.Count);
        Assert.Equal(PortfolioSeed.Day(7), rows[0].GetProperty("date").GetDateTime());
        Assert.Equal(new DateTime(2024, 12, 31), rows[^1].GetProperty("date").GetDateTime());
    }

    [Fact]
    public async Task GetData_filters_by_asset()
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/MarketData/GetData", new { assetId = _ids.BbbId }));

        var rows = json.GetProperty("data").GetProperty("data").EnumerateArray().ToList();
        Assert.Equal([21m, 20m], rows.Select(row => row.GetProperty("close").GetDecimal()));
        Assert.All(rows, row => Assert.Equal("BBB", row.GetProperty("ticker").GetString()));
        Assert.Equal(_ids.BbbId, rows[0].GetProperty("assetId").GetInt32());
    }

    [Fact]
    public async Task GetData_applies_ticker_text_dates_sorting_and_paging()
    {
        var filter = new
        {
            ticker = "GSPC", fechaDesde = "2025-01-01", fechaHasta = "2025-01-06",
            sortBy = "closeprice", sortDirection = "asc", page = 2, pageSize = 2
        };

        var json = await JsonAsync(await _client.PostAsJsonAsync("/MarketData/GetData", filter));

        var data = json.GetProperty("data");
        Assert.Equal(3, data.GetProperty("total").GetInt32());
        Assert.Equal(2, data.GetProperty("totalPages").GetInt32());
        var row = Assert.Single(data.GetProperty("data").EnumerateArray());
        Assert.Equal(5100m, row.GetProperty("close").GetDecimal());
    }

    [Fact]
    public async Task GetByAsset_returns_the_assets_prices_newest_first()
    {
        var json = await JsonAsync(await _client.GetAsync($"/MarketData/GetByAsset?assetId={_ids.AaaId}"));

        Assert.True(json.GetProperty("success").GetBoolean());
        var rows = json.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal([7, 6, 3, 2], rows.Select(row => row.GetProperty("date").GetDateTime().Day));
        Assert.Equal("AAA", rows[0].GetProperty("ticker").GetString());
    }

    [Fact]
    public async Task GetByAsset_limits_to_the_date_range()
    {
        var json = await JsonAsync(await _client.GetAsync(
            $"/MarketData/GetByAsset?assetId={_ids.AaaId}&fechaDesde=2025-01-03&fechaHasta=2025-01-06"));

        Assert.Equal([6, 3], json.GetProperty("data").EnumerateArray().Select(row => row.GetProperty("date").GetDateTime().Day));
    }

    [Fact]
    public async Task Edit_page_shows_the_price()
    {
        var price = await BbbPriceOfDayAsync(3);

        var response = await _client.GetAsync($"/MarketData/Edit/{price.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlAsync(response);
        Assert.Contains("value=\"BBB\"", html);
        Assert.Contains("value=\"2025-01-03\"", html);
    }

    [Fact]
    public async Task Edit_page_of_an_unknown_price_goes_back_to_the_list()
    {
        var response = await _client.GetAsync("/MarketData/Edit/99999");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/MarketData", response.Headers.Location?.OriginalString);
        Assert.Contains("No se encontró el registro de cotización.", await HtmlAsync(await _client.GetAsync("/MarketData")));
    }

    [Fact]
    public async Task Editing_changes_only_the_closing_price()
    {
        var price = await BbbPriceOfDayAsync(3);
        var token = await TokenAsync($"/MarketData/Edit/{price.Id}");

        var response = await PostEditAsync(token, price.Id, "25");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/MarketData", response.Headers.Location?.OriginalString);
        var edited = await BbbPriceOfDayAsync(3);
        Assert.Equal((price.Id, 25m, _ids.BbbId), (edited.Id, edited.Close, edited.AssetId));
        Assert.Contains("Cotización actualizada correctamente.", await HtmlAsync(await _client.GetAsync("/MarketData")));
    }

    [Fact]
    public async Task Editing_an_unknown_price_shows_the_form_with_an_error()
    {
        var price = await BbbPriceOfDayAsync(3);
        var token = await TokenAsync($"/MarketData/Edit/{price.Id}");

        var response = await PostEditAsync(token, 99999, "25");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("No se pudo actualizar la cotización.", await HtmlAsync(response));
        Assert.Equal(21m, (await BbbPriceOfDayAsync(3)).Close);
    }

    [Fact]
    public async Task Editing_with_a_negative_price_shows_the_form_again_and_changes_nothing()
    {
        var price = await BbbPriceOfDayAsync(3);
        var token = await TokenAsync($"/MarketData/Edit/{price.Id}");

        var response = await PostEditAsync(token, price.Id, "-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(21m, (await BbbPriceOfDayAsync(3)).Close);
    }

    [Fact]
    public async Task Editing_without_the_antiforgery_token_is_rejected()
    {
        var price = await BbbPriceOfDayAsync(3);

        var response = await _client.PostWithoutTokenAsync("/MarketData/Edit", Form(("Id", price.Id.ToString()), ("Close", "25")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(21m, (await BbbPriceOfDayAsync(3)).Close);
    }

    [Fact]
    public async Task New_price_page_starts_with_the_asset_and_date_it_was_given()
    {
        var response = await _client.GetAsync($"/MarketData/Create?assetId={_ids.BbbId}&date=2025-01-10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("value=\"2025-01-10\"", await HtmlAsync(response));
    }

    [Fact]
    public async Task New_price_page_starts_on_today_when_no_date_is_given()
    {
        var response = await _client.GetAsync("/MarketData/Create");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"value=\"{DateTime.Today:yyyy-MM-dd}\"", await HtmlAsync(response));
    }

    [Fact]
    public async Task Creating_a_price_saves_it()
    {
        var token = await TokenAsync("/MarketData/Create");

        var response = await PostCreateAsync(token, _ids.BbbId, "2025-01-08", "22");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/MarketData", response.Headers.Location?.OriginalString);
        var created = (await PricesAsync(_ids.BbbId)).Last();
        Assert.Equal((PortfolioSeed.Day(8), 22m), (created.Date, created.Close));
        Assert.Contains("Cotización creada correctamente.", await HtmlAsync(await _client.GetAsync("/MarketData")));
    }

    [Fact]
    public async Task Creating_a_price_for_a_day_that_already_has_one_shows_the_error()
    {
        var token = await TokenAsync("/MarketData/Create");

        var response = await PostCreateAsync(token, _ids.BbbId, "2025-01-03", "22");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Error al crear: Ya existe un registro para el asset BBB en la fecha 2025-01-03", await HtmlAsync(response));
        Assert.Equal(11, await TotalPricesAsync());
    }

    [Fact]
    public async Task Creating_a_price_with_a_negative_value_shows_the_form_again()
    {
        var token = await TokenAsync("/MarketData/Create");

        var response = await PostCreateAsync(token, _ids.BbbId, "2025-01-08", "-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(11, await TotalPricesAsync());
    }

    [Fact]
    public async Task Creating_a_price_that_fails_in_the_database_shows_the_error()
    {
        var token = await TokenAsync("/MarketData/Create");

        var response = await PostCreateAsync(token, 99999, "2025-01-08", "22");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Error al crear:", await HtmlAsync(response));
        Assert.Equal(11, await TotalPricesAsync());
    }

    [Fact]
    public async Task Creating_without_the_antiforgery_token_is_rejected()
    {
        var response = await _client.PostWithoutTokenAsync("/MarketData/Create", Form(
            ("AssetId", _ids.BbbId.ToString()), ("Date", "2025-01-08"), ("Close", "22")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(11, await TotalPricesAsync());
    }

    [Fact]
    public async Task Delete_removes_the_price()
    {
        var price = await BbbPriceOfDayAsync(3);

        var json = await JsonAsync(await _client.PostAsync($"/MarketData/Delete/{price.Id}", Form()));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("Cotización eliminada correctamente.", json.GetProperty("message").GetString());
        Assert.Equal(10, await TotalPricesAsync());
    }

    [Fact]
    public async Task Delete_of_an_unknown_price_reports_it_was_not_found()
    {
        var json = await JsonAsync(await _client.PostAsync("/MarketData/Delete/99999", Form()));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("No se encontró la cotización.", json.GetProperty("error").GetString());
        Assert.Equal(11, await TotalPricesAsync());
    }

    [Fact]
    public async Task GetDetails_returns_the_price()
    {
        var price = await BbbPriceOfDayAsync(3);

        var json = await JsonAsync(await _client.GetAsync($"/MarketData/GetDetails/{price.Id}"));

        Assert.True(json.GetProperty("success").GetBoolean());
        var data = json.GetProperty("data");
        Assert.Equal(price.Id, data.GetProperty("id").GetInt32());
        Assert.Equal("BBB", data.GetProperty("ticker").GetString());
        Assert.Equal(21m, data.GetProperty("close").GetDecimal());
        Assert.Equal(PortfolioSeed.Day(3), data.GetProperty("date").GetDateTime());
    }

    [Fact]
    public async Task GetDetails_of_an_unknown_price_reports_it_was_not_found()
    {
        var json = await JsonAsync(await _client.GetAsync("/MarketData/GetDetails/99999"));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("No se encontró la cotización.", json.GetProperty("error").GetString());
    }
}
