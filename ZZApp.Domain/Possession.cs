namespace ZZApp.Domain;

public class Possession
{
    private Possession()
    {
    }

    public int Id { get; private set; }

    public DateTime Date { get; private set; }

    public int AssetId { get; private set; }

    public Asset? Asset { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal TotalPrice { get; private set; }

    public decimal Worth { get; private set; }

    // Currency relationship - nullable for backward compatibility (null = USD)
    public int? CurrencyId { get; private set; }

    public Currency? Currency { get; private set; }

    public string? UserId { get; private set; }

    /// <summary>Creates what a user holds of an asset on one day.</summary>
    public static Possession Create(
        DateTime date, int assetId, decimal quantity, decimal totalPrice, decimal worth, int? currencyId, string userId) =>
        new()
        {
            Date = date,
            AssetId = assetId,
            Quantity = quantity,
            TotalPrice = totalPrice,
            Worth = worth,
            CurrencyId = currencyId,
            UserId = userId
        };

    /// <summary>Sets the currency the amounts are expressed in.</summary>
    public void ChangeCurrency(int? currencyId) => CurrencyId = currencyId;

    public override string ToString()
    {
        return $"Possession(AssetId={AssetId}, Date={Date}, Quantity={Quantity}, TotalPrice={TotalPrice}, Worth={Worth}, CurrencyId={CurrencyId})";
    }
}
