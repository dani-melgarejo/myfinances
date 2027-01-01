using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Application.Reports;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Infrastructure.Reports;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Characterization;

public class PortfolioReportGoldenTests : IClassFixture<PortfolioReportGoldenTests.SeededDatabase>
{
    private static readonly DateTime From = PortfolioSeed.Day(2);
    private static readonly DateTime To = PortfolioSeed.Day(7);
    private readonly SeededDatabase _database;

    public PortfolioReportGoldenTests(SeededDatabase database) => _database = database;

    [Theory]
    [InlineData(null, "usd")]
    [InlineData((byte)2, "eur")]
    [InlineData((byte)200, "usd")]
    public async Task Summary_report(byte? targetCurrencyId, string label)
    {
        using var db = _database.Fixture.CreateContext();
        var rows = await Reports(db).GetPortfolioReportAsync(From, To, PortfolioSeed.UserId, targetCurrencyId, default);
        Approved.Verify($"GetPortfolioReport-{label}", rows);
    }

    [Theory]
    [InlineData(null, "usd")]
    [InlineData((byte)2, "eur")]
    [InlineData((byte)200, "usd")]
    public async Task Monthly_report(byte? targetCurrencyId, string label)
    {
        using var db = _database.Fixture.CreateContext();
        var rows = await Reports(db).GetMonthlyPortfolioReportAsync(From, To, PortfolioSeed.UserId, targetCurrencyId, default);
        Approved.Verify($"GetMonthlyPortfolioReport-{label}", rows);
    }

    [Theory]
    [InlineData(null, "usd")]
    [InlineData((byte)2, "eur")]
    [InlineData((byte)200, "usd")]
    public async Task Daily_report(byte? targetCurrencyId, string label)
    {
        using var db = _database.Fixture.CreateContext();
        var rows = await Reports(db).GetDailyPortfolioReportAsync(From, To, PortfolioSeed.UserId, targetCurrencyId, default);
        Approved.Verify($"GetDailyPortfolioReport-{label}", rows);
    }

    [Theory]
    [InlineData(null, "usd")]
    [InlineData((byte)2, "eur")]
    [InlineData((byte)200, "usd")]
    public async Task Chart_comparison(byte? targetCurrencyId, string label)
    {
        using var db = _database.Fixture.CreateContext();
        var rows = await Reports(db).GetPortfolioChartComparisonAsync(From, To, PortfolioSeed.UserId, targetCurrencyId, default);
        Approved.Verify($"GetPortfolioChartComparison-{label}", rows);
    }

    private static IPortfolioReportQueries Reports(ApplicationDbContext db) =>
        new SqlPortfolioReportQueries(
            db,
            new EfCurrencyRepository(db),
            NullLogger<SqlPortfolioReportQueries>.Instance);

    /// <summary>One seeded database, with possessions rebuilt, shared by every report test.</summary>
    public sealed class SeededDatabase : IDisposable
    {
        public SqlServerFixture Fixture { get; } = new();

        public SeededDatabase()
        {
            using var db = Fixture.CreateContext();
            var ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
            foreach (var assetId in new[] { ids.AaaId, ids.BbbId, ids.Sp500Id })
            {
                using var rebuildDb = Fixture.CreateContext();
                Rebuild.ForAssetAsync(rebuildDb, assetId).GetAwaiter().GetResult();
            }
        }

        public void Dispose() => Fixture.Dispose();
    }
}
