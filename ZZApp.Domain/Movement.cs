namespace ZZApp.Domain;

public class Movement
{
    private Movement()
    {
    }

    public int Id { get; private set; }

    public int AssetId { get; private set; }

    public Asset? Asset { get; private set; }

    public MovementOperation Operation { get; private set; }

    public DateTime Date { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal Price { get; private set; }

    public MovementType Type { get; private set; }

    // Currency relationship - nullable for backward compatibility (null = USD)
    public byte? CurrencyId { get; private set; }

    public Currency? Currency { get; private set; }

    public Guid? UserId { get; private set; }

    /// <summary>Quantity as it affects the holding: positive for a buy, negative for anything else.</summary>
    public decimal SignedQuantity => Operation == MovementOperation.Buy ? Quantity : -Quantity;

    /// <summary>Creates a movement; the date is stored without time, as the column holds only the day. Throws <see cref="DomainException"/> when the quantity is not greater than zero or the price is negative.</summary>
    public static Movement Create(
        int assetId,
        MovementOperation operation,
        DateTime date,
        decimal quantity,
        decimal price,
        MovementType type,
        byte? currencyId,
        Guid? userId)
    {
        EnsureValid(quantity, price);

        return new Movement
        {
            AssetId = assetId,
            Operation = operation,
            Date = date.Date,
            Quantity = quantity,
            Price = price,
            Type = type,
            CurrencyId = currencyId,
            UserId = userId
        };
    }

    /// <summary>Changes everything but the owner; the date is stored without time. Throws <see cref="DomainException"/> under the same rules as <see cref="Create"/>.</summary>
    public void Update(
        int assetId,
        MovementOperation operation,
        DateTime date,
        decimal quantity,
        decimal price,
        MovementType type,
        byte? currencyId)
    {
        EnsureValid(quantity, price);

        AssetId = assetId;
        Operation = operation;
        Date = date.Date;
        Quantity = quantity;
        Price = price;
        Type = type;
        CurrencyId = currencyId;
    }

    public override string ToString()
    {
        return $"Movements(AssetId={AssetId}, Operation={Operation}, Date={Date}, CurrencyId={CurrencyId})";
    }

    private static void EnsureValid(decimal quantity, decimal price)
    {
        if (quantity <= 0)
            throw new DomainException("La cantidad debe ser mayor que cero.");

        if (price < 0)
            throw new DomainException("El precio no puede ser negativo.");
    }
}
