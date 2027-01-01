using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class MarketDataConfiguration : IEntityTypeConfiguration<MarketData>
{
    public void Configure(EntityTypeBuilder<MarketData> builder)
    {
        builder.ToTable("stocks_data");
        builder.HasKey(md => md.Id);
        builder.Property(md => md.Id).ValueGeneratedOnAdd();
        builder.Property(md => md.AssetId).HasColumnName("asset_id");
        builder.Property(md => md.Date).HasColumnType("date").IsRequired();
        builder.Property(md => md.Close).HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        builder.Property(md => md.CurrencyId).HasColumnName("currency_id").HasConversion(CurrencyIdConversion.Converter);

        builder.HasIndex(md => new { md.AssetId, md.Date }).IsUnique();

        builder.HasOne(md => md.Asset)
            .WithMany()
            .HasForeignKey(md => md.AssetId);

        builder.HasOne(md => md.Currency)
            .WithMany(c => c.MarketData)
            .HasForeignKey(md => md.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
