using ZZApp.Domain;

namespace ZZApp.Application.Movements;

public interface IMovementRepository
{
    /// <summary>Returns the movement, or null.</summary>
    Task<Movement?> GetByIdAsync(int id, CancellationToken ct);

    /// <summary>Returns the movement with ticker and currency for display, or null.</summary>
    Task<StockMovementViewModel?> GetDetailsAsync(int id, CancellationToken ct);

    /// <summary>Returns one page of the grid plus the invested and sold totals of everything the filter matches.</summary>
    Task<StockMovementPagedResult> GetPageAsync(StockMovementFilterViewModel filter, CancellationToken ct);

    /// <summary>Returns one user's movements for one asset, oldest first.</summary>
    Task<IReadOnlyList<Movement>> GetForAssetAsync(int assetId, Guid userId, CancellationToken ct);

    /// <summary>Returns the id of every asset the user has movements for, each once.</summary>
    Task<IReadOnlyList<int>> GetAssetIdsForUserAsync(Guid userId, CancellationToken ct);

    /// <summary>Returns the id of every user that has movements, each once.</summary>
    Task<IReadOnlyList<Guid>> GetUserIdsAsync(CancellationToken ct);

    Task AddAsync(Movement movement, CancellationToken ct);

    Task UpdateAsync(Movement movement, CancellationToken ct);

    Task DeleteAsync(Movement movement, CancellationToken ct);
}
