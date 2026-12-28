using Microsoft.Extensions.Logging;

namespace ZZApp.Application.MarketPrices;

public sealed class GetMarketDataPage(IMarketDataRepository marketData, ILogger<GetMarketDataPage> logger)
{
    /// <summary>Returns one page of the market data grid.</summary>
    public async Task<MarketDataPagedResult> ExecuteAsync(MarketDataFilterViewModel filter, CancellationToken ct = default)
    {
        try
        {
            return await marketData.GetPageAsync(filter, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo datos de mercado paginados");
            throw;
        }
    }
}
