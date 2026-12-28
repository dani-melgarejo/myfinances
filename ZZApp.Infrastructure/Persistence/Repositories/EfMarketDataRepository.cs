using Microsoft.EntityFrameworkCore;
using ZZApp.Application.MarketPrices;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfMarketDataRepository(ApplicationDbContext context) : IMarketDataRepository
{
    public Task<MarketData?> GetByIdAsync(int id, CancellationToken ct) =>
        context.MarketData.Include(md => md.Asset).FirstOrDefaultAsync(md => md.Id == id, ct);

    public Task<MarketData?> GetLastForAssetAsync(int assetId, CancellationToken ct) =>
        context.MarketData
            .Where(md => md.AssetId == assetId)
            .OrderByDescending(md => md.Date)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<MarketData>> GetForAssetAsync(int assetId, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var query = context.MarketData
            .Include(md => md.Asset)
            .Where(md => md.AssetId == assetId);

        if (from.HasValue)
            query = query.Where(md => md.Date >= from.Value.Date);

        if (to.HasValue)
            query = query.Where(md => md.Date <= to.Value.Date);

        return await query.OrderByDescending(md => md.Date).ToListAsync(ct);
    }

    public async Task<MarketDataPagedResult> GetPageAsync(MarketDataFilterViewModel filter, CancellationToken ct)
    {
        var query = context.MarketData
            .Include(md => md.Asset)
            .AsQueryable();

        // Aplicar filtros
        if (filter.AssetId.HasValue)
        {
            query = query.Where(md => md.AssetId == filter.AssetId.Value);
        }

        if (!string.IsNullOrEmpty(filter.Ticker))
        {
            query = query.Where(md => md.Asset!.Ticker.Contains(filter.Ticker));
        }

        if (filter.FechaDesde.HasValue)
        {
            query = query.Where(md => md.Date >= filter.FechaDesde.Value.Date);
        }

        if (filter.FechaHasta.HasValue)
        {
            query = query.Where(md => md.Date <= filter.FechaHasta.Value.Date);
        }

        // Aplicar ordenamiento
        query = filter.SortBy?.ToLower() switch
        {
            "ticker" => filter.SortDirection == "asc"
                ? query.OrderBy(md => md.Asset!.Ticker)
                : query.OrderByDescending(md => md.Asset!.Ticker),
            "closeprice" => filter.SortDirection == "asc"
                ? query.OrderBy(md => md.Close)
                : query.OrderByDescending(md => md.Close),
            _ => filter.SortDirection == "asc"
                ? query.OrderBy(md => md.Date)
                : query.OrderByDescending(md => md.Date)
        };

        // Contar total
        var total = await query.CountAsync(ct);

        // Aplicar paginación
        var data = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(md => new MarketDataViewModel
            {
                Id = md.Id,
                AssetId = md.AssetId,
                Ticker = md.Asset!.Ticker,
                Date = md.Date,
                Close = md.Close
            })
            .ToListAsync(ct);

        return new MarketDataPagedResult
        {
            Data = data,
            Total = total,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalPages = (int)Math.Ceiling((double)total / filter.PageSize)
        };
    }

    public async Task<IReadOnlySet<DateTime>> GetExistingDatesAsync(int assetId, CancellationToken ct)
    {
        var dates = await context.MarketData
            .Where(md => md.AssetId == assetId)
            .Select(md => md.Date)
            .ToListAsync(ct);

        return dates.ToHashSet();
    }

    public async Task AddAsync(MarketData item, CancellationToken ct)
    {
        context.MarketData.Add(item);
        await context.SaveChangesAsync(ct);
    }

    public async Task AddRangeAsync(IReadOnlyCollection<MarketData> items, CancellationToken ct)
    {
        context.MarketData.AddRange(items);
        await context.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(MarketData item, CancellationToken ct) => context.SaveChangesAsync(ct);

    public async Task DeleteAsync(MarketData item, CancellationToken ct)
    {
        context.MarketData.Remove(item);
        await context.SaveChangesAsync(ct);
    }
}
