using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestFramework("ZZApp.Tests.Support.PooledDatabasesTestFramework", "ZZApp.Tests")]

namespace ZZApp.Tests.Support;

/// <summary>The standard xUnit framework plus one step at the end of the run: dropping the databases <see cref="SqlServerFixture"/> pooled.</summary>
public sealed class PooledDatabasesTestFramework : XunitTestFramework
{
    public PooledDatabasesTestFramework(IMessageSink messageSink)
        : base(messageSink) =>
        DisposalTracker.Add(new PoolCleanup());

    private sealed class PoolCleanup : IDisposable
    {
        public void Dispose() => SqlServerFixture.DropPool();
    }
}
