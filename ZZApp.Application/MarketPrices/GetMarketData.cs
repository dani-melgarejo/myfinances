using Microsoft.Extensions.Logging;

namespace ZZApp.Application.MarketPrices;

public sealed class GetMarketData(IMarketDataRepository marketData, ILogger<GetMarketData> logger)
{
    /// <summary>Returns the price row with its ticker, or null.</summary>
    public async Task<MarketDataViewModel?> ExecuteAsync(int id, CancellationToken ct = default)
    {
        try
        {
            var item = await marketData.GetByIdAsync(id, ct);
            return item?.ToViewModel();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo MarketData con ID {Id}", id);
            throw;
        }
    }
}
