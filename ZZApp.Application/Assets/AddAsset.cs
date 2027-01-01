using ZZApp.Domain;

namespace ZZApp.Application.Assets;

public sealed class AddAsset(IAssetRepository assets)
{
    /// <summary>Registers a new asset.</summary>
    public Task ExecuteAsync(string ticker, byte? currencyId, CancellationToken ct = default) =>
        assets.AddAsync(Asset.Create(ticker, currencyId), ct);
}
