using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.Common;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketPrices;
using ZZApp.Infrastructure.Identity;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class MarketScheduleControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly FakeClock _clock = new(new DateTime(2025, 1, 8, 15, 0, 0, DateTimeKind.Utc));
    private readonly WebApplicationFactory<Program> _factory;

    public MarketScheduleControllerTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IClock>(_clock);
                services.AddSingleton<IExchangeRateProvider>(new FakeExchangeRateProvider());
                services.AddSingleton<IMarketPriceProvider>(new FakeMarketPriceProvider());
            });
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private static readonly FormUrlEncodedContent EmptyForm = new(new Dictionary<string, string>());

    private static FormUrlEncodedContent Times(string open, string close) =>
        new(new Dictionary<string, string> { ["OpenTimeUtc"] = open, ["CloseTimeUtc"] = close });

    private async Task<HttpClient> UserClientAsync()
    {
        var client = TestClients.Create(_factory);
        await client.RegisterAsync();
        return client;
    }

    /// <summary>Registers a user, puts them in the admin role and signs them in again, since the roles travel in the session cookie.</summary>
    private async Task<HttpClient> AdminClientAsync()
    {
        await TestClients.Create(_factory).RegisterAsync("boss", "boss@example.com", "Boss");
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var boss = await users.FindByNameAsync("boss");
            Assert.True((await users.AddToRoleAsync(boss!, Roles.Admin)).Succeeded);
        }

        var client = TestClients.Create(_factory);
        var login = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = "boss",
            ["Password"] = "secret1"
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private async Task<(TimeSpan Open, TimeSpan Close, DateTime? UpdatedAt)> StoredAsync()
    {
        using var db = _fixture.CreateContext();
        var schedule = await db.MarketSchedules.SingleAsync();
        return (schedule.OpenTimeUtc, schedule.CloseTimeUtc, schedule.UpdatedAt);
    }

    private static async Task<string> TextAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    [Fact]
    public async Task Without_signing_in_the_page_goes_to_login()
    {
        var response = await TestClients.Create(_factory).GetAsync("/MarketSchedule");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task A_user_who_is_not_admin_can_neither_see_nor_change_the_schedule()
    {
        var client = await UserClientAsync();

        var page = await client.GetAsync("/MarketSchedule");
        var save = await client.PostAsync("/MarketSchedule", Times("09:00", "17:00"));

        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Equal("/Account/AccessDenied", page.Headers.Location?.AbsolutePath);
        Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);
        Assert.Equal("/Account/AccessDenied", save.Headers.Location?.AbsolutePath);
        Assert.Equal((new TimeSpan(13, 30, 0), new TimeSpan(20, 0, 0), null), await StoredAsync());
    }

    [Fact]
    public async Task The_access_denied_page_says_so_with_status_403()
    {
        var client = await UserClientAsync();

        var response = await client.GetAsync("/Account/AccessDenied");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("You do not have permission to open this page.", await TextAsync(response));
    }

    [Fact]
    public async Task Only_an_admin_gets_the_menu_entry()
    {
        var user = await UserClientAsync();
        var admin = await AdminClientAsync();

        Assert.DoesNotContain("href=\"/MarketSchedule\"", await user.GetStringAsync("/"));
        Assert.Contains("href=\"/MarketSchedule\"", await admin.GetStringAsync("/"));
    }

    [Fact]
    public async Task An_admin_sees_the_current_times_in_the_form()
    {
        var admin = await AdminClientAsync();

        var response = await admin.GetAsync("/MarketSchedule");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Matches("<input[^>]*name=\"OpenTimeUtc\"[^>]*value=\"13:30\"|<input[^>]*value=\"13:30\"[^>]*name=\"OpenTimeUtc\"", html);
        Assert.Matches("<input[^>]*name=\"CloseTimeUtc\"[^>]*value=\"20:00\"|<input[^>]*value=\"20:00\"[^>]*name=\"CloseTimeUtc\"", html);
    }

    [Fact]
    public async Task An_admin_changes_the_schedule_and_the_rest_of_the_site_uses_it()
    {
        var admin = await AdminClientAsync();

        var save = await admin.PostAsync("/MarketSchedule", Times("16:00", "21:00"));

        Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);
        Assert.Equal("/MarketSchedule", save.Headers.Location?.OriginalString);
        Assert.Equal((new TimeSpan(16, 0, 0), new TimeSpan(21, 0, 0), _clock.UtcNow), await StoredAsync());
        var page = await TextAsync(await admin.GetAsync("/MarketSchedule"));
        Assert.Contains("Horario de mercado actualizado.", page);
        Assert.Contains("value=\"16:00\"", page);
        var completed = JsonDocument.Parse(
            await (await admin.PostAsync("/Tools/CompleteAllAssets", EmptyForm)).Content.ReadAsStringAsync()).RootElement;
        var status = completed.GetProperty("marketStatus");
        Assert.False(status.GetProperty("isOpen").GetBoolean());
        Assert.Equal("2025-01-08", status.GetProperty("effectiveDate").GetString());
        Assert.Equal("16:00", status.GetProperty("openTimeUtc").GetString());
        Assert.Equal("21:00", status.GetProperty("closeTimeUtc").GetString());
    }

    [Fact]
    public async Task With_the_initial_schedule_the_market_is_open_at_three_in_the_afternoon()
    {
        var admin = await AdminClientAsync();

        var completed = JsonDocument.Parse(
            await (await admin.PostAsync("/Tools/CompleteAllAssets", EmptyForm)).Content.ReadAsStringAsync()).RootElement;

        var status = completed.GetProperty("marketStatus");
        Assert.True(status.GetProperty("isOpen").GetBoolean());
        Assert.Equal("13:30", status.GetProperty("openTimeUtc").GetString());
        Assert.Equal("20:00", status.GetProperty("closeTimeUtc").GetString());
    }

    [Theory]
    [InlineData("20:00", "13:30", "La hora de apertura debe ser anterior a la de cierre.")]
    [InlineData("", "20:00", "La hora de apertura es obligatoria.")]
    [InlineData("13:30", "", "La hora de cierre es obligatoria.")]
    [InlineData("abc", "20:00", "abc")]
    public async Task Times_that_are_not_valid_show_the_reason_and_change_nothing(string open, string close, string message)
    {
        var admin = await AdminClientAsync();

        var response = await admin.PostAsync("/MarketSchedule", Times(open, close));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await TextAsync(response);
        Assert.Contains(message, html);
        Assert.DoesNotContain("Horario de mercado actualizado.", html);
        Assert.Equal((new TimeSpan(13, 30, 0), new TimeSpan(20, 0, 0), null), await StoredAsync());
    }

    [Fact]
    public async Task A_post_without_the_antiforgery_token_is_rejected()
    {
        var admin = await AdminClientAsync();

        var response = await admin.PostWithoutTokenAsync("/MarketSchedule", Times("09:00", "17:00"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal((new TimeSpan(13, 30, 0), new TimeSpan(20, 0, 0), null), await StoredAsync());
    }
}
