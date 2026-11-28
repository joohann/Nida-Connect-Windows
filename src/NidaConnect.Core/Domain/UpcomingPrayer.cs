namespace NidaConnect.Core.Domain;

/// <summary>The upcoming prayer at a given moment. Value object, computed by <see cref="Prayers.PrayerClock"/>.</summary>
/// <param name="IsEstimate">True when the time is today's time moved to tomorrow, until the source reports the new day.</param>
public sealed record UpcomingPrayer(
    Prayer Prayer,
    DateTimeOffset Time,
    DateTimeOffset? Previous,
    CountdownPhase Phase,
    bool IsEstimate)
{
    public TimeSpan Remaining(DateTimeOffset now)
    {
        var left = Time - now;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    /// <summary>0 to 1 from the previous prayer to this one; null when there is no previous prayer.</summary>
    public double? Progress(DateTimeOffset now)
    {
        if (Previous is not { } previous || Time <= previous)
        {
            return null;
        }
        var fraction = (now - previous) / (Time - previous);
        return Math.Clamp(fraction, 0, 1);
    }
}
