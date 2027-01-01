using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("assets");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();
        builder.Property(a => a.Ticker).HasColumnType("varchar(10)").IsRequired();
        builder.Property(a => a.CurrencyId).HasColumnName("currency_id").HasConversion(CurrencyIdConversion.Converter);

        builder.HasOne(a => a.Currency)
            .WithMany(c => c.Assets)
            .HasForeignKey(a => a.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
