using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.Reports;
using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Infrastructure.Persistence.Repositories;
using ZZApp.Infrastructure.Reports;
using ZZApp.Tests.Characterization;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

/// <summary>A movement on a day without price (here Saturday 4 January 2025) counts, in every report, on the next day that has one (Monday 6).</summary>
public class PortfolioReportEffectiveDateTests : IDisposable
{
    private const decimal WeekendPurchase = 22m;

    private readonly SqlServerFixture _fixture = new();
    private readonly PortfolioSeed.Ids _ids;

    public PortfolioReportEffectiveDateTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
    }

    public void Dispose() => _fixture.Dispose();

    private async Task AddWeekendPurchaseAndRebuildAsync()
    {
        using (var db = _fixture.CreateContext())
        {
            db.Movements.Add(Movement.Create(
                _ids.AaaId, MovementOperation.Buy, PortfolioSeed.Day(4), 2m, 11m, MovementType.Stock, null, PortfolioSeed.UserId));
            await db.SaveChangesAsync();
        }

        await RebuildAsync();
    }

    private async Task RebuildAsync()
    {
        foreach (var assetId in new[] { _ids.AaaId, _ids.BbbId, _ids.Sp500Id })
        {
            using var db = _fixture.CreateContext();
            await Rebuild.ForAssetAsync(db, assetId);
        }
    }

    private static IPortfolioReportQueries Reports(ApplicationDbContext db) =>
        new SqlPortfolioReportQueries(db, new EfCurrencyRepository(db), NullLogger<SqlPortfolioReportQueries>.Instance);

    [Fact]
    public async Task Daily_report_counts_the_movement_on_the_next_day_with_price()
    {
        await AddWeekendPurchaseAndRebuildAsync();
        using var db = _fixture.CreateContext();

        var rows = (await Reports(db).GetDailyPortfolioReportAsync(
            PortfolioSeed.Day(2), PortfolioSeed.Day(7), PortfolioSeed.UserId, null, default)).ToList();

        Assert.DoesNotContain(rows, r => r.Fecha == PortfolioSeed.Day(4));
        // 5 x 11.5 bought on Monday itself, plus Saturday's purchase.
        Assert.Equal(57.5m + WeekendPurchase, rows.Single(r => r.Fecha == PortfolioSeed.Day(6)).Compras);
    }

    [Fact]
    public async Task Summary_report_counts_the_movement_in_the_range_its_effective_day_falls_in()
    {
        await AddWeekendPurchaseAndRebuildAsync();
        using var db = _fixture.CreateContext();

        var rows = await Reports(db).GetPortfolioReportAsync(
            PortfolioSeed.Day(6), PortfolioSeed.Day(7), PortfolioSeed.UserId, null, default);

        var aaa = rows.Single(r => r.Ticker == "AAA");
        Assert.Equal(57.5m + WeekendPurchase, aaa.Compras);
        // Monday: 17 x 12 - 10 x 11 - 79.5 bought; Tuesday: nothing gained, 3 sold at the day's price.
        Assert.Equal(14.5m, aaa.GananciaPerdidaUsd);
    }

    [Fact]
    public async Task Summary_report_leaves_the_movement_out_of_a_range_that_ends_before_its_effective_day()
    {
        await AddWeekendPurchaseAndRebuildAsync();
        using var db = _fixture.CreateContext();

        var rows = await Reports(db).GetPortfolioReportAsync(
            PortfolioSeed.Day(3), PortfolioSeed.Day(5), PortfolioSeed.UserId, null, default);

        Assert.Equal(0m, rows.Single(r => r.Ticker == "AAA").Compras);
    }

    [Fact]
    public async Task Monthly_report_and_chart_include_the_movement()
    {
        await RebuildAsync();
        decimal monthlyBefore, chartBefore;
        using (var db = _fixture.CreateContext())
        {
            monthlyBefore = (await MonthlyAsync(db)).Compras;
            chartBefore = await LastChartPointAsync(db);
        }

        await AddWeekendPurchaseAndRebuildAsync();

        using var after = _fixture.CreateContext();
        Assert.Equal(monthlyBefore + WeekendPurchase, (await MonthlyAsync(after)).Compras);
        Assert.NotEqual(chartBefore, await LastChartPointAsync(after));
    }

    private static async Task<MonthlyPortfolioReportViewModel> MonthlyAsync(ApplicationDbContext db) =>
        (await Reports(db).GetMonthlyPortfolioReportAsync(
            PortfolioSeed.Day(2), PortfolioSeed.Day(7), PortfolioSeed.UserId, null, default)).Single();

    private static async Task<decimal> LastChartPointAsync(ApplicationDbContext db) =>
        (await Reports(db).GetPortfolioChartComparisonAsync(
            PortfolioSeed.Day(2), PortfolioSeed.Day(7), PortfolioSeed.UserId, null, default)).Last().PortfolioRendimientoAcumulado;
}
