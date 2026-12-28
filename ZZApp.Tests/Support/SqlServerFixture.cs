using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Persistence;

namespace ZZApp.Tests.Support;

/// <summary>Creates a throwaway LocalDB database with the application schema and drops it on dispose.</summary>
public sealed class SqlServerFixture : IDisposable
{
    private readonly string _connectionString =
        $"Server=(localdb)\\MSSQLLocalDB;Database=ZZApp_Tests_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True";

    public SqlServerFixture()
    {
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    /// <summary>Returns a new context on the fixture database.</summary>
    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_connectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    public void Dispose()
    {
        using var db = CreateContext();
        db.Database.EnsureDeleted();
    }
}
