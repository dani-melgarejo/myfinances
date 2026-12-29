using Microsoft.Extensions.Logging;
using ZZApp.Application.Possessions;
using ZZApp.Domain;

namespace ZZApp.Application.Movements;

public sealed class UpdateMovement(
    IMovementRepository movements,
    RebuildPossessionsForAsset rebuildPossessions,
    ILogger<UpdateMovement> logger)
{
    /// <summary>Changes a movement and recalculates its owner's possessions for the asset. Returns false when the movement does not exist or belongs to someone else; throws <see cref="DomainException"/> when quantity or price break the movement rules.</summary>
    public async Task<bool> ExecuteAsync(StockMovementViewModel model, Guid userId, CancellationToken ct = default)
    {
        try
        {
            var movement = await movements.GetByIdAsync(model.Id, ct);
            if (movement == null || movement.UserId != userId)
                return false;

            movement.Update(
                model.AssetId,
                (MovementOperation)model.Operation,
                model.Date,
                model.Quantity,
                model.Price,
                (MovementType)model.Type,
                model.CurrencyId);

            await movements.UpdateAsync(movement, ct);
            await rebuildPossessions.ExecuteAsync(movement.AssetId, movement.UserId!.Value, ct);

            logger.LogInformation("Movimiento actualizado: ID {Id}, Asset {Ticker}", model.Id, model.Ticker);
            return true;
        }
        catch (Exception ex) when (ex is not DomainException)
        {
            logger.LogError(ex, "Error actualizando movimiento ID {Id}", model.Id);
            throw;
        }
    }
}
