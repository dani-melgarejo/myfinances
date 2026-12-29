using System.Diagnostics.CodeAnalysis;
using OoplesFinance.YahooFinanceAPI;
using OoplesFinance.YahooFinanceAPI.Enums;
using ZZApp.Application.MarketPrices;

namespace ZZApp.Infrastructure.MarketPrices;

[ExcludeFromCodeCoverage]
public sealed class YahooMarketPriceProvider : IMarketPriceProvider
{
    private const string NoDataMessage = "Requested Information Not Available On Yahoo Finance";

    public async Task<IReadOnlyList<DailyPrice>> GetDailyPricesAsync(string ticker, DateTime from, CancellationToken ct)
    {
        try
        {
            var rows = await new YahooClient().GetHistoricalDataAsync(ticker, DataFrequency.Daily, from);

            return rows
                .Select(row => new DailyPrice(
                    row.Date.Date,
                    Convert.ToDecimal(row.Close),
                    row.Open != 0 ? Convert.ToDecimal(row.Open) : null,
                    row.High != 0 ? Convert.ToDecimal(row.High) : null,
                    row.Low != 0 ? Convert.ToDecimal(row.Low) : null,
                    row.Volume))
                .ToList();
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains(NoDataMessage))
        {
            throw new MarketDataUnavailableException(ex.Message, ex);
        }
    }
}
