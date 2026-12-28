using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfCurrencyRepositoryTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task GetActive_returns_the_seeded_currencies_ordered_by_code_without_inactive_ones()
    {
        using var db = _fixture.CreateContext();
        db.Currencies.Add(new Currency
        {
            Code = "AAA", Name = "Inactive", Symbol = "A", IsActive = false, CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var repository = new EfCurrencyRepository(db);

        var active = await repository.GetActiveAsync(default);

        Assert.Equal(20, active.Count);
        Assert.DoesNotContain(active, c => c.Code == "AAA");
        Assert.Equal(active.Select(c => c.Code).OrderBy(code => code, StringComparer.Ordinal), active.Select(c => c.Code));
    }

    [Fact]
    public async Task GetDefault_returns_usd_and_GetById_returns_null_for_unknown_id()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfCurrencyRepository(db);

        var byDefault = await repository.GetDefaultAsync(default);
        var euro = await repository.GetByIdAsync(2, default);
        var missing = await repository.GetByIdAsync(9999, default);

        Assert.Equal("USD", byDefault?.Code);
        Assert.Equal("EUR", euro?.Code);
        Assert.Null(missing);
    }
}
