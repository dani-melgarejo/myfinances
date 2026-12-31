using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using ZZApp.Application.Common;
using ZZApp.Infrastructure.Identity;
using ZZApp.Web.Models;

namespace ZZApp.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private const string InvalidResetLink = "This reset link is invalid or has expired.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender,
        ILogger<AccountController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _emailSender = emailSender;
        _logger = logger;
    }

    [AllowAnonymous]
    public IActionResult Login()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (ModelState.IsValid)
        {
            var user = await _userManager.FindByNameAsync(model.UserName) ?? await _userManager.FindByEmailAsync(model.UserName);
            var result = user == null
                ? Microsoft.AspNetCore.Identity.SignInResult.Failed
                : await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
            if (result.Succeeded)
            {
                return RedirectAfterSignIn(returnUrl);
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            }
        }

        return View(model);
    }

    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return _emailSender.IsConfigured ? View() : RedirectToAction("Login");
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!_emailSender.IsConfigured)
        {
            return RedirectToAction("Login");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user?.Email != null)
        {
            try
            {
                await SendResetLinkAsync(user, user.Email, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The password reset email for user {UserId} could not be sent", user.Id);
            }
        }

        return View("ForgotPasswordConfirmation");
    }

    [AllowAnonymous]
    public IActionResult ResetPassword(string? email = null, string? code = null)
    {
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(code))
        {
            return RedirectToAction("Login");
        }

        return View(new ResetPasswordViewModel { Email = email, Code = code });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        var token = DecodeResetCode(model.Code);
        if (user == null || token == null)
        {
            ModelState.AddModelError(string.Empty, InvalidResetLink);
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, token, model.Password);
        if (result.Succeeded)
        {
            return View("ResetPasswordConfirmation");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Code == "InvalidToken" ? InvalidResetLink : error.Description);
        }

        return View(model);
    }

    [AllowAnonymous]
    public IActionResult Register()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        if (ModelState.IsValid && await IsTakenAsync(model.UserName))
        {
            ModelState.AddModelError(nameof(model.UserName), "This user name is already taken.");
        }

        if (ModelState.IsValid && await IsTakenAsync(model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "This email is already registered.");
        }

        if (ModelState.IsValid)
        {
            var user = new ApplicationUser { UserName = model.UserName, Email = model.Email, Name = model.Name };
            var result = await _userManager.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                await _signInManager.SignInAsync(user, isPersistent: false);
                return RedirectAfterSignIn(returnUrl);
            }
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        return View(model);
    }

    /// <summary>Sends the browser to the external provider, or back to the login page when that provider is not available.</summary>
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExternalLogin(string provider, string? returnUrl = null)
    {
        var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
        if (!schemes.Any(scheme => scheme.Name == provider))
        {
            return RedirectToAction("Login");
        }

        var redirectUrl = Url.Action("ExternalLoginCallback", "Account", Url.IsLocalUrl(returnUrl) ? new { returnUrl } : null);
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    /// <summary>Signs in the user the external provider returned: the one already linked, else the account with that email, else a new one.</summary>
    [AllowAnonymous]
    public async Task<IActionResult> ExternalLoginCallback(string? remoteError = null, string? returnUrl = null)
    {
        var info = remoteError == null ? await _signInManager.GetExternalLoginInfoAsync() : null;
        if (info == null)
        {
            return await ExternalLoginFailedAsync("Google sign-in was cancelled or failed.");
        }

        var signIn = await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (signIn.Succeeded)
        {
            return RedirectAfterSignIn(returnUrl);
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return await ExternalLoginFailedAsync("Google did not share an email address.");
        }

        if (string.Equals(info.Principal.FindFirstValue("email_verified"), "false", StringComparison.OrdinalIgnoreCase))
        {
            return await ExternalLoginFailedAsync("Your Google email address is not verified.");
        }

        var user = await _userManager.FindByEmailAsync(email) ?? await _userManager.FindByNameAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email
            };
            var created = await _userManager.CreateAsync(user);
            if (!created.Succeeded)
            {
                return await ExternalLoginFailedAsync(created.Errors.Select(error => error.Description).ToArray());
            }
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            user.Email = email;
        }

        var linked = await _userManager.AddLoginAsync(user, info);
        if (!linked.Succeeded)
        {
            return await ExternalLoginFailedAsync(linked.Errors.Select(error => error.Description).ToArray());
        }

        await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        return RedirectAfterSignIn(returnUrl);
    }

    /// <summary>Goes back to the page of this site that asked for the sign-in, such as an OAuth authorization in progress; otherwise home.</summary>
    private IActionResult RedirectAfterSignIn(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Index", "Home");

    private async Task<IActionResult> ExternalLoginFailedAsync(params string[] messages)
    {
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        foreach (var message in messages)
        {
            ModelState.AddModelError(string.Empty, message);
        }

        return View("Login");
    }

    /// <summary>Emails the user a link, valid once, to the page where they choose a new password.</summary>
    private async Task SendResetLinkAsync(ApplicationUser user, string email, CancellationToken ct)
    {
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = Url.Action("ResetPassword", "Account", new { email, code }, Request.Scheme);
        var name = string.IsNullOrWhiteSpace(user.Name) ? email : user.Name;
        var body =
            $"<p>Hello {WebUtility.HtmlEncode(name)},</p>"
            + "<p>We received a request to reset the password of your ZZ Portfolio Manager account.</p>"
            + $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">Choose a new password</a></p>"
            + "<p>If you did not ask for this, you can ignore this email: your password stays the same.</p>";

        await _emailSender.SendAsync(email, name, "Reset your ZZ Portfolio Manager password", body, ct);
    }

    /// <summary>Turns the code of a reset link back into the Identity token; null when it is not one of ours.</summary>
    private static string? DecodeResetCode(string code)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Tells whether another account already uses the value as its user name or as its email.</summary>
    private async Task<bool> IsTakenAsync(string userNameOrEmail) =>
        await _userManager.FindByNameAsync(userNameOrEmail) != null
        || await _userManager.FindByEmailAsync(userNameOrEmail) != null;

    /// <summary>Tells whether an account other than the given one already uses the value as its user name or as its email.</summary>
    private async Task<bool> IsTakenByAnotherAsync(string userNameOrEmail, string userId)
    {
        var byName = await _userManager.FindByNameAsync(userNameOrEmail);
        var byEmail = await _userManager.FindByEmailAsync(userNameOrEmail);
        return (byName != null && byName.Id != userId) || (byEmail != null && byEmail.Id != userId);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return RedirectToAction("Login");
        }

        var model = new SettingsViewModel
        {
            Id = user.Id,
            Name = user.Name ?? string.Empty,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            CurrentUserName = user.UserName ?? string.Empty
        };

        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(SettingsViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.CurrentUserName = model.UserName;
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return RedirectToAction("Login");
        }

        try
        {
            bool hasChanges = false;

            // Actualizar nombre
            if (user.Name != model.Name)
            {
                user.Name = model.Name;
                hasChanges = true;
            }

            if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase))
            {
                if (await IsTakenByAnotherAsync(model.Email, user.Id))
                {
                    ModelState.AddModelError("Email", "This email is already registered.");
                    model.CurrentUserName = user.UserName ?? string.Empty;
                    return View(model);
                }

                user.Email = model.Email;
                hasChanges = true;
            }

            // Actualizar email/username si cambió
            if (user.UserName != model.UserName)
            {
                // Verificar que el nuevo username no exista
                if (await IsTakenByAnotherAsync(model.UserName, user.Id))
                {
                    ModelState.AddModelError("UserName", "This user name is already taken.");
                    model.CurrentUserName = user.UserName ?? string.Empty;
                    return View(model);
                }

                var setUserNameResult = await _userManager.SetUserNameAsync(user, model.UserName);
                if (!setUserNameResult.Succeeded)
                {
                    foreach (var error in setUserNameResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    model.CurrentUserName = user.UserName ?? string.Empty;
                    return View(model);
                }
                hasChanges = true;
            }

            // Actualizar contraseña si se proporcionó
            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                if (string.IsNullOrWhiteSpace(model.CurrentPassword))
                {
                    ModelState.AddModelError("CurrentPassword", "Current password is required to change your password.");
                    model.CurrentUserName = user.UserName ?? string.Empty;
                    return View(model);
                }

                var changePasswordResult = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
                if (!changePasswordResult.Succeeded)
                {
                    foreach (var error in changePasswordResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    model.CurrentUserName = user.UserName ?? string.Empty;
                    return View(model);
                }
                hasChanges = true;
            }

            // Guardar cambios de nombre si hubo
            if (hasChanges)
            {
                var updateResult = await _userManager.UpdateAsync(user);
                if (updateResult.Succeeded)
                {
                    await _signInManager.RefreshSignInAsync(user);
                    TempData["Success"] = "Your profile has been updated successfully.";
                }
                else
                {
                    foreach (var error in updateResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    model.CurrentUserName = user.UserName ?? string.Empty;
                    return View(model);
                }
            }
            else
            {
                TempData["Info"] = "No changes were made.";
            }

            return RedirectToAction("Settings");
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, $"An error occurred: {ex.Message}");
            model.CurrentUserName = user.UserName ?? string.Empty;
            return View(model);
        }
    }
}