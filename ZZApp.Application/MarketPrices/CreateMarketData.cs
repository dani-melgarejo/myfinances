using Microsoft.Extensions.Logging;
using ZZApp.Domain;

namespace ZZApp.Application.MarketPrices;

public sealed class CreateMarketData(IMarketDataRepository marketData, ILogger<CreateMarketData> logger)
{
    /// <summary>Stores a price for an asset and day; throws <see cref="ArgumentException"/> when that asset already has one for that day.</summary>
    public async Task<MarketDataViewModel> ExecuteAsync(EditMarketDataViewModel model, CancellationToken ct = default)
    {
        try
        {
            var existingDates = await marketData.GetExistingDatesAsync(model.AssetId, ct);
            if (existingDates.Any(existing => existing.Date == model.Date.Date))
            {
                throw new ArgumentException(
                    $"Ya existe un registro para el asset {model.Ticker} en la fecha {model.Date:yyyy-MM-dd}");
            }

            var item = MarketData.Create(model.AssetId, model.Date, model.Close);
            await marketData.AddAsync(item, ct);

            logger.LogInformation("MarketData creado: Asset {Ticker}, Fecha {Date:yyyy-MM-dd}", model.Ticker, model.Date);

            var stored = await marketData.GetByIdAsync(item.Id, ct);
            return stored!.ToViewModel();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creando MarketData para asset {AssetId}", model.AssetId);
            throw;
        }
    }
}
