using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Identity;
using ZZApp.Infrastructure.Persistence;

namespace ZZApp.Tests.Infrastructure;

public class MigrationTests
{
    private static ApplicationDbContext Context(string database) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database={database};Integrated Security=True;TrustServerCertificate=True")
            .Options);

    [Fact]
    public void The_migrations_describe_the_current_model()
    {
        using var db = Context("ZZApp_NotUsed");

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Applying_every_migration_to_an_empty_database_leaves_the_schedule_and_the_admin_role()
    {
        using var db = Context($"ZZApp_Tests_{Guid.NewGuid():N}");
        try
        {
            await db.Database.MigrateAsync();

            var schedule = await db.MarketSchedules.SingleAsync();
            Assert.Equal(new TimeSpan(13, 30, 0), schedule.OpenTimeUtc);
            Assert.Equal(new TimeSpan(20, 0, 0), schedule.CloseTimeUtc);
            Assert.Equal(Roles.Admin, (await db.Roles.SingleAsync()).Name);
            Assert.Equal(20, await db.Currencies.CountAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
