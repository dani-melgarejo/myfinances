namespace ZZApp.Application.Movements;

public class StockMovementViewModel
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public string? Ticker { get; set; }
    public int Operation { get; set; }
    public DateTime Date { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public int Type { get; set; }

    // Currency support - nullable for backward compatibility (null = USD)
    public int? CurrencyId { get; set; }
    public string? CurrencyCode { get; set; }
    public string? CurrencySymbol { get; set; }
}

public class StockMovementFilterViewModel
{
    public int? AssetId { get; set; }
    public string? Ticker { get; set; }
    public int? Operation { get; set; }
    public int? Type { get; set; }
    public DateTime? FechaDesde { get; set; }
    public DateTime? FechaHasta { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string SortBy { get; set; } = "Date";
    public string SortDirection { get; set; } = "desc";
    public string? UserId { get; set; }
}

public class StockMovementPagedResult
{
    public IEnumerable<StockMovementViewModel> Data { get; set; } = [];
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public decimal TotalInvested { get; set; }
    public decimal TotalSold { get; set; }
    public decimal NetInvestment { get; set; }
}
