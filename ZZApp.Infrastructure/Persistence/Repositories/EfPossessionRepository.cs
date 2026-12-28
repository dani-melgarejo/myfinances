using Microsoft.EntityFrameworkCore;
using ZZApp.Application.Possessions;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfPossessionRepository(ApplicationDbContext context) : IPossessionRepository
{
    public async Task ReplaceForAssetAsync(
        int assetId, string userId, IReadOnlyCollection<Possession> possessions, CancellationToken ct)
    {
        var existing = await context.Possessions
            .Where(p => p.AssetId == assetId && p.UserId == userId)
            .ToListAsync(ct);

        context.Possessions.RemoveRange(existing);
        context.Possessions.AddRange(possessions);
        await context.SaveChangesAsync(ct);
    }

    public async Task<int> SyncCurrencyWithAssetsAsync(CancellationToken ct)
    {
        var outdated = await context.Possessions
            .Include(p => p.Asset)
            .Where(p => p.Asset != null &&
                        (p.CurrencyId != p.Asset.CurrencyId ||
                         (p.CurrencyId == null && p.Asset.CurrencyId != null) ||
                         (p.CurrencyId != null && p.Asset.CurrencyId == null)))
            .ToListAsync(ct);

        foreach (var possession in outdated)
            possession.ChangeCurrency(possession.Asset!.CurrencyId);

        if (outdated.Count > 0)
            await context.SaveChangesAsync(ct);

        return outdated.Count;
    }
}
