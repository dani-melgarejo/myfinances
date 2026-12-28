using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence;
using MyFinances.Logic.Interfaces;

namespace MyFinances.Logic.Services;

public class MarketDataService(ApplicationDbContext context, ILogger<MarketDataService> logger) : IMarketDataService
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<MarketDataService> _logger = logger;
    public async Task<MarketData> GetLastMarketDataAsync(int assetId)
    {
        return await _context.MarketData
            .Where(md => md.AssetId == assetId)
            .OrderByDescending(md => md.Date)
            .FirstOrDefaultAsync();
    }
}
