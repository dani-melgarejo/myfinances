using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Movements;

public sealed class GetMovement(IMovementRepository movements, ILogger<GetMovement> logger)
{
    /// <summary>Returns the movement with ticker and currency for display, or null.</summary>
    public async Task<StockMovementViewModel?> ExecuteAsync(int id, CancellationToken ct = default)
    {
        try
        {
            return await movements.GetDetailsAsync(id, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo movimiento con ID {Id}", id);
            throw;
        }
    }
}
