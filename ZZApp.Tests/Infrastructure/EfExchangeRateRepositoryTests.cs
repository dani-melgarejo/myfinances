using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfExchangeRateRepositoryTests : IDisposable
{
    private static readonly DateTime Now = new(2025, 1, 8, 15, 0, 0, DateTimeKind.Utc);
    private readonly SqlServerFixture _fixture = new();

    public EfExchangeRateRepositoryTests()
    {
        using var db = _fixture.CreateContext();
        PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task ReplaceLatest_leaves_exactly_one_latest_row_per_pair()
    {
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfExchangeRateRepository(db);
            await repository.ReplaceLatestAsync(CurrencyExchangeRate.CreateLatest(1, 2, 0.6m, "Test", Now), Now, default);
        }

        using var check = _fixture.CreateContext();
        var rows = await check.CurrencyExchangeRates
            .Where(r => r.FromCurrencyId == 1 && r.ToCurrencyId == 2)
            .ToListAsync();

        Assert.Equal(2, rows.Count);
        var latest = Assert.Single(rows, r => r.IsLatest);
        Assert.Equal(0.6m, latest.Rate);
        var old = Assert.Single(rows, r => !r.IsLatest);
        Assert.Equal(0.5m, old.Rate);
        Assert.Equal(Now, old.UpdatedAt);
    }

    [Fact]
    public async Task GetLatest_returns_the_latest_row_of_the_pair()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfExchangeRateRepository(db);

        var latest = await repository.GetLatestAsync(1, 2, default);

        Assert.Equal(0.5m, latest?.Rate);
    }

    [Fact]
    public async Task GetLatest_returns_null_for_unknown_pair()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfExchangeRateRepository(db);

        Assert.Null(await repository.GetLatestAsync(2, 1, default));
    }
}
