namespace ZZApp.Domain;

public class Currency
{
    public byte Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Symbol { get; set; } = string.Empty;

    public bool IsDefault { get; set; } = false;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public virtual ICollection<Asset> Assets { get; set; } = new List<Asset>();
    public virtual ICollection<MarketData> MarketData { get; set; } = new List<MarketData>();
    public virtual ICollection<Movement> Movements { get; set; } = new List<Movement>();
    public virtual ICollection<Possession> Possessions { get; set; } = new List<Possession>();
    
    // Exchange rate navigation properties
    public virtual ICollection<CurrencyExchangeRate> FromExchangeRates { get; set; } = new List<CurrencyExchangeRate>();
    public virtual ICollection<CurrencyExchangeRate> ToExchangeRates { get; set; } = new List<CurrencyExchangeRate>();

    public override string ToString()
    {
        return $"Currency(Id={Id}, Code=\"{Code}\", Name=\"{Name}\", Symbol=\"{Symbol}\", IsDefault={IsDefault})";
    }
}