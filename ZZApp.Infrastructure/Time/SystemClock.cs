using System.Diagnostics.CodeAnalysis;
using ZZApp.Application.Common;

namespace ZZApp.Infrastructure.Time;

[ExcludeFromCodeCoverage]
public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
