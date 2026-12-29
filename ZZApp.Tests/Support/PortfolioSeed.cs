using ZZApp.Domain;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Tests.Support;

/// <summary>Fixed data set used by the characterization and repository tests.</summary>
public static class PortfolioSeed
{
    public static readonly Guid UserId = new("11111111-1111-1111-1111-111111111111");

    public static readonly Guid OtherUserId = new("22222222-2222-2222-2222-222222222222");

    public sealed record Ids(int AaaId, int BbbId, int Sp500Id);

    /// <summary>Inserts the user, three assets, their prices, the movements and one exchange rate.</summary>
    public static async Task<Ids> ApplyAsync(ApplicationDbContext db)
    {
        db.Users.Add(new ApplicationUser { Id = UserId, UserName = "u1", Name = "User One" });

        var aaa = Asset.Create("AAA", null);
        var bbb = Asset.Create("BBB", 2);
        var sp500 = Asset.Create("^GSPC", null);
        db.Assets.AddRange(aaa, bbb, sp500);
        await db.SaveChangesAsync();

        AddPrices(db, aaa.Id, (2, 10m), (3, 11m), (6, 12m), (7, 12m));
        AddPrices(db, bbb.Id, (2, 20m), (3, 21m));
        AddPrices(db, sp500.Id, (2, 5000m), (3, 5050m), (6, 5100m), (7, 5075m));
        db.MarketData.Add(MarketData.Create(sp500.Id, new DateTime(2024, 12, 31), 4900m));

        db.Movements.AddRange(
            NewMovement(aaa, 2, 0, 10m, 10m),
            NewMovement(aaa, 6, 0, 5m, 11.5m),
            NewMovement(aaa, 7, 1, 3m, 12m),
            NewMovement(bbb, 2, 0, 2m, 20m));

        db.CurrencyExchangeRates.Add(CurrencyExchangeRate.CreateLatest(1, 2, 0.5m, "Test", Day(2)));

        await db.SaveChangesAsync();
        return new Ids(aaa.Id, bbb.Id, sp500.Id);
    }

    /// <summary>A day of January 2025.</summary>
    public static DateTime Day(int day) => new(2025, 1, day);

    private static void AddPrices(ApplicationDbContext db, int assetId, params (int Day, decimal Close)[] prices)
    {
        foreach (var (day, close) in prices)
        {
            db.MarketData.Add(MarketData.Create(assetId, Day(day), close));
        }
    }

    private static Movement NewMovement(Asset asset, int day, int operation, decimal quantity, decimal price) =>
        Movement.Create(
            asset.Id, (MovementOperation)operation, Day(day), quantity, price, MovementType.Stock, asset.CurrencyId, UserId);
}
