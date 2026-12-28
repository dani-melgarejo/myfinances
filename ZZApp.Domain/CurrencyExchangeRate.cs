namespace ZZApp.Domain;

public class CurrencyExchangeRate
{
    public int Id { get; set; }

    public int FromCurrencyId { get; set; }

    public Currency FromCurrency { get; set; } = null!;

    public int ToCurrencyId { get; set; }

    public Currency ToCurrency { get; set; } = null!;

    public decimal Rate { get; set; }

    public DateTime Date { get; set; }

    public bool IsLatest { get; set; } = false;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    // Source of the exchange rate (Yahoo, API, Manual, etc.)
    public string? Source { get; set; }

    /// <summary>Creates the rate that becomes the latest one for its currency pair, dated on the UTC day of <paramref name="utcNow"/>.</summary>
    public static CurrencyExchangeRate CreateLatest(int fromCurrencyId, int toCurrencyId, decimal rate, string? source, DateTime utcNow) =>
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