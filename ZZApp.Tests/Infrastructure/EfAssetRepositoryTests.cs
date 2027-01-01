using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfAssetRepositoryTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly PortfolioSeed.Ids _ids;

    public EfAssetRepositoryTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task IsInUse_is_true_for_asset_with_movements_and_false_for_new_asset()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfAssetRepository(db);
        var unused = Asset.Create("NEW", null);
        await repository.AddAsync(unused, default);

        Assert.True(await repository.IsInUseAsync(_ids.AaaId, default));
        Assert.False(await repository.IsInUseAsync(unused.Id, default));
    }

    [Fact]
    public async Task Search_matches_ticker_text_and_loads_currency()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfAssetRepository(db);

        var byA = await repository.SearchAsync("A", 10, default);
        var byB = await repository.SearchAsync("BB", 10, default);

        Assert.Equal("AAA", Assert.Single(byA).Ticker);
        Assert.Equal("EUR", Assert.Single(byB).Currency?.Code);
    }

    [Fact]
    public async Task GetByIds_returns_exactly_the_requested_assets()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfAssetRepository(db);

        var assets = await repository.GetByIdsAsync([_ids.AaaId, _ids.Sp500Id], default);

        Assert.Equal(new[] { "AAA", "^GSPC" }, assets.Select(a => a.Ticker).OrderBy(t => t, StringComparer.Ordinal));
        Assert.Empty(await repository.GetByIdsAsync([], default));
    }

    [Fact]
    public async Task Update_and_delete_persist()
    {
        int id;
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfAssetRepository(db);
            var asset = Asset.Create("tmp", null);
            await repository.AddAsync(asset, default);
            id = asset.Id;
            asset.Update("tmp2", 2);
            await repository.UpdateAsync(asset, default);
        }

        using (var db = _fixture.CreateContext())
        {
            var repository = new EfAssetRepository(db);
            var reloaded = await repository.GetByIdAsync(id, default);
            Assert.Equal("TMP2", reloaded!.Ticker);
            Assert.Equal((byte?)2, reloaded.CurrencyId);
            await repository.DeleteAsync(reloaded, default);
            Assert.Null(await repository.GetByIdAsync(id, default));
        }
    }
}
