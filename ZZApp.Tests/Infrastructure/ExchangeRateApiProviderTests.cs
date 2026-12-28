using System.Net;
using System.Text;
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
}
