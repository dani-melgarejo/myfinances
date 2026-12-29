using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace ZZApp.Tests.Web;

/// <summary>Builds the HTTP clients the web tests use: cookies are kept, redirects are not followed, and unsafe requests carry the anti-forgery token the way the pages' scripts send it.</summary>
public static class TestClients
{
    private static readonly HttpRequestOptionsKey<bool> WithoutToken = new("WithoutAntiforgeryToken");

    private sealed class AntiforgeryHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var unsafeMethod = request.Method != HttpMethod.Get && request.Method != HttpMethod.Head;
            if (unsafeMethod && !request.Options.TryGetValue(WithoutToken, out _))
            {
                var page = await base.SendAsync(
                    new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri!, "/Account/Login")), cancellationToken);
                var token = FormToken(await page.Content.ReadAsStringAsync(cancellationToken));
                request.Headers.Remove("RequestVerificationToken");
                request.Headers.Add("RequestVerificationToken", token);
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>Creates a client with its own cookies on the given application.</summary>
    public static HttpClient Create(WebApplicationFactory<Program> factory) =>
        factory.CreateDefaultClient(new Uri("https://localhost"), new AntiforgeryHandler(), new CookieContainerHandler());

    /// <summary>Reads the anti-forgery token a page put in its form.</summary>
    public static string FormToken(string html) =>
        Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

    /// <summary>Registers a user through the register form, which leaves the client signed in as them.</summary>
    public static Task<HttpResponseMessage> RegisterAsync(
        this HttpClient client, string userName = "ana", string email = "ana@example.com", string name = "Ana") =>
        client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = name,
            ["UserName"] = userName,
            ["Email"] = email,
            ["Password"] = "secret1",
            ["ConfirmPassword"] = "secret1"
        }));

    /// <summary>Posts without any anti-forgery token, as a request forged from another site would arrive.</summary>
    public static Task<HttpResponseMessage> PostWithoutTokenAsync(this HttpClient client, string url, HttpContent content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Options.Set(WithoutToken, true);
        return client.SendAsync(request);
    }
}
