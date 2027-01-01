namespace ZZApp.Domain;

public class MarketSchedule
{
    private MarketSchedule()
    {
    }

    public int Id { get; private set; }

    public TimeSpan OpenTimeUtc { get; private set; }

    public TimeSpan CloseTimeUtc { get; private set; }

    public DateTime? UpdatedAt { get; private set; }

    /// <summary>Last market day every user's portfolio was brought up to date for by the scheduled refresh; null until it first runs.</summary>
    public DateTime? LastPortfolioRefreshDate { get; private set; }

    /// <summary>The opening hours this schedule describes.</summary>
    public MarketHours Hours => new(OpenTimeUtc, CloseTimeUtc);

    /// <summary>Creates a schedule. Throws <see cref="DomainException"/> when a time is not a time of day or the opening is not before the closing.</summary>
    public static MarketSchedule Create(TimeSpan openTimeUtc, TimeSpan closeTimeUtc)
    {
        EnsureValid(openTimeUtc, closeTimeUtc);

        return new MarketSchedule { OpenTimeUtc = openTimeUtc, CloseTimeUtc = closeTimeUtc };
    }

    /// <summary>Replaces both times and records when it happened. Throws <see cref="DomainException"/> under the same rules as <see cref="Create"/>.</summary>
    public void Change(TimeSpan openTimeUtc, TimeSpan closeTimeUtc, DateTime utcNow)
    {
        EnsureValid(openTimeUtc, closeTimeUtc);

        OpenTimeUtc = openTimeUtc;
        CloseTimeUtc = closeTimeUtc;
        UpdatedAt = utcNow;
    }

    /// <summary>Records that every portfolio is up to date with the prices of <paramref name="dataDate"/>.</summary>
    public void MarkPortfoliosRefreshed(DateTime dataDate) => LastPortfolioRefreshDate = dataDate.Date;

    private static void EnsureValid(TimeSpan openTimeUtc, TimeSpan closeTimeUtc)
    {
        if (!IsTimeOfDay(openTimeUtc) || !IsTimeOfDay(closeTimeUtc))
            throw new DomainException("Los horarios deben estar entre 00:00 y 23:59.");

        if (openTimeUtc >= closeTimeUtc)
            throw new DomainException("La hora de apertura debe ser anterior a la de cierre.");
    }

    private static bool IsTimeOfDay(TimeSpan time) => time >= TimeSpan.Zero && time < TimeSpan.FromDays(1);
}
