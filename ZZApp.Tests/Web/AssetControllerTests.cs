using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class AssetControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;
    private readonly HttpClient _client;

    public AssetControllerTests()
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

    private async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<List<Asset>> AssetsAsync()
    {
        using var db = _fixture.CreateContext();
        return await db.Assets.OrderBy(a => a.Id).ToListAsync();
    }

    private async Task<int> AddUnusedAssetAsync(string ticker)
    {
        using var db = _fixture.CreateContext();
        var asset = Asset.Create(ticker, 1);
        db.Assets.Add(asset);
        await db.SaveChangesAsync();
        return asset.Id;
    }

    [Fact]
    public async Task Index_shows_the_page()
    {
        var response = await _client.GetAsync("/Asset");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Create_saves_the_asset_and_goes_back_to_the_list_with_a_message()
    {
        var response = await _client.PostAsync("/Asset/Create", Form(("Ticker", "NEW"), ("CurrencyId", "2")));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Asset", response.Headers.Location?.OriginalString);
        var created = Assert.Single(await AssetsAsync(), a => a.Ticker == "NEW");
        Assert.Equal((byte?)2, created.CurrencyId);
        Assert.Contains("Asset creado correctamente.", await _client.GetStringAsync("/Asset"));
    }

    [Fact]
    public async Task Create_without_ticker_shows_the_form_again_and_saves_nothing()
    {
        var response = await _client.PostAsync("/Asset/Create", Form(("CurrencyId", "2")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, (await AssetsAsync()).Count);
    }

    [Fact]
    public async Task Create_that_fails_in_the_database_shows_the_error_on_the_form()
    {
        var response = await _client.PostAsync("/Asset/Create", Form(("Ticker", "TICKER-TOO-LONG")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Error al crear el asset:", await response.Content.ReadAsStringAsync());
        Assert.Equal(3, (await AssetsAsync()).Count);
    }

    [Fact]
    public async Task Edit_page_shows_the_asset()
    {
        var response = await _client.GetAsync($"/Asset/Edit/{_ids.BbbId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("value=\"BBB\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Edit_page_of_an_unknown_asset_goes_back_to_the_list_with_a_message()
    {
        var response = await _client.GetAsync("/Asset/Edit/99999");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Asset", response.Headers.Location?.OriginalString);
        Assert.Contains("Asset no encontrado.", await _client.GetStringAsync("/Asset"));
    }

    [Fact]
    public async Task Edit_saves_the_changes_and_goes_back_to_the_list()
    {
        var response = await _client.PostAsync("/Asset/Edit",
            Form(("Id", _ids.BbbId.ToString()), ("Ticker", "BBB2"), ("CurrencyId", "1")));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Asset", response.Headers.Location?.OriginalString);
        var edited = Assert.Single(await AssetsAsync(), a => a.Id == _ids.BbbId);
        Assert.Equal(("BBB2", (byte?)1), (edited.Ticker, edited.CurrencyId));
    }

    [Fact]
    public async Task Edit_of_an_unknown_asset_shows_an_error_on_the_form()
    {
        var response = await _client.PostAsync("/Asset/Edit", Form(("Id", "99999"), ("Ticker", "XXX")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("No se pudo actualizar el asset.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Edit_without_ticker_shows_the_form_again_and_changes_nothing()
    {
        var response = await _client.PostAsync("/Asset/Edit", Form(("Id", _ids.BbbId.ToString())));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("BBB", (await AssetsAsync()).Single(a => a.Id == _ids.BbbId).Ticker);
    }

    [Fact]
    public async Task Edit_that_fails_in_the_database_shows_the_error_on_the_form()
    {
        var response = await _client.PostAsync("/Asset/Edit",
            Form(("Id", _ids.BbbId.ToString()), ("Ticker", "TICKER-TOO-LONG")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Error al actualizar el asset:", await response.Content.ReadAsStringAsync());
        Assert.Equal("BBB", (await AssetsAsync()).Single(a => a.Id == _ids.BbbId).Ticker);
    }

    [Fact]
    public async Task Delete_removes_an_asset_nothing_uses()
    {
        var id = await AddUnusedAssetAsync("FREE");

        var json = await JsonAsync(await _client.PostAsync($"/Asset/Delete/{id}", Form()));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("Asset eliminado correctamente.", json.GetProperty("message").GetString());
        Assert.DoesNotContain(await AssetsAsync(), a => a.Id == id);
    }

    [Fact]
    public async Task Delete_refuses_an_asset_that_is_in_use()
    {
        var json = await JsonAsync(await _client.PostAsync($"/Asset/Delete/{_ids.AaaId}", Form()));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("No se puede eliminar el asset porque está siendo utilizado.", json.GetProperty("error").GetString());
        Assert.Contains(await AssetsAsync(), a => a.Id == _ids.AaaId);
    }

    [Fact]
    public async Task Delete_of_an_unknown_asset_reports_failure()
    {
        var json = await JsonAsync(await _client.PostAsync("/Asset/Delete/99999", Form()));

        Assert.False(json.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task GetCurrencies_lists_the_active_currencies_for_the_selector()
    {
        var json = await JsonAsync(await _client.GetAsync("/Asset/GetCurrencies"));

        var usd = json.EnumerateArray().Single(c => c.GetProperty("code").GetString() == "USD");
        Assert.Equal(1, usd.GetProperty("id").GetInt32());
        Assert.Equal("USD - US Dollar", usd.GetProperty("text").GetString());
        Assert.Equal("$", usd.GetProperty("symbol").GetString());
        Assert.True(usd.GetProperty("isDefault").GetBoolean());
        var eur = json.EnumerateArray().Single(c => c.GetProperty("code").GetString() == "EUR");
        Assert.False(eur.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task Grid_returns_the_assets_with_their_currency_and_the_total()
    {
        var json = await JsonAsync(await _client.GetAsync("/Asset/Grid"));

        Assert.Equal(3, json.GetProperty("total").GetInt32());
        var rows = json.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(["AAA", "BBB", "^GSPC"], rows.Select(r => r.GetProperty("ticker").GetString()));
        Assert.Equal(_ids.AaaId, rows[0].GetProperty("id").GetInt32());
        Assert.Equal(("USD", "$"), (rows[0].GetProperty("currencyCode").GetString(), rows[0].GetProperty("currencySymbol").GetString()));
        Assert.Equal(("EUR", "€"), (rows[1].GetProperty("currencyCode").GetString(), rows[1].GetProperty("currencySymbol").GetString()));
    }

    [Fact]
    public async Task Grid_returns_only_the_requested_page()
    {
        var json = await JsonAsync(await _client.GetAsync("/Asset/Grid?page=2&perPage=2"));

        Assert.Equal(3, json.GetProperty("total").GetInt32());
        var row = Assert.Single(json.GetProperty("data").EnumerateArray());
        Assert.Equal("^GSPC", row.GetProperty("ticker").GetString());
    }

    [Fact]
    public async Task Grid_with_an_invalid_page_reports_the_error()
    {
        var response = await _client.GetAsync("/Asset/Grid?page=0&perPage=10");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await JsonAsync(response)).TryGetProperty("error", out _));
    }

    [Fact]
    public async Task Search_returns_matching_assets_as_selector_options()
    {
        var json = await JsonAsync(await _client.GetAsync("/Asset/Search?q=B"));

        var option = Assert.Single(json.EnumerateArray());
        Assert.Equal(_ids.BbbId, option.GetProperty("id").GetInt32());
        Assert.Equal("BBB (EUR)", option.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Search_without_text_returns_every_asset_and_defaults_the_currency_to_usd()
    {
        var json = await JsonAsync(await _client.GetAsync("/Asset/Search"));

        Assert.Equal(["^GSPC (USD)", "AAA (USD)", "BBB (EUR)"], json.EnumerateArray().Select(o => o.GetProperty("text").GetString()));
    }
}
