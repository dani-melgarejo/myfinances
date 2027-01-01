using ZZApp.Domain;

namespace ZZApp.Application.Currencies;

public interface ICurrencyRepository
{
    /// <summary>Returns the active currencies ordered by code.</summary>
    Task<IReadOnlyList<Currency>> GetActiveAsync(CancellationToken ct);

    /// <summary>Returns the currency with that id, or null.</summary>
    Task<Currency?> GetByIdAsync(byte id, CancellationToken ct);

    /// <summary>Returns the active currency marked as default, or null.</summary>
    Task<Currency?> GetDefaultAsync(CancellationToken ct);
}
