using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

/// <summary>The path an MCP connector such as ChatGPT follows: discover, register, send the user to authorize, get tokens, call the tools.</summary>
public class OAuthMcpTests : IDisposable
{
    private const string RedirectUri = "https://chatgpt.com/connector_platform_oauth_redirect";

    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;

    public OAuthMcpTests()
    {
        using (var db = _fixture.CreateContext())
        {
            _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        }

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

    /// <summary>A client like the connector's own server: no cookies, no anti-forgery token.</summary>
    private HttpClient MachineClient() => _factory.CreateDefaultClient(new Uri("https://localhost"));

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<HttpResponseMessage> RegisterClientAsync(params string[] redirectUris) =>
        await MachineClient().PostAsJsonAsync("/connect/register", new
        {
            client_name = "ChatGPT",
            redirect_uris = redirectUris,
            grant_types = new[] { "authorization_code", "refresh_token" },
            response_types = new[] { "code" },
            token_endpoint_auth_method = "none"
        });

    private async Task<string> RegisteredClientIdAsync()
    {
        var response = await RegisterClientAsync(RedirectUri);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await JsonAsync(response)).GetProperty("client_id").GetString()!;
    }

    private static (string Verifier, string Challenge) Pkce()
    {
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (verifier, WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
    }

    private static string AuthorizeUrl(string clientId, string challenge) =>
        QueryHelpers.AddQueryString("/connect/authorize", new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = RedirectUri,
            ["scope"] = "movements offline_access",
            ["state"] = "state-1",
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["resource"] = "https://localhost/mcp"
        });

    /// <summary>Answers the consent page the browser is on and returns where the site sends the browser next.</summary>
    private static async Task<Uri> DecideAsync(HttpClient browser, HttpResponseMessage consentPage, string decision)
    {
        Assert.Equal(HttpStatusCode.OK, consentPage.StatusCode);
        var html = await consentPage.Content.ReadAsStringAsync();
        var fields = System.Text.RegularExpressions.Regex
            .Matches(html, "<input type=\"hidden\" name=\"([^\"]+)\" value=\"([^\"]*)\"")
            .Select(match => new KeyValuePair<string, string>(match.Groups[1].Value, WebUtility.HtmlDecode(match.Groups[2].Value)))
            .Append(new KeyValuePair<string, string>("decision", decision))
            .Append(new KeyValuePair<string, string>("__RequestVerificationToken", TestClients.FormToken(html)));

        var response = await browser.PostAsync("/connect/authorize", new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!;
    }

    private async Task<JsonElement> TokenAsync(params (string Key, string Value)[] fields)
    {
        var response = await MachineClient().PostAsync(
            "/connect/token", new FormUrlEncodedContent(fields.ToDictionary(field => field.Key, field => field.Value)));
        return await JsonAsync(response);
    }

    /// <summary>Signs a new user in on a browser, authorizes a newly registered client and returns the tokens it obtains.</summary>
    private async Task<(JsonElement Tokens, string ClientId, HttpClient Browser)> AuthorizedAsync(string userName = "ana")
    {
        var clientId = await RegisteredClientIdAsync();
        var browser = TestClients.Create(_factory);
        await browser.RegisterAsync(userName, $"{userName}@example.com", userName);
        var (verifier, challenge) = Pkce();

        var callback = await DecideAsync(browser, await browser.GetAsync(AuthorizeUrl(clientId, challenge)), "allow");

        Assert.StartsWith(RedirectUri, callback.OriginalString);
        var query = QueryHelpers.ParseQuery(callback.Query);
        Assert.Equal("state-1", query["state"]);
        var tokens = await TokenAsync(
            ("grant_type", "authorization_code"), ("code", query["code"].ToString()), ("redirect_uri", RedirectUri),
            ("client_id", clientId), ("code_verifier", verifier), ("resource", "https://localhost/mcp"));
        Assert.True(tokens.TryGetProperty("access_token", out _), tokens.ToString());
        return (tokens, clientId, browser);
    }

    private async Task<McpClient> McpAsync(string accessToken)
    {
        var http = MachineClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri("https://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http);
        return await McpClient.CreateAsync(transport);
    }

    private static string Text(CallToolResult result) =>
        string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private async Task<string> UserIdAsync(string userName)
    {
        using var db = _fixture.CreateContext();
        return (await db.Users.SingleAsync(user => user.UserName == userName)).Id;
    }

    [Theory]
    [InlineData("/.well-known/oauth-authorization-server")]
    [InlineData("/.well-known/openid-configuration")]
    public async Task The_server_metadata_tells_a_client_where_to_register_authorize_and_get_tokens(string url)
    {
        var metadata = await JsonAsync(await MachineClient().GetAsync(url));

        Assert.Equal("https://localhost/", metadata.GetProperty("issuer").GetString());
        Assert.Equal("https://localhost/connect/authorize", metadata.GetProperty("authorization_endpoint").GetString());
        Assert.Equal("https://localhost/connect/token", metadata.GetProperty("token_endpoint").GetString());
        Assert.Equal("https://localhost/connect/register", metadata.GetProperty("registration_endpoint").GetString());
        Assert.Contains("S256", metadata.GetProperty("code_challenge_methods_supported").EnumerateArray().Select(m => m.GetString()));
        Assert.Contains("movements", metadata.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()));
    }

    [Fact]
    public async Task The_mcp_endpoint_without_a_token_answers_401_and_points_to_its_metadata()
    {
        var client = MachineClient();

        var response = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = response.Headers.WwwAuthenticate.ToString();
        var metadataUrl = System.Text.RegularExpressions.Regex.Match(challenge, "resource_metadata=\"([^\"]+)\"").Groups[1].Value;
        Assert.StartsWith("https://localhost/.well-known/oauth-protected-resource", metadataUrl);
        var metadata = await JsonAsync(await client.GetAsync(metadataUrl));
        Assert.Equal("https://localhost/mcp", metadata.GetProperty("resource").GetString());
        Assert.Equal("https://localhost", metadata.GetProperty("authorization_servers")[0].GetString()!.TrimEnd('/'));
        Assert.Contains("movements", metadata.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()));
    }

    [Fact]
    public async Task The_mcp_endpoint_refuses_a_token_it_did_not_issue_and_the_login_cookie()
    {
        var forged = MachineClient();
        forged.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        var browser = TestClients.Create(_factory);
        await browser.RegisterAsync();
        var body = new { jsonrpc = "2.0", id = 1, method = "tools/list" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await forged.PostAsJsonAsync("/mcp", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsJsonAsync("/mcp", body)).StatusCode);
    }

    [Fact]
    public async Task A_client_that_returns_to_an_allowed_host_is_registered_as_a_public_client()
    {
        var response = await RegisterClientAsync(RedirectUri);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal("none", json.GetProperty("token_endpoint_auth_method").GetString());
        Assert.False(json.TryGetProperty("client_secret", out _));
        Assert.Equal(RedirectUri, json.GetProperty("redirect_uris")[0].GetString());
    }

    [Theory]
    [InlineData("https://evil.example.com/callback")]
    [InlineData("https://chatgpt.com.evil.example.com/callback")]
    [InlineData("http://chatgpt.com/callback")]
    [InlineData("http://localhost:1234/callback")]
    [InlineData("not a uri")]
    public async Task A_client_that_returns_anywhere_else_is_not_registered(string redirectUri)
    {
        var response = await RegisterClientAsync(redirectUri);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_redirect_uri", (await JsonAsync(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task A_registration_without_redirect_uris_is_rejected()
    {
        var response = await RegisterClientAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_visitor_who_is_not_signed_in_is_sent_to_login_and_returns_to_the_authorization()
    {
        var clientId = await RegisteredClientIdAsync();
        await TestClients.Create(_factory).RegisterAsync();
        var browser = TestClients.Create(_factory);
        var authorizeUrl = AuthorizeUrl(clientId, Pkce().Challenge);

        var toLogin = await browser.GetAsync(authorizeUrl);

        Assert.Equal(HttpStatusCode.Redirect, toLogin.StatusCode);
        Assert.Equal("/Account/Login", toLogin.Headers.Location!.AbsolutePath);
        var signedIn = await browser.PostAsync(toLogin.Headers.Location, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = "ana",
            ["Password"] = "secret1"
        }));
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal(authorizeUrl, signedIn.Headers.Location!.OriginalString);
        var consent = await browser.GetStringAsync(signedIn.Headers.Location);
        Assert.Contains("ChatGPT", consent);
        Assert.Contains("chatgpt.com", consent);
    }

    [Theory]
    [InlineData("https://evil.example.com/")]
    [InlineData("//evil.example.com/")]
    public async Task Login_does_not_send_the_user_to_another_site(string returnUrl)
    {
        await TestClients.Create(_factory).RegisterAsync();
        var browser = TestClients.Create(_factory);

        var signedIn = await browser.PostAsync(
            "/Account/Login?ReturnUrl=" + Uri.EscapeDataString(returnUrl),
            new FormUrlEncodedContent(new Dictionary<string, string> { ["UserName"] = "ana", ["Password"] = "secret1" }));

        Assert.Equal("/", signedIn.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Denying_sends_the_client_an_error_and_no_code()
    {
        var clientId = await RegisteredClientIdAsync();
        var browser = TestClients.Create(_factory);
        await browser.RegisterAsync();

        var callback = await DecideAsync(browser, await browser.GetAsync(AuthorizeUrl(clientId, Pkce().Challenge)), "deny");

        var query = QueryHelpers.ParseQuery(callback.Query);
        Assert.StartsWith(RedirectUri, callback.OriginalString);
        Assert.Equal("access_denied", query["error"]);
        Assert.False(query.ContainsKey("code"));
    }

    [Fact]
    public async Task The_consent_cannot_be_given_by_a_request_forged_from_another_site()
    {
        var clientId = await RegisteredClientIdAsync();
        var browser = TestClients.Create(_factory);
        await browser.RegisterAsync();
        var form = QueryHelpers.ParseQuery(new Uri("https://localhost" + AuthorizeUrl(clientId, Pkce().Challenge)).Query)
            .ToDictionary(field => field.Key, field => field.Value.ToString());
        form["decision"] = "allow";

        var response = await browser.PostWithoutTokenAsync("/connect/authorize", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_authorization_without_pkce_is_refused()
    {
        var clientId = await RegisteredClientIdAsync();
        var browser = TestClients.Create(_factory);
        await browser.RegisterAsync();

        var response = await browser.GetAsync(
            $"/connect/authorize?response_type=code&client_id={clientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}&scope=movements");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("code=", response.Headers.Location?.Query ?? string.Empty);
    }

    [Fact]
    public async Task The_code_is_exchanged_for_an_access_token_and_a_refresh_token_that_renews_it()
    {
        var (tokens, clientId, _) = await AuthorizedAsync();

        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());
        var refreshed = await TokenAsync(
            ("grant_type", "refresh_token"), ("refresh_token", tokens.GetProperty("refresh_token").GetString()!), ("client_id", clientId));

        Assert.True(refreshed.TryGetProperty("access_token", out var accessToken), refreshed.ToString());
        await using var mcp = await McpAsync(accessToken.GetString()!);
        Assert.NotEmpty(await mcp.ListToolsAsync());
    }

    [Fact]
    public async Task The_code_cannot_be_exchanged_with_another_verifier()
    {
        var clientId = await RegisteredClientIdAsync();
        var browser = TestClients.Create(_factory);
        await browser.RegisterAsync();
        var callback = await DecideAsync(browser, await browser.GetAsync(AuthorizeUrl(clientId, Pkce().Challenge)), "allow");

        var tokens = await TokenAsync(
            ("grant_type", "authorization_code"), ("code", QueryHelpers.ParseQuery(callback.Query)["code"].ToString()),
            ("redirect_uri", RedirectUri), ("client_id", clientId), ("code_verifier", Pkce().Verifier));

        Assert.Equal("invalid_grant", tokens.GetProperty("error").GetString());
    }

    [Fact]
    public async Task A_client_already_authorized_is_not_asked_again()
    {
        var (_, clientId, browser) = await AuthorizedAsync();

        var again = await browser.GetAsync(AuthorizeUrl(clientId, Pkce().Challenge));

        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        Assert.StartsWith(RedirectUri, again.Headers.Location!.OriginalString);
        Assert.True(QueryHelpers.ParseQuery(again.Headers.Location.Query).ContainsKey("code"));
    }

    [Fact]
    public async Task A_user_who_is_locked_out_cannot_renew_the_token()
    {
        var (tokens, clientId, _) = await AuthorizedAsync();
        using (var db = _fixture.CreateContext())
        {
            await db.Users.Where(user => user.UserName == "ana").ExecuteUpdateAsync(set => set
                .SetProperty(u => u.LockoutEnabled, true)
                .SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddDays(1)));
        }

        var refreshed = await TokenAsync(
            ("grant_type", "refresh_token"), ("refresh_token", tokens.GetProperty("refresh_token").GetString()!), ("client_id", clientId));

        Assert.Equal("invalid_grant", refreshed.GetProperty("error").GetString());
    }

    [Fact]
    public async Task The_tools_are_listed_with_the_token()
    {
        var (tokens, _, _) = await AuthorizedAsync();
        await using var mcp = await McpAsync(tokens.GetProperty("access_token").GetString()!);

        var tools = await mcp.ListToolsAsync();

        Assert.Equal(
            ["add_movement", "list_currencies", "list_movements", "search_assets"],
            tools.Select(tool => tool.Name).Order().ToArray());
    }

    [Fact]
    public async Task Add_movement_records_it_for_the_user_of_the_token()
    {
        var (tokens, _, _) = await AuthorizedAsync();
        await using var mcp = await McpAsync(tokens.GetProperty("access_token").GetString()!);

        var result = await mcp.CallToolAsync("add_movement", new Dictionary<string, object?>
        {
            ["ticker"] = "bbb",
            ["operation"] = "Sell",
            ["date"] = "2025-01-08",
            ["quantity"] = 1.5,
            ["price"] = 22.25
        });

        Assert.NotEqual(true, result.IsError);
        Assert.Contains("sell 1.5 BBB at 22.25", Text(result));
        using var db = _fixture.CreateContext();
        var userId = await UserIdAsync("ana");
        var movement = await db.Movements.SingleAsync(m => m.UserId == userId);
        Assert.Equal(
            (_ids.BbbId, MovementOperation.Sell, new DateTime(2025, 1, 8), 1.5m, 22.25m, (int?)2),
            (movement.AssetId, movement.Operation, movement.Date, movement.Quantity, movement.Price, movement.CurrencyId));
    }

    [Fact]
    public async Task Add_movement_takes_the_currency_named()
    {
        var (tokens, _, _) = await AuthorizedAsync();
        await using var mcp = await McpAsync(tokens.GetProperty("access_token").GetString()!);
        string code;
        int currencyId;
        using (var db = _fixture.CreateContext())
        {
            var currency = await db.Currencies.Where(c => c.IsActive).OrderBy(c => c.Id).Skip(2).FirstAsync();
            (code, currencyId) = (currency.Code, currency.Id);
        }

        var result = await mcp.CallToolAsync("add_movement", new Dictionary<string, object?>
        {
            ["ticker"] = "AAA", ["operation"] = "buy", ["date"] = "2025-01-08", ["quantity"] = 2, ["price"] = 10,
            ["currency"] = code.ToLowerInvariant()
        });

        Assert.NotEqual(true, result.IsError);
        using var check = _fixture.CreateContext();
        var userId = await UserIdAsync("ana");
        Assert.Equal(currencyId, (await check.Movements.SingleAsync(m => m.UserId == userId)).CurrencyId);
    }

    [Theory]
    [InlineData("ZZZ", "buy", "2025-01-08", 1, 1, null, "no asset with ticker 'ZZZ'")]
    [InlineData("AAA", "hold", "2025-01-08", 1, 1, null, "operation must be")]
    [InlineData("AAA", "buy", "08/01/2025", 1, 1, null, "date must be")]
    [InlineData("AAA", "buy", "2025-01-08", 0, 1, null, "cantidad")]
    [InlineData("AAA", "buy", "2025-01-08", 1, -1, null, "precio")]
    [InlineData("AAA", "buy", "2025-01-08", 1, 1, "XXX", "no active currency")]
    public async Task Add_movement_explains_what_is_wrong_and_records_nothing(
        string ticker, string operation, string date, double quantity, double price, string? currency, string expected)
    {
        var (tokens, _, _) = await AuthorizedAsync();
        await using var mcp = await McpAsync(tokens.GetProperty("access_token").GetString()!);
        var arguments = new Dictionary<string, object?>
        {
            ["ticker"] = ticker, ["operation"] = operation, ["date"] = date, ["quantity"] = quantity, ["price"] = price
        };
        if (currency != null)
        {
            arguments["currency"] = currency;
        }

        var result = await mcp.CallToolAsync("add_movement", arguments);

        Assert.True(result.IsError);
        Assert.Contains(expected, Text(result), StringComparison.OrdinalIgnoreCase);
        using var db = _fixture.CreateContext();
        Assert.Equal(4, await db.Movements.CountAsync());
    }

    [Fact]
    public async Task List_movements_shows_only_those_of_the_user_of_the_token()
    {
        var (tokens, _, _) = await AuthorizedAsync();
        var (otherTokens, _, _) = await AuthorizedAsync("bob");
        var anaId = await UserIdAsync("ana");
        using (var db = _fixture.CreateContext())
        {
            await db.Movements.Where(m => m.AssetId == _ids.AaaId)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.UserId, anaId));
        }

        await using var mcp = await McpAsync(tokens.GetProperty("access_token").GetString()!);
        await using var otherMcp = await McpAsync(otherTokens.GetProperty("access_token").GetString()!);

        var mine = Text(await mcp.CallToolAsync("list_movements", new Dictionary<string, object?> { ["from"] = "2025-01-06" }));
        var theirs = Text(await otherMcp.CallToolAsync("list_movements", new Dictionary<string, object?>()));

        var page = JsonDocument.Parse(mine).RootElement;
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.All(page.GetProperty("movements").EnumerateArray(), m => Assert.Equal("AAA", m.GetProperty("ticker").GetString()));
        Assert.Equal("sell", page.GetProperty("movements")[0].GetProperty("operation").GetString());
        Assert.Equal(0, JsonDocument.Parse(theirs).RootElement.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Search_assets_and_list_currencies_answer_with_the_catalog()
    {
        var (tokens, _, _) = await AuthorizedAsync();
        await using var mcp = await McpAsync(tokens.GetProperty("access_token").GetString()!);

        var assets = Text(await mcp.CallToolAsync("search_assets", new Dictionary<string, object?> { ["query"] = "BB" }));
        var currencies = Text(await mcp.CallToolAsync("list_currencies", new Dictionary<string, object?>()));

        Assert.Contains("BBB", assets);
        Assert.DoesNotContain("AAA", assets);
        Assert.Contains("USD", currencies);
    }
}
