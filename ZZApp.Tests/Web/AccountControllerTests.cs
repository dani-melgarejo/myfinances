using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Identity;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class AccountControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;

    public AccountControllerTests()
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

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.ToDictionary(field => field.Key, field => field.Value));

    private static async Task<string> HtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private async Task<HttpClient> SignedInAsAnaAsync()
    {
        var client = TestClients.Create(_factory);
        await client.RegisterAsync();
        return client;
    }

    private Task<HttpResponseMessage> LoginAsync(HttpClient client, string userName, string password) =>
        client.PostAsync("/Account/Login", Form(("UserName", userName), ("Password", password)));

    private static Task<HttpResponseMessage> SaveSettingsAsync(HttpClient client, params (string Key, string Value)[] changes)
    {
        var fields = new Dictionary<string, string> { ["Name"] = "Ana", ["UserName"] = "ana", ["Email"] = "ana@example.com" };
        foreach (var (key, value) in changes)
        {
            fields[key] = value;
        }

        return client.PostAsync("/Account/Settings", new FormUrlEncodedContent(fields));
    }

    private async Task<ApplicationUser> AnaAsync()
    {
        using var db = _fixture.CreateContext();
        return await db.Users.SingleAsync(u => u.Email == "ana@example.com");
    }

    private static async Task<bool> IsSignedInAsync(HttpClient client) =>
        (await client.GetAsync("/")).StatusCode == HttpStatusCode.OK;

    [Theory]
    [InlineData("ana", "wrong-password")]
    [InlineData("nobody", "secret1")]
    public async Task Login_with_wrong_credentials_shows_an_error_and_does_not_sign_in(string userName, string password)
    {
        await SignedInAsAnaAsync();
        var client = TestClients.Create(_factory);

        var response = await LoginAsync(client, userName, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid login attempt.", await HtmlAsync(response));
        Assert.False(await IsSignedInAsync(client));
    }

    [Fact]
    public async Task Login_without_password_shows_the_form_again()
    {
        var client = TestClients.Create(_factory);

        var response = await client.PostAsync("/Account/Login", Form(("UserName", "ana")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await IsSignedInAsync(client));
    }

    [Fact]
    public async Task Registering_with_a_user_name_identity_rejects_shows_its_message()
    {
        var client = TestClients.Create(_factory);

        var response = await client.RegisterAsync("ana maria", "ana@example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("is invalid, can only contain letters or digits.", await HtmlAsync(response));
        using var db = _fixture.CreateContext();
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Settings_of_an_account_that_no_longer_exists_goes_to_login()
    {
        var client = await SignedInAsAnaAsync();
        using (var db = _fixture.CreateContext())
        {
            await db.Users.ExecuteDeleteAsync();
        }

        var page = await client.GetAsync("/Account/Settings");
        var save = await SaveSettingsAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Equal("/Account/Login", page.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);
        Assert.Equal("/Account/Login", save.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Saving_settings_without_changes_says_so()
    {
        var client = await SignedInAsAnaAsync();

        var response = await SaveSettingsAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("No changes were made.", await HtmlAsync(await client.GetAsync("/Account/Settings")));
    }

    [Fact]
    public async Task Changing_the_name_saves_it_and_confirms()
    {
        var client = await SignedInAsAnaAsync();

        var response = await SaveSettingsAsync(client, ("Name", "Ana Maria"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Settings", response.Headers.Location?.OriginalString);
        Assert.Equal("Ana Maria", (await AnaAsync()).Name);
        Assert.Contains("Your profile has been updated successfully.", await HtmlAsync(await client.GetAsync("/Account/Settings")));
    }

    [Fact]
    public async Task Changing_the_user_name_keeps_the_session_and_the_new_name_logs_in()
    {
        var client = await SignedInAsAnaAsync();

        var response = await SaveSettingsAsync(client, ("UserName", "ana2"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("ana2", (await AnaAsync()).UserName);
        Assert.True(await IsSignedInAsync(client));
        var fresh = TestClients.Create(_factory);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(fresh, "ana2", "secret1")).StatusCode);
        Assert.True(await IsSignedInAsync(fresh));
    }

    [Fact]
    public async Task A_user_name_identity_rejects_shows_its_message_and_changes_nothing()
    {
        var client = await SignedInAsAnaAsync();

        var response = await SaveSettingsAsync(client, ("UserName", "ana maria"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("is invalid, can only contain letters or digits.", await HtmlAsync(response));
        Assert.Equal("ana", (await AnaAsync()).UserName);
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one()
    {
        var client = await SignedInAsAnaAsync();
        var hashBefore = (await AnaAsync()).PasswordHash;

        var response = await SaveSettingsAsync(client, ("NewPassword", "newsecret"), ("ConfirmNewPassword", "newsecret"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Current password is required to change your password.", await HtmlAsync(response));
        Assert.Equal(hashBefore, (await AnaAsync()).PasswordHash);
    }

    [Fact]
    public async Task Changing_the_password_with_a_wrong_current_one_is_refused()
    {
        var client = await SignedInAsAnaAsync();
        var hashBefore = (await AnaAsync()).PasswordHash;

        var response = await SaveSettingsAsync(
            client, ("CurrentPassword", "not-it"), ("NewPassword", "newsecret"), ("ConfirmNewPassword", "newsecret"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Incorrect password.", await HtmlAsync(response));
        Assert.Equal(hashBefore, (await AnaAsync()).PasswordHash);
    }

    [Fact]
    public async Task Changing_the_password_with_a_confirmation_that_differs_is_refused()
    {
        var client = await SignedInAsAnaAsync();
        var hashBefore = (await AnaAsync()).PasswordHash;

        var response = await SaveSettingsAsync(
            client, ("CurrentPassword", "secret1"), ("NewPassword", "newsecret"), ("ConfirmNewPassword", "different"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(hashBefore, (await AnaAsync()).PasswordHash);
    }

    [Fact]
    public async Task Changing_the_password_keeps_the_session_and_only_the_new_password_logs_in()
    {
        var client = await SignedInAsAnaAsync();

        var response = await SaveSettingsAsync(
            client, ("CurrentPassword", "secret1"), ("NewPassword", "newsecret"), ("ConfirmNewPassword", "newsecret"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await IsSignedInAsync(client));
        var withOld = TestClients.Create(_factory);
        await LoginAsync(withOld, "ana", "secret1");
        Assert.False(await IsSignedInAsync(withOld));
        var withNew = TestClients.Create(_factory);
        await LoginAsync(withNew, "ana", "newsecret");
        Assert.True(await IsSignedInAsync(withNew));
    }

    [Fact]
    public async Task Saving_settings_of_an_account_identity_considers_invalid_shows_its_message()
    {
        var client = await SignedInAsAnaAsync();
        using (var db = _fixture.CreateContext())
        {
            await db.Users.ExecuteUpdateAsync(set => set
                .SetProperty(u => u.UserName, "ana maria")
                .SetProperty(u => u.NormalizedUserName, "ANA MARIA"));
        }

        var response = await SaveSettingsAsync(client, ("UserName", "ana maria"), ("Name", "Renamed"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("is invalid, can only contain letters or digits.", await HtmlAsync(response));
        Assert.Equal("Ana", (await AnaAsync()).Name);
    }
}
