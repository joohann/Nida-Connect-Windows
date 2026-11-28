namespace NidaConnect.Core.Time;

/// <summary>Calendar arithmetic in a time zone, so "the same time tomorrow" respects daylight saving changes.</summary>
public sealed class LocalCalendar(TimeZoneInfo zone)
{
    public TimeZoneInfo Zone { get; } = zone;

    /// <summary>The same wall-clock time a number of days later, as an instant in this time zone.</summary>
    public DateTimeOffset AddDays(DateTimeOffset instant, int days)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Zone);
        var wall = DateTime.SpecifyKind(local.DateTime.AddDays(days), DateTimeKind.Unspecified);
        while (Zone.IsInvalidTime(wall))
        {
            // Skipped by a spring-forward change: move to the first valid minute.
            wall = wall.AddMinutes(1);
        }
        return new DateTimeOffset(wall, Zone.GetUtcOffset(wall));
    }

    /// <summary>The calendar date of an instant in this time zone.</summary>
    public DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    /// <summary>The instant as wall-clock time in this time zone.</summary>
    public DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);
}
