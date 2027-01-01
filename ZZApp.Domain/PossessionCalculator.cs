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
            var worth = previous is null ? 0m : totalPrice - previous.TotalPrice - NetInvestedOn(price.Date, movements);

            previous = new PossessionSnapshot(price.Date, quantity, totalPrice, worth);
            snapshots.Add(previous);
        }

        return snapshots;
    }

    private static decimal NetInvestedOn(DateTime day, IReadOnlyList<Movement> movements)
    {
        var sameDay = movements.Where(m => m.Date.Date == day.Date).ToList();
        var purchases = sameDay.Where(m => m.Operation == MovementOperation.Buy).Sum(m => m.Quantity * m.Price);
        var sales = sameDay.Where(m => m.Operation == MovementOperation.Sell).Sum(m => m.Quantity * m.Price);
        return purchases - sales;
    }
}
