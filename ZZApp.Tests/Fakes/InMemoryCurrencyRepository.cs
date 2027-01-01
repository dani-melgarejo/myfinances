using ZZApp.Application.Currencies;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>List-backed stand-in for the currency repository, for use-case tests.</summary>
public sealed class InMemoryCurrencyRepository : ICurrencyRepository
{
    public List<Currency> Items { get; } = [];

    /// <summary>When set, every call throws it, to simulate a database failure.</summary>
    public Exception? FailWith { get; set; }

    public Task<IReadOnlyList<Currency>> GetActiveAsync(CancellationToken ct)
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<Currency>>(Items.Where(c => c.IsActive).OrderBy(c => c.Code).ToList());
    }

    public Task<Currency?> GetByIdAsync(byte id, CancellationToken ct)
    {
        ThrowIfFailing();
        return Task.FromResult(Items.FirstOrDefault(c => c.Id == id));
    }

    public Task<Currency?> GetDefaultAsync(CancellationToken ct)
    {
        ThrowIfFailing();
        return Task.FromResult(Items.FirstOrDefault(c => c.IsDefault && c.IsActive));
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
            throw FailWith;
    }
}
