namespace ZZApp.Application.MarketSchedules;

public sealed record MarketScheduleViewModel(TimeSpan OpenTimeUtc, TimeSpan CloseTimeUtc, DateTime? UpdatedAt);

public sealed record MarketStatusViewModel(
    bool IsOpen, DateTime EffectiveDataDate, TimeSpan OpenTimeUtc, TimeSpan CloseTimeUtc, DateTime CurrentTimeUtc);
