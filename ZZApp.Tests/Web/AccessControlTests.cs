using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketPrices;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class AccessControlTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;

    public AccessControlTests()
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
                services.AddScoped<IExchangeRateProvider>(_ => new FakeExchangeRateProvider());
                services.AddScoped<IMarketPriceProvider>(_ => new FakeMarketPriceProvider());
            });
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private static readonly FormUrlEncodedContent EmptyForm = new(new Dictionary<string, string>());

    private static void AssertSentToLogin(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    public static TheoryData<string> ProtectedPages => new()
    {
        "/", "/Account/Settings",
        "/Asset", "/Asset/Grid", "/Asset/Search", "/Asset/GetCurrencies", "/Asset/Edit/1",
        "/Stocks", "/Stocks/GetCurrencies", "/Stocks/CreateOrEdit", "/Stocks/Edit/1", "/Stocks/GetDetails/1",
        "/MarketData", "/MarketData/GetByAsset?assetId=1", "/MarketData/Create", "/MarketData/Edit/1", "/MarketData/GetDetails/1",
        "/Historic", "/Historic/GetExchangeRateStatus",
        "/Portfolio/Report", "/Portfolio/ChartReport", "/Portfolio/MonthlyReport", "/Portfolio/GetCurrencies",
        "/StockQuote"
    };

    public static TheoryData<string> ProtectedPosts => new()
    {
        "/Account/Logout", "/Account/Settings",
        "/Asset/Create", "/Asset/Edit", "/Asset/Delete/1",
        "/Stocks/GetData", "/Stocks/CreateOrEdit", "/Stocks/Edit", "/Stocks/Delete/1",
        "/MarketData/GetData", "/MarketData/Create", "/MarketData/Edit", "/MarketData/Delete/1",
        "/Historic/CompleteAllAssets", "/Historic/UpdateExchangeRates", "/Historic/UpdateSpecificExchangeRates", "/Historic/UpdatePossessionsCurrency",
        "/Portfolio/GetReportData", "/Portfolio/GetMonthlyReportData", "/Portfolio/GetDailyReportData", "/Portfolio/GetChartComparisonData",
        "/StockQuote/GetQuotes", "/StockQuote/SaveQuotes"
    };

    [Theory]
    [MemberData(nameof(ProtectedPages))]
    public async Task A_visitor_who_is_not_signed_in_is_sent_to_login(string url)
    {
        var response = await TestClients.Create(_factory).GetAsync(url);

        AssertSentToLogin(response);
    }

    [Theory]
    [MemberData(nameof(ProtectedPosts))]
    public async Task A_post_from_a_visitor_who_is_not_signed_in_is_sent_to_login(string url)
    {
        var response = await TestClients.Create(_factory).PostAsync(url, EmptyForm);

        AssertSentToLogin(response);
    }

    [Fact]
    public async Task A_visitor_who_is_not_signed_in_cannot_delete_anything()
    {
        var client = TestClients.Create(_factory);
        int movementId, priceId;
        using (var db = _fixture.CreateContext())
        {
            movementId = (await db.Movements.FirstAsync()).Id;
            priceId = (await db.MarketData.FirstAsync()).Id;
        }

        await client.PostAsync($"/Stocks/Delete/{movementId}", EmptyForm);
        await client.PostAsync($"/MarketData/Delete/{priceId}", EmptyForm);
        await client.PostAsync($"/Asset/Delete/{_ids.BbbId}", EmptyForm);

        using var check = _fixture.CreateContext();
        Assert.Equal((4, 11, 3), (await check.Movements.CountAsync(), await check.MarketData.CountAsync(), await check.Assets.CountAsync()));
    }

    [Theory]
    [MemberData(nameof(ProtectedPosts))]
    public async Task A_post_without_the_antiforgery_token_is_rejected_even_when_signed_in(string url)
    {
        var client = TestClients.Create(_factory);
        await client.RegisterAsync();

        var response = await client.PostWithoutTokenAsync(url, EmptyForm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    [InlineData("/Account/ExternalLogin")]
    [InlineData("/Account/ForgotPassword")]
    [InlineData("/Account/ResetPassword")]
    public async Task The_public_forms_also_reject_a_post_without_the_antiforgery_token(string url)
    {
        var response = await TestClients.Create(_factory).PostWithoutTokenAsync(url, EmptyForm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    [InlineData("/Home/Privacy")]
    [InlineData("/Home/Error")]
    [InlineData("/js/site.js")]
    public async Task The_public_pages_and_static_files_stay_open(string url)
    {
        var response = await TestClients.Create(_factory).GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Signed_in_pages_give_the_scripts_the_antiforgery_token_to_send()
    {
        var client = TestClients.Create(_factory);
        await client.RegisterAsync();

        var html = await client.GetStringAsync("/");

        Assert.Matches("<meta name=\"request-verification-token\" content=\"[^\"]{20,}\"", html);
        Assert.Contains("$.ajaxPrefilter", html);
        Assert.Contains("window.fetch = ", html);
        Assert.Contains("'RequestVerificationToken'", html);
    }
}
