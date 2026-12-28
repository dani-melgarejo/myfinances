using Microsoft.Extensions.Logging;

namespace ZZApp.Application.Movements;

public sealed class GetMovementsPage(IMovementRepository movements, ILogger<GetMovementsPage> logger)
{
    /// <summary>Returns one page of the movements grid with its totals.</summary>
    public async Task<StockMovementPagedResult> ExecuteAsync(StockMovementFilterViewModel filter, CancellationToken ct = default)
    {
        try
        {
            return await movements.GetPageAsync(filter, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error obteniendo movimientos paginados");
            throw;
        }
    }
}
