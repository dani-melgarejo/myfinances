using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence;
using MyFinances.Logic.Interfaces;

namespace MyFinances.Logic.Services;

public class AssetService : IAssetService
{
    private readonly ApplicationDbContext _context;

    public AssetService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Asset>> GetAssetsByIdsAsync(IEnumerable<int> assetIds)
    {
        var assetIdList = assetIds.ToList();
        if (!assetIdList.Any())
            return Enumerable.Empty<Asset>();

        return await _context.Assets
            .Include(a => a.Currency)
            .ToListAsync()
            .ContinueWith(t => t.Result.Where(a => assetIdList.Contains(a.Id)).ToList());
    }
}
