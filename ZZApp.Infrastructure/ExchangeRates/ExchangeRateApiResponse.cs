namespace ZZApp.Infrastructure.ExchangeRates;

public class ExchangeRateApiResponse
{
    public string Result { get; set; } = string.Empty;
    public string Documentation { get; set; } = string.Empty;
    public string TermsOfUse { get; set; } = string.Empty;
    public long TimeLastUpdateUnix { get; set; }
    public string TimeLastUpdateUtc { get; set; } = string.Empty;
    public long TimeNextUpdateUnix { get; set; }
    public string TimeNextUpdateUtc { get; set; } = string.Empty;
    public string BaseCode { get; set; } = string.Empty;
    public Dictionary<string, decimal> ConversionRates { get; set; } = new Dictionary<string, decimal>();
}
