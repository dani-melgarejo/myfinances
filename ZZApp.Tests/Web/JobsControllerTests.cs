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
using ZZApp.Web.Controllers;

namespace ZZApp.Tests.Web;

/// <summary>The seeded market closes at 20:00 UTC; 8 January 2025 is a Wednesday.</summary>
public class JobsControllerTests : IDisposable
{
    private const string Key = "the-scheduler-key";
    private const string Url = "/jobs/refresh-portfolios";
    private static readonly DateTime WednesdayAnHourAfterClose = new(2025, 1, 8, 21, 0, 0, DateTimeKind.Utc);

    private readonly SqlServerFixture _fixture = new();
    private readonly FakeClock _clock = new(WednesdayAnHourAfterClose);
    private readonly FakeMarketPriceProvider _prices = new();
    private readonly List<WebApplicationFactory<Program>> _factories = [];
    private readonly PortfolioSeed.Ids _ids;

    public JobsControllerTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        _prices.Prices.Add(new DailyPrice(PortfolioSeed.Day(8), 24m, null, null, null, null));
    }

    public void Dispose()
    {
        _factories.ForEach(factory => factory.Dispose());
        _fixture.Dispose();
    }

    private HttpClient Client(string? configuredKey = Key)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
            if (configuredKey != null)
                builder.UseSetting(JobsController.KeySetting, configuredKey);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IClock>(_clock);
                services.AddSingleton<IExchangeRateProvider>(new FakeExchangeRateProvider());
                services.AddSingleton<IMarketPriceProvider>(_prices);
            });
        });
        _factories.Add(factory);
        return factory.CreateDefaultClient(new Uri("https://localhost"));
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url);
        if (key != null)
            request.Headers.Add(JobsController.KeyHeader, key);
        return client.SendAsync(request);
    }

    private async Task<int> PossessionCountAsync()
    {
        using var db = _fixture.CreateContext();
        return await db.Possessions.CountAsync();
    }

    [Fact]
    public async Task With_the_key_it_refreshes_every_user_without_anyone_signed_in()
    {
        var response = await PostAsync(Client(), Key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("refreshed").GetBoolean());
        Assert.Equal("2025-01-08", json.GetProperty("dataDate").GetString());
        Assert.Equal(1, json.GetProperty("users").GetInt32());
        using var db = _fixture.CreateContext();
        Assert.Equal(
            PortfolioSeed.Day(8),
            await db.Possessions.Where(p => p.AssetId == _ids.AaaId && p.UserId == PortfolioSeed.UserId).MaxAsync(p => p.Date));
        Assert.Equal(PortfolioSeed.Day(8), (await db.MarketSchedules.SingleAsync()).LastPortfolioRefreshDate);
    }

    [Fact]
    public async Task A_second_call_the_same_day_reports_that_nothing_was_done()
    {
        var client = Client();
        await PostAsync(client, Key);

        var response = await PostAsync(client, Key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("refreshed").GetBoolean());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("another-key")]
    [InlineData("the-scheduler-key ")]
    public async Task Without_the_right_key_it_is_refused_and_nothing_runs(string? key)
    {
        var response = await PostAsync(Client(), key);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await PossessionCountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task While_no_key_is_configured_the_endpoint_does_not_exist(string? sentKey)
    {
        var response = await PostAsync(Client(configuredKey: null), sentKey);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await PossessionCountAsync());
    }
}
