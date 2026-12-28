using Microsoft.Extensions.Logging;
using ZZApp.Application.Assets;
using ZZApp.Domain;

namespace ZZApp.Application.MarketPrices;

public sealed class SaveStockQuotes(
    IAssetRepository assets,
    IMarketDataRepository marketData,
    ILogger<SaveStockQuotes> logger)
{
    /// <summary>Stores the quotes whose day is still missing, creating the asset when the ticker is new. Returns false for an empty list or when saving fails.</summary>
    public async Task<bool> ExecuteAsync(string ticker, List<StockQuoteResultViewModel> quotes, CancellationToken ct = default)
    {
        try
        {
            if (quotes == null || quotes.Count == 0)
                return false;

            var asset = await assets.GetByTickerAsync(ticker.ToUpper(), ct);
            if (asset == null)
            {
                asset = Asset.Create(ticker, null);
                await assets.AddAsync(asset, ct);

                logger.LogInformation("Creado nuevo asset: {Ticker}", asset.Ticker);
            }

            var knownDates = new HashSet<DateTime>(await marketData.GetExistingDatesAsync(asset.Id, ct));
            var missing = new List<MarketData>();

            foreach (var quote in quotes)
            {
                if (knownDates.Add(quote.Date.Date))
                    missing.Add(MarketData.Create(asset.Id, quote.Date, quote.Close));
            }

            if (missing.Count > 0)
            {
                await marketData.AddRangeAsync(missing, ct);
                logger.LogInformation(
                    "✅ {Count} cotizaciones guardadas en base de datos para {Ticker}", missing.Count, ticker);
            }
            else
            {
                logger.LogInformation("No hay nuevas cotizaciones para guardar para {Ticker}", ticker);
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error guardando cotizaciones para {Ticker}", ticker);
            return false;
        }
    }
}
