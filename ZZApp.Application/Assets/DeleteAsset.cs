namespace ZZApp.Application.Assets;

public sealed class DeleteAsset(IAssetRepository assets)
{
    /// <summary>Deletes an asset; returns false when it does not exist or is in use.</summary>
    public async Task<bool> ExecuteAsync(int id, CancellationToken ct = default)
    {
        var asset = await assets.GetByIdAsync(id, ct);
        if (asset == null)
            return false;

        if (await assets.IsInUseAsync(id, ct))
            return false;

        await assets.DeleteAsync(asset, ct);
        return true;
    }
}
