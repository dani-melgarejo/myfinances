using ZZApp.Application.Assets;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>List-backed stand-in for the asset repository, for use-case tests.</summary>
public sealed class InMemoryAssetRepository : IAssetRepository
{
    private int _nextId = 1;

    public List<Asset> Items { get; } = [];

    public HashSet<int> InUseIds { get; } = [];

    public Task<Asset?> GetByIdAsync(int id, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(a => a.Id == id));

    public Task<Asset?> GetByTickerAsync(string ticker, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(a => a.Ticker == ticker));

    public Task<IReadOnlyList<Asset>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Asset>>(Items.Where(a => ids.Contains(a.Id)).ToList());

    public Task<(IReadOnlyList<Asset> Items, int Total)> GetPageAsync(int page, int perPage, CancellationToken ct)
    {
        IReadOnlyList<Asset> items = Items.OrderBy(a => a.Id).Skip((page - 1) * perPage).Take(perPage).ToList();
        return Task.FromResult((items, Items.Count));
    }

    public Task<IReadOnlyList<Asset>> SearchAsync(string query, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Asset>>(
            Items.Where(a => a.Ticker.Contains(query)).OrderBy(a => a.Ticker).Take(limit).ToList());

    public Task<bool> IsInUseAsync(int id, CancellationToken ct) => Task.FromResult(InUseIds.Contains(id));

    public Task AddAsync(Asset asset, CancellationToken ct)
    {
        typeof(Asset).GetProperty(nameof(Asset.Id))!.SetValue(asset, _nextId++);
        Items.Add(asset);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Asset asset, CancellationToken ct) => Task.CompletedTask;

    public Task DeleteAsync(Asset asset, CancellationToken ct)
    {
        Items.Remove(asset);
        return Task.CompletedTask;
    }
}
