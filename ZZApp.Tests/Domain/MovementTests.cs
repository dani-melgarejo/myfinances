using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Domain;

public class MovementTests
{
    private static readonly DateTime Afternoon = new(2025, 1, 3, 15, 30, 0);

    private static Movement Create(decimal quantity = 4m, decimal price = 10m, MovementOperation operation = MovementOperation.Buy) =>
        Movement.Create(1, operation, Afternoon, quantity, price, MovementType.Stock, 2, PortfolioSeed.UserId);

    [Fact]
    public void Create_sets_every_field()
    {
        var movement = Create();

        Assert.Equal(1, movement.AssetId);
        Assert.Equal(MovementOperation.Buy, movement.Operation);
        Assert.Equal(4m, movement.Quantity);
        Assert.Equal(10m, movement.Price);
        Assert.Equal(MovementType.Stock, movement.Type);
        Assert.Equal((byte?)2, movement.CurrencyId);
        Assert.Equal(PortfolioSeed.UserId, movement.UserId);
    }

    [Fact]
    public void Create_rejects_zero_quantity()
    {
        var error = Assert.Throws<DomainException>(() => Create(quantity: 0m));

        Assert.Equal("La cantidad debe ser mayor que cero.", error.Message);
    }

    [Fact]
    public void Create_rejects_negative_quantity()
    {
        var error = Assert.Throws<DomainException>(() => Create(quantity: -5m));

        Assert.Equal("La cantidad debe ser mayor que cero.", error.Message);
    }

    [Fact]
    public void Create_rejects_negative_price()
    {
        var error = Assert.Throws<DomainException>(() => Create(price: -0.01m));

        Assert.Equal("El precio no puede ser negativo.", error.Message);
    }

    [Fact]
    public void Create_accepts_zero_price() => Assert.Equal(0m, Create(price: 0m).Price);

    [Fact]
    public void Create_drops_time_of_day() => Assert.Equal(Afternoon.Date, Create().Date);

    [Fact]
    public void Update_applies_the_same_rules()
    {
        var movement = Create();

        var quantityError = Assert.Throws<DomainException>(() =>
            movement.Update(1, MovementOperation.Buy, Afternoon, 0m, 10m, MovementType.Stock, null));
        var priceError = Assert.Throws<DomainException>(() =>
            movement.Update(1, MovementOperation.Buy, Afternoon, 4m, -1m, MovementType.Stock, null));

        Assert.Equal("La cantidad debe ser mayor que cero.", quantityError.Message);
        Assert.Equal("El precio no puede ser negativo.", priceError.Message);
        Assert.Equal(4m, movement.Quantity);
        Assert.Equal(10m, movement.Price);
    }

    [Fact]
    public void Update_stores_date_without_time()
    {
        var movement = Create();

        movement.Update(7, MovementOperation.Sell, new DateTime(2025, 1, 6, 9, 45, 0), 2m, 12m, MovementType.Stock, null);

        Assert.Equal(new DateTime(2025, 1, 6), movement.Date);
        Assert.Equal(7, movement.AssetId);
        Assert.Equal(MovementOperation.Sell, movement.Operation);
        Assert.Equal(2m, movement.Quantity);
        Assert.Equal(12m, movement.Price);
        Assert.Null(movement.CurrencyId);
        Assert.Equal(PortfolioSeed.UserId, movement.UserId);
    }

    [Fact]
    public void SignedQuantity_is_positive_for_buy_negative_for_sell()
    {
        Assert.Equal(4m, Create(operation: MovementOperation.Buy).SignedQuantity);
        Assert.Equal(-4m, Create(operation: MovementOperation.Sell).SignedQuantity);
    }

    [Fact]
    public void SignedQuantity_is_negative_for_unknown_operation() =>
        Assert.Equal(-4m, Create(operation: (MovementOperation)2).SignedQuantity);
}
