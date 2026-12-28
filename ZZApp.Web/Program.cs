using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Infrastructure.Identity;
using ZZApp.Domain;
using ZZApp.Web.Configuration;
using MyFinances.Logic.Interfaces;
using MyFinances.Logic.Services;
using ZZApp.Application.Assets;
using ZZApp.Application.Common;
using ZZApp.Application.Currencies;
using ZZApp.Application.ExchangeRates;
using ZZApp.Application.MarketPrices;
using ZZApp.Application.Movements;
using ZZApp.Application.Possessions;
using ZZApp.Infrastructure.ExchangeRates;
using ZZApp.Infrastructure.MarketPrices;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Infrastructure.Time;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

builder.Services.AddHttpClient<IExchangeRateProvider, ExchangeRateApiProvider>();

// Configurar opciones de configuración
builder.Services.Configure<AppConfig>(builder.Configuration);

// Registrar tus servicios
builder.Services.AddScoped<IMovementService, MovementService>();
builder.Services.AddScoped<IAssetService, AssetService>();
builder.Services.AddScoped<IMarketDataService, MarketDataService>();
builder.Services.AddScoped<IPortfolioReportService, PortfolioReportService>();
builder.Services.AddScoped<ICurrencyService, CurrencyService>();

builder.Services.AddScoped<IAssetRepository, EfAssetRepository>();
builder.Services.AddScoped<AddAsset>();
builder.Services.AddScoped<UpdateAsset>();
builder.Services.AddScoped<DeleteAsset>();
builder.Services.AddScoped<GetAsset>();
builder.Services.AddScoped<GetAssetsPage>();
builder.Services.AddScoped<SearchAssets>();

builder.Services.AddScoped<ICurrencyRepository, EfCurrencyRepository>();
builder.Services.AddScoped<GetActiveCurrencies>();

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<IExchangeRateRepository, EfExchangeRateRepository>();
builder.Services.AddScoped<UpdateExchangeRates>();

builder.Services.AddScoped<IMarketDataRepository, EfMarketDataRepository>();
builder.Services.AddScoped<GetMarketDataPage>();
builder.Services.AddScoped<GetMarketDataByAsset>();
builder.Services.AddScoped<GetMarketData>();
builder.Services.AddScoped<CreateMarketData>();
builder.Services.AddScoped<UpdateMarketData>();
builder.Services.AddScoped<DeleteMarketData>();
var marketHoursConfig = builder.Configuration.GetSection("MarketHours").Get<MarketHoursConfig>() ?? new MarketHoursConfig();
builder.Services.AddSingleton(new MarketHours(
    TimeSpan.Parse(marketHoursConfig.OpenTimeUtc),
    TimeSpan.Parse(marketHoursConfig.CloseTimeUtc)));
builder.Services.AddScoped<IMarketPriceProvider, YahooMarketPriceProvider>();
builder.Services.AddScoped<ImportHistoricPrices>();
builder.Services.AddScoped<GetStockQuotes>();
builder.Services.AddScoped<SaveStockQuotes>();

builder.Services.AddScoped<IMovementRepository, EfMovementRepository>();
builder.Services.AddScoped<IPossessionRepository, EfPossessionRepository>();
builder.Services.AddScoped<RebuildPossessionsForAsset>();
builder.Services.AddScoped<SyncPossessionCurrencies>();
builder.Services.AddScoped<AddMovement>();
builder.Services.AddScoped<UpdateMovement>();
builder.Services.AddScoped<DeleteMovement>();
builder.Services.AddScoped<GetMovement>();
builder.Services.AddScoped<GetMovementsPage>();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Configurar Entity Framework
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlServerOptions => sqlServerOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null)
    ));

var app = builder.Build();
// Add services to the container.

// Aplicar migraciones automáticamente en desarrollo
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    context.Database.EnsureCreated(); // O usar context.Database.Migrate() si prefieres migraciones
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");



app.Run();