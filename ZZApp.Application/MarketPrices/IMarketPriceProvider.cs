namespace ZZApp.Application.MarketPrices;

public interface IMarketPriceProvider
{
    /// <summary>Daily prices from the given date. Throws MarketDataUnavailableException when the source has no data for the ticker.</summary>
    Task<IReadOnlyList<DailyPrice>> GetDailyPricesAsync(string ticker, DateTime from, CancellationToken ct);
}
