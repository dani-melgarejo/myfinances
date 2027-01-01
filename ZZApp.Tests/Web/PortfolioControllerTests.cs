using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ZZApp.Tests.Characterization;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class PortfolioControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public PortfolioControllerTests()
    {
        PortfolioSeed.Ids ids;
        using (var db = _fixture.CreateContext())
        {
            ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        }

        foreach (var assetId in new[] { ids.AaaId, ids.BbbId, ids.Sp500Id })
        {
            using var db = _fixture.CreateContext();
            Rebuild.ForAssetAsync(db, assetId).GetAwaiter().GetResult();
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
        });
        _client = TestClients.Create(_factory);
        _client.RegisterAsync().GetAwaiter().GetResult();
        GiveTheSeededPortfolioToAsync("ana").GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private async Task GiveTheSeededPortfolioToAsync(string userName)
    {
        using var db = _fixture.CreateContext();
        var userId = (await db.Users.SingleAsync(u => u.UserName == userName)).Id;
        await db.Movements.ExecuteUpdateAsync(set => set.SetProperty(m => m.UserId, userId));
        await db.Possessions.ExecuteUpdateAsync(set => set.SetProperty(p => p.UserId, userId));
    }

    private static object Period(byte? targetCurrencyId = null) =>
        new { fechaInicio = "2025-01-02", fechaFin = "2025-01-07", targetCurrencyId };

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    /// <summary>Checks the rows the controller returned against an approved report file, property by property.</summary>
    private static void AssertSameAsApproved(string approvedName, JsonElement rows)
    {
        var expected = JsonDocument.Parse(Approved.Read(approvedName)).RootElement.EnumerateArray().ToList();
        var actual = rows.EnumerateArray().ToList();
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            foreach (var property in expected[i].EnumerateObject())
            {
                var value = actual[i].GetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name));
                if (property.Value.ValueKind == JsonValueKind.Number)
                {
                    Assert.Equal(property.Value.GetDecimal(), value.GetDecimal());
                }
                else
                {
                    Assert.Equal(property.Value.GetString(), value.GetString());
                }
            }
        }
    }

    [Theory]
    [InlineData("/Portfolio/Report")]
    [InlineData("/Portfolio/ChartReport")]
    [InlineData("/Portfolio/MonthlyReport")]
    public async Task Report_pages_load(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetCurrencies_lists_the_active_currencies_for_the_selector()
    {
        var json = await JsonAsync(await _client.GetAsync("/Portfolio/GetCurrencies"));

        var eur = json.EnumerateArray().Single(c => c.GetProperty("code").GetString() == "EUR");
        Assert.Equal(2, eur.GetProperty("id").GetInt32());
        Assert.Equal("EUR - Euro", eur.GetProperty("text").GetString());
        Assert.Equal("€", eur.GetProperty("symbol").GetString());
        Assert.False(eur.GetProperty("isDefault").GetBoolean());
    }

    [Theory]
    [InlineData(null, "usd", "USD", "$")]
    [InlineData((byte)2, "eur", "EUR", "€")]
    public async Task Summary_report_returns_the_signed_in_users_rows_in_the_chosen_currency(byte? currencyId, string label, string code, string symbol)
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/Portfolio/GetReportData", Period(currencyId)));

        Assert.True(json.GetProperty("success").GetBoolean());
        AssertSameAsApproved($"GetPortfolioReport-{label}", json.GetProperty("data"));
        Assert.Equal(code, json.GetProperty("currency").GetProperty("code").GetString());
        Assert.Equal(symbol, json.GetProperty("currency").GetProperty("symbol").GetString());
    }

    [Theory]
    [InlineData(null, "usd", "USD", "$")]
    [InlineData((byte)2, "eur", "EUR", "€")]
    public async Task Monthly_report_returns_the_signed_in_users_rows_in_the_chosen_currency(byte? currencyId, string label, string code, string symbol)
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/Portfolio/GetMonthlyReportData", Period(currencyId)));

        Assert.True(json.GetProperty("success").GetBoolean());
        AssertSameAsApproved($"GetMonthlyPortfolioReport-{label}", json.GetProperty("data"));
        Assert.Equal(code, json.GetProperty("currency").GetProperty("code").GetString());
        Assert.Equal(symbol, json.GetProperty("currency").GetProperty("symbol").GetString());
    }

    [Theory]
    [InlineData(null, "usd", "USD", "$")]
    [InlineData((byte)2, "eur", "EUR", "€")]
    public async Task Daily_report_returns_the_signed_in_users_rows_in_the_chosen_currency(byte? currencyId, string label, string code, string symbol)
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/Portfolio/GetDailyReportData", Period(currencyId)));

        Assert.True(json.GetProperty("success").GetBoolean());
        AssertSameAsApproved($"GetDailyPortfolioReport-{label}", json.GetProperty("data"));
        Assert.Equal(code, json.GetProperty("currency").GetProperty("code").GetString());
        Assert.Equal(symbol, json.GetProperty("currency").GetProperty("symbol").GetString());
    }

    [Theory]
    [InlineData(null, "usd")]
    [InlineData((byte)2, "eur")]
    public async Task Chart_comparison_returns_the_signed_in_users_series(byte? currencyId, string label)
    {
        var json = await JsonAsync(await _client.PostAsJsonAsync("/Portfolio/GetChartComparisonData", Period(currencyId)));

        Assert.True(json.GetProperty("success").GetBoolean());
        AssertSameAsApproved($"GetPortfolioChartComparison-{label}", json.GetProperty("data"));
    }

    [Fact]
    public async Task Another_user_does_not_get_this_portfolio_in_the_monthly_report()
    {
        var other = TestClients.Create(_factory);
        await other.RegisterAsync("bob", "bob@example.com", "Bob");

        var json = await JsonAsync(await other.PostAsJsonAsync("/Portfolio/GetMonthlyReportData", Period()));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.All(json.GetProperty("data").EnumerateArray(), row =>
        {
            Assert.Equal(0m, row.GetProperty("tenenciaFinal").GetDecimal());
            Assert.Equal(0m, row.GetProperty("compras").GetDecimal());
        });
    }

    [Theory]
    [InlineData("/Portfolio/GetReportData", "")]
    [InlineData("/Portfolio/GetMonthlyReportData", "Error al generar el reporte: ")]
    [InlineData("/Portfolio/GetDailyReportData", "Error al generar el reporte diario: ")]
    [InlineData("/Portfolio/GetChartComparisonData", "Error al generar el gráfico de comparación: ")]
    public async Task A_request_the_report_cannot_read_is_answered_with_an_error_instead_of_failing(string url, string prefix)
    {
        var json = await JsonAsync(await _client.PostAsync(url, new StringContent("not json", Encoding.UTF8, "application/json")));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.StartsWith(prefix, json.GetProperty("error").GetString());
    }
}
