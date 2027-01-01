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

    public Task<Currency?> GetByIdAsync(int id, CancellationToken ct) =>
        // The key is a tinyint: an id outside its range cannot exist, and asking the database for it would overflow.
        id is < byte.MinValue or > byte.MaxValue
            ? Task.FromResult<Currency?>(null)
            : context.Currencies.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Currency?> GetDefaultAsync(CancellationToken ct) =>
        context.Currencies.FirstOrDefaultAsync(c => c.IsDefault && c.IsActive, ct);
}
