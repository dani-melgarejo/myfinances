namespace ZZApp.Web.Configuration;

public class FmpConfig
{
    public required string BaseAddress { get; set; }
    public required string ApiKey { get; set; }
}

public class MarketHoursConfig
{
    public string OpenTimeUtc { get; set; } = "14:30";
    public string CloseTimeUtc { get; set; } = "21:00";
    public string TimeZone { get; set; } = "UTC";
    public string? Comment { get; set; }
}

public class AppConfig
{
    public required FmpConfig Fmp { get; set; }
    public MarketHoursConfig MarketHours { get; set; } = new MarketHoursConfig();
}
