using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class MarketScheduleConfiguration : IEntityTypeConfiguration<MarketSchedule>
{
    public void Configure(EntityTypeBuilder<MarketSchedule> builder)
    {
        builder.ToTable("market_schedule");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedOnAdd();
        builder.Property(s => s.OpenTimeUtc).HasColumnType("time(0)").IsRequired();
        builder.Property(s => s.CloseTimeUtc).HasColumnType("time(0)").IsRequired();
        builder.Property(s => s.LastPortfolioRefreshDate).HasColumnType("date");
        builder.Ignore(s => s.Hours);

        builder.HasData(new
        {
            Id = 1,
            OpenTimeUtc = new TimeSpan(13, 30, 0),
            CloseTimeUtc = new TimeSpan(20, 0, 0)
        });
    }
}
