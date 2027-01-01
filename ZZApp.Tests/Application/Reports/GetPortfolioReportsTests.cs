using ZZApp.Application.Reports;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Application.Reports;

public class GetPortfolioReportsTests
{
    private static readonly DateTime From = new(2025, 1, 2);
    private static readonly DateTime To = new(2025, 1, 7);

    private readonly RecordingQueries _queries = new();

    [Fact]
    public async Task Summary_returns_the_rows_of_the_summary_query()
    {
        var rows = await new GetPortfolioReports(_queries).SummaryAsync(From, To, PortfolioSeed.UserId, 2);

        Assert.Equal("AAA", Assert.Single(rows).Ticker);
        Assert.Equal([("summary", From, To, PortfolioSeed.UserId, 2)], _queries.Calls);
    }

    [Fact]
    public async Task Monthly_returns_the_rows_of_the_monthly_query()
    {
        var rows = await new GetPortfolioReports(_queries).MonthlyAsync(From, To, PortfolioSeed.UserId, null);

        Assert.Equal("2025-01", Assert.Single(rows).Mes);
        Assert.Equal([("monthly", From, To, PortfolioSeed.UserId, null)], _queries.Calls);
    }

    [Fact]
    public async Task Daily_returns_the_rows_of_the_daily_query()
    {
        var rows = await new GetPortfolioReports(_queries).DailyAsync(From, To, PortfolioSeed.UserId, 2);

        Assert.Equal(From, Assert.Single(rows).Fecha);
        Assert.Equal([("daily", From, To, PortfolioSeed.UserId, 2)], _queries.Calls);
    }

    [Fact]
    public async Task Chart_comparison_returns_the_rows_of_the_chart_query()
    {
        var rows = await new GetPortfolioReports(_queries).ChartComparisonAsync(From, To, PortfolioSeed.UserId, null);

        Assert.Equal(To, Assert.Single(rows).Fecha);
        Assert.Equal([("chart", From, To, PortfolioSeed.UserId, null)], _queries.Calls);
    }

    private sealed class RecordingQueries : IPortfolioReportQueries
    {
        public List<(string Report, DateTime From, DateTime To, Guid UserId, byte? CurrencyId)> Calls { get; } = [];

        public Task<IEnumerable<PortfolioReportViewModel>> GetPortfolioReportAsync(
            DateTime fechaInicio, DateTime fechaFin, Guid userId, byte? targetCurrencyId, CancellationToken ct)
        {
            Calls.Add(("summary", fechaInicio, fechaFin, userId, targetCurrencyId));
            return Task.FromResult<IEnumerable<PortfolioReportViewModel>>([new PortfolioReportViewModel { TipoReporte = "Total", Ticker = "AAA" }]);
        }

        public Task<IEnumerable<MonthlyPortfolioReportViewModel>> GetMonthlyPortfolioReportAsync(
            DateTime fechaInicio, DateTime fechaFin, Guid userId, byte? targetCurrencyId, CancellationToken ct)
        {
            Calls.Add(("monthly", fechaInicio, fechaFin, userId, targetCurrencyId));
            return Task.FromResult<IEnumerable<MonthlyPortfolioReportViewModel>>([new MonthlyPortfolioReportViewModel { Mes = "2025-01" }]);
        }

        public Task<IEnumerable<DailyPortfolioReportViewModel>> GetDailyPortfolioReportAsync(
            DateTime fechaInicio, DateTime fechaFin, Guid userId, byte? targetCurrencyId, CancellationToken ct)
        {
            Calls.Add(("daily", fechaInicio, fechaFin, userId, targetCurrencyId));
            return Task.FromResult<IEnumerable<DailyPortfolioReportViewModel>>([new DailyPortfolioReportViewModel { Fecha = fechaInicio }]);
        }

        public Task<IEnumerable<PortfolioChartComparisonViewModel>> GetPortfolioChartComparisonAsync(
            DateTime fechaInicio, DateTime fechaFin, Guid userId, byte? targetCurrencyId, CancellationToken ct)
        {
            Calls.Add(("chart", fechaInicio, fechaFin, userId, targetCurrencyId));
            return Task.FromResult<IEnumerable<PortfolioChartComparisonViewModel>>([new PortfolioChartComparisonViewModel { Fecha = fechaFin }]);
        }
    }
}
