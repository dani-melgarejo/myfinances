using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Domain;

public class EntityDescriptionTests
{
    private static readonly DateTime Day = new(2025, 1, 3);

    [Fact]
    public void Asset_describes_itself()
    {
        Assert.Equal("Asset(Id=0, Ticker=\"AAA\", CurrencyId=2)", Asset.Create("aaa", 2).ToString());
    }

    [Fact]
    public void Currency_describes_itself()
    {
        var currency = new Currency { Id = 2, Code = "EUR", Name = "Euro", Symbol = "€", IsDefault = false };

        Assert.Equal("Currency(Id=2, Code=\"EUR\", Name=\"Euro\", Symbol=\"€\", IsDefault=False)", currency.ToString());
    }

    [Fact]
    public void Movement_describes_itself()
    {
        var movement = Movement.Create(1, MovementOperation.Sell, Day, 4m, 10m, MovementType.Stock, 2, PortfolioSeed.UserId);

        Assert.Equal($"Movements(AssetId=1, Operation=Sell, Date={Day}, CurrencyId=2)", movement.ToString());
    }

    [Fact]
    public void Possession_describes_itself()
    {
        var possession = Possession.Create(Day, 1, 4m, 40m, 44m, null, PortfolioSeed.UserId);

        Assert.Equal(
            $"Possession(AssetId=1, Date={Day}, Quantity=4, TotalPrice=40, Worth=44, CurrencyId=)",
            possession.ToString());
    }

    [Fact]
    public void MarketData_describes_itself()
    {
        var price = MarketData.Create(1, Day.AddHours(15), 12m, 2);

        Assert.Equal($"MarketData(AssetId=1, Date={Day}, Close=12, CurrencyId=2)", price.ToString());
    }

    [Fact]
    public void CurrencyExchangeRate_describes_itself()
    {
        var rate = CurrencyExchangeRate.CreateLatest(1, 2, 2m, "Test", Day.AddHours(15));

        Assert.Equal(
            $"CurrencyExchangeRate(FromCurrencyId=1, ToCurrencyId=2, Rate=2, Date={Day}, IsLatest=True)",
            rate.ToString());
    }
}
