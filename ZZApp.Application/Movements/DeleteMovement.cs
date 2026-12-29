using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Movements;

public sealed class DeleteMovement(IMovementRepository movements, ILogger<DeleteMovement> logger)
{
    /// <summary>Deletes the user's movement. Returns false when it does not exist or belongs to someone else.</summary>
    public async Task<bool> ExecuteAsync(int id, string userId, CancellationToken ct = default)
    {
        try
        {
            var movement = await movements.GetByIdAsync(id, ct);
            if (movement == null || movement.UserId != userId)
                return false;

            await movements.DeleteAsync(movement, ct);

            logger.LogInformation("Movimiento eliminado: ID {Id}", id);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error eliminando movimiento ID {Id}", id);
            throw;
        }
    }
}
