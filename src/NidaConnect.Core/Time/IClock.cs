namespace NidaConnect.Core.Time;

/// <summary>The current moment and the local time zone. Replaced by a fixed clock in tests.</summary>
public interface IClock
{
    DateTimeOffset Now { get; }

    TimeZoneInfo TimeZone { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.Now;

    public TimeZoneInfo TimeZone => TimeZoneInfo.Local;
}
