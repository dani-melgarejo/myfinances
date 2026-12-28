using System.Text.Json;
using Microsoft.Extensions.Logging;
using ZZApp.Application.ExchangeRates;

namespace ZZApp.Infrastructure.ExchangeRates;

public sealed class ExchangeRateApiProvider(HttpClient httpClient, ILogger<ExchangeRateApiProvider> logger)
    : IExchangeRateProvider
{
    private const string ApiKey = "ac27b4e67166f936e3441a7c";
    private const string BaseUrl = "https://v6.exchangerate-api.com/v6";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public async Task<IReadOnlyDictionary<string, decimal>?> GetLatestRatesAsync(string baseCurrencyCode, CancellationToken ct)
    {
        try
        {
            var url = $"{BaseUrl}/{ApiKey}/latest/{baseCurrencyCode}";

            logger.LogInformation("Fetching exchange rates from: {Url}", url);

            var response = await httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();

            var jsonContent = await response.Content.ReadAsStringAsync(ct);
            var apiResponse = JsonSerializer.Deserialize<ExchangeRateApiResponse>(jsonContent, JsonOptions);

            if (apiResponse?.Result == "success")
            {
                logger.LogInformation("Successfully fetched {Count} exchange rates", apiResponse.ConversionRates?.Count ?? 0);
                return apiResponse.ConversionRates;
            }

            logger.LogError("API returned error result: {Result}", apiResponse?.Result);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching exchange rates from API");
            throw;
        }
    }
}
