using Microsoft.Extensions.Logging;
using ZZApp.Application.Common;
using ZZApp.Application.Currencies;
using ZZApp.Domain;

namespace ZZApp.Application.ExchangeRates;

public sealed class UpdateExchangeRates(
    IExchangeRateProvider provider,
    ICurrencyRepository currencies,
    IExchangeRateRepository exchangeRates,
    IClock clock,
    ILogger<UpdateExchangeRates> logger)
{
    private const string BaseCurrencyCode = "USD";

    /// <summary>Fetches the latest rates from USD and stores one latest rate per active currency, reporting what was added, updated and skipped.</summary>
    public async Task<ExchangeRateUpdateResponse> ExecuteAsync(ExchangeRateUpdateRequest? request, CancellationToken ct = default)
    {
        request ??= new ExchangeRateUpdateRequest();

        var response = new ExchangeRateUpdateResponse
        {
            UpdatedAt = clock.UtcNow,
            Source = request.Source
        };

        try
        {
            var rates = await provider.GetLatestRatesAsync(BaseCurrencyCode, ct);
            if (rates == null)
            {
                response.Error = "Failed to fetch exchange rates from API";
                return response;
            }

            var active = await currencies.GetActiveAsync(ct);
            var currencyIdByCode = active.ToDictionary(c => c.Code, c => c.Id);

            if (!currencyIdByCode.TryGetValue(BaseCurrencyCode, out var usdCurrencyId))
            {
                response.Error = "USD currency not found in database";
                return response;
            }

            foreach (var (toCurrencyCode, rate) in rates)
            {
                try
                {
                    await ProcessRateAsync(request, response, usdCurrencyId, currencyIdByCode, toCurrencyCode, rate, ct);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error processing rate for currency {Currency}", toCurrencyCode);
                    response.ErrorMessages.Add($"Error processing {toCurrencyCode}: {ex.Message}");
                }
            }

            response.Success = response.TotalRatesProcessed > 0;

            logger.LogInformation(
                "Exchange rate update completed. Processed: {Processed}, New: {New}, Updated: {Updated}, Skipped: {Skipped}, Errors: {Errors}",
                response.TotalRatesProcessed, response.NewRatesAdded, response.RatesUpdated,
                response.RatesSkipped, response.ErrorMessages.Count);

            return response;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating exchange rates");
            response.Error = ex.Message;
            return response;
        }
    }

    private async Task ProcessRateAsync(
        ExchangeRateUpdateRequest request,
        ExchangeRateUpdateResponse response,
        int usdCurrencyId,
        Dictionary<string, int> currencyIdByCode,
        string toCurrencyCode,
        decimal rate,
        CancellationToken ct)
    {
        if (!currencyIdByCode.TryGetValue(toCurrencyCode, out var toCurrencyId))
        {
            Skip(response, $"{toCurrencyCode} (not in database)");
            return;
        }

        if (request.SpecificCurrencies != null && !request.SpecificCurrencies.Contains(toCurrencyCode))
        {
            Skip(response, $"{toCurrencyCode} (not in filter)");
            return;
        }

        if (toCurrencyCode == BaseCurrencyCode)
        {
            Skip(response, "USD (base currency)");
            return;
        }

        var now = clock.UtcNow;
        var existing = await exchangeRates.GetLatestAsync(usdCurrencyId, toCurrencyId, ct);

        if (existing != null
            && existing.Date.Date == now.Date
            && Math.Abs(existing.Rate - rate) < 0.00000001m
            && !request.OverwriteExisting)
        {
            Skip(response, $"{toCurrencyCode} (already up to date)");
            return;
        }

        var newLatest = CurrencyExchangeRate.CreateLatest(usdCurrencyId, toCurrencyId, rate, request.Source, now);
        await exchangeRates.ReplaceLatestAsync(newLatest, now, ct);

        response.ProcessedCurrencies.Add(toCurrencyCode);
        if (existing != null)
            response.RatesUpdated++;
        else
            response.NewRatesAdded++;
        response.TotalRatesProcessed++;

        logger.LogDebug("Updated exchange rate: USD to {Currency} = {Rate}", toCurrencyCode, rate);
    }

    private static void Skip(ExchangeRateUpdateResponse response, string reason)
    {
        response.SkippedCurrencies.Add(reason);
        response.RatesSkipped++;
    }
}
