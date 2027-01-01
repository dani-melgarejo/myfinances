using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZZApp.Application.Common;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketSchedules;
using ZZApp.Application.Possessions;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Web.Controllers;

public class ToolsController(
    RefreshUserPortfolio refreshUserPortfolio,
    UpdateExchangeRates updateExchangeRates,
    UserManager<ApplicationUser> userManager,
    GetMarketStatus getMarketStatus) : Controller
{
    private const string TimeFormat = @"hh\:mm";

    private readonly UserManager<ApplicationUser> _userManager = userManager;

    [HttpPost]
    public async Task<IActionResult> CompleteAllAssets(CancellationToken cancellationToken = default)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Unauthorized();
            }

            var result = await refreshUserPortfolio.ExecuteAsync(user.Id, cancellationToken);
            var status = await getMarketStatus.ExecuteAsync(cancellationToken);

            var statusMessage = result.IsMarketOpen
                ? $"Mercado ABIERTO - Trayendo datos hasta: {result.EffectiveDate:yyyy-MM-dd} (día hábil anterior)"
                : $"Mercado CERRADO - Trayendo datos hasta: {result.EffectiveDate:yyyy-MM-dd} (incluye día actual)";

            return Json(new 
            { 
                message = $"Datos históricos completados para todos los assets y posesiones actualizadas. {statusMessage}",
                marketStatus = new
                {
                    isOpen = result.IsMarketOpen,
                    effectiveDate = result.EffectiveDate.ToString("yyyy-MM-dd"),
                    currentTimeUtc = status.CurrentTimeUtc.ToString("yyyy-MM-dd HH:mm:ss"),
                    openTimeUtc = status.OpenTimeUtc.ToString(TimeFormat),
                    closeTimeUtc = status.CloseTimeUtc.ToString(TimeFormat)
                }
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost]
    public async Task<IActionResult> UpdateExchangeRates()
    {
        try
        {
            var request = new ExchangeRateUpdateRequest
            {
                Source = "ExchangeRate-API",
                OverwriteExisting = true
            };

            var result = await updateExchangeRates.ExecuteAsync(request);

            if (result.Success)
            {
                var message = $"Cotizaciones actualizadas correctamente. " +
                             $"Procesadas: {result.TotalRatesProcessed}, " +
                             $"Nuevas: {result.NewRatesAdded}, " +
                             $"Actualizadas: {result.RatesUpdated}, " +
                             $"Omitidas: {result.RatesSkipped}";

                if (result.ErrorMessages.Any())
                {
                    message += $". Errores: {result.ErrorMessages.Count}";
                }

                return Json(new 
                { 
                    message = message,
                    details = new
                    {
                        totalProcessed = result.TotalRatesProcessed,
                        newRates = result.NewRatesAdded,
                        updatedRates = result.RatesUpdated,
                        skippedRates = result.RatesSkipped,
                        errors = result.ErrorMessages.Count,
                        processedCurrencies = result.ProcessedCurrencies,
                        source = result.Source,
                        updatedAt = result.UpdatedAt
                    }
                });
            }
            else
            {
                var errorMessage = "Error actualizando cotizaciones";
                if (!string.IsNullOrEmpty(result.Error))
                {
                    errorMessage += $": {result.Error}";
                }

                if (result.ErrorMessages.Any())
                {
                    errorMessage += $". Errores adicionales: {string.Join(", ", result.ErrorMessages)}";
                }

                return BadRequest(new { error = errorMessage });
            }
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = $"Error actualizando cotizaciones: {ex.Message}" });
        }
    }
}
