using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Identity;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EfMarketScheduleRepositoryTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task A_new_database_starts_with_the_schedule_the_settings_file_had()
    {
        using var db = _fixture.CreateContext();

        var schedule = await new EfMarketScheduleRepository(db).GetAsync(default);

        Assert.Equal(new TimeSpan(13, 30, 0), schedule.OpenTimeUtc);
        Assert.Equal(new TimeSpan(20, 0, 0), schedule.CloseTimeUtc);
        Assert.Null(schedule.UpdatedAt);
        Assert.Equal(1, await db.MarketSchedules.CountAsync());
    }

    [Fact]
    public async Task Update_stores_the_changed_times()
    {
        var now = new DateTime(2025, 1, 8, 15, 0, 0, DateTimeKind.Utc);
        using (var db = _fixture.CreateContext())
        {
            var repository = new EfMarketScheduleRepository(db);
            var schedule = await repository.GetAsync(default);
            schedule.Change(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0), now);
            await repository.UpdateAsync(schedule, default);
        }

        using var check = _fixture.CreateContext();
        var stored = await new EfMarketScheduleRepository(check).GetAsync(default);
        Assert.Equal(new TimeSpan(14, 30, 0), stored.OpenTimeUtc);
        Assert.Equal(new TimeSpan(21, 0, 0), stored.CloseTimeUtc);
        Assert.Equal(now, stored.UpdatedAt);
        Assert.Equal(1, await check.MarketSchedules.CountAsync());
    }

    [Fact]
    public async Task A_new_database_has_the_admin_role_and_nobody_in_it()
    {
        using var db = _fixture.CreateContext();

        var role = await db.Roles.SingleAsync();

        Assert.Equal(Roles.Admin, role.Name);
        Assert.Equal("ADMIN", role.NormalizedName);
        Assert.Empty(await db.UserRoles.ToListAsync());
    }
}
