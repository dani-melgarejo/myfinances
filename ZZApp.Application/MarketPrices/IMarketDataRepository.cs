using ZZApp.Domain;

namespace ZZApp.Application.MarketPrices;

public interface IMarketDataRepository
{
    /// <summary>Returns the row with its asset, or null.</summary>
    Task<MarketData?> GetByIdAsync(int id, CancellationToken ct);

    /// <summary>Returns the row with the highest date for the asset, or null.</summary>
    Task<MarketData?> GetLastForAssetAsync(int assetId, CancellationToken ct);

    /// <summary>Returns the asset's rows with their asset, newest first; both dates are inclusive and optional.</summary>
    Task<IReadOnlyList<MarketData>> GetForAssetAsync(int assetId, DateTime? from, DateTime? to, CancellationToken ct);

    /// <summary>Returns one page of the grid, filtered and sorted as the filter says.</summary>
    Task<MarketDataPagedResult> GetPageAsync(MarketDataFilterViewModel filter, CancellationToken ct);

    /// <summary>Returns every date that already has a row for the asset.</summary>
    Task<IReadOnlySet<DateTime>> GetExistingDatesAsync(int assetId, CancellationToken ct);

    Task AddAsync(MarketData item, CancellationToken ct);

    Task AddRangeAsync(IReadOnlyCollection<MarketData> items, CancellationToken ct);

    Task UpdateAsync(MarketData item, CancellationToken ct);

    Task DeleteAsync(MarketData item, CancellationToken ct);
}
