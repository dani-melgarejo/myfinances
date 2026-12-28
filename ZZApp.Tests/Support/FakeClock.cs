using ZZApp.Application.Common;

namespace ZZApp.Tests.Support;

/// <summary>Clock whose time is whatever the test sets.</summary>
public sealed class FakeClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}
