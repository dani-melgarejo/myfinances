namespace ZZApp.Application.MarketPrices;

public sealed class MarketDataUnavailableException(string message, Exception inner) : Exception(message, inner);
