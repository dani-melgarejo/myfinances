using ZZApp.Application.Currencies;

namespace MyFinances.Logic.Interfaces;

public interface ICurrencyService
{
    Task<CurrencyViewModel?> GetCurrencyByIdAsync(int id);
    Task<CurrencyViewModel?> GetDefaultCurrencyAsync();
}