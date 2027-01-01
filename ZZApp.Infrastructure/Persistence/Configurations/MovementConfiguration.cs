using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class MovementConfiguration : IEntityTypeConfiguration<Movement>
{
    public void Configure(EntityTypeBuilder<Movement> builder)
    {
        builder.ToTable("movements");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedOnAdd();
        builder.Property(m => m.AssetId).HasColumnName("asset_id");
        builder.Property(m => m.Operation).HasConversion<byte>();
        builder.Property(m => m.Date).HasColumnType("date");
        builder.Property(m => m.Quantity).HasColumnType("decimal(10,4)");
        builder.Property(m => m.Price).HasColumnType("decimal(10,3)");
        builder.Property(m => m.Type).HasConversion<byte>();
        builder.Property(m => m.CurrencyId).HasColumnName("currency_id");

        builder.HasOne(m => m.Asset)
            .WithMany()
            .HasForeignKey(m => m.AssetId);

        builder.HasOne(m => m.Currency)
            .WithMany(c => c.Movements)
            .HasForeignKey(m => m.CurrencyId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            // Every row has an owner. Required, but without the cascade a required relationship gets by default:
            // deleting a user must not silently take their history with it.
            .OnDelete(DeleteBehavior.Restrict);
    }
}
