using System.Collections.Immutable;
using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using ZZApp.Infrastructure.Identity;
using ZZApp.Web.Models;
using ZZApp.Web.OAuth;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace ZZApp.Web.Controllers;

/// <summary>The interactive half of the OAuth server: asks the signed-in user for consent and hands out codes and tokens.</summary>
public class AuthorizationController(
    IOpenIddictApplicationManager applications,
    IOpenIddictAuthorizationManager authorizations,
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : Controller
{
    /// <summary>
    /// Where an external client sends the user's browser. A visitor who is not signed in is first sent to the login page
    /// (password or Google) and comes back here; then they are asked once per client whether to give it access.
    /// </summary>
    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    public async Task<IActionResult> Authorize(string? decision)
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OAuth authorization request cannot be read.");

        var user = await userManager.GetUserAsync(User);
        if (user == null)
        {
            return Challenge(IdentityConstants.ApplicationScheme);
        }

        var application = await applications.FindByClientIdAsync(request.ClientId!)
            ?? throw new InvalidOperationException("The OAuth client of the request cannot be found.");
        var applicationId = await applications.GetIdAsync(application);
        var scopes = OAuthServer.GrantedScopes.ToImmutableArray();

        object? authorization = null;
        await foreach (var existing in authorizations.FindAsync(
            subject: user.Id.ToString(), client: applicationId, status: Statuses.Valid, type: AuthorizationTypes.Permanent, scopes: scopes))
        {
            authorization = existing;
            break;
        }

        if (authorization == null)
        {
            if (!HttpMethods.IsPost(Request.Method))
            {
                return View("Consent", await ConsentAsync(application, request));
            }

            if (decision != "allow")
            {
                return Forbid(
                    new AuthenticationProperties(new Dictionary<string, string?>
                    {
                        [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.AccessDenied,
                        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The user denied the access."
                    }),
                    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }

            authorization = await authorizations.CreateAsync(
                identity: new ClaimsIdentity(),
                subject: user.Id.ToString(),
                client: applicationId!,
                type: AuthorizationTypes.Permanent,
                scopes: scopes);
        }

        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, user.Id.ToString())
            .SetClaim(Claims.Name, user.UserName)
            .SetScopes(scopes)
            .SetAuthorizationId(await authorizations.GetIdAsync(authorization))
            .SetDestinations(_ => [Destinations.AccessToken]);

        return SignIn(new ClaimsPrincipal(identity), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>Exchanges an authorization code or a refresh token for tokens, as long as the user can still sign in.</summary>
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [HttpPost("~/connect/token")]
    public async Task<IActionResult> Exchange()
    {
        var result = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var subject = result.Principal?.GetClaim(Claims.Subject);
        var user = subject == null ? null : await userManager.FindByIdAsync(subject);

        if (user == null || !await signInManager.CanSignInAsync(user) || await userManager.IsLockedOutAsync(user))
        {
            return Forbid(
                new AuthenticationProperties(new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidGrant,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The user can no longer sign in."
                }),
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        var identity = new ClaimsIdentity(result.Principal!.Claims, TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Name, user.UserName)
            .SetDestinations(_ => [Destinations.AccessToken]);

        return SignIn(new ClaimsPrincipal(identity), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>Builds the consent page: who is asking, where the user will be sent back, and the request to repeat on submit.</summary>
    private async Task<ConsentViewModel> ConsentAsync(object application, OpenIddictRequest request)
    {
        var parameters = Request.HasFormContentType
            ? Request.Form.Where(field => field.Key != "__RequestVerificationToken" && field.Key != "decision")
            : Request.Query;

        return new ConsentViewModel
        {
            ClientName = await applications.GetDisplayNameAsync(application) ?? request.ClientId!,
            RedirectHost = Uri.TryCreate(request.RedirectUri, UriKind.Absolute, out var redirect) ? redirect.Host : string.Empty,
            Parameters = parameters
                .SelectMany(field => field.Value.Select(value => new KeyValuePair<string, string>(field.Key, value ?? string.Empty)))
                .ToList()
        };
    }
}
