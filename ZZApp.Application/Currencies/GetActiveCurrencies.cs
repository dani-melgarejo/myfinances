using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Currencies;

public sealed class GetActiveCurrencies(ICurrencyRepository currencies, ILogger<GetActiveCurrencies> logger)
{
    /// <summary>Returns the active currencies ordered by code, or an empty list if they cannot be read.</summary>
    public async Task<List<CurrencyViewModel>> ExecuteAsync(CancellationToken ct = default)
    {
        try
        {
            var active = await currencies.GetActiveAsync(ct);

            return active.Select(c => new CurrencyViewModel
            {
                Id = c.Id,
                Code = c.Code,
                Name = c.Name,
                Symbol = c.Symbol,
                IsDefault = c.IsDefault,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            }).ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error getting active currencies");
            return [];
        }
    }
}
