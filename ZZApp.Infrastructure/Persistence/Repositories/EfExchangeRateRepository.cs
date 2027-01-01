using Microsoft.EntityFrameworkCore;
using ZZApp.Application.ExchangeRates;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfExchangeRateRepository(ApplicationDbContext context) : IExchangeRateRepository
{
    public Task<CurrencyExchangeRate?> GetLatestAsync(byte fromCurrencyId, byte toCurrencyId, CancellationToken ct) =>
        context.CurrencyExchangeRates
            .Include(r => r.FromCurrency)
            .Include(r => r.ToCurrency)
            .FirstOrDefaultAsync(
                r => r.FromCurrencyId == fromCurrencyId && r.ToCurrencyId == toCurrencyId && r.IsLatest, ct);

    public async Task ReplaceLatestAsync(CurrencyExchangeRate newLatest, DateTime utcNow, CancellationToken ct)
    {
        var currentLatest = await context.CurrencyExchangeRates
            .Where(r => r.FromCurrencyId == newLatest.FromCurrencyId
                        && r.ToCurrencyId == newLatest.ToCurrencyId
                        && r.IsLatest)
            .ToListAsync(ct);

        foreach (var rate in currentLatest)
            rate.Demote(utcNow);

        context.CurrencyExchangeRates.Add(newLatest);
        await context.SaveChangesAsync(ct);
    }
}
