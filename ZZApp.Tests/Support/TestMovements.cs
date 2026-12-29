using ZZApp.Domain;

namespace ZZApp.Tests.Support;

public static class TestMovements
{
    /// <summary>Builds a movement the way EF does when reading a row: no validation runs, so it can hold values the rules reject.</summary>
    /// <summary>Builds a movement of the seed user the way EF does when reading a row.</summary>
    public static Movement Loaded(int assetId, int operation, DateTime date, decimal quantity, decimal price) =>
        Loaded(assetId, operation, date, quantity, price, PortfolioSeed.UserId);

    public static Movement Loaded(int assetId, int operation, DateTime date, decimal quantity, decimal price, Guid? userId)
    {
        var movement = (Movement)Activator.CreateInstance(typeof(Movement), nonPublic: true)!;
        Set(movement, nameof(Movement.AssetId), assetId);
        Set(movement, nameof(Movement.Operation), (MovementOperation)operation);
        Set(movement, nameof(Movement.Date), date);
        Set(movement, nameof(Movement.Quantity), quantity);
        Set(movement, nameof(Movement.Price), price);
        Set(movement, nameof(Movement.UserId), userId);
        return movement;
    }

    private static void Set(Movement movement, string property, object? value) =>
        typeof(Movement).GetProperty(property)!.SetValue(movement, value);
}
