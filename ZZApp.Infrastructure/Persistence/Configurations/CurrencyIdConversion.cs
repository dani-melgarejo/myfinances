using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ZZApp.Infrastructure.Persistence.Configurations;

/// <summary>Stores a currency id, an int in the domain, as tinyint. An id outside 0-255 throws <see cref="OverflowException"/> instead of wrapping around to the id of another currency.</summary>
internal static class CurrencyIdConversion
{
    public static readonly ValueConverter<int, byte> Converter = new(id => checked((byte)id), stored => stored);
}
