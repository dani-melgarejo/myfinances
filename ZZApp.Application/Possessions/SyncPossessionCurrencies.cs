using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Possessions;

public sealed class SyncPossessionCurrencies(IPossessionRepository possessions, ILogger<SyncPossessionCurrencies> logger)
{
    /// <summary>Makes every possession carry the currency of its asset.</summary>
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        try
        {
            await possessions.SyncCurrencyWithAssetsAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating currency information for possessions");
            throw;
        }
    }
}
