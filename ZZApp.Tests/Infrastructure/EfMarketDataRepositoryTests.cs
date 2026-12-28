using ZZApp.Application.MarketPrices;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfMarketDataRepositoryTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly PortfolioSeed.Ids _ids;

    public EfMarketDataRepositoryTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task GetLastForAsset_returns_highest_date()
    {
        using var db = _fixture.CreateContext();

        var last = await new EfMarketDataRepository(db).GetLastForAssetAsync(_ids.AaaId, default);

        Assert.Equal(PortfolioSeed.Day(7), last?.Date);
    }

    [Fact]
    public async Task GetExistingDates_returns_all_dates_of_asset()
    {
        using var db = _fixture.CreateContext();

        var dates = await new EfMarketDataRepository(db).GetExistingDatesAsync(_ids.BbbId, default);

        Assert.Equal([PortfolioSeed.Day(2), PortfolioSeed.Day(3)], dates.Order());
    }

    [Fact]
    public async Task GetPage_sorts_by_date_descending_by_default()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMarketDataRepository(db).GetPageAsync(
            new MarketDataFilterViewModel { AssetId = _ids.AaaId, PageSize = 3 }, default);

        Assert.Equal(4, page.Total);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal([PortfolioSeed.Day(7), PortfolioSeed.Day(6), PortfolioSeed.Day(3)], page.Data.Select(d => d.Date));
        Assert.All(page.Data, d => Assert.Equal("AAA", d.Ticker));
    }

    [Fact]
    public async Task GetPage_filters_by_ticker_text_and_sorts_by_close_ascending()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMarketDataRepository(db).GetPageAsync(
            new MarketDataFilterViewModel { Ticker = "BB", SortBy = "ClosePrice", SortDirection = "asc" }, default);

        Assert.Equal([20m, 21m], page.Data.Select(d => d.Close));
    }

    [Fact]
    public async Task Add_update_and_delete_round_trip()
    {
        int id;
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfMarketDataRepository(db);
            var item = MarketData.Create(_ids.BbbId, PortfolioSeed.Day(6), 22m);
            await repository.AddAsync(item, default);
            id = item.Id;
            item.ChangeClose(23m);
            await repository.UpdateAsync(item, default);
        }

        using (var db = _fixture.CreateContext())
        {
            var repository = new EfMarketDataRepository(db);
            var stored = await repository.GetByIdAsync(id, default);
            Assert.Equal(23m, stored?.Close);
            Assert.Equal("BBB", stored?.Asset?.Ticker);
            await repository.DeleteAsync(stored!, default);
        }

        using var check = _fixture.CreateContext();
        Assert.Null(await new EfMarketDataRepository(check).GetByIdAsync(id, default));
    }

    [Fact]
    public async Task GetForAsset_returns_range_descending_with_asset()
    {
        using var db = _fixture.CreateContext();

        var rows = await new EfMarketDataRepository(db).GetForAssetAsync(
            _ids.AaaId, PortfolioSeed.Day(3), PortfolioSeed.Day(6), default);

        Assert.Equal([PortfolioSeed.Day(6), PortfolioSeed.Day(3)], rows.Select(r => r.Date));
        Assert.All(rows, r => Assert.Equal("AAA", r.Asset?.Ticker));
    }
}
