using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class CurrencyExchangeRateConfiguration : IEntityTypeConfiguration<CurrencyExchangeRate>
{
    public void Configure(EntityTypeBuilder<CurrencyExchangeRate> builder)
    {
        builder.ToTable("currency_exchange_rates");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedOnAdd();
        builder.Property(r => r.FromCurrencyId).HasColumnName("from_currency_id").HasConversion(CurrencyIdConversion.Converter).IsRequired();
        builder.Property(r => r.ToCurrencyId).HasColumnName("to_currency_id").HasConversion(CurrencyIdConversion.Converter).IsRequired();
        builder.Property(r => r.Rate).HasColumnType("decimal(18,8)").IsRequired();
        builder.Property(r => r.Date).IsRequired();
        builder.Property(r => r.IsLatest).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.Source).HasColumnType("varchar(50)").HasMaxLength(50);

        builder.HasOne(r => r.FromCurrency)
            .WithMany(c => c.FromExchangeRates)
            .HasForeignKey(r => r.FromCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ToCurrency)
            .WithMany(c => c.ToExchangeRates)
            .HasForeignKey(r => r.ToCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.FromCurrencyId, r.ToCurrencyId, r.IsLatest });

        builder.HasIndex(r => new { r.Date, r.IsLatest });

        builder.HasIndex(r => new { r.FromCurrencyId, r.ToCurrencyId, r.IsLatest })
            .HasFilter("IsLatest = 1")
            .IsUnique();
    }
}
