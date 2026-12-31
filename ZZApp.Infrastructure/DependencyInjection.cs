using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application.Assets;
using ZZApp.Application.Common;
using ZZApp.Application.Currencies;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.MarketSchedules;
using ZZApp.Application.Movements;
using ZZApp.Application.Possessions;
using ZZApp.Application.Reports;
using ZZApp.Infrastructure.Email;
using ZZApp.Infrastructure.ExchangeRates;
using ZZApp.Infrastructure.MarketPrices;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Infrastructure.Reports;
using ZZApp.Infrastructure.Time;

namespace ZZApp.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the database context and the implementation of every port the application declares.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("DefaultConnection"),
                sqlServerOptions => sqlServerOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null)));

        services.AddScoped<IAssetRepository, EfAssetRepository>();
        services.AddScoped<ICurrencyRepository, EfCurrencyRepository>();
        services.AddScoped<IExchangeRateRepository, EfExchangeRateRepository>();
        services.AddScoped<IMarketDataRepository, EfMarketDataRepository>();
        services.AddScoped<IMarketScheduleRepository, EfMarketScheduleRepository>();
        services.AddScoped<IMovementRepository, EfMovementRepository>();
        services.AddScoped<IPossessionRepository, EfPossessionRepository>();
        services.AddScoped<IPortfolioReportQueries, SqlPortfolioReportQueries>();

        services.AddHttpClient<IExchangeRateProvider, ExchangeRateApiProvider>();
        services.AddScoped<IMarketPriceProvider, YahooMarketPriceProvider>();
        services.AddSingleton<IClock, SystemClock>();

        services.AddSingleton(new BrevoOptions(
            configuration["Brevo:ApiKey"],
            configuration["Brevo:SenderEmail"],
            configuration["Brevo:SenderName"]));
        services.AddHttpClient<IEmailSender, BrevoEmailSender>();

        return services;
    }

    /// <summary>Stores Identity users and roles in the application database.</summary>
    public static IdentityBuilder AddInfrastructureStores(this IdentityBuilder identity) =>
        identity.AddEntityFrameworkStores<ApplicationDbContext>();

    /// <summary>Stores OAuth clients, authorizations and tokens in the application database.</summary>
    public static OpenIddictCoreBuilder AddInfrastructureStores(this OpenIddictCoreBuilder core)
    {
        core.UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>();
        return core;
    }
}
