using ZZApp.Application.MarketPrices;

namespace ZZApp.Tests.Fakes;

/// <summary>Price provider that answers with whatever the test sets.</summary>
public sealed class FakeMarketPriceProvider : IMarketPriceProvider
{
    public List<DailyPrice> Prices { get; } = [];

    /// <summary>When set, the call throws it, to simulate a source failure.</summary>
    public Exception? FailWith { get; set; }

    public string? RequestedTicker { get; private set; }

    public DateTime? RequestedFrom { get; private set; }

    /// <summary>Every call received, in order.</summary>
    public List<(string Ticker, DateTime From)> Requests { get; } = [];

    /// <summary>Tickers the source answers "no data" for.</summary>
    public HashSet<string> UnavailableTickers { get; } = [];

    public Task<IReadOnlyList<DailyPrice>> GetDailyPricesAsync(string ticker, DateTime from, CancellationToken ct)
    {
        RequestedTicker = ticker;
        RequestedFrom = from;
        Requests.Add((ticker, from));
        if (UnavailableTickers.Contains(ticker))
            throw new MarketDataUnavailableException("no data for " + ticker, new InvalidOperationException());

        if (FailWith is not null)
            throw FailWith;

        return Task.FromResult<IReadOnlyList<DailyPrice>>(Prices.ToList());
    }
}
