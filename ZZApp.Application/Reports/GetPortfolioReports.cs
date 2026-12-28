namespace ZZApp.Application.Reports;

public sealed class GetPortfolioReports(IPortfolioReportQueries queries)
{
    /// <summary>Per-asset summary of the period, plus totals.</summary>
    public Task<IEnumerable<PortfolioReportViewModel>> SummaryAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct = default) =>
        queries.GetPortfolioReportAsync(fechaInicio, fechaFin, userId, targetCurrencyId, ct);

    /// <summary>One row per month of the period.</summary>
    public Task<IEnumerable<MonthlyPortfolioReportViewModel>> MonthlyAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct = default) =>
        queries.GetMonthlyPortfolioReportAsync(fechaInicio, fechaFin, userId, targetCurrencyId, ct);

    /// <summary>One row per day of the period.</summary>
    public Task<IEnumerable<DailyPortfolioReportViewModel>> DailyAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct = default) =>
        queries.GetDailyPortfolioReportAsync(fechaInicio, fechaFin, userId, targetCurrencyId, ct);

    /// <summary>Accumulated return of the portfolio against the S&amp;P 500, one row per day.</summary>
    public Task<IEnumerable<PortfolioChartComparisonViewModel>> ChartComparisonAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct = default) =>
        queries.GetPortfolioChartComparisonAsync(fechaInicio, fechaFin, userId, targetCurrencyId, ct);
}
