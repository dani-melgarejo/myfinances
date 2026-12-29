using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.Common;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class PasswordRecoveryTests : IDisposable
{
    private const string SameAnswer = "If an account uses that email, we have sent it a link to reset the password.";
    private const string BadLink = "This reset link is invalid or has expired.";

    private readonly SqlServerFixture _fixture = new();
    private readonly FakeEmailSender _email = new();
    private readonly WebApplicationFactory<Program> _factory;

    public PasswordRecoveryTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(_email));
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    /// <summary>Registers ana with password secret1 on a client that is thrown away, so the account exists and nobody is signed in.</summary>
    private Task AnaExistsAsync() => TestClients.Create(_factory).RegisterAsync();

    private static Task<HttpResponseMessage> AskForLinkAsync(HttpClient client, string email) =>
        client.PostAsync("/Account/ForgotPassword", new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = email }));

    private static async Task<string> TextAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private string LinkInTheEmail() =>
        WebUtility.HtmlDecode(Regex.Match(Assert.Single(_email.Sent).HtmlBody, "href=\"([^\"]+)\"").Groups[1].Value);

    private static async Task<HttpResponseMessage> ChoosePasswordAsync(
        HttpClient client, string link, string password, string? confirmation = null, string? code = null)
    {
        var form = await client.GetStringAsync(link);
        string Hidden(string name) => WebUtility.HtmlDecode(
            Regex.Match(form, $"name=\"{name}\"[^>]*value=\"([^\"]*)\"|value=\"([^\"]*)\"[^>]*name=\"{name}\"").Groups.Values.Skip(1).First(g => g.Success).Value);

        return await client.PostAsync("/Account/ResetPassword", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = Hidden("Email"),
            ["Code"] = code ?? Hidden("Code"),
            ["Password"] = password,
            ["ConfirmPassword"] = confirmation ?? password
        }));
    }

    private async Task<bool> CanLogInAsync(string password)
    {
        var response = await TestClients.Create(_factory).PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = "ana",
            ["Password"] = password
        }));
        return response.StatusCode == HttpStatusCode.Redirect;
    }

    [Fact]
    public async Task Login_links_to_password_recovery_and_the_page_asks_for_the_email()
    {
        var client = TestClients.Create(_factory);

        var login = await client.GetStringAsync("/Account/Login");
        var page = await client.GetAsync("/Account/ForgotPassword");

        Assert.Contains("href=\"/Account/ForgotPassword\"", login);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("name=\"Email\"", await page.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Without_a_mail_service_recovery_is_not_offered()
    {
        await AnaExistsAsync();
        _email.IsConfigured = false;
        var client = TestClients.Create(_factory);

        var login = await client.GetStringAsync("/Account/Login");
        var page = await client.GetAsync("/Account/ForgotPassword");
        var post = await AskForLinkAsync(client, "ana@example.com");

        Assert.DoesNotContain("Forgot your password?", login);
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Equal("/Account/Login", page.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal("/Account/Login", post.Headers.Location?.OriginalString);
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task Asking_with_the_email_of_an_account_sends_it_one_link()
    {
        await AnaExistsAsync();

        var response = await AskForLinkAsync(TestClients.Create(_factory), "ANA@example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(SameAnswer, await TextAsync(response));
        var email = Assert.Single(_email.Sent);
        Assert.Equal("ana@example.com", email.ToEmail);
        Assert.Equal("Ana", email.ToName);
        Assert.Equal("Reset your ZZ Portfolio Manager password", email.Subject);
        var link = new Uri(LinkInTheEmail());
        Assert.Equal("https://localhost/Account/ResetPassword", link.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(link.Query);
        Assert.Equal("ana@example.com", query["email"]);
        Assert.Matches("^[A-Za-z0-9_-]{20,}$", query["code"].ToString());
    }

    [Fact]
    public async Task Asking_with_an_email_nobody_uses_answers_the_same_and_sends_nothing()
    {
        await AnaExistsAsync();

        var response = await AskForLinkAsync(TestClients.Create(_factory), "nobody@example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(SameAnswer, await TextAsync(response));
        Assert.Empty(_email.Sent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Asking_without_a_valid_email_shows_the_form_again(string email)
    {
        var response = await AskForLinkAsync(TestClients.Create(_factory), email);

        var html = await TextAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(SameAnswer, html);
        Assert.Contains("name=\"Email\"", html);
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task When_the_mail_service_fails_the_answer_is_still_the_same()
    {
        await AnaExistsAsync();
        _email.FailWith = new HttpRequestException("Brevo rejected the email (401)");

        var response = await AskForLinkAsync(TestClients.Create(_factory), "ana@example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(SameAnswer, await TextAsync(response));
    }

    [Fact]
    public async Task The_link_lets_the_owner_choose_a_new_password()
    {
        await AnaExistsAsync();
        var client = TestClients.Create(_factory);
        await AskForLinkAsync(client, "ana@example.com");

        var response = await ChoosePasswordAsync(client, LinkInTheEmail(), "brandnew1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await TextAsync(response);
        Assert.Contains("Your password has been changed.", html);
        Assert.Contains("href=\"/Account/Login\"", html);
        Assert.True(await CanLogInAsync("brandnew1"));
        Assert.False(await CanLogInAsync("secret1"));
    }

    [Fact]
    public async Task A_link_works_only_once()
    {
        await AnaExistsAsync();
        var client = TestClients.Create(_factory);
        await AskForLinkAsync(client, "ana@example.com");
        var link = LinkInTheEmail();
        await ChoosePasswordAsync(client, link, "brandnew1");

        var again = await ChoosePasswordAsync(client, link, "another1");

        Assert.Contains(BadLink, await TextAsync(again));
        Assert.True(await CanLogInAsync("brandnew1"));
        Assert.False(await CanLogInAsync("another1"));
    }

    [Theory]
    [InlineData("forged")]
    [InlineData("not base64 !!")]
    public async Task A_code_that_was_not_issued_changes_nothing(string code)
    {
        await AnaExistsAsync();
        var client = TestClients.Create(_factory);
        await AskForLinkAsync(client, "ana@example.com");

        var response = await ChoosePasswordAsync(client, LinkInTheEmail(), "brandnew1", code: code);

        Assert.Contains(BadLink, await TextAsync(response));
        Assert.True(await CanLogInAsync("secret1"));
        Assert.False(await CanLogInAsync("brandnew1"));
    }

    [Fact]
    public async Task A_link_for_an_email_nobody_uses_gives_the_same_error()
    {
        await AnaExistsAsync();
        var client = TestClients.Create(_factory);
        await AskForLinkAsync(client, "ana@example.com");
        var code = QueryHelpers.ParseQuery(new Uri(LinkInTheEmail()).Query)["code"].ToString();
        var link = $"/Account/ResetPassword?email=nobody%40example.com&code={code}";

        var response = await ChoosePasswordAsync(client, link, "brandnew1");

        Assert.Contains(BadLink, await TextAsync(response));
    }

    [Fact]
    public async Task The_new_password_must_be_confirmed_and_meet_the_rules()
    {
        await AnaExistsAsync();
        var client = TestClients.Create(_factory);
        await AskForLinkAsync(client, "ana@example.com");
        var link = LinkInTheEmail();

        var unconfirmed = await ChoosePasswordAsync(client, link, "brandnew1", confirmation: "different1");
        var tooShort = await ChoosePasswordAsync(client, link, "abc");

        Assert.Contains("The password and confirmation password do not match.", await TextAsync(unconfirmed));
        Assert.Contains("at least 6", await TextAsync(tooShort));
        Assert.True(await CanLogInAsync("secret1"));
        Assert.True((await ChoosePasswordAsync(client, link, "brandnew1")).IsSuccessStatusCode);
        Assert.True(await CanLogInAsync("brandnew1"));
    }

    [Theory]
    [InlineData("/Account/ResetPassword")]
    [InlineData("/Account/ResetPassword?email=ana%40example.com")]
    [InlineData("/Account/ResetPassword?code=abc")]
    public async Task The_reset_page_without_its_link_data_goes_to_login(string url)
    {
        var response = await TestClients.Create(_factory).GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);
    }
}
