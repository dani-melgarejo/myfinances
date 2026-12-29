using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Infrastructure.ExchangeRates;

namespace ZZApp.Tests.Infrastructure;

public class ExchangeRateApiProviderTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? RequestedUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private static ExchangeRateApiProvider Provider(StubHandler handler) =>
        new(new HttpClient(handler), NullLogger<ExchangeRateApiProvider>.Instance);

    [Fact]
    public async Task Success_response_returns_the_conversion_rates()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"result":"success","base_code":"USD","conversion_rates":{"USD":1,"ARS":1050.5}}""");

        var rates = await Provider(handler).GetLatestRatesAsync("USD", default);

        Assert.NotNull(rates);
        Assert.Equal(2, rates.Count);
        Assert.Equal(1050.5m, rates["ARS"]);
        Assert.EndsWith("/latest/USD", handler.RequestedUri!.AbsolutePath);
    }

    [Fact]
    public async Task Error_result_returns_null()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"result":"error","error-type":"unsupported-code"}""");

        var rates = await Provider(handler).GetLatestRatesAsync("XXX", default);

        Assert.Null(rates);
    }

    [Fact]
    public async Task Http_failure_throws()
    {
        var handler = new StubHandler(HttpStatusCode.InternalServerError, "");

        await Assert.ThrowsAsync<HttpRequestException>(() => Provider(handler).GetLatestRatesAsync("USD", default));
    }

    [Fact]
    public void The_response_of_the_api_maps_every_field()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true
        };

        var response = JsonSerializer.Deserialize<ExchangeRateApiResponse>(
            """
            {
              "result": "success",
              "documentation": "https://www.exchangerate-api.com/docs",
              "terms_of_use": "https://www.exchangerate-api.com/terms",
              "time_last_update_unix": 1735689601,
              "time_last_update_utc": "Wed, 01 Jan 2025 00:00:01 +0000",
              "time_next_update_unix": 1735776001,
              "time_next_update_utc": "Thu, 02 Jan 2025 00:00:01 +0000",
              "base_code": "USD",
              "conversion_rates": { "USD": 1, "EUR": 0.96 }
            }
            """,
            options)!;

        Assert.Equal("success", response.Result);
        Assert.Equal("https://www.exchangerate-api.com/docs", response.Documentation);
        Assert.Equal("https://www.exchangerate-api.com/terms", response.TermsOfUse);
        Assert.Equal(1735689601, response.TimeLastUpdateUnix);
        Assert.Equal("Wed, 01 Jan 2025 00:00:01 +0000", response.TimeLastUpdateUtc);
        Assert.Equal(1735776001, response.TimeNextUpdateUnix);
        Assert.Equal("Thu, 02 Jan 2025 00:00:01 +0000", response.TimeNextUpdateUtc);
        Assert.Equal("USD", response.BaseCode);
        Assert.Equal(0.96m, response.ConversionRates["EUR"]);
    }
}
