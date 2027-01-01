using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class PossessionConfiguration : IEntityTypeConfiguration<Possession>
{
    public void Configure(EntityTypeBuilder<Possession> builder)
    {
        builder.ToTable("possessions");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedOnAdd();
        builder.Property(p => p.Date).HasColumnType("date").IsRequired();
        builder.Property(p => p.AssetId).HasColumnName("asset_id").IsRequired();
        builder.Property(p => p.Quantity).HasColumnType("decimal(10,2)").IsRequired();
        builder.Property(p => p.TotalPrice).HasColumnName("totalprice").HasColumnType("decimal(10,3)").IsRequired();
        builder.Property(p => p.Worth).HasColumnType("decimal(12,5)").IsRequired();
        builder.Property(p => p.CurrencyId).HasColumnName("currency_id");

        builder.HasOne(p => p.Asset)
            .WithMany()
            .HasForeignKey(p => p.AssetId);

        builder.HasOne(p => p.Currency)
            .WithMany(c => c.Possessions)
            .HasForeignKey(p => p.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            // Every row has an owner. Required, but without the cascade a required relationship gets by default:
            // deleting a user must not silently take their history with it.
            .OnDelete(DeleteBehavior.Restrict);
    }
}
