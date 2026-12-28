namespace ZZApp.Domain;

public sealed class MarketHours(TimeSpan openUtc, TimeSpan closeUtc)
{
    /// <summary>True on weekdays from the opening time up to, but not including, the closing time (UTC).</summary>
    public bool IsOpenAt(DateTime utc)
    {
        if (IsWeekend(utc))
            return false;

        return utc.TimeOfDay >= openUtc && utc.TimeOfDay < closeUtc;
    }

    /// <summary>Last day with a final closing price: the previous business day while the market is open, otherwise that day, moved back to Friday on weekends.</summary>
    public DateTime EffectiveDataDateAt(DateTime utc)
    {
        var effectiveDate = utc.Date;

        if (IsOpenAt(utc))
            effectiveDate = effectiveDate.AddDays(-1);

        while (IsWeekend(effectiveDate))
            effectiveDate = effectiveDate.AddDays(-1);

        return effectiveDate;
    }

    private static bool IsWeekend(DateTime date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}
