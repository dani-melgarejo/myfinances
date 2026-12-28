using ZZApp.Application.Possessions;

namespace ZZApp.Tests.Fakes;

/// <summary>Records every possession rebuild that was asked for.</summary>
public sealed class FakePossessionRebuilder : IPossessionRebuilder
{
    public List<(int AssetId, string? UserId)> Calls { get; } = [];

    public Task RebuildForAssetAsync(int assetId, string userId, CancellationToken ct)
    {
        Calls.Add((assetId, userId));
        return Task.CompletedTask;
    }
}
