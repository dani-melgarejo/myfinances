using ZZApp.Application.MarketPrices;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>List-backed stand-in for the market data repository; reads attach the asset from the given asset repository.</summary>
public sealed class InMemoryMarketDataRepository(InMemoryAssetRepository assets) : IMarketDataRepository
{
    private int _nextId = 1;

    public List<MarketData> Items { get; } = [];

    public Task<MarketData?> GetByIdAsync(int id, CancellationToken ct) =>
        Task.FromResult(WithAsset(Items.FirstOrDefault(m => m.Id == id)));

    public Task<MarketData?> GetLastForAssetAsync(int assetId, CancellationToken ct) =>
        Task.FromResult(Items.Where(m => m.AssetId == assetId).OrderByDescending(m => m.Date).FirstOrDefault());

    public Task<IReadOnlyList<MarketData>> GetForAssetAsync(int assetId, DateTime? from, DateTime? to, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<MarketData>>(Items
            .Where(m => m.AssetId == assetId)
            .Where(m => from == null || m.Date >= from.Value.Date)
            .Where(m => to == null || m.Date <= to.Value.Date)
            .OrderByDescending(m => m.Date)
            .Select(m => WithAsset(m)!)
            .ToList());

    public Task<MarketDataPagedResult> GetPageAsync(MarketDataFilterViewModel filter, CancellationToken ct)
    {
        var matching = Items
            .Where(m => filter.AssetId == null || m.AssetId == filter.AssetId)
            .OrderByDescending(m => m.Date)
            .ToList();

        return Task.FromResult(new MarketDataPagedResult
        {
            Data = matching
                .Skip((filter.Page - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(m => new MarketDataViewModel
                {
                    Id = m.Id, AssetId = m.AssetId, Ticker = WithAsset(m)!.Asset!.Ticker, Date = m.Date, Close = m.Close
                })
                .ToList(),
            Total = matching.Count,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalPages = (int)Math.Ceiling((double)matching.Count / filter.PageSize)
        });
    }

    public Task<IReadOnlySet<DateTime>> GetExistingDatesAsync(int assetId, CancellationToken ct) =>
        Task.FromResult<IReadOnlySet<DateTime>>(Items.Where(m => m.AssetId == assetId).Select(m => m.Date).ToHashSet());

    public Task AddAsync(MarketData item, CancellationToken ct)
    {
        typeof(MarketData).GetProperty(nameof(MarketData.Id))!.SetValue(item, _nextId++);
        Items.Add(item);
        return Task.CompletedTask;
    }

    public async Task AddRangeAsync(IReadOnlyCollection<MarketData> items, CancellationToken ct)
    {
        foreach (var item in items)
            await AddAsync(item, ct);
    }

    public Task UpdateAsync(MarketData item, CancellationToken ct) => Task.CompletedTask;

    public Task DeleteAsync(MarketData item, CancellationToken ct)
    {
        Items.Remove(item);
        return Task.CompletedTask;
    }

    private MarketData? WithAsset(MarketData? item)
    {
        if (item is not null)
            typeof(MarketData).GetProperty(nameof(MarketData.Asset))!
                .SetValue(item, assets.Items.FirstOrDefault(a => a.Id == item.AssetId));

        return item;
    }
}
