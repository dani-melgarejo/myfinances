using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfPossessionRepositoryTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly PortfolioSeed.Ids _ids;

    public EfPossessionRepositoryTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        db.Users.Add(new ZZApp.Infrastructure.Identity.ApplicationUser { Id = PortfolioSeed.OtherUserId, UserName = "other", Name = "Other" });
        db.SaveChanges();
    }

    public void Dispose() => _fixture.Dispose();

    private static Possession New(int assetId, int day, decimal quantity, Guid userId, byte? currencyId = null) =>
        Possession.Create(PortfolioSeed.Day(day), assetId, quantity, quantity * 10m, 0m, currencyId, userId);

    [Fact]
    public async Task Replace_swaps_only_the_rows_of_that_asset_and_user()
    {
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfPossessionRepository(db);
            await repository.ReplaceForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, [New(_ids.AaaId, 2, 1m, PortfolioSeed.UserId), New(_ids.AaaId, 3, 1m, PortfolioSeed.UserId)], default);
            await repository.ReplaceForAssetAsync(_ids.AaaId, PortfolioSeed.OtherUserId, [New(_ids.AaaId, 2, 7m, PortfolioSeed.OtherUserId)], default);
            await repository.ReplaceForAssetAsync(_ids.BbbId, PortfolioSeed.UserId, [New(_ids.BbbId, 2, 8m, PortfolioSeed.UserId)], default);
        }

        using (var db = _fixture.CreateContext())
        {
            await new EfPossessionRepository(db).ReplaceForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, [New(_ids.AaaId, 6, 5m, PortfolioSeed.UserId)], default);
        }

        using var check = _fixture.CreateContext();
        var rows = await check.Possessions.OrderBy(p => p.Quantity).Select(p => new { p.AssetId, p.UserId, p.Quantity }).ToListAsync();
        Assert.Equal(
            [(_ids.AaaId, PortfolioSeed.UserId, 5m), (_ids.AaaId, PortfolioSeed.OtherUserId, 7m), (_ids.BbbId, PortfolioSeed.UserId, 8m)],
            rows.Select(r => (r.AssetId, r.UserId!, r.Quantity)));
    }

    [Fact]
    public async Task Replace_with_an_empty_list_removes_the_rows()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfPossessionRepository(db);
        await repository.ReplaceForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, [New(_ids.AaaId, 2, 1m, PortfolioSeed.UserId)], default);

        await repository.ReplaceForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, [], default);

        Assert.False(await db.Possessions.AnyAsync());
    }

    [Fact]
    public async Task SyncCurrency_sets_the_asset_currency_where_it_differs_and_returns_the_count()
    {
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfPossessionRepository(db);
            await repository.ReplaceForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, [New(_ids.AaaId, 2, 1m, PortfolioSeed.UserId, 2)], default);
            await repository.ReplaceForAssetAsync(
                _ids.BbbId, PortfolioSeed.UserId, [New(_ids.BbbId, 2, 1m, PortfolioSeed.UserId, null), New(_ids.BbbId, 3, 1m, PortfolioSeed.UserId, 2)], default);
        }

        int changed;
        using (var db = _fixture.CreateContext())
        {
            changed = await new EfPossessionRepository(db).SyncCurrencyWithAssetsAsync(default);
        }

        using var check = _fixture.CreateContext();
        Assert.Equal(2, changed);
        Assert.All(check.Possessions.Where(p => p.AssetId == _ids.AaaId), p => Assert.Null(p.CurrencyId));
        Assert.All(check.Possessions.Where(p => p.AssetId == _ids.BbbId), p => Assert.Equal((byte?)2, p.CurrencyId));
    }
}
