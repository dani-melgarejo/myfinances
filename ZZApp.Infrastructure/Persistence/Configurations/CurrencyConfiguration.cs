using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.ToTable("currencies");
        builder.HasKey(c => c.Id);
        // tinyint en la base: hay pocas monedas y la clave se repite en cada movimiento, precio y tenencia.
        // La clave no usa CurrencyIdConversion: al insertar, EF le pone un valor temporal negativo que esa conversión rechazaría.
        builder.Property(c => c.Id).HasConversion<byte>().ValueGeneratedOnAdd();
        builder.Property(c => c.Code).HasColumnType("varchar(3)").HasMaxLength(3).IsRequired();
        builder.Property(c => c.Name).HasColumnType("varchar(50)").HasMaxLength(50).IsRequired();
        builder.Property(c => c.Symbol).HasColumnType("varchar(5)").HasMaxLength(5).IsRequired();
        builder.Property(c => c.IsDefault).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.IsDefault);

        var baseDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        builder.HasData(
            new Currency { Id = 1, Code = "USD", Name = "US Dollar", Symbol = "$", IsDefault = true, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 2, Code = "EUR", Name = "Euro", Symbol = "€", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 3, Code = "GBP", Name = "British Pound Sterling", Symbol = "£", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 4, Code = "JPY", Name = "Japanese Yen", Symbol = "¥", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 5, Code = "CAD", Name = "Canadian Dollar", Symbol = "C$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 6, Code = "AUD", Name = "Australian Dollar", Symbol = "A$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 7, Code = "CHF", Name = "Swiss Franc", Symbol = "CHF", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 8, Code = "CNY", Name = "Chinese Yuan", Symbol = "¥", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 9, Code = "ARS", Name = "Argentine Peso", Symbol = "$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 10, Code = "BRL", Name = "Brazilian Real", Symbol = "R$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 11, Code = "MXN", Name = "Mexican Peso", Symbol = "$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 12, Code = "CLP", Name = "Chilean Peso", Symbol = "$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 13, Code = "COP", Name = "Colombian Peso", Symbol = "$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 14, Code = "PEN", Name = "Peruvian Sol", Symbol = "S/", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 15, Code = "UYU", Name = "Uruguayan Peso", Symbol = "$U", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 16, Code = "INR", Name = "Indian Rupee", Symbol = "₹", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 17, Code = "KRW", Name = "South Korean Won", Symbol = "₩", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 18, Code = "SGD", Name = "Singapore Dollar", Symbol = "S$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 19, Code = "HKD", Name = "Hong Kong Dollar", Symbol = "HK$", IsDefault = false, IsActive = true, CreatedAt = baseDate },
            new Currency { Id = 20, Code = "NZD", Name = "New Zealand Dollar", Symbol = "NZ$", IsDefault = false, IsActive = true, CreatedAt = baseDate });
    }
}
