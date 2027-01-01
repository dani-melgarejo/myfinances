using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ZZApp.Infrastructure.Persistence;

namespace ZZApp.Tests.Support;

/// <summary>
/// Gives a test its own LocalDB database with the application schema and only the seeded rows.
/// Databases are pooled: creating one is slow, so a fixture takes a free one and empties it instead of creating and dropping a database per test.
/// They are dropped when the run ends (see <see cref="PooledDatabasesTestFramework"/>); the ones a killed run left behind are dropped by the next run.
/// </summary>
public sealed class SqlServerFixture : IDisposable
{
    private const string Server = "(localdb)\\MSSQLLocalDB";
    private const string NamePrefix = "ZZApp_Tests_";

    // Databases no fixture is using right now. Each test takes one for itself, so tests still run in parallel.
    private static readonly ConcurrentBag<string> Free = [];
    private static readonly ConcurrentBag<string> Created = [];
    private static readonly object DropLock = new();

    private readonly string _database;
    private readonly string _connectionString;

    static SqlServerFixture()
    {
        DropDatabasesOfDeadRuns();
        // Fallback for runners that do not dispose the test framework: the process may be killed before this ends.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DropPool();
    }

    /// <summary>Drops every database this run created. Called when the run is over.</summary>
    internal static void DropPool()
    {
        // The framework is disposed more than once (and the process exit calls this too), sometimes before any
        // database exists: each call drops what there is, one call at a time so two never drop the same database at once.
        lock (DropLock)
            DropDatabases(Created, inParallel: true);
    }

    /// <summary>Connection string of the fixture database.</summary>
    public string ConnectionString => _connectionString;

    public SqlServerFixture()
    {
        if (Free.TryTake(out var pooled))
        {
            _database = pooled;
            _connectionString = ConnectionStringFor(pooled);
            Execute(_connectionString, ResetSql);
            return;
        }

        // The process id in the name tells a later run whether the run that created the database is still alive.
        _database = $"{NamePrefix}{Environment.ProcessId}_{Guid.NewGuid():N}";
        _connectionString = ConnectionStringFor(_database);
        Created.Add(_database);

        using var db = CreateContext();
        db.Database.EnsureCreated();
        Execute(_connectionString, CaptureSeedSql);
    }

    /// <summary>Returns a new context on the fixture database, with the same retry options the application registers.</summary>
    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(
                _connectionString,
                sqlServerOptions => sqlServerOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null))
            .Options;
        return new ApplicationDbContext(options);
    }

    /// <summary>Hands the database back to the pool. It is emptied when the next fixture takes it, so a test that failed half way leaves nothing behind.</summary>
    public void Dispose() => Free.Add(_database);

    private static string ConnectionStringFor(string database) =>
        $"Server={Server};Database={database};Integrated Security=True;TrustServerCertificate=True";

    private static void Execute(string connectionString, string sql)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void DropDatabasesOfDeadRuns()
    {
        var stale = new List<string>();
        using (var connection = new SqlConnection(ConnectionStringFor("master")))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT name FROM sys.databases WHERE name LIKE '{NamePrefix}%'";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var name = reader.GetString(0);
                var processId = name[NamePrefix.Length..].Split('_')[0];
                if (int.TryParse(processId, out var id) && !IsRunning(id))
                    stale.Add(name);
            }
        }

        // One by one: this runs inside the static constructor, and another thread that touches this class
        // would wait for the constructor to finish while the constructor waits for that thread.
        DropDatabases(stale, inParallel: false);
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void DropDatabases(IEnumerable<string> databases, bool inParallel)
    {
        SqlConnection.ClearAllPools();

        if (!inParallel)
        {
            foreach (var database in databases)
                Drop(database);
            return;
        }

        // One thread each, not the thread pool: at the end of a run the pool is slow to hand out threads,
        // and the test host kills the process shortly after.
        var threads = databases.Select(database => new Thread(() => Drop(database))).ToList();
        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());
    }

    private static void Drop(string database)
    {
        try
        {
            Execute(
                ConnectionStringFor("master"),
                // The plain drop is the quick one and is enough once the connection pools are cleared; the second form is for a database something still holds open.
                $"""
                BEGIN TRY
                    DROP DATABASE IF EXISTS [{database}];
                END TRY
                BEGIN CATCH
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END CATCH
                """);
        }
        catch (SqlException)
        {
            // Best effort: a database that cannot be dropped now is dropped by a later run.
        }
    }

    // Copies the rows the schema creation inserted (currencies, the admin role, the market schedule...) to a side schema.
    private const string CaptureSeedSql = """
        EXEC('CREATE SCHEMA seed');
        DECLARE @sql nvarchar(max) = N'';
        SELECT @sql += N'IF EXISTS (SELECT 1 FROM dbo.' + QUOTENAME(t.name) + N') SELECT * INTO seed.' + QUOTENAME(t.name) + N' FROM dbo.' + QUOTENAME(t.name) + N';'
        FROM sys.tables t WHERE t.schema_id = SCHEMA_ID('dbo');
        EXEC sp_executesql @sql;
        """;

    // Leaves the database as it was right after its creation: no rows but the seeded ones, and identities counting from where they did.
    private const string ResetSql = """
        SET NOCOUNT ON;
        DECLARE @sql nvarchar(max) = N'';

        SELECT @sql += N'ALTER TABLE dbo.' + QUOTENAME(t.name) + N' NOCHECK CONSTRAINT ALL;'
        FROM sys.tables t WHERE t.schema_id = SCHEMA_ID('dbo');

        SELECT @sql += N'DELETE FROM dbo.' + QUOTENAME(t.name) + N';'
        FROM sys.tables t WHERE t.schema_id = SCHEMA_ID('dbo');

        SELECT @sql +=
            CASE WHEN i.object_id IS NOT NULL THEN N'SET IDENTITY_INSERT dbo.' + QUOTENAME(t.name) + N' ON;' ELSE N'' END
            + N'INSERT INTO dbo.' + QUOTENAME(t.name) + N' (' + cols.list + N') SELECT ' + cols.list + N' FROM seed.' + QUOTENAME(t.name) + N';'
            + CASE WHEN i.object_id IS NOT NULL THEN N'SET IDENTITY_INSERT dbo.' + QUOTENAME(t.name) + N' OFF;' ELSE N'' END
        FROM sys.tables t
        JOIN sys.tables s ON s.name = t.name AND s.schema_id = SCHEMA_ID('seed')
        LEFT JOIN sys.identity_columns i ON i.object_id = t.object_id
        CROSS APPLY (
            SELECT STRING_AGG(CAST(QUOTENAME(c.name) AS nvarchar(max)), N', ') AS list
            FROM sys.columns c
            WHERE c.object_id = t.object_id AND c.is_computed = 0 AND c.system_type_id <> 189) cols
        WHERE t.schema_id = SCHEMA_ID('dbo');

        -- A table that never held a row keeps its first identity value; reseeding it would shift that value by one.
        SELECT @sql += N'DECLARE @m' + CAST(t.object_id AS nvarchar(20)) + N' bigint = ISNULL((SELECT MAX(' + QUOTENAME(i.name) + N') FROM dbo.' + QUOTENAME(t.name) + N'), 0);'
            + N'DBCC CHECKIDENT (''dbo.' + REPLACE(t.name, '''', '''''') + N''', RESEED, @m' + CAST(t.object_id AS nvarchar(20)) + N') WITH NO_INFOMSGS;'
        FROM sys.tables t
        JOIN sys.identity_columns i ON i.object_id = t.object_id
        WHERE t.schema_id = SCHEMA_ID('dbo') AND i.last_value IS NOT NULL;

        SELECT @sql += N'ALTER TABLE dbo.' + QUOTENAME(t.name) + N' WITH CHECK CHECK CONSTRAINT ALL;'
        FROM sys.tables t WHERE t.schema_id = SCHEMA_ID('dbo');

        EXEC sp_executesql @sql;
        """;
}
