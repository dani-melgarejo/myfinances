using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Movements;

public sealed class DeleteMovement(IMovementRepository movements, ILogger<DeleteMovement> logger)
{
    /// <summary>Deletes a movement. Returns false when it does not exist.</summary>
    public async Task<bool> ExecuteAsync(int id, CancellationToken ct = default)
    {
        try
        {
            var movement = await movements.GetByIdAsync(id, ct);
            if (movement == null)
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
