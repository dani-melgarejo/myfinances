using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Infrastructure.Identity;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class RegistrationTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;

    public RegistrationTests()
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

    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    private static FormUrlEncodedContent RegistrationForm(string userName, string email) => new(new Dictionary<string, string>
    {
        ["Name"] = "New User",
        ["UserName"] = userName,
        ["Email"] = email,
        ["Password"] = "secret1",
        ["ConfirmPassword"] = "secret1"
    });

    private static FormUrlEncodedContent LoginForm(string userName) => new(new Dictionary<string, string>
    {
        ["UserName"] = userName,
        ["Password"] = "secret1"
    });

    private async Task<int> UserCountAsync()
    {
        using var db = _fixture.CreateContext();
        return await db.Users.CountAsync();
    }

    [Fact]
    public async Task Registering_creates_the_user_and_redirects_to_home()
    {
        var response = await Client().PostAsync("/Account/Register", RegistrationForm("newuser", "new@example.com"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        using var db = _fixture.CreateContext();
        var user = await db.Users.SingleAsync(u => u.UserName == "newuser");
        Assert.Equal("New User", user.Name);
        Assert.Equal("new@example.com", user.Email);
    }

    [Fact]
    public async Task After_registering_the_user_is_signed_in_and_sees_the_dashboard()
    {
        var client = Client();
        await client.PostAsync("/Account/Register", RegistrationForm("newuser", "new@example.com"));

        var home = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Contains("Dashboard", await home.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registering_with_an_email_already_registered_is_rejected()
    {
        await Client().PostAsync("/Account/Register", RegistrationForm("first", "same@example.com"));

        var response = await Client().PostAsync("/Account/Register", RegistrationForm("second", "SAME@example.com"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This email is already registered.", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await UserCountAsync());
    }

    [Fact]
    public async Task Registering_with_an_email_that_is_another_users_user_name_is_rejected()
    {
        await Client().PostAsync("/Account/Register", RegistrationForm("legacy@example.com", "other@example.com"));

        var response = await Client().PostAsync("/Account/Register", RegistrationForm("second", "legacy@example.com"));

        Assert.Contains("This email is already registered.", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await UserCountAsync());
    }

    [Fact]
    public async Task Registering_with_a_user_name_already_taken_is_rejected()
    {
        await Client().PostAsync("/Account/Register", RegistrationForm("sameuser", "first@example.com"));

        var response = await Client().PostAsync("/Account/Register", RegistrationForm("SameUser", "second@example.com"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This user name is already taken.", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await UserCountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Registering_without_a_valid_email_is_rejected(string email)
    {
        var response = await Client().PostAsync("/Account/Register", RegistrationForm("newuser", email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await UserCountAsync());
    }

    [Fact]
    public async Task Register_page_asks_for_user_name_and_email()
    {
        var html = await Client().GetStringAsync("/Account/Register");

        Assert.Contains("name=\"UserName\"", html);
        Assert.Contains("name=\"Email\"", html);
    }

    [Fact]
    public async Task Identity_itself_refuses_a_second_account_with_the_same_email()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await users.CreateAsync(new ApplicationUser { UserName = "first", Email = "same@example.com", Name = "First" });

        var second = await users.CreateAsync(new ApplicationUser { UserName = "second", Email = "same@example.com", Name = "Second" });

        Assert.Contains(second.Errors, error => error.Code == "DuplicateEmail");
        Assert.Equal(1, await UserCountAsync());
    }

    [Theory]
    [InlineData("newuser")]
    [InlineData("new@example.com")]
    public async Task Login_accepts_user_name_or_email(string login)
    {
        await Client().PostAsync("/Account/Register", RegistrationForm("newuser", "new@example.com"));
        var client = Client();

        var response = await client.PostAsync("/Account/Login", LoginForm(login));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }
}
