namespace ZZApp.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Infrastructure.Identity;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Asset> Assets { get; set; }
    public DbSet<Currency> Currencies { get; set; }
    public DbSet<CurrencyExchangeRate> CurrencyExchangeRates { get; set; }
    public DbSet<MarketData> MarketData { get; set; }
    public DbSet<Movement> Movements { get; set; }
    public DbSet<Possession> Possessions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // MarketData configuration
        modelBuilder.Entity<MarketData>()
            .Property(m => m.Close)
            .HasPrecision(10, 2);

        modelBuilder.Entity<MarketData>()
            .HasIndex(md => new { md.AssetId, md.Date })
            .IsUnique();

        // MarketData-Currency relationship (optional)
        modelBuilder.Entity<MarketData>()
            .HasOne(md => md.Currency)
            .WithMany(c => c.MarketData)
            .HasForeignKey(md => md.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);

        // Movement-Currency relationship (optional)
        modelBuilder.Entity<Movement>()
            .HasOne(m => m.Currency)
            .WithMany(c => c.Movements)
            .HasForeignKey(m => m.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);

        // Possession-Currency relationship (optional)
        modelBuilder.Entity<Possession>()
            .HasOne(p => p.Currency)
            .WithMany(c => c.Possessions)
            .HasForeignKey(p => p.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Movement>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(m => m.UserId);

        modelBuilder.Entity<Possession>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UserId);

        // CurrencyExchangeRate configuration
        modelBuilder.Entity<CurrencyExchangeRate>()
            .HasOne(cer => cer.FromCurrency)
            .WithMany(c => c.FromExchangeRates)
            .HasForeignKey(cer => cer.FromCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CurrencyExchangeRate>()
            .HasOne(cer => cer.ToCurrency)
            .WithMany(c => c.ToExchangeRates)
            .HasForeignKey(cer => cer.ToCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Index for performance on exchange rates
        modelBuilder.Entity<CurrencyExchangeRate>()
            .HasIndex(cer => new { cer.FromCurrencyId, cer.ToCurrencyId, cer.IsLatest });

        modelBuilder.Entity<CurrencyExchangeRate>()
            .HasIndex(cer => new { cer.Date, cer.IsLatest });

        // Ensure unique latest rate per currency pair
        modelBuilder.Entity<CurrencyExchangeRate>()
            .HasIndex(cer => new { cer.FromCurrencyId, cer.ToCurrencyId, cer.IsLatest })
            .HasFilter("IsLatest = 1")
            .IsUnique();

        base.OnModelCreating(modelBuilder);
    }
}
