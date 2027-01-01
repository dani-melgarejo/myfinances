using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.Movements;
using ZZApp.Application.Possessions;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.Movements;

public class MovementUseCaseTests
{
    private static readonly DateTime Afternoon = new(2025, 1, 3, 15, 30, 0);

    private readonly InMemoryMovementRepository _movements = new();
    private readonly InMemoryAssetRepository _assets = new();
    private readonly InMemoryPossessionRepository _possessions = new();

    public MovementUseCaseTests()
    {
        for (var i = 0; i < 6; i++)
            _assets.AddAsync(Asset.Create($"A{i}", null), default).GetAwaiter().GetResult();
    }

    private AddMovement Add() => new(_movements);

    private UpdateMovement Update() => new(
        _movements,
        new RebuildPossessionsForAsset(
            _assets,
            new InMemoryMarketDataRepository(_assets),
            _movements,
            _possessions,
            NullLogger<RebuildPossessionsForAsset>.Instance),
        NullLogger<UpdateMovement>.Instance);

    private DeleteMovement Delete() => new(_movements, NullLogger<DeleteMovement>.Instance);

    private async Task<Movement> ExistingAsync()
    {
        await Add().ExecuteAsync(5, 0, Afternoon, 10m, 10m, 0, null, PortfolioSeed.UserId);
        return _movements.Items.Single();
    }

    [Fact]
    public async Task AddMovement_stores_the_movement_with_its_owner_and_day()
    {
        await Add().ExecuteAsync(5, 1, Afternoon, 3m, 12m, 0, 2, PortfolioSeed.UserId);

        var stored = Assert.Single(_movements.Items);
        Assert.Equal(5, stored.AssetId);
        Assert.Equal(MovementOperation.Sell, stored.Operation);
        Assert.Equal(Afternoon.Date, stored.Date);
        Assert.Equal(3m, stored.Quantity);
        Assert.Equal(12m, stored.Price);
        Assert.Equal((byte?)2, stored.CurrencyId);
        Assert.Equal(PortfolioSeed.UserId, stored.UserId);
    }

    [Fact]
    public async Task AddMovement_does_not_rebuild_possessions()
    {
        await Add().ExecuteAsync(5, 0, Afternoon, 10m, 10m, 0, null, PortfolioSeed.UserId);

        Assert.Empty(_possessions.Replacements);
    }

    [Fact]
    public async Task AddMovement_with_invalid_quantity_throws_and_saves_nothing()
    {
        var error = await Assert.ThrowsAsync<DomainException>(() =>
            Add().ExecuteAsync(5, 0, Afternoon, 0m, 10m, 0, null, PortfolioSeed.UserId));

        Assert.Equal("La cantidad debe ser mayor que cero.", error.Message);
        Assert.Empty(_movements.Items);
    }

    [Fact]
    public async Task UpdateMovement_rebuilds_possessions_for_asset_and_owner()
    {
        var existing = await ExistingAsync();
        var model = new StockMovementViewModel
        {
            Id = existing.Id, AssetId = 5, Operation = 1, Date = new DateTime(2025, 1, 6, 9, 0, 0), Quantity = 2m, Price = 11m
        };

        var updated = await Update().ExecuteAsync(model, PortfolioSeed.UserId);

        Assert.True(updated);
        Assert.Equal(MovementOperation.Sell, existing.Operation);
        Assert.Equal(new DateTime(2025, 1, 6), existing.Date);
        Assert.Equal(2m, existing.Quantity);
        Assert.Equal(11m, existing.Price);
        Assert.Equal([(5, PortfolioSeed.UserId)], _possessions.Replacements);
    }

    [Fact]
    public async Task UpdateMovement_returns_false_when_missing()
    {
        var updated = await Update().ExecuteAsync(new StockMovementViewModel { Id = 99, Quantity = 1m }, PortfolioSeed.UserId);

        Assert.False(updated);
        Assert.Empty(_possessions.Replacements);
    }

    [Fact]
    public async Task UpdateMovement_with_invalid_quantity_throws_and_saves_nothing()
    {
        var existing = await ExistingAsync();
        var savesBefore = _movements.SaveCount;
        var model = new StockMovementViewModel { Id = existing.Id, AssetId = 5, Date = Afternoon, Quantity = -1m, Price = 11m };

        await Assert.ThrowsAsync<DomainException>(() => Update().ExecuteAsync(model, PortfolioSeed.UserId));

        Assert.Equal(10m, existing.Quantity);
        Assert.Equal(savesBefore, _movements.SaveCount);
        Assert.Empty(_possessions.Replacements);
    }

    [Fact]
    public async Task DeleteMovement_does_not_rebuild_possessions()
    {
        var existing = await ExistingAsync();

        var deleted = await Delete().ExecuteAsync(existing.Id, PortfolioSeed.UserId);

        Assert.True(deleted);
        Assert.Empty(_movements.Items);
        Assert.Empty(_possessions.Replacements);
    }

    [Fact]
    public async Task DeleteMovement_returns_false_when_missing() => Assert.False(await Delete().ExecuteAsync(99, PortfolioSeed.UserId));

    [Fact]
    public async Task UpdateMovement_of_another_users_movement_returns_false_and_changes_nothing()
    {
        var existing = await ExistingAsync();
        var savesBefore = _movements.SaveCount;
        var model = new StockMovementViewModel { Id = existing.Id, AssetId = 5, Date = Afternoon, Quantity = 2m, Price = 11m };

        var updated = await Update().ExecuteAsync(model, PortfolioSeed.OtherUserId);

        Assert.False(updated);
        Assert.Equal(10m, existing.Quantity);
        Assert.Equal(savesBefore, _movements.SaveCount);
        Assert.Empty(_possessions.Replacements);
    }

    [Fact]
    public async Task DeleteMovement_of_another_users_movement_returns_false_and_keeps_it()
    {
        var existing = await ExistingAsync();

        var deleted = await Delete().ExecuteAsync(existing.Id, PortfolioSeed.OtherUserId);

        Assert.False(deleted);
        Assert.Single(_movements.Items);
    }

    [Fact]
    public async Task GetMovement_of_another_users_movement_returns_null()
    {
        var existing = await ExistingAsync();
        var useCase = new GetMovement(_movements, NullLogger<GetMovement>.Instance);

        Assert.Null(await useCase.ExecuteAsync(existing.Id, PortfolioSeed.OtherUserId));
    }

    [Fact]
    public async Task A_movement_without_owner_belongs_to_nobody()
    {
        _movements.Items.Add(TestMovements.Loaded(5, 0, Afternoon, 1m, 1m, userId: null));
        var orphanId = _movements.Items.Last().Id;
        var useCase = new GetMovement(_movements, NullLogger<GetMovement>.Instance);

        Assert.Null(await useCase.ExecuteAsync(orphanId, Guid.Empty));
        Assert.False(await Delete().ExecuteAsync(orphanId, Guid.Empty));
    }

    [Fact]
    public async Task GetMovement_returns_details_or_null()
    {
        var existing = await ExistingAsync();
        var useCase = new GetMovement(_movements, NullLogger<GetMovement>.Instance);

        Assert.Equal(10m, (await useCase.ExecuteAsync(existing.Id, PortfolioSeed.UserId))?.Quantity);
        Assert.Null(await useCase.ExecuteAsync(99, PortfolioSeed.UserId));
    }

    [Fact]
    public async Task GetMovementsPage_returns_what_the_repository_pages()
    {
        await ExistingAsync();
        await Add().ExecuteAsync(6, 0, Afternoon, 1m, 1m, 0, null, PortfolioSeed.OtherUserId);
        var useCase = new GetMovementsPage(_movements, NullLogger<GetMovementsPage>.Instance);

        var page = await useCase.ExecuteAsync(new StockMovementFilterViewModel { UserId = PortfolioSeed.UserId });

        Assert.Equal(1, page.Total);
    }
}
