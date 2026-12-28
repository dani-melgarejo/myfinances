namespace ZZApp.Application.Common;

public interface IClock
{
    /// <summary>The current moment in UTC.</summary>
    DateTime UtcNow { get; }
}
