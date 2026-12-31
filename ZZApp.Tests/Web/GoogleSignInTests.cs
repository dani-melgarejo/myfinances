using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZZApp.Infrastructure.Identity;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class GoogleSignInTests : IDisposable
{
    private sealed class FakeGoogleAccount
    {
        public string Subject { get; set; } = "google-sub-1";
        public string? Email { get; set; } = "ana@example.com";
        public string Name { get; set; } = "Ana Google";
        public string EmailVerified { get; set; } = "true";
        public string? RemoteError { get; set; }
    }

    /// <summary>Stands in for Google: a challenge signs the configured account into the external cookie and returns to the callback, as the real handler does after the round trip.</summary>
    private sealed class FakeGoogleHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        FakeGoogleAccount account) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());

        protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            if (account.RemoteError != null)
            {
                Response.Redirect(QueryHelpers.AddQueryString(properties.RedirectUri!, "remoteError", account.RemoteError));
                return;
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, account.Subject),
                new(ClaimTypes.Name, account.Name),
                new("email_verified", account.EmailVerified)
            };
            if (account.Email != null)
            {
                claims.Add(new Claim(ClaimTypes.Email, account.Email));
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            await Context.SignInAsync(IdentityConstants.ExternalScheme, principal, properties);
            Response.Redirect(properties.RedirectUri!);
        }
    }

    private readonly SqlServerFixture _fixture = new();
    private readonly FakeGoogleAccount _google = new();
    private readonly WebApplicationFactory<Program> _factory;

    public GoogleSignInTests()
    {
        _factory = App(withFakeGoogle: true);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private WebApplicationFactory<Program> App(bool withFakeGoogle, Action<IWebHostBuilder>? configure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
            builder.UseSetting("Authentication:Google:ClientId", "");
            builder.UseSetting("Authentication:Google:ClientSecret", "");
            configure?.Invoke(builder);
            if (withFakeGoogle)
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton(_google);
                    services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, FakeGoogleHandler>("Google", "Google", _ => { });
                });
            }
        });

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        TestClients.Create(factory);

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client)
    {
        var page = await client.GetStringAsync("/Account/Login");
        return Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    /// <summary>Presses the Google button and follows the provider back to the callback; returns the callback's response.</summary>
    private static async Task<HttpResponseMessage> SignInWithGoogleAsync(HttpClient client)
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["provider"] = "Google",
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client)
        });
        var challenge = await client.PostAsync("/Account/ExternalLogin", form);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.StartsWith("/Account/ExternalLoginCallback", challenge.Headers.Location!.OriginalString);
        return await client.GetAsync(challenge.Headers.Location);
    }

    private static Task RegisterWithPasswordAsync(HttpClient client, string userName, string email) =>
        client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Ana Password",
            ["UserName"] = userName,
            ["Email"] = email,
            ["Password"] = "secret1",
            ["ConfirmPassword"] = "secret1"
        }));

    [Fact]
    public async Task First_google_sign_in_creates_a_user_without_password_and_signs_in()
    {
        var client = Client(_factory);

        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/", callback.Headers.Location?.OriginalString);
        using var db = _fixture.CreateContext();
        var user = await db.Users.SingleAsync();
        Assert.Equal("ana@example.com", user.UserName);
        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal("Ana Google", user.Name);
        Assert.Null(user.PasswordHash);
        var login = await db.UserLogins.SingleAsync();
        Assert.Equal(("Google", "google-sub-1", user.Id), (login.LoginProvider, login.ProviderKey, login.UserId));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Google_sign_in_links_to_the_password_account_with_the_same_email()
    {
        await RegisterWithPasswordAsync(Client(_factory), "ana", "ana@example.com");
        var client = Client(_factory);

        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal("/", callback.Headers.Location?.OriginalString);
        using var db = _fixture.CreateContext();
        var user = await db.Users.SingleAsync();
        Assert.Equal("ana", user.UserName);
        Assert.Equal("Ana Password", user.Name);
        Assert.NotNull(user.PasswordHash);
        Assert.Equal(user.Id, (await db.UserLogins.SingleAsync()).UserId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Google_sign_in_links_to_an_older_account_whose_user_name_is_the_email()
    {
        using (var seed = _fixture.CreateContext())
        {
            seed.Users.Add(new ApplicationUser
            {
                UserName = "ana@example.com",
                NormalizedUserName = "ANA@EXAMPLE.COM",
                Name = "Ana Legacy",
                SecurityStamp = "stamp"
            });
            await seed.SaveChangesAsync();
        }

        var callback = await SignInWithGoogleAsync(Client(_factory));

        Assert.Equal("/", callback.Headers.Location?.OriginalString);
        using var db = _fixture.CreateContext();
        var user = await db.Users.SingleAsync();
        Assert.Equal("Ana Legacy", user.Name);
        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal(user.Id, (await db.UserLogins.SingleAsync()).UserId);
    }

    [Fact]
    public async Task Returning_google_user_signs_in_without_creating_another_user()
    {
        await SignInWithGoogleAsync(Client(_factory));
        var client = Client(_factory);

        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal("/", callback.Headers.Location?.OriginalString);
        using var db = _fixture.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(1, await db.UserLogins.CountAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }

    [Theory]
    [InlineData("/connect/authorize?client_id=abc&state=1", "/connect/authorize?client_id=abc&state=1")]
    [InlineData("https://evil.example.com/", "/")]
    public async Task Google_sign_in_returns_to_the_page_of_this_site_that_asked_for_it(string returnUrl, string expected)
    {
        var client = Client(_factory);
        var loginPage = await client.GetStringAsync("/Account/Login?ReturnUrl=" + Uri.EscapeDataString(returnUrl));
        Assert.Contains($"name=\"returnUrl\" value=\"{WebUtility.HtmlEncode(returnUrl)}\"", loginPage);

        var challenge = await client.PostAsync("/Account/ExternalLogin", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["provider"] = "Google",
            ["returnUrl"] = returnUrl,
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client)
        }));
        var callback = await client.GetAsync(challenge.Headers.Location);

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal(expected, callback.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Cancelling_at_google_returns_to_login_with_a_message()
    {
        _google.RemoteError = "access_denied";
        var client = Client(_factory);

        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Contains("Google sign-in was cancelled or failed.", await callback.Content.ReadAsStringAsync());
        using var db = _fixture.CreateContext();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Unverified_google_email_is_refused()
    {
        await RegisterWithPasswordAsync(Client(_factory), "ana", "ana@example.com");
        _google.EmailVerified = "false";
        var client = Client(_factory);

        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Contains("Your Google email address is not verified.", await callback.Content.ReadAsStringAsync());
        using var db = _fixture.CreateContext();
        Assert.Equal(0, await db.UserLogins.CountAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Google_account_without_email_is_refused()
    {
        _google.Email = null;

        var callback = await SignInWithGoogleAsync(Client(_factory));

        Assert.Contains("Google did not share an email address.", await callback.Content.ReadAsStringAsync());
        using var db = _fixture.CreateContext();
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Google_email_that_cannot_be_a_user_name_shows_the_reason_and_creates_nothing()
    {
        _google.Email = "ana maría@example.com";
        var client = Client(_factory);

        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Contains("is invalid", WebUtility.HtmlDecode(await callback.Content.ReadAsStringAsync()));
        using var db = _fixture.CreateContext();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task A_locked_out_google_user_is_not_signed_in()
    {
        await SignInWithGoogleAsync(Client(_factory));
        using (var db = _fixture.CreateContext())
        {
            await db.Users.ExecuteUpdateAsync(set => set
                .SetProperty(u => u.LockoutEnabled, true)
                .SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddDays(1)));
        }

        var client = Client(_factory);
        var callback = await SignInWithGoogleAsync(client);

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
        using var check = _fixture.CreateContext();
        Assert.Equal(1, await check.UserLogins.CountAsync());
    }

    [Fact]
    public async Task Callback_without_a_google_sign_in_returns_to_login_with_a_message()
    {
        var callback = await Client(_factory).GetAsync("/Account/ExternalLoginCallback");

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Contains("Google sign-in was cancelled or failed.", await callback.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task Google_button_is_shown_when_google_is_available(string page)
    {
        var html = await Client(_factory).GetStringAsync(page);

        Assert.Contains("Continue with Google", html);
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task Google_button_is_hidden_without_credentials(string page)
    {
        using var app = App(withFakeGoogle: false);

        var html = await Client(app).GetStringAsync(page);

        Assert.DoesNotContain("Continue with Google", html);
    }

    [Theory]
    [InlineData("/Account/Login", false)]
    [InlineData("/Account/Register", false)]
    [InlineData("/Account/Login", true)]
    [InlineData("/Account/Register", true)]
    public async Task Google_is_the_only_sign_in_button_ever_offered(string page, bool withGoogle)
    {
        using var app = App(withFakeGoogle: withGoogle);

        var html = await Client(app).GetStringAsync(page);

        Assert.Equal(withGoogle ? 1 : 0, Regex.Matches(html, "name=\"provider\"").Count);
        Assert.DoesNotContain("Continue with Mcp", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_mcp_scheme_cannot_be_used_to_sign_in()
    {
        var client = Client(_factory);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["provider"] = ModelContextProtocol.AspNetCore.Authentication.McpAuthenticationDefaults.AuthenticationScheme,
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client)
        });

        var response = await client.PostAsync("/Account/ExternalLogin", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Without_credentials_the_external_login_post_goes_back_to_login()
    {
        using var app = App(withFakeGoogle: false);
        var client = Client(app);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["provider"] = "Google",
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client)
        });

        var response = await client.PostAsync("/Account/ExternalLogin", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Credentials_in_configuration_register_google_and_show_the_button()
    {
        using var app = App(withFakeGoogle: false, builder =>
        {
            builder.UseSetting("Authentication:Google:ClientId", "test-client-id");
            builder.UseSetting("Authentication:Google:ClientSecret", "test-client-secret");
        });

        var html = await Client(app).GetStringAsync("/Account/Login");

        Assert.Contains("Continue with Google", html);
        var schemes = app.Services.GetRequiredService<IAuthenticationSchemeProvider>();
        Assert.NotNull(await schemes.GetSchemeAsync("Google"));
    }

    [Fact]
    public async Task The_request_sent_to_google_asks_for_the_account_chooser()
    {
        using var app = App(withFakeGoogle: false, builder =>
        {
            builder.UseSetting("Authentication:Google:ClientId", "test-client-id");
            builder.UseSetting("Authentication:Google:ClientSecret", "test-client-secret");
        });
        var client = Client(app);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["provider"] = "Google",
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client)
        });

        var response = await client.PostAsync("/Account/ExternalLogin", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("accounts.google.com", location.Host);
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal("select_account", query["prompt"]);
        Assert.Equal("test-client-id", query["client_id"]);
        Assert.Equal("https://localhost/signin-google", query["redirect_uri"]);
    }

    [Fact]
    public async Task External_login_post_without_antiforgery_token_is_rejected()
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["provider"] = "Google" });

        var response = await Client(_factory).PostWithoutTokenAsync("/Account/ExternalLogin", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_return_from_google_that_cannot_be_trusted_goes_to_the_callback_as_a_failure()
    {
        using var app = App(withFakeGoogle: false, builder =>
        {
            builder.UseSetting("Authentication:Google:ClientId", "test-client-id");
            builder.UseSetting("Authentication:Google:ClientSecret", "test-client-secret");
        });
        var client = Client(app);

        var response = await client.GetAsync("/signin-google?code=abc&state=forged");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/ExternalLoginCallback?remoteError=failed", response.Headers.Location?.OriginalString);
        var html = await client.GetStringAsync(response.Headers.Location);
        Assert.Contains("Google sign-in was cancelled or failed.", html);
    }
}
