using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Possessions;

public sealed class SyncPossessionCurrencies(IPossessionRepository possessions, ILogger<SyncPossessionCurrencies> logger)
{
    /// <summary>Makes every possession carry the currency of its asset.</summary>
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        try
        {
            logger.LogInformation("Updating currency information for all possessions");

            var changed = await possessions.SyncCurrencyWithAssetsAsync(ct);

            if (changed > 0)
                logger.LogInformation("✅ Updated currency for {Count} possessions", changed);
            else
                logger.LogInformation("No possessions needed currency update");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating currency information for possessions");
            throw;
        }
    }
}
