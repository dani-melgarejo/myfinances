using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Identity;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class SettingsTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;

    public SettingsTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private HttpClient Client() => TestClients.Create(_factory);

    private async Task<HttpClient> RegisteredClientAsync(string userName, string email)
    {
        var client = Client();
        await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Some User",
            ["UserName"] = userName,
            ["Email"] = email,
            ["Password"] = "secret1",
            ["ConfirmPassword"] = "secret1"
        }));
        return client;
    }

    private static async Task<HttpResponseMessage> SaveSettingsAsync(HttpClient client, string userName, string email, string name = "Some User")
    {
        var page = await client.GetStringAsync("/Account/Settings");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync("/Account/Settings", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = name,
            ["UserName"] = userName,
            ["Email"] = email,
            ["__RequestVerificationToken"] = token
        }));
    }

    private async Task<ApplicationUser> UserAsync(string userName)
    {
        using var db = _fixture.CreateContext();
        return await db.Users.SingleAsync(u => u.UserName == userName);
    }

    [Fact]
    public async Task Settings_page_shows_the_current_email()
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var page = await client.GetStringAsync("/Account/Settings");

        Assert.Matches("<input[^>]*name=\"Email\"[^>]*value=\"ana@example.com\"|<input[^>]*value=\"ana@example.com\"[^>]*name=\"Email\"", page);
    }

    [Fact]
    public async Task Changing_the_email_saves_it()
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana", "ana.new@example.com");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = await UserAsync("ana");
        Assert.Equal("ana.new@example.com", user.Email);
        Assert.Equal("ANA.NEW@EXAMPLE.COM", user.NormalizedEmail);
    }

    [Fact]
    public async Task An_email_of_another_account_is_rejected()
    {
        await RegisteredClientAsync("bob", "bob@example.com");
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana", "BOB@example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This email is already registered.", await response.Content.ReadAsStringAsync());
        Assert.Equal("ana@example.com", (await UserAsync("ana")).Email);
    }

    [Fact]
    public async Task An_email_that_is_another_accounts_user_name_is_rejected()
    {
        await RegisteredClientAsync("legacy@example.com", "other@example.com");
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana", "legacy@example.com");

        Assert.Contains("This email is already registered.", await response.Content.ReadAsStringAsync());
        Assert.Equal("ana@example.com", (await UserAsync("ana")).Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task An_invalid_email_is_rejected(string email)
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana", email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ana@example.com", (await UserAsync("ana")).Email);
    }

    [Fact]
    public async Task An_older_account_without_email_can_set_it()
    {
        var client = await RegisteredClientAsync("ana@example.com", "placeholder@example.com");
        using (var db = _fixture.CreateContext())
        {
            await db.Users.ExecuteUpdateAsync(set => set
                .SetProperty(u => u.Email, (string?)null)
                .SetProperty(u => u.NormalizedEmail, (string?)null));
        }

        var response = await SaveSettingsAsync(client, "ana@example.com", "ana@example.com");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("ana@example.com", (await UserAsync("ana@example.com")).Email);
    }

    [Fact]
    public async Task A_user_name_that_is_not_an_email_can_save_settings()
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana", "ana@example.com", name: "Ana Renamed");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("Ana Renamed", (await UserAsync("ana")).Name);
    }

    [Fact]
    public async Task A_user_name_that_is_another_accounts_email_is_rejected()
    {
        await RegisteredClientAsync("bob", "bob@example.com");
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "bob@example.com", "ana@example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This user name is already taken.", await response.Content.ReadAsStringAsync());
        Assert.Equal("ana@example.com", (await UserAsync("ana")).Email);
    }
}
