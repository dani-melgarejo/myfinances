using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZZApp.Application;
using ZZApp.Domain;
using ZZApp.Infrastructure;
using ZZApp.Infrastructure.Identity;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Web.Configuration;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddRazorPages();

// Configurar opciones de configuración
builder.Services.Configure<AppConfig>(builder.Configuration);

var marketHoursConfig = builder.Configuration.GetSection("MarketHours").Get<MarketHoursConfig>() ?? new MarketHoursConfig();
builder.Services.AddSingleton(new MarketHours(
    TimeSpan.Parse(marketHoursConfig.OpenTimeUtc),
    TimeSpan.Parse(marketHoursConfig.CloseTimeUtc)));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.User.RequireUniqueEmail = true;
})
.AddInfrastructureStores()
.AddDefaultTokenProviders();

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication().AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.ClaimActions.MapJsonKey("email_verified", "email_verified");
        options.AdditionalAuthorizationParameters.Add("prompt", "select_account");
        options.Events.OnRemoteFailure = context =>
        {
            context.Response.Redirect("/Account/ExternalLoginCallback?remoteError=failed");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    });
}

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