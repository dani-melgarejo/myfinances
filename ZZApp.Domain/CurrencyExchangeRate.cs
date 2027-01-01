namespace ZZApp.Domain;

public class CurrencyExchangeRate
{
    private CurrencyExchangeRate()
    {
    }

    public int Id { get; private set; }

    public byte FromCurrencyId { get; private set; }

    public Currency FromCurrency { get; private set; } = null!;

    public byte ToCurrencyId { get; private set; }

    public Currency ToCurrency { get; private set; } = null!;

    public decimal Rate { get; private set; }

    public DateTime Date { get; private set; }

    public bool IsLatest { get; private set; } = false;

    public DateTime CreatedAt { get; private set; }

    public DateTime? UpdatedAt { get; private set; }

    // Source of the exchange rate (Yahoo, API, Manual, etc.)
    public string? Source { get; private set; }

    /// <summary>Creates the rate that becomes the latest one for its currency pair, dated on the UTC day of <paramref name="utcNow"/>.</summary>
    public static CurrencyExchangeRate CreateLatest(byte fromCurrencyId, byte toCurrencyId, decimal rate, string? source, DateTime utcNow) =>
        new()
        {
            FromCurrencyId = fromCurrencyId,
            ToCurrencyId = toCurrencyId,
            Rate = rate,
            Date = utcNow.Date,
            IsLatest = true,
            Source = source,
            CreatedAt = utcNow
        };

    /// <summary>Marks the rate as no longer the latest one for its currency pair.</summary>
    public void Demote(DateTime utcNow)
    {
        IsLatest = false;
        UpdatedAt = utcNow;
    }

    public override string ToString()
    {
        return $"CurrencyExchangeRate(FromCurrencyId={FromCurrencyId}, ToCurrencyId={ToCurrencyId}, Rate={Rate}, Date={Date}, IsLatest={IsLatest})";
    }
}