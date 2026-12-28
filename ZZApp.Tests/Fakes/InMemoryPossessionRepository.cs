using ZZApp.Application.Possessions;
using ZZApp.Domain;

namespace ZZApp.Tests.Fakes;

/// <summary>List-backed stand-in for the possession repository, for use-case tests.</summary>
public sealed class InMemoryPossessionRepository : IPossessionRepository
{
    public List<Possession> Items { get; } = [];

    public List<(int AssetId, string UserId)> Replacements { get; } = [];

    public int SyncCalls { get; private set; }

    public int RowsChangedBySync { get; set; }

    public Task ReplaceForAssetAsync(int assetId, string userId, IReadOnlyCollection<Possession> possessions, CancellationToken ct)
    {
        Replacements.Add((assetId, userId));
        Items.RemoveAll(p => p.AssetId == assetId && p.UserId == userId);
        Items.AddRange(possessions);
        return Task.CompletedTask;
    }

    public Task<int> SyncCurrencyWithAssetsAsync(CancellationToken ct)
    {
        SyncCalls++;
        return Task.FromResult(RowsChangedBySync);
    }
}
