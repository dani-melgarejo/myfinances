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

        base.OnModelCreating(modelBuilder);
    }
}
