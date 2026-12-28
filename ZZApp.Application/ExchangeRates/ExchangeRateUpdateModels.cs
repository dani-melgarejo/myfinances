namespace ZZApp.Application.ExchangeRates;

public class ExchangeRateUpdateRequest
{
    public string Source { get; set; } = "ExchangeRate-API";
    public bool OverwriteExisting { get; set; } = true;
    public List<string>? SpecificCurrencies { get; set; }
}

public class ExchangeRateUpdateResponse
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public int TotalRatesProcessed { get; set; }
    public int NewRatesAdded { get; set; }
    public int RatesUpdated { get; set; }
    public int RatesSkipped { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string Source { get; set; } = string.Empty;
    public List<string> ProcessedCurrencies { get; set; } = new List<string>();
    public List<string> SkippedCurrencies { get; set; } = new List<string>();
    public List<string> ErrorMessages { get; set; } = new List<string>();
}
