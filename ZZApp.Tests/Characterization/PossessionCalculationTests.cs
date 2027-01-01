using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Application.Possessions;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Characterization;

public class PossessionCalculationTests
{
    [Fact]
    public async Task AAA_possessions_match_the_current_figures()
    {
        using var fixture = new SqlServerFixture();
        var ids = await SeedAsync(fixture);

        await RebuildAsync(fixture, ids.AaaId);

        Assert.Equal(
            [
                (PortfolioSeed.Day(2), 10m, 100m, 0m),
                (PortfolioSeed.Day(3), 10m, 110m, 10m),
                (PortfolioSeed.Day(6), 15m, 180m, 12.5m),
                (PortfolioSeed.Day(7), 12m, 144m, 0m)
            ],
            await LoadAsync(fixture, ids.AaaId));
    }

    [Fact]
    public async Task BBB_possessions_match_the_current_figures_and_carry_the_asset_currency()
    {
        using var fixture = new SqlServerFixture();
        var ids = await SeedAsync(fixture);

        await RebuildAsync(fixture, ids.BbbId);

        Assert.Equal(
            [
                (PortfolioSeed.Day(2), 2m, 40m, 0m),
                (PortfolioSeed.Day(3), 2m, 42m, 2m)
            ],
            await LoadAsync(fixture, ids.BbbId));

        using var db = fixture.CreateContext();
        Assert.All(db.Possessions.Where(p => p.AssetId == ids.BbbId), p => Assert.Equal((byte?)2, p.CurrencyId));
    }

    [Fact]
    public async Task Rebuild_with_no_market_data_removes_existing_possessions()
    {
        using var fixture = new SqlServerFixture();
        var ids = await SeedAsync(fixture);
        await RebuildAsync(fixture, ids.AaaId);

        using (var db = fixture.CreateContext())
        {
            await db.MarketData.Where(md => md.AssetId == ids.AaaId).ExecuteDeleteAsync();
        }

        await RebuildAsync(fixture, ids.AaaId);

        Assert.Empty(await LoadAsync(fixture, ids.AaaId));
    }

    private static async Task<PortfolioSeed.Ids> SeedAsync(SqlServerFixture fixture)
    {
        using var db = fixture.CreateContext();
        return await PortfolioSeed.ApplyAsync(db);
    }

    private static async Task RebuildAsync(SqlServerFixture fixture, int assetId)
    {
        using var db = fixture.CreateContext();
        await Rebuild.ForAssetAsync(db, assetId);
    }

    private static async Task<List<(DateTime, decimal, decimal, decimal)>> LoadAsync(SqlServerFixture fixture, int assetId)
    {
        using var db = fixture.CreateContext();
        var rows = await db.Possessions
            .Where(p => p.AssetId == assetId && p.UserId == PortfolioSeed.UserId)
            .OrderBy(p => p.Date)
            .ToListAsync();
        return rows.Select(p => (p.Date, p.Quantity, p.TotalPrice, p.Worth)).ToList();
    }
}

/// <summary>The one place the safety-net tests call the possession rebuild.</summary>
internal static class Rebuild
{
    public static Task ForAssetAsync(ApplicationDbContext db, int assetId) =>
        new RebuildPossessionsForAsset(
                new EfAssetRepository(db),
                new EfMarketDataRepository(db),
                new EfMovementRepository(db),
                new EfPossessionRepository(db),
                NullLogger<RebuildPossessionsForAsset>.Instance)
            .ExecuteAsync(assetId, PortfolioSeed.UserId);
}
