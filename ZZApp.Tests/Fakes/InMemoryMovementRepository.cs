using ZZApp.Application.Movements;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>List-backed stand-in for the movement repository, for use-case tests.</summary>
public sealed class InMemoryMovementRepository : IMovementRepository
{
    private int _nextId = 1;

    public List<Movement> Items { get; } = [];

    public int SaveCount { get; private set; }

    public Task<Movement?> GetByIdAsync(int id, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(m => m.Id == id));

    public Task<StockMovementViewModel?> GetDetailsAsync(int id, CancellationToken ct) =>
        Task.FromResult(Items.Where(m => m.Id == id).Select(ToViewModel).FirstOrDefault());

    public Task<StockMovementPagedResult> GetPageAsync(StockMovementFilterViewModel filter, CancellationToken ct)
    {
        var matching = Items.Where(m => filter.UserId == null || m.UserId == filter.UserId).ToList();
        return Task.FromResult(new StockMovementPagedResult
        {
            Data = matching.Select(ToViewModel).ToList(),
            Total = matching.Count,
            Page = filter.Page,
            PageSize = filter.PageSize
        });
    }

    public Task<IReadOnlyList<Movement>> GetForAssetAsync(int assetId, Guid userId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Movement>>(
            Items.Where(m => m.AssetId == assetId && m.UserId == userId).OrderBy(m => m.Date).ToList());

    public Task<IReadOnlyList<int>> GetAssetIdsForUserAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<int>>(
            Items.Where(m => m.UserId == userId).Select(m => m.AssetId).Distinct().ToList());

    public Task<IReadOnlyList<Guid>> GetUserIdsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Items.Select(m => m.UserId).Distinct().ToList());

    public Task AddAsync(Movement movement, CancellationToken ct)
    {
        typeof(Movement).GetProperty(nameof(Movement.Id))!.SetValue(movement, _nextId++);
        Items.Add(movement);
        SaveCount++;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Movement movement, CancellationToken ct)
    {
        SaveCount++;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Movement movement, CancellationToken ct)
    {
        Items.Remove(movement);
        SaveCount++;
        return Task.CompletedTask;
    }

    private static StockMovementViewModel ToViewModel(Movement m) => new()
    {
        Id = m.Id,
        AssetId = m.AssetId,
        Operation = (int)m.Operation,
        Date = m.Date,
        Quantity = m.Quantity,
        Price = m.Price,
        Type = (int)m.Type,
        CurrencyId = m.CurrencyId
    };
}
