namespace ZZApp.Application.MarketPrices;

public sealed record DailyPrice(DateTime Date, decimal Close, decimal? Open, decimal? High, decimal? Low, long? Volume);
