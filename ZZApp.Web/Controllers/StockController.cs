using Microsoft.AspNetCore.Mvc;
using ZZApp.Application.Currencies;
using ZZApp.Application.Movements;
using ZZApp.Domain;
using Microsoft.AspNetCore.Identity;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Web.Controllers;

public class StocksController(
    AddMovement addMovement,
    UpdateMovement updateMovement,
    DeleteMovement deleteMovement,
    GetMovement getMovement,
    GetMovementsPage getMovementsPage,
    GetActiveCurrencies getActiveCurrencies,
    UserManager<ApplicationUser> userManager) : Controller
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    /// <summary>Id of the signed-in user; empty when there is none, which matches no movement.</summary>
    private Guid CurrentUserId() => Guid.TryParse(_userManager.GetUserId(User), out var id) ? id : Guid.Empty;

    [HttpGet]
    public IActionResult Index()
    {
        var model = new StockMovementFilterViewModel
        {
            FechaDesde = DateTime.Today.AddDays(-30),
            FechaHasta = DateTime.Today
        };
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> GetData([FromBody] StockMovementFilterViewModel filter)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            filter.UserId = user?.Id;

            var result = await getMovementsPage.ExecuteAsync(filter);
            return Json(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetCurrencies()
    {
        try
        {
            var currencies = await getActiveCurrencies.ExecuteAsync();
            var result = currencies.Select(c => new {
                id = c.Id,
                text = $"{c.Code} - {c.Name}",
                code = c.Code,
                symbol = c.Symbol,
                isDefault = c.IsDefault
            }).ToList();
            
            return Json(result);
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = ex.Message });
        }
    }

    [HttpGet]
    public IActionResult CreateOrEdit()
    {
        return View(new StockMovementViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> CreateOrEdit(StockMovementViewModel model)
    {
        try
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    TempData["Error"] = "Usuario no autenticado.";
                    return RedirectToAction("Login", "Account");
                }

                await addMovement.ExecuteAsync(
                    model.AssetId,
                    model.Operation,
                    model.Date,
                    model.Quantity,
                    model.Price,
                    model.Type,
                    model.CurrencyId, // Add currency support
                    user.Id
                );

                TempData["Success"] = "Operación registrada exitosamente.";
                return RedirectToAction("Index");
            }
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al registrar la operación: {ex.Message}";
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        try
        {
            var movement = await getMovement.ExecuteAsync(id, CurrentUserId());

            if (movement == null)
            {
                TempData["Error"] = "No se encontró la operación.";
                return RedirectToAction("Index");
            }

            return View("CreateOrEdit", movement);
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al cargar la operación: {ex.Message}";
            return RedirectToAction("Index");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(StockMovementViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("CreateOrEdit", model);
        }

        try
        {
            var success = await updateMovement.ExecuteAsync(model, CurrentUserId());

            if (success)
            {
                TempData["Success"] = "Operación actualizada correctamente.";
                return RedirectToAction("Index");
            }
            else
            {
                TempData["Error"] = "No se pudo actualizar la operación.";
                return View("CreateOrEdit", model);
            }
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return View("CreateOrEdit", model);
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error al actualizar: {ex.Message}";
            return View("CreateOrEdit", model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var success = await deleteMovement.ExecuteAsync(id, CurrentUserId());

            if (success)
            {
                return Json(new { success = true, message = "Operación eliminada correctamente." });
            }
            else
            {
                return Json(new { success = false, error = "No se encontró la operación." });
            }
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetDetails(int id)
    {
        try
        {
            var movement = await getMovement.ExecuteAsync(id, CurrentUserId());

            if (movement == null)
            {
                return Json(new { success = false, error = "No se encontró la operación." });
            }

            return Json(new { success = true, data = movement });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = ex.Message });
        }
    }
}