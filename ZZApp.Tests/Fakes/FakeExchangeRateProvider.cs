using ZZApp.Application.ExchangeRates;

namespace ZZApp.Tests.Fakes;

/// <summary>Exchange-rate provider that answers with whatever the test sets.</summary>
public sealed class FakeExchangeRateProvider : IExchangeRateProvider
{
    public IReadOnlyDictionary<string, decimal>? Rates { get; set; }

    /// <summary>When set, the call throws it, to simulate a network failure.</summary>
    public Exception? FailWith { get; set; }

    public string? RequestedBase { get; private set; }

    public Task<IReadOnlyDictionary<string, decimal>?> GetLatestRatesAsync(string baseCurrencyCode, CancellationToken ct)
    {
        RequestedBase = baseCurrencyCode;
        if (FailWith is not null)
            throw FailWith;

        return Task.FromResult(Rates);
    }
}
