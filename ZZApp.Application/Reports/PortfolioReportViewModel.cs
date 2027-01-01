namespace ZZApp.Application.Reports;

public class PortfolioReportViewModel
{
    public required string TipoReporte { get; set; }
    public required string Ticker { get; set; }
    public decimal TenenciaInicial { get; set; }
    public decimal TenenciaFinal { get; set; }
    public decimal TenenciaInicialMasInversionNeta { get; set; }
    public decimal GananciaPerdidaUsd { get; set; }
    public decimal Compras { get; set; }
    public decimal Ventas { get; set; }
    public decimal InversionNeta { get; set; }
    public decimal PorcentajeGananciaPerdida { get; set; }
    public decimal SP500Rendimiento { get; set; }

    // Currency display properties
    public string CurrencyCode { get; set; } = "USD";
    public string CurrencySymbol { get; set; } = "$";
}

public class PortfolioReportRequestViewModel
{
    public DateTime FechaInicio { get; set; } = DateTime.Today.AddMonths(-1);
    public DateTime FechaFin { get; set; } = DateTime.Today;
    public byte? TargetCurrencyId { get; set; } = null; // null = USD by default
    public string TargetCurrencyCode { get; set; } = "USD";
    public string TargetCurrencySymbol { get; set; } = "$";
}

public class MonthlyPortfolioReportViewModel
{
    public required string Mes { get; set; }
    public decimal TenenciaInicial { get; set; }
    public decimal TenenciaFinal { get; set; }
    public decimal GananciaPerdidaUsd { get; set; }
    public decimal Compras { get; set; }
    public decimal Ventas { get; set; }
    public decimal InversionNeta { get; set; }
    public decimal PorcentajeGananciaPerdida { get; set; }
    public decimal SP500Rendimiento { get; set; }

    // Currency display properties
    public string CurrencyCode { get; set; } = "USD";
    public string CurrencySymbol { get; set; } = "$";
}

public class DailyPortfolioReportViewModel
{
    public DateTime Fecha { get; set; }
    public decimal TenenciaInicial { get; set; }
    public decimal TenenciaFinal { get; set; }
    public decimal GananciaPerdidaUsd { get; set; }
    public decimal Compras { get; set; }
    public decimal Ventas { get; set; }
    public decimal InversionNeta { get; set; }
    public decimal PorcentajeGananciaPerdida { get; set; }
    public decimal SP500Rendimiento { get; set; }

    // Currency display properties
    public string CurrencyCode { get; set; } = "USD";
    public string CurrencySymbol { get; set; } = "$";
}

public class PortfolioChartComparisonViewModel
{
    public DateTime Fecha { get; set; }
    public decimal PortfolioRendimientoAcumulado { get; set; }
    public decimal SP500RendimientoAcumulado { get; set; }
}