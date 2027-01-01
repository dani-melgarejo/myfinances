using Microsoft.EntityFrameworkCore;
using ZZApp.Application.Currencies;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfCurrencyRepository(ApplicationDbContext context) : ICurrencyRepository
{
    public async Task<IReadOnlyList<Currency>> GetActiveAsync(CancellationToken ct) =>
        await context.Currencies
            .Where(c => c.IsActive)
            .OrderBy(c => c.Code)
            .ToListAsync(ct);

    public Task<Currency?> GetByIdAsync(byte id, CancellationToken ct) =>
        context.Currencies.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Currency?> GetDefaultAsync(CancellationToken ct) =>
        context.Currencies.FirstOrDefaultAsync(c => c.IsDefault && c.IsActive, ct);
}
