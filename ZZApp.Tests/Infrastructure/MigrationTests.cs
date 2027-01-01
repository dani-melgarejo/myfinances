using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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

    [Fact]
    public async Task Making_the_user_required_refuses_to_run_while_a_movement_has_no_user()
    {
        using var db = Context($"ZZApp_Tests_{Guid.NewGuid():N}");
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("MarketScheduleLastPortfolioRefresh");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO assets (Ticker, currency_id) VALUES ('AAA', NULL);
                INSERT INTO movements (asset_id, Operation, Date, Quantity, Price, Type, currency_id, UserId)
                VALUES (SCOPE_IDENTITY(), 0, '2025-01-02', 1, 10, 0, NULL, NULL);
                """);

            var error = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => migrator.MigrateAsync());

            Assert.Contains("without a user", error.Message);
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM movements WHERE UserId IS NULL").SingleAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Turning_the_user_ids_into_guids_keeps_every_user_with_their_roles_logins_and_data()
    {
        const string userId = "3f2b8c1e-9d4a-4f6b-8a2e-5c7d1e0f9a3b";
        const string adminRoleId = "7d3c1f0a-5b0e-4c57-9a52-2f6f0b8f4a11";
        using var db = Context($"ZZApp_Tests_{Guid.NewGuid():N}");
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("AddMarketScheduleAndAdminRole");
            await db.Database.ExecuteSqlRawAsync($"""
                INSERT INTO AspNetUsers (Id, Name, UserName, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES ('{userId}', 'Ana', 'ana', 0, 0, 0, 0, 0);
                INSERT INTO AspNetUserRoles (UserId, RoleId) VALUES ('{userId}', '{adminRoleId}');
                INSERT INTO AspNetUserLogins (LoginProvider, ProviderKey, UserId) VALUES ('Google', 'sub-1', '{userId}');
                INSERT INTO AspNetUserClaims (UserId, ClaimType, ClaimValue) VALUES ('{userId}', 'kind', 'tester');
                INSERT INTO AspNetUserTokens (UserId, LoginProvider, Name, Value) VALUES ('{userId}', 'Google', 'access', 'token');
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue) VALUES ('{adminRoleId}', 'can', 'everything');
                INSERT INTO assets (Ticker, currency_id) VALUES ('AAA', NULL);
                INSERT INTO movements (asset_id, Operation, Date, Quantity, Price, Type, currency_id, UserId)
                VALUES (SCOPE_IDENTITY(), 0, '2025-01-02', 1, 10, 0, NULL, '{userId}');
                INSERT INTO possessions (Date, asset_id, Quantity, totalprice, Worth, currency_id, UserId)
                VALUES ('2025-01-02', (SELECT MAX(Id) FROM assets), 1, 10, 10, NULL, '{userId}');
                """);

            await migrator.MigrateAsync();

            var id = new Guid(userId);
            var roleId = new Guid(adminRoleId);
            Assert.Equal((id, "ana"), await db.Users.Select(u => new ValueTuple<Guid, string?>(u.Id, u.UserName)).SingleAsync());
            Assert.Equal((roleId, Roles.Admin), await db.Roles.Select(r => new ValueTuple<Guid, string?>(r.Id, r.Name)).SingleAsync());
            Assert.Equal((id, roleId), await db.UserRoles.Select(r => new ValueTuple<Guid, Guid>(r.UserId, r.RoleId)).SingleAsync());
            Assert.Equal(id, (await db.UserLogins.SingleAsync()).UserId);
            Assert.Equal(id, (await db.UserClaims.SingleAsync()).UserId);
            Assert.Equal(id, (await db.UserTokens.SingleAsync()).UserId);
            Assert.Equal(roleId, (await db.RoleClaims.SingleAsync()).RoleId);
            Assert.Equal([id], await db.Movements.Select(m => m.UserId).ToListAsync());
            Assert.Equal(id, (await db.Possessions.SingleAsync()).UserId);
            var types = await db.Database.SqlQueryRaw<string>("""
                SELECT DISTINCT DATA_TYPE AS Value FROM INFORMATION_SCHEMA.COLUMNS
                WHERE COLUMN_NAME IN ('UserId', 'RoleId') OR (COLUMN_NAME = 'Id' AND TABLE_NAME IN ('AspNetUsers', 'AspNetRoles'))
                """).ToListAsync();
            Assert.Equal(["uniqueidentifier"], types);
            await Assert.ThrowsAsync<DbUpdateException>(async () =>
            {
                db.UserLogins.Add(new Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid> { LoginProvider = "X", ProviderKey = "k", UserId = Guid.NewGuid() });
                await db.SaveChangesAsync();
            });
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Undoing_the_guid_user_ids_gives_back_the_text_ids_in_lower_case()
    {
        const string userId = "3f2b8c1e-9d4a-4f6b-8a2e-5c7d1e0f9a3b";
        using var db = Context($"ZZApp_Tests_{Guid.NewGuid():N}");
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync();
            await db.Database.ExecuteSqlRawAsync($"""
                INSERT INTO AspNetUsers (Id, Name, UserName, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES ('{userId}', 'Ana', 'ana', 0, 0, 0, 0, 0);
                INSERT INTO AspNetUserRoles (UserId, RoleId) SELECT '{userId}', Id FROM AspNetRoles;
                """);

            await migrator.MigrateAsync("AddMarketScheduleAndAdminRole");

            Assert.Equal([userId], await db.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM AspNetUsers").ToListAsync());
            Assert.Equal(
                [userId + "|7d3c1f0a-5b0e-4c57-9a52-2f6f0b8f4a11"],
                await db.Database.SqlQueryRaw<string>("SELECT UserId + '|' + RoleId AS Value FROM AspNetUserRoles").ToListAsync());
            Assert.Equal(
                ["nvarchar"],
                await db.Database.SqlQueryRaw<string>("SELECT DISTINCT DATA_TYPE AS Value FROM INFORMATION_SCHEMA.COLUMNS WHERE COLUMN_NAME IN ('UserId', 'RoleId')").ToListAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
