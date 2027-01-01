using System.Threading.RateLimiting;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using ZZApp.Infrastructure;

namespace ZZApp.Web.OAuth;

/// <summary>Names shared by the OAuth server, the MCP endpoint and the controllers that serve them.</summary>
public static class OAuthServer
{
    /// <summary>The one scope an external client can be granted: read and add the user's movements.</summary>
    public const string MovementsScope = "movements";

    /// <summary>Authorization policy of the MCP endpoint: a valid access token that carries <see cref="MovementsScope"/>.</summary>
    public const string McpPolicy = "Mcp";

    /// <summary>Rate limiter policy of the client registration endpoint.</summary>
    public const string RegistrationRateLimit = "oauth-registration";

    // Generated once per process and only on first use: OpenIddict requires that some key exists, but creating a pair
    // of keys every time the server options are built takes over a second.
    private static readonly Lazy<Microsoft.IdentityModel.Tokens.RsaSecurityKey> EncryptionKey = new(NewKey);
    private static readonly Lazy<Microsoft.IdentityModel.Tokens.RsaSecurityKey> SigningKey = new(NewKey);

    private static Microsoft.IdentityModel.Tokens.RsaSecurityKey NewKey() =>
        new(System.Security.Cryptography.RSA.Create(2048)) { KeyId = Guid.NewGuid().ToString("N") };

    public const string McpPath = "/mcp";
    public const string RegistrationPath = "/connect/register";

    /// <summary>Scopes every authorization grants; the refresh token is what keeps a connector working past the first hour.</summary>
    public static readonly string[] GrantedScopes = [MovementsScope, OpenIddictConstants.Scopes.OfflineAccess];

    /// <summary>Hosts a registered client may be redirected to when configuration names none.</summary>
    private static readonly string[] DefaultRedirectHosts = ["chatgpt.com", "chat.openai.com"];

    /// <summary>
    /// Makes the site an OAuth 2.1 authorization server whose users are the site's own (password or Google),
    /// and protects the MCP endpoint with the access tokens it issues.
    /// </summary>
    public static IServiceCollection AddOAuthServer(this IServiceCollection services, IConfiguration configuration)
    {
        var redirectHosts = configuration.GetSection("OAuth:AllowedRedirectHosts").Get<string[]>();
        services.AddSingleton(new OAuthClientRegistrationOptions(
            redirectHosts is { Length: > 0 } ? redirectHosts : DefaultRedirectHosts));

        services.AddOpenIddict()
            .AddCore(core => core.AddInfrastructureStores())
            .AddServer(server =>
            {
                server.SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token")
                    .SetRevocationEndpointUris("connect/revoke")
                    .SetConfigurationEndpointUris(".well-known/openid-configuration", ".well-known/oauth-authorization-server");

                server.AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .RequireProofKeyForCodeExchange();

                server.RegisterScopes(MovementsScope);

                // The only resource is this site's own MCP endpoint, whose address depends on the host
                // the site is published under, so the "resource" a client names is not checked against a list.
                server.DisableResourceValidation().IgnoreResourcePermissions();

                // Codes and tokens are protected with ASP.NET Core Data Protection, the same key ring that already
                // protects the login cookie, so they survive a restart exactly when the cookie does.
                // The ephemeral keys below are never used for them: OpenIddict only requires that some key exists.
                server.AddEncryptionKey(EncryptionKey.Value).AddSigningKey(SigningKey.Value);
                server.UseDataProtection();

                server.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough();

                server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(handler =>
                    handler.UseInlineHandler(context =>
                    {
                        var request = context.Transaction.GetHttpRequest();
                        if (request != null)
                        {
                            context.Metadata["registration_endpoint"] = BaseUrl(request) + RegistrationPath;
                        }

                        return default;
                    }));
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.UseDataProtection();
                validation.UseAspNetCore();
            });

        // The MCP scheme reads the token through OpenIddict and answers a missing or bad one with the
        // challenge MCP clients expect: a 401 that points to the protected resource metadata.
        // It gets no display name: the login page offers every scheme that has one as a sign-in button.
        services.AddAuthentication().AddMcp(McpAuthenticationDefaults.AuthenticationScheme, displayName: null!, options =>
        {
            options.ForwardAuthenticate = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
            options.Events.OnResourceMetadataRequest = context =>
            {
                var baseUrl = BaseUrl(context.Request);
                context.ResourceMetadata = new ProtectedResourceMetadata
                {
                    Resource = baseUrl + McpPath,
                    AuthorizationServers = { baseUrl },
                    ScopesSupported = [.. GrantedScopes],
                    BearerMethodsSupported = ["header"],
                    ResourceName = "ZZ Portfolio Manager"
                };
                return Task.CompletedTask;
            };
        });

        services.AddAuthorizationBuilder().AddPolicy(McpPolicy, new AuthorizationPolicyBuilder(McpAuthenticationDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.HasScope(MovementsScope))
            .Build());

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RegistrationRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(10) }));
        });

        return services;
    }

    /// <summary>Address the site is being reached at, without a trailing slash: the OAuth issuer.</summary>
    public static string BaseUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}{request.PathBase}";
}

/// <summary>Hosts an OAuth client may ask to be redirected to when it registers itself.</summary>
public sealed record OAuthClientRegistrationOptions(IReadOnlyCollection<string> AllowedRedirectHosts);
