using ZZApp.Application.ExchangeRates;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>List-backed stand-in for the exchange-rate repository, for use-case tests.</summary>
public sealed class InMemoryExchangeRateRepository : IExchangeRateRepository
{
    public List<CurrencyExchangeRate> Items { get; } = [];

    public Task<CurrencyExchangeRate?> GetLatestAsync(byte fromCurrencyId, byte toCurrencyId, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(r =>
            r.FromCurrencyId == fromCurrencyId && r.ToCurrencyId == toCurrencyId && r.IsLatest));

    public Task ReplaceLatestAsync(CurrencyExchangeRate newLatest, DateTime utcNow, CancellationToken ct)
    {
        foreach (var current in Items.Where(r =>
                     r.FromCurrencyId == newLatest.FromCurrencyId && r.ToCurrencyId == newLatest.ToCurrencyId && r.IsLatest))
            current.Demote(utcNow);

        Items.Add(newLatest);
        return Task.CompletedTask;
    }
}
