namespace ZZApp.Domain;

public static class PossessionCalculator
{
    /// <summary>One snapshot per price date, in date order. Values are not rounded.</summary>
    public static IReadOnlyList<PossessionSnapshot> Calculate(
        IReadOnlyList<Movement> movements,
        IReadOnlyList<(DateTime Date, decimal Close)> prices)
    {
        var snapshots = new List<PossessionSnapshot>(prices.Count);
        PossessionSnapshot? previous = null;

        foreach (var price in prices.OrderBy(p => p.Date))
        {
            // A movement counts from its calendar day on, whatever its time of day: the same rule NetInvestedOn uses.
            var quantity = movements.Where(m => m.Date.Date <= price.Date.Date).Sum(m => m.SignedQuantity);
            var totalPrice = quantity * price.Close;
            var worth = previous is null ? 0m : totalPrice - previous.TotalPrice - NetInvestedBetween(previous.Date, price.Date, movements);

            previous = new PossessionSnapshot(price.Date, quantity, totalPrice, worth);
            snapshots.Add(previous);
        }

        return snapshots;
    }

    /// <summary>What was bought minus what was sold after one price date and up to the next. It is a range and not a single day because a movement can fall on a day without price, such as a weekend: it belongs to the next day that has one.</summary>
    private static decimal NetInvestedBetween(DateTime previousDay, DateTime day, IReadOnlyList<Movement> movements)
    {
        var inRange = movements.Where(m => m.Date.Date > previousDay.Date && m.Date.Date <= day.Date).ToList();
        var purchases = inRange.Where(m => m.Operation == MovementOperation.Buy).Sum(m => m.Quantity * m.Price);
        var sales = inRange.Where(m => m.Operation == MovementOperation.Sell).Sum(m => m.Quantity * m.Price);
        return purchases - sales;
    }
}
