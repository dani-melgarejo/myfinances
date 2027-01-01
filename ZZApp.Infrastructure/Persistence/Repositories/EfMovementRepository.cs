using Microsoft.EntityFrameworkCore;
using ZZApp.Application.Movements;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfMovementRepository(ApplicationDbContext context) : IMovementRepository
{
    public Task<Movement?> GetByIdAsync(int id, CancellationToken ct) =>
        context.Movements.FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<StockMovementViewModel?> GetDetailsAsync(int id, CancellationToken ct) =>
        context.Movements
            .Where(m => m.Id == id)
            .Select(m => new StockMovementViewModel
            {
                Id = m.Id,
                AssetId = m.AssetId,
                Ticker = m.Asset!.Ticker,
                Operation = (int)m.Operation,
                Date = m.Date,
                Quantity = m.Quantity,
                Price = m.Price,
                Type = (int)m.Type,
                CurrencyId = m.CurrencyId,
                CurrencyCode = m.Currency != null ? m.Currency.Code : "USD",
                CurrencySymbol = m.Currency != null ? m.Currency.Symbol : "$"
            })
            .FirstOrDefaultAsync(ct);

    public async Task<StockMovementPagedResult> GetPageAsync(StockMovementFilterViewModel filter, CancellationToken ct)
    {
        var query = context.Movements
            .Include(m => m.Asset)
            .Include(m => m.Currency)
            .AsQueryable();

        // Aplicar filtros
        if (filter.AssetId.HasValue)
        {
            query = query.Where(m => m.AssetId == filter.AssetId.Value);
        }

        if (!string.IsNullOrEmpty(filter.Ticker))
        {
            query = query.Where(m => m.Asset!.Ticker.Contains(filter.Ticker));
        }

        if (filter.Operation.HasValue)
        {
            var operation = (MovementOperation)filter.Operation.Value;
            query = query.Where(m => m.Operation == operation);
        }

        if (filter.Type.HasValue)
        {
            var type = (MovementType)filter.Type.Value;
            query = query.Where(m => m.Type == type);
        }

        if (filter.UserId.HasValue)
        {
            query = query.Where(m => m.UserId == filter.UserId);
        }

        if (filter.FechaDesde.HasValue)
        {
            query = query.Where(m => m.Date >= filter.FechaDesde.Value.Date);
        }

        if (filter.FechaHasta.HasValue)
        {
            query = query.Where(m => m.Date <= filter.FechaHasta.Value.Date);
        }

        // Calcular totales antes de paginación
        var totalInvested = await query
            .Where(m => m.Operation == MovementOperation.Buy)
            .SumAsync(m => m.Quantity * m.Price, ct);

        var totalSold = await query
            .Where(m => m.Operation == MovementOperation.Sell)
            .SumAsync(m => m.Quantity * m.Price, ct);

        // Aplicar ordenamiento
        query = filter.SortBy?.ToLower() switch
        {
            "ticker" => filter.SortDirection == "asc"
                ? query.OrderBy(m => m.Asset!.Ticker)
                : query.OrderByDescending(m => m.Asset!.Ticker),
            "operation" => filter.SortDirection == "asc"
                ? query.OrderBy(m => m.Operation)
                : query.OrderByDescending(m => m.Operation),
            "quantity" => filter.SortDirection == "asc"
                ? query.OrderBy(m => m.Quantity)
                : query.OrderByDescending(m => m.Quantity),
            "price" => filter.SortDirection == "asc"
                ? query.OrderBy(m => m.Price)
                : query.OrderByDescending(m => m.Price),
            "type" => filter.SortDirection == "asc"
                ? query.OrderBy(m => m.Type)
                : query.OrderByDescending(m => m.Type),
            _ => filter.SortDirection == "asc"
                ? query.OrderBy(m => m.Date)
                : query.OrderByDescending(m => m.Date)
        };

        // Contar total
        var total = await query.CountAsync(ct);

        // Aplicar paginación
        var data = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(m => new StockMovementViewModel()
            {
                Id = m.Id,
                AssetId = m.AssetId,
                Ticker = m.Asset!.Ticker,
                Operation = (int)m.Operation,
                Date = m.Date,
                Quantity = m.Quantity,
                Price = m.Price,
                Type = (int)m.Type,
                CurrencyId = m.CurrencyId,
                CurrencyCode = m.Currency != null ? m.Currency.Code : "USD",
                CurrencySymbol = m.Currency != null ? m.Currency.Symbol : "$"
            })
            .ToListAsync(ct);

        return new StockMovementPagedResult
        {
            Data = data,
            Total = total,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalPages = (int)Math.Ceiling((double)total / filter.PageSize),
            TotalInvested = totalInvested,
            TotalSold = totalSold,
            NetInvestment = totalInvested - totalSold
        };
    }

    public async Task<IReadOnlyList<Movement>> GetForAssetAsync(int assetId, Guid userId, CancellationToken ct) =>
        await context.Movements
            .Where(m => m.AssetId == assetId && m.UserId == userId)
            .OrderBy(m => m.Date)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<int>> GetAssetIdsForUserAsync(Guid userId, CancellationToken ct) =>
        await context.Movements
            .Where(m => m.UserId == userId)
            .Select(m => m.AssetId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> GetUserIdsAsync(CancellationToken ct) =>
        await context.Movements
            .Select(m => m.UserId)
            .Distinct()
            .ToListAsync(ct);

    public async Task AddAsync(Movement movement, CancellationToken ct)
    {
        context.Movements.Add(movement);
        await context.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Movement movement, CancellationToken ct) => context.SaveChangesAsync(ct);

    public async Task DeleteAsync(Movement movement, CancellationToken ct)
    {
        context.Movements.Remove(movement);
        await context.SaveChangesAsync(ct);
    }
}
