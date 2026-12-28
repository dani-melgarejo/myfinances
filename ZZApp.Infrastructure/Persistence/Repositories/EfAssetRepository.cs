using Microsoft.EntityFrameworkCore;
using ZZApp.Application.Assets;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfAssetRepository(ApplicationDbContext context) : IAssetRepository
{
    public Task<Asset?> GetByIdAsync(int id, CancellationToken ct) =>
        context.Assets.Include(a => a.Currency).FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<Asset?> GetByTickerAsync(string ticker, CancellationToken ct) =>
        context.Assets.FirstOrDefaultAsync(a => a.Ticker == ticker, ct);

    public async Task<IReadOnlyList<Asset>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
            return [];

        return await context.Assets
            .Include(a => a.Currency)
            .Where(a => ids.Contains(a.Id))
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<Asset> Items, int Total)> GetPageAsync(int page, int perPage, CancellationToken ct)
    {
        var items = await context.Assets
            .Include(a => a.Currency)
            .OrderBy(a => a.Id)
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .ToListAsync(ct);

        var total = await context.Assets.CountAsync(ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<Asset>> SearchAsync(string query, int limit, CancellationToken ct) =>
        await context.Assets
            .Include(a => a.Currency)
            .Where(a => a.Ticker.Contains(query))
            .OrderBy(a => a.Ticker)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<bool> IsInUseAsync(int id, CancellationToken ct) =>
        await context.Movements.AnyAsync(m => m.AssetId == id, ct)
        || await context.MarketData.AnyAsync(md => md.AssetId == id, ct)
        || await context.Possessions.AnyAsync(p => p.AssetId == id, ct);

    public async Task AddAsync(Asset asset, CancellationToken ct)
    {
        context.Assets.Add(asset);
        await context.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Asset asset, CancellationToken ct) => context.SaveChangesAsync(ct);

    public async Task DeleteAsync(Asset asset, CancellationToken ct)
    {
        context.Assets.Remove(asset);
        await context.SaveChangesAsync(ct);
    }
}
