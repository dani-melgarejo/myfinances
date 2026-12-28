using Microsoft.Extensions.Logging;

namespace ZZApp.Application.MarketPrices;

public sealed class GetStockQuotes(IMarketPriceProvider provider, ILogger<GetStockQuotes> logger)
{
    /// <summary>Fetches the ticker's daily quotes from <paramref name="fechaDesde"/>, newest first. Failures come back in the response, not as exceptions.</summary>
    public async Task<StockQuoteResponseViewModel> ExecuteAsync(
        string ticker, DateTime fechaDesde, DateTime fechaHasta, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrEmpty(ticker))
            {
                return new StockQuoteResponseViewModel
                {
                    Success = false,
                    Error = "El ticker es requerido"
                };
            }

            if (fechaDesde > fechaHasta)
            {
                return new StockQuoteResponseViewModel
                {
                    Success = false,
                    Error = "La fecha desde no puede ser mayor a la fecha hasta"
                };
            }

            logger.LogInformation(
                "Obteniendo cotizaciones para {Ticker} desde {Desde:yyyy-MM-dd} hasta {Hasta:yyyy-MM-dd}",
                ticker, fechaDesde, fechaHasta);

            var prices = await provider.GetDailyPricesAsync(ticker.ToUpper(), fechaDesde, ct);

            var quotes = prices
                .OrderByDescending(p => p.Date)
                .Select(p => new StockQuoteResultViewModel
                {
                    Ticker = ticker.ToUpper(),
                    Date = p.Date.Date,
                    Close = p.Close,
                    Open = p.Open,
                    High = p.High,
                    Low = p.Low,
                    Volume = p.Volume
                })
                .ToList();

            logger.LogInformation("✅ Obtenidas {Count} cotizaciones para {Ticker}", quotes.Count, ticker);

            return new StockQuoteResponseViewModel
            {
                Success = true,
                Data = quotes,
                Total = quotes.Count
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo cotizaciones para {Ticker}", ticker);

            return new StockQuoteResponseViewModel
            {
                Success = false,
                Error = $"Error al obtener cotizaciones: {ex.Message}"
            };
        }
    }
}
