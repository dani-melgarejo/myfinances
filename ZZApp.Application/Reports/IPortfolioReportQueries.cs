namespace ZZApp.Application.Reports;

public interface IPortfolioReportQueries
{
    /// <summary>Per-asset summary of the period, plus totals, in the target currency (USD when null).</summary>
    Task<IEnumerable<PortfolioReportViewModel>> GetPortfolioReportAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct);

    /// <summary>One row per month of the period, in the target currency (USD when null).</summary>
    Task<IEnumerable<MonthlyPortfolioReportViewModel>> GetMonthlyPortfolioReportAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct);

    /// <summary>One row per day of the period, in the target currency (USD when null).</summary>
    Task<IEnumerable<DailyPortfolioReportViewModel>> GetDailyPortfolioReportAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct);

    /// <summary>Accumulated return of the portfolio and of the S&amp;P 500, one row per day of the period.</summary>
    Task<IEnumerable<PortfolioChartComparisonViewModel>> GetPortfolioChartComparisonAsync(
        DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct);
}
