using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZZApp.Infrastructure.Identity;
using ZZApp.Web.Models;

namespace ZZApp.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [AllowAnonymous]
    public IActionResult Login()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (ModelState.IsValid)
        {
            var user = await _userManager.FindByNameAsync(model.UserName) ?? await _userManager.FindByEmailAsync(model.UserName);
            var result = user == null
                ? Microsoft.AspNetCore.Identity.SignInResult.Failed
                : await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
            if (result.Succeeded)
            {
                return RedirectToAction("Index", "Home");
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            }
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
    public async Task<IActionResult> Register(RegisterViewModel model)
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
                return RedirectToAction("Index", "Home");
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
    public async Task<IActionResult> ExternalLogin(string provider)
    {
        var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
        if (!schemes.Any(scheme => scheme.Name == provider))
        {
            return RedirectToAction("Login");
        }

        var redirectUrl = Url.Action("ExternalLoginCallback", "Account");
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    /// <summary>Signs in the user the external provider returned: the one already linked, else the account with that email, else a new one.</summary>
    [AllowAnonymous]
    public async Task<IActionResult> ExternalLoginCallback(string? remoteError = null)
    {
        var info = remoteError == null ? await _signInManager.GetExternalLoginInfoAsync() : null;
        if (info == null)
        {
            return await ExternalLoginFailedAsync("Google sign-in was cancelled or failed.");
        }

        var signIn = await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (signIn.Succeeded)
        {
            return RedirectToAction("Index", "Home");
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
        return RedirectToAction("Index", "Home");
    }

    private async Task<IActionResult> ExternalLoginFailedAsync(params string[] messages)
    {
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        foreach (var message in messages)
        {
            ModelState.AddModelError(string.Empty, message);
        }

        return View("Login");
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