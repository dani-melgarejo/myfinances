using ZZApp.Domain;

namespace MyFinances.Logic.Interfaces;

public interface IMarketDataService
{
    Task<MarketData> GetLastMarketDataAsync(int assetId);
}