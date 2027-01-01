using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using ZZApp.Domain;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class StocksControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly PortfolioSeed.Ids _ids;

    public StocksControllerTests()
    {
        using (var db = _fixture.CreateContext())
        {
            _ids = PortfolioSeed.ApplyAsync(db).GetAwaiter().GetResult();
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    private HttpClient AnonymousClient() => TestClients.Create(_factory);

    /// <summary>Registers a user, signs in as them and makes them the owner of the seeded AAA movements; BBB's stays with the seed user.</summary>
    private async Task<(HttpClient Client, Guid UserId)> SignedInOwnerOfAaaAsync()
    {
        var client = AnonymousClient();
        await client.PostAsync("/Account/Register", Form(
            ("Name", "Ana"), ("UserName", "ana"), ("Email", "ana@example.com"), ("Password", "secret1"), ("ConfirmPassword", "secret1")));
        using var db = _fixture.CreateContext();
        var userId = (await db.Users.SingleAsync(u => u.UserName == "ana")).Id;
        await db.Movements.Where(m => m.AssetId == _ids.AaaId)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.UserId, userId));
        return (client, userId);
    }

    /// <summary>Signs in as a user who owns no movements.</summary>
    private async Task<HttpClient> OtherUserClientAsync()
    {
        var client = AnonymousClient();
        await client.RegisterAsync("bob", "bob@example.com", "Bob");
        return client;
    }

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.ToDictionary(field => field.Key, field => field.Value));

    private static (string Key, string Value)[] MovementFields(int assetId, string quantity = "4", string price = "13") =>
    [
        ("AssetId", assetId.ToString()), ("Operation", "0"), ("Date", "2025-01-08"),
        ("Quantity", quantity), ("Price", price), ("Type", "0"), ("CurrencyId", "1")
    ];

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<List<Movement>> MovementsAsync()
    {
        using var db = _fixture.CreateContext();
        return await db.Movements.OrderBy(m => m.Id).ToListAsync();
    }

    private async Task<Movement> FirstAaaMovementAsync() =>
        (await MovementsAsync()).First(m => m.AssetId == _ids.AaaId);

    private static async Task<string> EditTokenAsync(HttpClient client, int movementId)
    {
        var page = await client.GetStringAsync($"/Stocks/Edit/{movementId}");
        return Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    [Fact]
    public async Task Index_shows_the_page()
    {
        var response = await (await SignedInOwnerOfAaaAsync()).Client.GetAsync("/Stocks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetData_returns_the_signed_in_users_movements_newest_first_with_totals()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();

        var json = await JsonAsync(await client.PostAsJsonAsync("/Stocks/GetData", new { }));

        Assert.True(json.GetProperty("success").GetBoolean());
        var data = json.GetProperty("data");
        Assert.Equal(3, data.GetProperty("total").GetInt32());
        var rows = data.GetProperty("data").EnumerateArray().ToList();
        Assert.All(rows, row => Assert.Equal("AAA", row.GetProperty("ticker").GetString()));
        Assert.Equal([3m, 5m, 10m], rows.Select(row => row.GetProperty("quantity").GetDecimal()));
        Assert.Equal(1, rows[0].GetProperty("operation").GetInt32());
        Assert.Equal(157.5m, data.GetProperty("totalInvested").GetDecimal());
        Assert.Equal(36m, data.GetProperty("totalSold").GetDecimal());
        Assert.Equal(121.5m, data.GetProperty("netInvestment").GetDecimal());
    }

    [Fact]
    public async Task GetData_applies_the_filter_and_paging_sent_by_the_grid()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();

        var json = await JsonAsync(await client.PostAsJsonAsync("/Stocks/GetData", new { operation = 0, page = 1, pageSize = 1 }));

        var data = json.GetProperty("data");
        Assert.Equal(2, data.GetProperty("total").GetInt32());
        Assert.Equal(2, data.GetProperty("totalPages").GetInt32());
        var row = Assert.Single(data.GetProperty("data").EnumerateArray());
        Assert.Equal(5m, row.GetProperty("quantity").GetDecimal());
    }

    [Fact]
    public async Task GetCurrencies_lists_the_active_currencies_for_the_selector()
    {
        var json = await JsonAsync(await (await SignedInOwnerOfAaaAsync()).Client.GetAsync("/Stocks/GetCurrencies"));

        var usd = json.EnumerateArray().Single(c => c.GetProperty("code").GetString() == "USD");
        Assert.Equal(1, usd.GetProperty("id").GetInt32());
        Assert.Equal("USD - US Dollar", usd.GetProperty("text").GetString());
        Assert.Equal("$", usd.GetProperty("symbol").GetString());
        Assert.True(usd.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task New_operation_page_shows_the_form()
    {
        var response = await (await SignedInOwnerOfAaaAsync()).Client.GetAsync("/Stocks/CreateOrEdit");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Nueva Operación", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Creating_an_operation_saves_it_for_the_signed_in_user()
    {
        var (client, userId) = await SignedInOwnerOfAaaAsync();

        var response = await client.PostAsync("/Stocks/CreateOrEdit", Form(MovementFields(_ids.BbbId)));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Stocks", response.Headers.Location?.OriginalString);
        var created = (await MovementsAsync()).Last();
        Assert.Equal((_ids.BbbId, MovementOperation.Buy, 4m, 13m, userId), (created.AssetId, created.Operation, created.Quantity, created.Price, created.UserId));
        Assert.Equal(new DateTime(2025, 1, 8), created.Date);
        Assert.Equal((byte?)1, created.CurrencyId);
    }

    [Fact]
    public async Task Creating_an_operation_without_signing_in_goes_to_login_and_saves_nothing()
    {
        var response = await AnonymousClient().PostAsync("/Stocks/CreateOrEdit", Form(MovementFields(_ids.BbbId)));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.AbsolutePath);
        Assert.Equal(4, (await MovementsAsync()).Count);
    }

    [Theory]
    [InlineData("0", "13", "La cantidad debe ser mayor que cero.")]
    [InlineData("4", "-1", "El precio no puede ser negativo.")]
    public async Task Creating_an_operation_that_breaks_a_rule_shows_the_message_and_saves_nothing(string quantity, string price, string message)
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();

        var response = await client.PostAsync("/Stocks/CreateOrEdit", Form(MovementFields(_ids.BbbId, quantity, price)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(4, (await MovementsAsync()).Count);
    }

    [Fact]
    public async Task Creating_an_operation_with_a_value_that_is_not_a_number_shows_the_form_again()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();

        var response = await client.PostAsync("/Stocks/CreateOrEdit", Form(MovementFields(_ids.BbbId, quantity: "abc")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4, (await MovementsAsync()).Count);
    }

    [Fact]
    public async Task Creating_an_operation_that_fails_in_the_database_shows_the_error()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();

        var response = await client.PostAsync("/Stocks/CreateOrEdit", Form(MovementFields(assetId: 99999)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Error al registrar la operación:", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(4, (await MovementsAsync()).Count);
    }

    [Fact]
    public async Task Edit_page_shows_the_operation()
    {
        var movement = await FirstAaaMovementAsync();

        var response = await (await SignedInOwnerOfAaaAsync()).Client.GetAsync($"/Stocks/Edit/{movement.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Editar Operación", html);
        Assert.Contains($"action=\"/Stocks/Edit/{movement.Id}\"", html);
    }

    [Fact]
    public async Task Edit_page_of_an_unknown_operation_goes_back_to_the_list()
    {
        var response = await (await SignedInOwnerOfAaaAsync()).Client.GetAsync("/Stocks/Edit/99999");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Stocks", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Editing_an_operation_saves_the_changes()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(_ids.AaaId, quantity: "7", price: "9")
            .Append(("Id", movement.Id.ToString()))
            .Append(("__RequestVerificationToken", await EditTokenAsync(client, movement.Id)))
            .ToArray();

        var response = await client.PostAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Stocks", response.Headers.Location?.OriginalString);
        var edited = (await MovementsAsync()).Single(m => m.Id == movement.Id);
        Assert.Equal((7m, 9m, new DateTime(2025, 1, 8)), (edited.Quantity, edited.Price, edited.Date));
    }

    [Fact]
    public async Task Editing_an_operation_so_that_it_breaks_a_rule_shows_the_message_and_changes_nothing()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(_ids.AaaId, quantity: "0")
            .Append(("Id", movement.Id.ToString()))
            .Append(("__RequestVerificationToken", await EditTokenAsync(client, movement.Id)))
            .ToArray();

        var response = await client.PostAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("La cantidad debe ser mayor que cero.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(movement.Quantity, (await MovementsAsync()).Single(m => m.Id == movement.Id).Quantity);
    }

    [Fact]
    public async Task Editing_with_a_value_that_is_not_a_number_shows_the_form_again()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(_ids.AaaId, quantity: "abc")
            .Append(("Id", movement.Id.ToString()))
            .Append(("__RequestVerificationToken", await EditTokenAsync(client, movement.Id)))
            .ToArray();

        var response = await client.PostAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Editar Operación", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(movement.Quantity, (await MovementsAsync()).Single(m => m.Id == movement.Id).Quantity);
    }

    [Fact]
    public async Task Editing_an_unknown_operation_shows_the_form_with_an_error()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(_ids.AaaId)
            .Append(("Id", "99999"))
            .Append(("__RequestVerificationToken", await EditTokenAsync(client, movement.Id)))
            .ToArray();

        var response = await client.PostAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("No se pudo actualizar la operación.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Editing_that_fails_in_the_database_shows_the_form_with_the_error()
    {
        var (client, _) = await SignedInOwnerOfAaaAsync();
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(assetId: 99999)
            .Append(("Id", movement.Id.ToString()))
            .Append(("__RequestVerificationToken", await EditTokenAsync(client, movement.Id)))
            .ToArray();

        var response = await client.PostAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Error al actualizar:", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(_ids.AaaId, (await MovementsAsync()).Single(m => m.Id == movement.Id).AssetId);
    }

    [Fact]
    public async Task Editing_without_the_antiforgery_token_is_rejected()
    {
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(_ids.AaaId, quantity: "7").Append(("Id", movement.Id.ToString())).ToArray();

        var response = await (await SignedInOwnerOfAaaAsync()).Client.PostWithoutTokenAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(movement.Quantity, (await MovementsAsync()).Single(m => m.Id == movement.Id).Quantity);
    }

    [Fact]
    public async Task Delete_removes_the_operation()
    {
        var movement = await FirstAaaMovementAsync();

        var json = await JsonAsync(await (await SignedInOwnerOfAaaAsync()).Client.PostAsync($"/Stocks/Delete/{movement.Id}", Form()));

        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal("Operación eliminada correctamente.", json.GetProperty("message").GetString());
        Assert.DoesNotContain(await MovementsAsync(), m => m.Id == movement.Id);
    }

    [Fact]
    public async Task Another_user_cannot_open_the_edit_page_of_an_operation()
    {
        var movement = await FirstAaaMovementAsync();
        var client = await OtherUserClientAsync();

        var response = await client.GetAsync($"/Stocks/Edit/{movement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Stocks", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Another_user_cannot_read_the_details_of_an_operation()
    {
        var movement = await FirstAaaMovementAsync();

        var json = await JsonAsync(await (await OtherUserClientAsync()).GetAsync($"/Stocks/GetDetails/{movement.Id}"));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("No se encontró la operación.", json.GetProperty("error").GetString());
        Assert.False(json.TryGetProperty("data", out _));
    }

    [Fact]
    public async Task Another_user_cannot_edit_an_operation()
    {
        var movement = await FirstAaaMovementAsync();
        var fields = MovementFields(_ids.AaaId, quantity: "7", price: "9").Append(("Id", movement.Id.ToString())).ToArray();

        var response = await (await OtherUserClientAsync()).PostAsync("/Stocks/Edit", Form(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("No se pudo actualizar la operación.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(movement.Quantity, (await MovementsAsync()).Single(m => m.Id == movement.Id).Quantity);
    }

    [Fact]
    public async Task Another_user_cannot_delete_an_operation()
    {
        var movement = await FirstAaaMovementAsync();

        var json = await JsonAsync(await (await OtherUserClientAsync()).PostAsync($"/Stocks/Delete/{movement.Id}", Form()));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Contains(await MovementsAsync(), m => m.Id == movement.Id);
    }

    [Fact]
    public async Task Delete_of_an_unknown_operation_reports_it_was_not_found()
    {
        var json = await JsonAsync(await (await SignedInOwnerOfAaaAsync()).Client.PostAsync("/Stocks/Delete/99999", Form()));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("No se encontró la operación.", json.GetProperty("error").GetString());
        Assert.Equal(4, (await MovementsAsync()).Count);
    }

    [Fact]
    public async Task GetDetails_returns_the_operation()
    {
        var movement = await FirstAaaMovementAsync();

        var json = await JsonAsync(await (await SignedInOwnerOfAaaAsync()).Client.GetAsync($"/Stocks/GetDetails/{movement.Id}"));

        Assert.True(json.GetProperty("success").GetBoolean());
        var data = json.GetProperty("data");
        Assert.Equal(movement.Id, data.GetProperty("id").GetInt32());
        Assert.Equal("AAA", data.GetProperty("ticker").GetString());
        Assert.Equal(10m, data.GetProperty("quantity").GetDecimal());
        Assert.Equal(10m, data.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task GetDetails_of_an_unknown_operation_reports_it_was_not_found()
    {
        var json = await JsonAsync(await (await SignedInOwnerOfAaaAsync()).Client.GetAsync("/Stocks/GetDetails/99999"));

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("No se encontró la operación.", json.GetProperty("error").GetString());
    }
}
