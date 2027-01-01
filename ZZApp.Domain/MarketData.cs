namespace ZZApp.Domain;

public class MarketData
{
    private MarketData()
    {
    }

    public int Id { get; private set; }

    public int AssetId { get; private set; }

    public Asset? Asset { get; private set; }

    public DateTime Date { get; private set; }

    public decimal Close { get; private set; }

    // Currency relationship - nullable for backward compatibility (null = USD)
    public byte? CurrencyId { get; private set; }

    public Currency? Currency { get; private set; }

    /// <summary>Creates the closing price of an asset for one day; the time of day is dropped.</summary>
    public static MarketData Create(int assetId, DateTime date, decimal close, byte? currencyId = null) =>
        new() { AssetId = assetId, Date = date.Date, Close = close, CurrencyId = currencyId };

    /// <summary>Replaces the closing price.</summary>
    public void ChangeClose(decimal close) => Close = close;

    public override string ToString()
    {
        return $"MarketData(AssetId={AssetId}, Date={Date}, Close={Close}, CurrencyId={CurrencyId})";
    }
}
