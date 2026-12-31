using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using OpenIddict.Abstractions;
using ZZApp.Web.OAuth;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace ZZApp.Web.Controllers;

/// <summary>
/// OAuth dynamic client registration (RFC 7591): lets a connector such as ChatGPT obtain its own client id
/// without anybody creating it by hand. Only clients that return to an allowed host are accepted.
/// </summary>
public class ClientRegistrationController(
    IOpenIddictApplicationManager applications,
    OAuthClientRegistrationOptions options,
    IWebHostEnvironment environment) : Controller
{
    public sealed class RegistrationRequest
    {
        [JsonPropertyName("redirect_uris")]
        public List<string>? RedirectUris { get; set; }

        [JsonPropertyName("client_name")]
        public string? ClientName { get; set; }

        [JsonPropertyName("token_endpoint_auth_method")]
        public string? TokenEndpointAuthMethod { get; set; }
    }

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(OAuthServer.RegistrationRateLimit)]
    [HttpPost("~" + OAuthServer.RegistrationPath)]
    public async Task<IActionResult> Register([FromBody] RegistrationRequest? request, CancellationToken ct)
    {
        if (request?.RedirectUris is not { Count: > 0 and <= 10 })
        {
            return Error("invalid_redirect_uri", "Between one and ten redirect_uris are required.");
        }

        var redirectUris = new List<Uri>();
        foreach (var value in request.RedirectUris)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.Fragment) || !IsAllowed(uri))
            {
                return Error("invalid_redirect_uri", $"The redirect URI '{value}' is not allowed on this server.");
            }

            redirectUris.Add(uri);
        }

        var authMethod = request.TokenEndpointAuthMethod ?? ClientAuthenticationMethods.None;
        if (authMethod is not (ClientAuthenticationMethods.None
            or ClientAuthenticationMethods.ClientSecretPost
            or ClientAuthenticationMethods.ClientSecretBasic))
        {
            return Error("invalid_client_metadata", "The token_endpoint_auth_method is not supported.");
        }

        var name = string.IsNullOrWhiteSpace(request.ClientName) ? redirectUris[0].Host : request.ClientName.Trim();
        var secret = authMethod == ClientAuthenticationMethods.None
            ? null
            : WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = Guid.NewGuid().ToString("N"),
            ClientSecret = secret,
            ClientType = secret == null ? ClientTypes.Public : ClientTypes.Confidential,
            ConsentType = ConsentTypes.Explicit,
            DisplayName = name.Length > 100 ? name[..100] : name,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Scope + OAuthServer.MovementsScope
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange }
        };
        descriptor.RedirectUris.UnionWith(redirectUris);

        await applications.CreateAsync(descriptor, ct);

        var response = new Dictionary<string, object>
        {
            ["client_id"] = descriptor.ClientId,
            ["client_id_issued_at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            ["client_name"] = descriptor.DisplayName,
            ["redirect_uris"] = request.RedirectUris,
            ["grant_types"] = new[] { GrantTypes.AuthorizationCode, GrantTypes.RefreshToken },
            ["response_types"] = new[] { ResponseTypes.Code },
            ["token_endpoint_auth_method"] = authMethod,
            ["scope"] = string.Join(' ', OAuthServer.GrantedScopes)
        };
        if (secret != null)
        {
            response["client_secret"] = secret;
            response["client_secret_expires_at"] = 0;
        }

        Response.Headers.CacheControl = "no-store";
        return new JsonResult(response) { StatusCode = StatusCodes.Status201Created };
    }

    /// <summary>An HTTPS address on an allowed host or one of its subdomains; while developing, also this machine over HTTP.</summary>
    private bool IsAllowed(Uri uri)
    {
        if (environment.IsDevelopment() && uri.IsLoopback)
        {
            return true;
        }

        return uri.Scheme == Uri.UriSchemeHttps && options.AllowedRedirectHosts.Any(host =>
            uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith("." + host, StringComparison.OrdinalIgnoreCase));
    }

    private JsonResult Error(string error, string description) =>
        new(new Dictionary<string, string> { ["error"] = error, ["error_description"] = description })
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
}
