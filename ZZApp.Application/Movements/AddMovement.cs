using ZZApp.Domain;

namespace ZZApp.Application.Movements;

public sealed class AddMovement(IMovementRepository movements)
{
    /// <summary>Records a buy or a sell for the user. Throws <see cref="DomainException"/> when quantity or price break the movement rules.</summary>
    public async Task ExecuteAsync(
        int assetId,
        int operation,
        DateTime date,
        decimal quantity,
        decimal price,
        int type,
        int? currencyId,
        string? userId,
        CancellationToken ct = default)
    {
        var movement = Movement.Create(
            assetId, (MovementOperation)operation, date, quantity, price, (MovementType)type, currencyId, userId);

        await movements.AddAsync(movement, ct);
    }
}
