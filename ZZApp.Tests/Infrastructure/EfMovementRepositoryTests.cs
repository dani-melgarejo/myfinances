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
            $"INSERT INTO movements (asset_id, Operation, Date, Quantity, Price, Type, currency_id, UserId) VALUES ({_ids.Sp500Id}, 2, '2025-01-02', 0, -1, 0, NULL, 'u1')");

        var rows = await new EfMovementRepository(db).GetForAssetAsync(_ids.Sp500Id, "u1", default);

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
            $"INSERT INTO movements (asset_id, Operation, Date, Quantity, Price, Type, currency_id, UserId) VALUES ({_ids.Sp500Id}, 2, '2025-01-02', 0, -1, 0, NULL, 'u1')");
        var repository = new EfMovementRepository(db);

        var page = await repository.GetPageAsync(
            new StockMovementFilterViewModel { AssetId = _ids.Sp500Id, UserId = "u1" }, default);

        var listed = Assert.Single(page.Data);
        Assert.Equal(2, listed.Operation);
        Assert.Equal(0m, listed.Quantity);
        Assert.Equal(-1m, (await repository.GetDetailsAsync(listed.Id, default))?.Price);
    }

    [Fact]
    public async Task GetForAsset_returns_the_users_movements_ordered_by_date()
    {
        using var db = _fixture.CreateContext();

        var rows = await new EfMovementRepository(db).GetForAssetAsync(_ids.AaaId, "u1", default);

        Assert.Equal([10m, 5m, -3m], rows.Select(m => m.SignedQuantity));
        Assert.Empty(await new EfMovementRepository(db).GetForAssetAsync(_ids.AaaId, "other", default));
    }

    [Fact]
    public async Task GetPage_totals()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { AssetId = _ids.AaaId, UserId = "u1" }, default);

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

        var mine = await repository.GetPageAsync(new StockMovementFilterViewModel { UserId = "u1" }, default);
        var theirs = await repository.GetPageAsync(new StockMovementFilterViewModel { UserId = "other" }, default);

        Assert.Equal(4, mine.Total);
        Assert.Equal(0, theirs.Total);
        Assert.Equal(0m, theirs.TotalInvested);
    }

    [Fact]
    public async Task GetPage_filters_by_operation_and_sorts_by_quantity()
    {
        using var db = _fixture.CreateContext();

        var page = await new EfMovementRepository(db).GetPageAsync(
            new StockMovementFilterViewModel { UserId = "u1", Operation = 0, SortBy = "Quantity", SortDirection = "asc" }, default);

        Assert.Equal([2m, 5m, 10m], page.Data.Select(m => m.Quantity));
    }

    [Fact]
    public async Task GetDetails_falls_back_to_USD_symbol_when_currency_null()
    {
        using var db = _fixture.CreateContext();
        var repository = new EfMovementRepository(db);
        var aaa = (await repository.GetForAssetAsync(_ids.AaaId, "u1", default))[0];
        var bbb = (await repository.GetForAssetAsync(_ids.BbbId, "u1", default))[0];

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

        var ids = await new EfMovementRepository(db).GetAssetIdsForUserAsync("u1", default);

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
                _ids.BbbId, MovementOperation.Sell, PortfolioSeed.Day(3), 1m, 21m, MovementType.Stock, 2, "u1");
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
}
