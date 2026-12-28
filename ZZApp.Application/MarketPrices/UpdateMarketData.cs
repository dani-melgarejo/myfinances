using Microsoft.Extensions.Logging;

namespace ZZApp.Application.MarketPrices;

public sealed class UpdateMarketData(IMarketDataRepository marketData, ILogger<UpdateMarketData> logger)
{
    /// <summary>Changes the closing price of a row; asset and date are never changed. Returns false when the row does not exist.</summary>
    public async Task<bool> ExecuteAsync(EditMarketDataViewModel model, CancellationToken ct = default)
    {
        try
        {
            var item = await marketData.GetByIdAsync(model.Id, ct);
            if (item == null)
                return false;

            item.ChangeClose(model.Close);
            await marketData.UpdateAsync(item, ct);

            logger.LogInformation(
                "MarketData actualizado: ID {Id}, Asset {Ticker}, Fecha {Date:yyyy-MM-dd}", model.Id, model.Ticker, model.Date);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error actualizando MarketData ID {Id}", model.Id);
            throw;
        }
    }
}
