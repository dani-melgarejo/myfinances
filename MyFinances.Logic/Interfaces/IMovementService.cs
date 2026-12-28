namespace MyFinances.Logic.Interfaces;

public interface IMovementService
{
    Task<IEnumerable<int>> GetAssetIdsByUserAsync(string userId);
}