using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Movements;

public sealed class GetMovement(IMovementRepository movements, ILogger<GetMovement> logger)
{
    /// <summary>Returns the user's movement with ticker and currency for display, or null when it does not exist or belongs to someone else.</summary>
    public async Task<StockMovementViewModel?> ExecuteAsync(int id, string userId, CancellationToken ct = default)
    {
        try
        {
            var movement = await movements.GetByIdAsync(id, ct);
            if (movement == null || movement.UserId != userId)
                return null;

            return await movements.GetDetailsAsync(id, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo movimiento con ID {Id}", id);
            throw;
        }
    }
}
