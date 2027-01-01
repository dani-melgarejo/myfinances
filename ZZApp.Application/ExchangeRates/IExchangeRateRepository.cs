using ZZApp.Domain;

namespace ZZApp.Application.ExchangeRates;

public interface IExchangeRateRepository
{
    /// <summary>Returns the rate flagged as latest for the currency pair, or null.</summary>
    Task<CurrencyExchangeRate?> GetLatestAsync(byte fromCurrencyId, byte toCurrencyId, CancellationToken ct);

    /// <summary>Demotes every current latest rate of the pair and stores the new one, in a single save.</summary>
    Task ReplaceLatestAsync(CurrencyExchangeRate newLatest, DateTime utcNow, CancellationToken ct);
}
