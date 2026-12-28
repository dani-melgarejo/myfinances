using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZZApp.Infrastructure.Persistence;
using MyFinances.Logic.Interfaces;
using ZZApp.Application.Currencies;

namespace MyFinances.Logic.Services;

public class CurrencyService(
    ApplicationDbContext context,
    ILogger<CurrencyService> logger) : ICurrencyService
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<CurrencyService> _logger = logger;

    public async Task<CurrencyViewModel?> GetCurrencyByIdAsync(int id)
    {
        try
        {
            var currency = await _context.Currencies
                .FirstOrDefaultAsync(c => c.Id == id);

            if (currency == null)
                return null;

            return new CurrencyViewModel
            {
                Id = currency.Id,
                Code = currency.Code,
                Name = currency.Name,
                Symbol = currency.Symbol,
                IsDefault = currency.IsDefault,
                IsActive = currency.IsActive,
                CreatedAt = currency.CreatedAt,
                UpdatedAt = currency.UpdatedAt
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting currency by id {Id}", id);
            return null;
        }
    }

    public async Task<CurrencyViewModel?> GetDefaultCurrencyAsync()
    {
        try
        {
            var currency = await _context.Currencies
                .FirstOrDefaultAsync(c => c.IsDefault && c.IsActive);

            if (currency == null)
                return null;

            return new CurrencyViewModel
            {
                Id = currency.Id,
                Code = currency.Code,
                Name = currency.Name,
                Symbol = currency.Symbol,
                IsDefault = currency.IsDefault,
                IsActive = currency.IsActive,
                CreatedAt = currency.CreatedAt,
                UpdatedAt = currency.UpdatedAt
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting default currency");
            return null;
        }
    }
}