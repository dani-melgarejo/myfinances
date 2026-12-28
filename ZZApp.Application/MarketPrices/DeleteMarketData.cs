using Microsoft.Extensions.Logging;

namespace ZZApp.Application.MarketPrices;

public sealed class DeleteMarketData(IMarketDataRepository marketData, ILogger<DeleteMarketData> logger)
{
    /// <summary>Deletes a price row. Returns false when the row does not exist.</summary>
    public async Task<bool> ExecuteAsync(int id, CancellationToken ct = default)
    {
        try
        {
            var item = await marketData.GetByIdAsync(id, ct);
            if (item == null)
                return false;

            await marketData.DeleteAsync(item, ct);

            logger.LogInformation("MarketData eliminado: ID {Id}", id);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error eliminando MarketData ID {Id}", id);
            throw;
        }
    }
}
