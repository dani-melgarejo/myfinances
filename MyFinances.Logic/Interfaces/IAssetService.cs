using ZZApp.Domain;

namespace MyFinances.Logic.Interfaces;

public interface IAssetService
{
    Task<IEnumerable<Asset>> GetAssetsByIdsAsync(IEnumerable<int> assetIds);
}
