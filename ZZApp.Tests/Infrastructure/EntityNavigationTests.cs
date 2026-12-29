using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Infrastructure;

public class EntityNavigationTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly PortfolioSeed.Ids _ids;

    public EntityNavigationTests()
    {
        using var db = _fixture.CreateContext();
        _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task A_movement_loads_its_asset_and_currency()
    {
        using var db = _fixture.CreateContext();

        var movement = await db.Movements
            .Include(m => m.Asset)
            .Include(m => m.Currency)
            .SingleAsync(m => m.AssetId == _ids.BbbId);

        Assert.Equal("BBB", movement.Asset?.Ticker);
        Assert.Equal("EUR", movement.Currency?.Code);
    }

    [Fact]
    public async Task A_possession_gets_an_id_and_loads_its_asset_and_currency()
    {
        using (var db = _fixture.CreateContext())
        {
            db.Possessions.Add(Possession.Create(PortfolioSeed.Day(2), _ids.BbbId, 2m, 40m, 40m, 2, PortfolioSeed.UserId));
            await db.SaveChangesAsync();
        }

        using var check = _fixture.CreateContext();
        var possession = await check.Possessions
            .Include(p => p.Asset)
            .Include(p => p.Currency)
            .SingleAsync();

        Assert.True(possession.Id > 0);
        Assert.Equal("BBB", possession.Asset?.Ticker);
        Assert.Equal("EUR", possession.Currency?.Code);
    }

    [Fact]
    public async Task A_price_loads_its_asset_and_currency()
    {
        using (var db = _fixture.CreateContext())
        {
            db.MarketData.Add(MarketData.Create(_ids.BbbId, PortfolioSeed.Day(9), 22m, 2));
            await db.SaveChangesAsync();
        }

        using var check = _fixture.CreateContext();
        var price = await check.MarketData
            .Include(m => m.Asset)
            .Include(m => m.Currency)
            .SingleAsync(m => m.Date == PortfolioSeed.Day(9));

        Assert.Equal("BBB", price.Asset?.Ticker);
        Assert.Equal("EUR", price.Currency?.Code);
    }

    [Fact]
    public async Task An_exchange_rate_gets_an_id_and_loads_both_currencies()
    {
        using var db = _fixture.CreateContext();

        var rate = await db.CurrencyExchangeRates
            .Include(r => r.FromCurrency)
            .Include(r => r.ToCurrency)
            .SingleAsync();

        Assert.True(rate.Id > 0);
        Assert.Equal("USD", rate.FromCurrency.Code);
        Assert.Equal("EUR", rate.ToCurrency.Code);
    }
}
