using Microsoft.AspNetCore.Mvc;
using ZZApp.Application.Currencies;
using ZZApp.Application.Reports;
using Microsoft.AspNetCore.Identity;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Web.Controllers;

public class PortfolioController(
    GetPortfolioReports getPortfolioReports,
    GetActiveCurrencies getActiveCurrencies,
    UserManager<ApplicationUser> userManager) : Controller
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    [HttpGet]
    public IActionResult Report()
    {
        var model = new PortfolioReportRequestViewModel();
        return View(model);
    }

    [HttpGet]
    public IActionResult ChartReport()
    {
        var model = new PortfolioReportRequestViewModel();
        return View(model);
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

    [HttpPost]
    public async Task<IActionResult> GetReportData([FromBody] PortfolioReportRequestViewModel request)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var data = await getPortfolioReports.SummaryAsync(
                request.FechaInicio, 
                request.FechaFin,
                user.Id,
                request.TargetCurrencyId);

            var targetCurrency = data.FirstOrDefault();
            var currencyInfo = new
            {
                code = targetCurrency?.CurrencyCode ?? "USD",
                symbol = targetCurrency?.CurrencySymbol ?? "$"
            };

            return Json(new { success = true, data, currency = currencyInfo });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = ex.Message });
        }
    }

    public async Task<IActionResult> MonthlyReport()
    {
        var model = new PortfolioReportRequestViewModel
        {
            FechaInicio = DateTime.Now.AddMonths(-12),
            FechaFin = DateTime.Now
        };

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> GetMonthlyReportData([FromBody] PortfolioReportRequestViewModel request)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var data = await getPortfolioReports.MonthlyAsync(
                request.FechaInicio, 
                request.FechaFin,
                user.Id,
                request.TargetCurrencyId);

            var targetCurrency = data.FirstOrDefault();
            var currencyInfo = new
            {
                code = targetCurrency?.CurrencyCode ?? "USD",
                symbol = targetCurrency?.CurrencySymbol ?? "$"
            };

            return Json(new { success = true, data, currency = currencyInfo });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = "Error al generar el reporte: " + ex.Message });
        }
    }

    [HttpPost]
    public async Task<IActionResult> GetDailyReportData([FromBody] PortfolioReportRequestViewModel request)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var data = await getPortfolioReports.DailyAsync(
                request.FechaInicio, 
                request.FechaFin,
                user.Id,
                request.TargetCurrencyId);

            var targetCurrency = data.FirstOrDefault();
            var currencyInfo = new
            {
                code = targetCurrency?.CurrencyCode ?? "USD",
                symbol = targetCurrency?.CurrencySymbol ?? "$"
            };

            return Json(new { success = true, data, currency = currencyInfo });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = "Error al generar el reporte diario: " + ex.Message });
        }
    }

    [HttpPost]
    public async Task<IActionResult> GetChartComparisonData([FromBody] PortfolioReportRequestViewModel request)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var data = await getPortfolioReports.ChartComparisonAsync(
                request.FechaInicio, 
                request.FechaFin,
                user.Id,
                request.TargetCurrencyId);

            return Json(new { success = true, data });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, error = "Error al generar el gráfico de comparación: " + ex.Message });
        }
    }
}
