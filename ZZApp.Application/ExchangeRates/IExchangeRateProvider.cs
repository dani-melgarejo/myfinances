namespace ZZApp.Application.ExchangeRates;

public interface IExchangeRateProvider
{
    /// <summary>Rates per currency code for one unit of the base currency; null when the provider reports failure.</summary>
    Task<IReadOnlyDictionary<string, decimal>?> GetLatestRatesAsync(string baseCurrencyCode, CancellationToken ct);
}
