using Microsoft.Extensions.Logging;
using ZZApp.Application.Assets;
using ZZApp.Application.Common;
using ZZApp.Application.MarketSchedules;
using ZZApp.Domain;

namespace ZZApp.Application.MarketPrices;

public sealed class ImportHistoricPrices(
    IAssetRepository assets,
    IMarketDataRepository marketData,
    IMarketPriceProvider provider,
    IMarketScheduleRepository marketSchedules,
    IClock clock,
    ILogger<ImportHistoricPrices> logger)
{
    /// <summary>Stores the asset's daily prices that are still missing, from <paramref name="dateFrom"/> up to <paramref name="dateTo"/> or, when null, the last day with a final closing price. An asset the source has no data for is skipped.</summary>
    public async Task ExecuteAsync(int assetId, DateTime dateFrom, DateTime? dateTo, CancellationToken ct = default)
    {
        try
        {
            var asset = await assets.GetByIdAsync(assetId, ct)
                        ?? throw new Exception($"Asset con ID {assetId} no encontrado");

            var marketHours = (await marketSchedules.GetAsync(ct)).Hours;
            var now = clock.UtcNow;
            var effectiveDateTo = dateTo ?? marketHours.EffectiveDataDateAt(now);

            logger.LogInformation(
                "Estado del mercado: {Estado}. Fecha efectiva para datos: {Fecha:yyyy-MM-dd}",
                marketHours.IsOpenAt(now) ? "ABIERTO" : "CERRADO", effectiveDateTo);

            IReadOnlyList<DailyPrice> prices;
            try
            {
                prices = await provider.GetDailyPricesAsync(asset.Ticker, dateFrom, ct);
            }
            catch (MarketDataUnavailableException)
            {
                logger.LogWarning("No hay datos disponibles en Yahoo Finance para {Ticker}. Se omite el asset.", asset.Ticker);
                return;
            }

            logger.LogInformation(
                "Obteniendo datos históricos para {Ticker} desde {Desde:yyyy-MM-dd} hasta {Hasta:yyyy-MM-dd}",
                asset.Ticker, dateFrom, effectiveDateTo);

            var knownDates = new HashSet<DateTime>(await marketData.GetExistingDatesAsync(assetId, ct));
            var missing = new List<MarketData>();

            foreach (var price in prices.Where(p => p.Date.Date <= effectiveDateTo.Date))
            {
                if (knownDates.Add(price.Date.Date))
                    missing.Add(MarketData.Create(assetId, price.Date, price.Close));
            }

            if (missing.Count > 0)
            {
                await marketData.AddRangeAsync(missing, ct);
                logger.LogInformation("✅ {Count} registros guardados para {Ticker}", missing.Count, asset.Ticker);
            }
            else
            {
                logger.LogInformation("No hay nuevos datos para {Ticker}", asset.Ticker);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo datos históricos para asset {AssetId}", assetId);
            throw;
        }
    }
}
