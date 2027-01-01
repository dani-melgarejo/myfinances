using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.Assets;
using ZZApp.Application.Currencies;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.MarketSchedules;
using ZZApp.Application.Movements;
using ZZApp.Application.Possessions;
using ZZApp.Application.Reports;

namespace ZZApp.Application;

public static class DependencyInjection
{
    /// <summary>Registers every use case, one instance per request.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AddAsset>();
        services.AddScoped<UpdateAsset>();
        services.AddScoped<DeleteAsset>();
        services.AddScoped<GetAsset>();
        services.AddScoped<GetAssetByTicker>();
        services.AddScoped<GetAssetsPage>();
        services.AddScoped<SearchAssets>();

        services.AddScoped<GetActiveCurrencies>();

        services.AddScoped<UpdateExchangeRates>();

        services.AddScoped<GetMarketDataPage>();
        services.AddScoped<GetMarketDataByAsset>();
        services.AddScoped<GetMarketData>();
        services.AddScoped<CreateMarketData>();
        services.AddScoped<UpdateMarketData>();
        services.AddScoped<DeleteMarketData>();
        services.AddScoped<ImportHistoricPrices>();
        services.AddScoped<GetStockQuotes>();
        services.AddScoped<SaveStockQuotes>();

        services.AddScoped<GetMarketSchedule>();
        services.AddScoped<GetMarketStatus>();
        services.AddScoped<UpdateMarketSchedule>();

        services.AddScoped<AddMovement>();
        services.AddScoped<UpdateMovement>();
        services.AddScoped<DeleteMovement>();
        services.AddScoped<GetMovement>();
        services.AddScoped<GetMovementsPage>();

        services.AddScoped<RebuildPossessionsForAsset>();
        services.AddScoped<SyncPossessionCurrencies>();
        services.AddScoped<RefreshUserPortfolio>();
        services.AddScoped<RefreshAllPortfolios>();

        services.AddScoped<GetPortfolioReports>();

        return services;
    }
}
