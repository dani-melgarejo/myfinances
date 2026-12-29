using Microsoft.EntityFrameworkCore;
using ZZApp.Application.Movements;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfMovementRepositoryTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly PortfolioSeed.Ids _ids;

    public EfMovementRepositoryTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task Loads_rows_that_break_the_new_rules()
    {
        using var db = _fixture.CreateContext();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO movements (asset_id, Operation, Date, Quantity, Price, Type, currency_id, UserId) VALUES ({_ids.Sp500Id}, 2, '2025-01-02', 0, -1, 0, NULL, {PortfolioSeed.UserId})");

        var rows = await new EfMovementRepository(db).GetForAssetAsync(_ids.Sp500Id, PortfolioSeed.UserId, default);

        var row = Assert.Single(rows);
        Assert.Equal(0m, row.SignedQuantity);
        Assert.Equal(-1m, row.Price);
        Assert.Equal((MovementOperation)2, row.Operation);
    }

    [Fact]
    public async Task Rows_that_break_the_new_rules_appear_in_the_page_and_details()
    {
        using var db = _fixture.CreateContext();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO movements (asset_id, Operation, Date, Quantity, Price, Type, currency_id, UserId) VALUES ({_ids.Sp500Id}, 2, '2025-01-02', 0, -1, 0, NULL, {PortfolioSeed.UserId})");
        var repository = new EfMovementRepository(db);

        var page = await repository.GetPageAsync(
            new StockMovementFilterViewModel { AssetId = _ids.Sp500Id, UserId = PortfolioSeed.UserId }, default);

        var listed = Assert.Single(page.Data);
        Assert.Equal(2, listed.Operation);
        Assert.Equal(0m, listed.Quantity);
        Assert.Equal(-1m, (await repository.GetDetailsAsync(listed.Id, default))?.Price);
    }

    [Fact]
    public async Task GetForAsset_returns_the_users_movements_ordered_by_date()
    {
        using var db = _fixture.CreateContext();

        var rows = await new EfMovementRepository(db).GetForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, default);

        Assert.Equal([10m, 5m, -3m], rows.Select(m => m.SignedQuantity));
        Assert.Empty(await new EfMovementRepository(db).GetForAssetAsync(_ids.AaaId, PortfolioSeed.OtherUserId, default));
    }

    [Fact]
    public async Task GetPage_totals()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { AssetId = _ids.AaaId, UserId = PortfolioSeed.UserId }, default);

        Assert.Equal(157.5m, page.TotalInvested);
        Assert.Equal(36m, page.TotalSold);
        Assert.Equal(121.5m, page.NetInvestment);
        Assert.Equal(3, page.Total);
        Assert.Equal(PortfolioSeed.Day(7), page.Data.First().Date);
        Assert.All(page.Data, m => Assert.Equal("AAA", m.Ticker));
    }

    [Fact]
    public async Task GetPage_filters_by_user()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfMovementRepository(db);

        var mine = await repository.GetPageAsync(new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId }, default);
        var theirs = await repository.GetPageAsync(new StockMovementFilterViewModel { UserId = PortfolioSeed.OtherUserId }, default);

        Assert.Equal(4, mine.Total);
        Assert.Equal(0, theirs.Total);
        Assert.Equal(0m, theirs.TotalInvested);
    }

    [Fact]
    public async Task GetPage_filters_by_operation_and_sorts_by_quantity()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, Operation = 0, SortBy = "Quantity", SortDirection = "asc" }, default);

        Assert.Equal([2m, 5m, 10m], page.Data.Select(m => m.Quantity));
    }

    [Fact]
    public async Task GetDetails_falls_back_to_USD_symbol_when_currency_null()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfMovementRepository(db);
        var aaa = (await repository.GetForAssetAsync(_ids.AaaId, PortfolioSeed.UserId, default))[0];
        var bbb = (await repository.GetForAssetAsync(_ids.BbbId, PortfolioSeed.UserId, default))[0];

        var aaaDetails = await repository.GetDetailsAsync(aaa.Id, default);
        var bbbDetails = await repository.GetDetailsAsync(bbb.Id, default);

        Assert.Equal("USD", aaaDetails?.CurrencyCode);
        Assert.Equal("$", aaaDetails?.CurrencySymbol);
        Assert.Equal("AAA", aaaDetails?.Ticker);
        Assert.Equal("EUR", bbbDetails?.CurrencyCode);
        Assert.Null(await repository.GetDetailsAsync(9999, default));
    }

    [Fact]
    public async Task GetAssetIdsForUser_returns_each_asset_once()
    {
        using var db = _fixture.CreateContext();

        var ids = await new EfMovementRepository(db).GetAssetIdsForUserAsync(PortfolioSeed.UserId, default);

        Assert.Equal(new[] { _ids.AaaId, _ids.BbbId }.Order(), ids.Order());
    }

    [Fact]
    public async Task Add_update_and_delete_round_trip()
    {
        int id;
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfMovementRepository(db);
            var movement = Movement.Create(
                _ids.BbbId, MovementOperation.Sell, PortfolioSeed.Day(3), 1m, 21m, MovementType.Stock, 2, PortfolioSeed.UserId);
            await repository.AddAsync(movement, default);
            id = movement.Id;
            movement.Update(_ids.BbbId, MovementOperation.Sell, PortfolioSeed.Day(3), 1.5m, 21m, MovementType.Stock, 2);
            await repository.UpdateAsync(movement, default);
        }

        using (var db = _fixture.CreateContext())
        {
            var repository = new EfMovementRepository(db);
            var stored = await repository.GetByIdAsync(id, default);
            Assert.Equal(1.5m, stored?.Quantity);
            Assert.Equal(MovementOperation.Sell, stored?.Operation);
            await repository.DeleteAsync(stored!, default);
        }

        using var check = _fixture.CreateContext();
        Assert.Null(await new EfMovementRepository(check).GetByIdAsync(id, default));
    }

    [Fact]
    public async Task GetPage_filters_by_part_of_the_ticker()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, Ticker = "BB" }, default);

        Assert.Equal("BBB", Assert.Single(page.Data).Ticker);
    }

    [Fact]
    public async Task GetPage_filters_by_type()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfMovementRepository(db);

        var stocks = await repository.GetPageAsync(new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, Type = 0 }, default);
        var others = await repository.GetPageAsync(new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, Type = 1 }, default);

        Assert.Equal(4, stocks.Total);
        Assert.Equal(0, others.Total);
    }

    [Fact]
    public async Task GetPage_filters_by_date_range_including_both_ends()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfMovementRepository(db);

        var fromTheSixth = await repository.GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, FechaDesde = PortfolioSeed.Day(6).AddHours(10) }, default);
        var untilTheSixth = await repository.GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, FechaHasta = PortfolioSeed.Day(6).AddHours(10) }, default);
        var onlyTheSixth = await repository.GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, FechaDesde = PortfolioSeed.Day(6), FechaHasta = PortfolioSeed.Day(6) }, default);

        Assert.Equal([PortfolioSeed.Day(7), PortfolioSeed.Day(6)], fromTheSixth.Data.Select(m => m.Date));
        Assert.Equal(3, untilTheSixth.Total);
        Assert.Equal(5m, Assert.Single(onlyTheSixth.Data).Quantity);
    }

    [Theory]
    [InlineData("ticker", "asc", "AAA", "BBB")]
    [InlineData("ticker", "desc", "BBB", "AAA")]
    public async Task GetPage_sorts_by_ticker(string sortBy, string direction, string first, string last)
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, SortBy = sortBy, SortDirection = direction }, default);

        Assert.Equal(first, page.Data.First().Ticker);
        Assert.Equal(last, page.Data.Last().Ticker);
    }

    [Theory]
    [InlineData("asc", 0, 1)]
    [InlineData("desc", 1, 0)]
    public async Task GetPage_sorts_by_operation(string direction, int first, int last)
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, SortBy = "Operation", SortDirection = direction }, default);

        Assert.Equal(first, page.Data.First().Operation);
        Assert.Equal(last, page.Data.Last().Operation);
    }

    [Fact]
    public async Task GetPage_sorts_by_price_quantity_and_date_in_both_directions()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfMovementRepository(db);

        async Task<List<StockMovementViewModel>> SortedAsync(string sortBy, string direction) =>
            (await repository.GetPageAsync(
                new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, SortBy = sortBy, SortDirection = direction }, default))
            .Data.ToList();

        Assert.Equal([10m, 11.5m, 12m, 20m], (await SortedAsync("price", "asc")).Select(m => m.Price));
        Assert.Equal([20m, 12m, 11.5m, 10m], (await SortedAsync("price", "desc")).Select(m => m.Price));
        Assert.Equal([10m, 5m, 3m, 2m], (await SortedAsync("quantity", "desc")).Select(m => m.Quantity));
        Assert.Equal(PortfolioSeed.Day(2), (await SortedAsync("date", "asc"))[0].Date);
        Assert.Equal(PortfolioSeed.Day(7), (await SortedAsync("date", "desc"))[0].Date);
    }

    [Theory]
    [InlineData("asc")]
    [InlineData("desc")]
    public async Task GetPage_sorted_by_type_keeps_every_row(string direction)
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId, SortBy = "type", SortDirection = direction }, default);

        Assert.Equal(4, page.Data.Count());
        Assert.All(page.Data, m => Assert.Equal(0, m.Type));
    }
}
