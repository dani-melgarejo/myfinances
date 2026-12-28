using ZZApp.Domain;

namespace ZZApp.Application.Assets;

/// <summary>What the asset use cases need from storage.</summary>
public interface IAssetRepository
{
    /// <summary>Asset with its currency, or null.</summary>
    Task<Asset?> GetByIdAsync(int id, CancellationToken ct);

    /// <summary>Asset with exactly this ticker, or null.</summary>
    Task<Asset?> GetByTickerAsync(string ticker, CancellationToken ct);

    /// <summary>Assets with the given ids, with their currencies.</summary>
    Task<IReadOnlyList<Asset>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct);

    /// <summary>One page ordered by id, plus the total number of assets.</summary>
    Task<(IReadOnlyList<Asset> Items, int Total)> GetPageAsync(int page, int perPage, CancellationToken ct);

    /// <summary>Assets whose ticker contains the text, ordered by ticker.</summary>
    Task<IReadOnlyList<Asset>> SearchAsync(string query, int limit, CancellationToken ct);

    /// <summary>True when a movement, market data row or possession refers to the asset.</summary>
    Task<bool> IsInUseAsync(int id, CancellationToken ct);

    Task AddAsync(Asset asset, CancellationToken ct);

    Task UpdateAsync(Asset asset, CancellationToken ct);

    Task DeleteAsync(Asset asset, CancellationToken ct);
}
