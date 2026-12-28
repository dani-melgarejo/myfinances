using Microsoft.Extensions.Logging.Abstractions;
using ZZApp.Application.Currencies;
using ZZApp.Domain;
using ZZApp.Tests.Fakes;

namespace ZZApp.Tests.Application.Currencies;

public class GetActiveCurrenciesTests
{
    private readonly InMemoryCurrencyRepository _currencies = new();

    private GetActiveCurrencies UseCase() => new(_currencies, NullLogger<GetActiveCurrencies>.Instance);

    [Fact]
    public async Task Returns_only_active_currencies_ordered_by_code()
    {
        _currencies.Items.Add(new Currency { Id = 1, Code = "USD", IsActive = true });
        _currencies.Items.Add(new Currency { Id = 2, Code = "EUR", IsActive = true });
        _currencies.Items.Add(new Currency { Id = 3, Code = "ARS", IsActive = false });

        var result = await UseCase().ExecuteAsync();

        Assert.Equal(["EUR", "USD"], result.Select(c => c.Code));
    }

    [Fact]
    public async Task Maps_all_fields()
    {
        var created = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var updated = new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        _currencies.Items.Add(new Currency
        {
            Id = 7, Code = "CHF", Name = "Swiss Franc", Symbol = "Fr", IsDefault = true, IsActive = true,
            CreatedAt = created, UpdatedAt = updated
        });

        var currency = Assert.Single(await UseCase().ExecuteAsync());

        Assert.Equal(7, currency.Id);
        Assert.Equal("CHF", currency.Code);
        Assert.Equal("Swiss Franc", currency.Name);
        Assert.Equal("Fr", currency.Symbol);
        Assert.True(currency.IsDefault);
        Assert.True(currency.IsActive);
        Assert.Equal(created, currency.CreatedAt);
        Assert.Equal(updated, currency.UpdatedAt);
    }

    [Fact]
    public async Task Returns_empty_list_when_repository_throws()
    {
        _currencies.FailWith = new InvalidOperationException("db down");

        var result = await UseCase().ExecuteAsync();

        Assert.Empty(result);
    }
}
