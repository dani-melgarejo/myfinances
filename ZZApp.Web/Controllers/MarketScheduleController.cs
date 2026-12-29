using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZZApp.Application.MarketSchedules;
using ZZApp.Domain;
using ZZApp.Infrastructure.Identity;
using ZZApp.Web.Models;

namespace ZZApp.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class MarketScheduleController(
    GetMarketSchedule getMarketSchedule,
    UpdateMarketSchedule updateMarketSchedule) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var schedule = await getMarketSchedule.ExecuteAsync(cancellationToken);

        return View(new EditMarketScheduleViewModel
        {
            OpenTimeUtc = schedule.OpenTimeUtc,
            CloseTimeUtc = schedule.CloseTimeUtc,
            UpdatedAt = schedule.UpdatedAt
        });
    }

    [HttpPost]
    public async Task<IActionResult> Index(EditMarketScheduleViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            await updateMarketSchedule.ExecuteAsync(model.OpenTimeUtc!.Value, model.CloseTimeUtc!.Value, cancellationToken);
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }

        TempData["Success"] = "Horario de mercado actualizado.";
        return RedirectToAction(nameof(Index));
    }
}
