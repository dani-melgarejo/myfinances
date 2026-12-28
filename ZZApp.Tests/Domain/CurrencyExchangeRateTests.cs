using ZZApp.Domain;

namespace ZZApp.Tests.Domain;

public class CurrencyExchangeRateTests
{
    private static readonly DateTime Now = new(2025, 1, 3, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CreateLatest_sets_date_to_utc_day_and_flags_latest()
    {
        var rate = CurrencyExchangeRate.CreateLatest(1, 2, 0.6m, "ExchangeRate-API", Now);

        Assert.Equal(1, rate.FromCurrencyId);
        Assert.Equal(2, rate.ToCurrencyId);
        Assert.Equal(0.6m, rate.Rate);
        Assert.Equal("ExchangeRate-API", rate.Source);
        Assert.Equal(new DateTime(2025, 1, 3), rate.Date);
        Assert.True(rate.IsLatest);
        Assert.Equal(Now, rate.CreatedAt);
        Assert.Null(rate.UpdatedAt);
    }

    [Fact]
    public void Demote_clears_latest_and_stamps_updated()
    {
        var rate = CurrencyExchangeRate.CreateLatest(1, 2, 0.6m, null, Now);
        var later = Now.AddHours(2);

        rate.Demote(later);

        Assert.False(rate.IsLatest);
        Assert.Equal(later, rate.UpdatedAt);
    }
}
