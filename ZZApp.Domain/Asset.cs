namespace ZZApp.Domain;

public class Asset
{
    private Asset()
    {
    }

    public int Id { get; private set; }

    public string Ticker { get; private set; } = string.Empty;

    // Currency relationship - nullable for backward compatibility (null = USD)
    public byte? CurrencyId { get; private set; }

    public Currency? Currency { get; private set; }

    /// <summary>Creates an asset; the ticker is stored in upper case.</summary>
    public static Asset Create(string ticker, byte? currencyId) =>
        new() { Ticker = ticker.ToUpper(), CurrencyId = currencyId };

    /// <summary>Changes ticker and currency; the ticker is stored in upper case.</summary>
    public void Update(string ticker, byte? currencyId)
    {
        Ticker = ticker.ToUpper();
        CurrencyId = currencyId;
    }

    public override string ToString()
    {
        return $"Asset(Id={Id}, Ticker=\"{Ticker}\", CurrencyId={CurrencyId})";
    }
}
