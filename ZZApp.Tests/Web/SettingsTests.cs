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
    public async Task Settings_page_shows_the_user_name_and_the_email_without_letting_edit_them()
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var page = await client.GetStringAsync("/Account/Settings");

        Assert.Matches("<input id=\"UserName\"[^>]*value=\"ana\"[^>]*disabled", page);
        Assert.Matches("<input id=\"Email\"[^>]*value=\"ana@example.com\"[^>]*disabled", page);
        Assert.DoesNotContain("name=\"UserName\"", page);
        Assert.DoesNotContain("name=\"Email\"", page);
    }

    [Fact]
    public async Task A_posted_email_or_user_name_changes_neither()
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana2", "ana.new@example.com");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = await UserAsync("ana");
        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal("ANA@EXAMPLE.COM", user.NormalizedEmail);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("ana maria", "not-an-email")]
    public async Task The_name_is_saved_whatever_comes_as_user_name_and_email(string userName, string email)
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, userName, email, name: "Ana Renamed");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = await UserAsync("ana");
        Assert.Equal("Ana Renamed", user.Name);
        Assert.Equal("ana@example.com", user.Email);
    }

    [Fact]
    public async Task A_failed_save_still_shows_the_real_user_name_and_email()
    {
        var client = await RegisteredClientAsync("ana", "ana@example.com");

        var response = await SaveSettingsAsync(client, "ana2", "other@example.com", name: "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Matches("<input id=\"UserName\"[^>]*value=\"ana\"", page);
        Assert.Matches("<input id=\"Email\"[^>]*value=\"ana@example.com\"", page);
    }
}
