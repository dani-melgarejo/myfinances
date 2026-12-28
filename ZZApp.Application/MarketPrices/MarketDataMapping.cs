using ZZApp.Domain;

namespace ZZApp.Application.MarketPrices;

internal static class MarketDataMapping
{
    /// <summary>Maps a row loaded with its asset to the view model the screens use.</summary>
    public static MarketDataViewModel ToViewModel(this MarketData item) => new()
    {
        Id = item.Id,
        AssetId = item.AssetId,
        Ticker = item.Asset!.Ticker,
        Date = item.Date,
        Close = item.Close
    };
}
