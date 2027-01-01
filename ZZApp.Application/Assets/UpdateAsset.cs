namespace ZZApp.Application.Assets;

public sealed class UpdateAsset(IAssetRepository assets)
{
    /// <summary>Changes an asset; returns false when it does not exist.</summary>
    public async Task<bool> ExecuteAsync(int id, string ticker, byte? currencyId, CancellationToken ct = default)
    {
        var asset = await assets.GetByIdAsync(id, ct);
        if (asset == null)
            return false;

        asset.Update(ticker, currencyId);
        await assets.UpdateAsync(asset, ct);
        return true;
    }
}
