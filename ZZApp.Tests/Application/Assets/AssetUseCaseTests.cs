using ZZApp.Application.Assets;
using ZZApp.Tests.Fakes;

namespace ZZApp.Tests.Application.Assets;

public class AssetUseCaseTests
{
    private readonly InMemoryAssetRepository _assets = new();

    [Fact]
    public async Task AddAsset_stores_ticker_upper_case()
    {
        await new AddAsset(_assets).ExecuteAsync("aapl", 2);

        var stored = Assert.Single(_assets.Items);
        Assert.Equal("AAPL", stored.Ticker);
        Assert.Equal((byte?)2, stored.CurrencyId);
    }

    [Fact]
    public async Task UpdateAsset_returns_false_when_missing()
    {
        Assert.False(await new UpdateAsset(_assets).ExecuteAsync(99, "msft", null));
    }

    [Fact]
    public async Task UpdateAsset_upper_cases_ticker()
    {
        await new AddAsset(_assets).ExecuteAsync("AAPL", null);

        var updated = await new UpdateAsset(_assets).ExecuteAsync(1, "msft", 3);

        Assert.True(updated);
        Assert.Equal("MSFT", _assets.Items[0].Ticker);
        Assert.Equal((byte?)3, _assets.Items[0].CurrencyId);
    }

    [Fact]
    public async Task DeleteAsset_returns_false_when_in_use()
    {
        await new AddAsset(_assets).ExecuteAsync("AAPL", null);
        _assets.InUseIds.Add(1);

        Assert.False(await new DeleteAsset(_assets).ExecuteAsync(1));
        Assert.Single(_assets.Items);
    }

    [Fact]
    public async Task DeleteAsset_returns_false_when_missing()
    {
        Assert.False(await new DeleteAsset(_assets).ExecuteAsync(99));
    }

    [Fact]
    public async Task DeleteAsset_removes_unused_asset()
    {
        await new AddAsset(_assets).ExecuteAsync("AAPL", null);

        Assert.True(await new DeleteAsset(_assets).ExecuteAsync(1));
        Assert.Empty(_assets.Items);
    }

    [Fact]
    public async Task GetAssetsPage_returns_items_and_total()
    {
        foreach (var ticker in new[] { "A", "B", "C" })
        {
            await new AddAsset(_assets).ExecuteAsync(ticker, null);
        }

        var page = await new GetAssetsPage(_assets).ExecuteAsync(2, 2);

        Assert.Equal("C", Assert.Single(page.Items).Ticker);
        Assert.Equal(3, page.Total);
    }
}
