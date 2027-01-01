using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using ZZApp.Application.Assets;
using ZZApp.Application.Currencies;
using ZZApp.Application.Movements;
using ZZApp.Domain;

namespace ZZApp.Web.Mcp;

/// <summary>What an assistant connected through MCP can do: always on behalf of the user the access token belongs to.</summary>
[McpServerToolType]
public sealed class MovementTools(
    AddMovement addMovement,
    GetMovementsPage getMovementsPage,
    GetAssetByTicker getAssetByTicker,
    SearchAssets searchAssets,
    GetActiveCurrencies getActiveCurrencies,
    IHttpContextAccessor http)
{
    private const int PageSize = 25;
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"];

    public sealed record AssetResult(string Ticker, string Currency);

    public sealed record CurrencyResult(string Code, string Name, bool IsDefault);

    public sealed record MovementResult(int Id, string Ticker, string Operation, string Date, decimal Quantity, decimal Price, string Currency);

    public sealed record MovementsPageResult(IReadOnlyList<MovementResult> Movements, int Page, int TotalPages, int Total);

    [McpServerTool(Name = "search_assets", Title = "Search assets", ReadOnly = true, OpenWorld = false)]
    [Description("Finds the assets (stocks, ETFs...) a movement can be recorded for, by part of their ticker. Use it to get the exact ticker before adding a movement.")]
    public async Task<IReadOnlyList<AssetResult>> SearchAssetsAsync(
        [Description("Text the ticker must contain, for example 'AAP'.")] string query,
        CancellationToken ct)
    {
        var assets = await searchAssets.ExecuteAsync(query.Trim(), 20, ct);
        return assets.Select(asset => new AssetResult(asset.Ticker, asset.Currency?.Code ?? "USD")).ToList();
    }

    [McpServerTool(Name = "list_currencies", Title = "List currencies", ReadOnly = true, OpenWorld = false)]
    [Description("Lists the currencies a movement's price can be expressed in.")]
    public async Task<IReadOnlyList<CurrencyResult>> ListCurrenciesAsync(CancellationToken ct)
    {
        var currencies = await getActiveCurrencies.ExecuteAsync(ct);
        return currencies.Select(currency => new CurrencyResult(currency.Code, currency.Name, currency.IsDefault)).ToList();
    }

    [McpServerTool(Name = "list_movements", Title = "List movements", ReadOnly = true, OpenWorld = false)]
    [Description("Lists the user's buy and sell movements, newest first, 25 per page. Use it to check what is already recorded before adding, so nothing is loaded twice.")]
    public async Task<MovementsPageResult> ListMovementsAsync(
        [Description("Only movements whose ticker contains this text.")] string? ticker = null,
        [Description("Only movements on or after this date, as yyyy-MM-dd.")] string? from = null,
        [Description("Only movements on or before this date, as yyyy-MM-dd.")] string? to = null,
        [Description("Page number, starting at 1.")] int page = 1,
        CancellationToken ct = default)
    {
        var result = await getMovementsPage.ExecuteAsync(
            new StockMovementFilterViewModel
            {
                Ticker = string.IsNullOrWhiteSpace(ticker) ? null : ticker.Trim(),
                FechaDesde = from == null ? null : ParseDate(from, nameof(from)),
                FechaHasta = to == null ? null : ParseDate(to, nameof(to)),
                Page = Math.Max(page, 1),
                PageSize = PageSize,
                UserId = UserId()
            },
            ct);

        var movements = result.Data
            .Select(movement => new MovementResult(
                movement.Id,
                movement.Ticker ?? string.Empty,
                movement.Operation == (int)MovementOperation.Buy ? "buy" : "sell",
                movement.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                movement.Quantity,
                movement.Price,
                movement.CurrencyCode ?? "USD"))
            .ToList();
        return new MovementsPageResult(movements, result.Page, result.TotalPages, result.Total);
    }

    [McpServerTool(Name = "add_movement", Title = "Add movement", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Records one buy or sell of an asset in the user's portfolio. Each call adds a new movement, so do not repeat a call that succeeded.")]
    public async Task<string> AddMovementAsync(
        [Description("Exact ticker of the asset, as search_assets returns it.")] string ticker,
        [Description("'buy' or 'sell'.")] string operation,
        [Description("Date of the trade, as yyyy-MM-dd.")] string date,
        [Description("Number of units traded; greater than zero.")] decimal quantity,
        [Description("Price paid or received per unit; not negative.")] decimal price,
        [Description("Currency code of the price, as list_currencies returns it. Leave it out to use the asset's own currency.")] string? currency = null,
        CancellationToken ct = default)
    {
        var userId = UserId();

        MovementOperation movementOperation = operation.Trim().ToLowerInvariant() switch
        {
            "buy" => MovementOperation.Buy,
            "sell" => MovementOperation.Sell,
            _ => throw new McpException("operation must be 'buy' or 'sell'.")
        };
        var movementDate = ParseDate(date, nameof(date));

        var asset = await getAssetByTicker.ExecuteAsync(ticker, ct)
            ?? throw new McpException(
                $"There is no asset with ticker '{ticker.Trim()}'. Use search_assets to find it; a new asset has to be created in ZZ Portfolio Manager first.");

        var currencies = await getActiveCurrencies.ExecuteAsync(ct);
        var currencyId = asset.CurrencyId;
        if (!string.IsNullOrWhiteSpace(currency))
        {
            var chosen = currencies.FirstOrDefault(c => c.Code.Equals(currency.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new McpException($"There is no active currency with code '{currency.Trim()}'. Use list_currencies to see the valid codes.");
            currencyId = chosen.Id;
        }

        // A movement without currency is in USD, the same as everywhere else in the application.
        var currencyCode = currencies.FirstOrDefault(c => c.Id == currencyId)?.Code ?? "USD";

        try
        {
            await addMovement.ExecuteAsync(
                asset.Id, (int)movementOperation, movementDate, quantity, price, (int)MovementType.Stock, currencyId, userId, ct);
        }
        catch (DomainException ex)
        {
            throw new McpException(ex.Message);
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Recorded: {(movementOperation == MovementOperation.Buy ? "buy" : "sell")} {quantity} {asset.Ticker} at {price} {currencyCode} on {movementDate:yyyy-MM-dd}.");
    }

    /// <summary>Id of the user the access token was issued for.</summary>
    private Guid UserId() =>
        Guid.TryParse(http.HttpContext?.User.GetClaim(OpenIddictConstants.Claims.Subject), out var id)
            ? id
            : throw new McpException("The request carries no user.");

    private static DateTime ParseDate(string value, string parameter) =>
        DateTime.TryParseExact(value.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : throw new McpException($"{parameter} must be a date as yyyy-MM-dd.");
}
