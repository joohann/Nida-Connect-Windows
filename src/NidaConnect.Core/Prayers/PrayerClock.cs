using NidaConnect.Core.Domain;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Prayers;

/// <summary>Finds the upcoming prayer and its phase. Pure logic.</summary>
public sealed class PrayerClock(LocalCalendar calendar)
{
    /// <summary>The prayer whose time began less than <paramref name="duration"/> ago; null otherwise.</summary>
    public static StartedPrayer? JustStarted(PrayerDay day, DateTimeOffset now, TimeSpan duration) =>
        day.Ordered()
            .Reverse()
            .Where(t => t.Time <= now && now - t.Time < duration)
            .Select(t => new StartedPrayer(t.Prayer, t.Time))
            .FirstOrDefault();

    public UpcomingPrayer? Upcoming(PrayerDay day, PreAdhanSettings preAdhan, DateTimeOffset now)
    {
        var today = day.Ordered().ToList();
        if (today.Count == 0)
        {
            return null;
        }

        (Prayer Prayer, DateTimeOffset Time)? next = today.Where(t => t.Time > now).Select(t => ((Prayer, DateTimeOffset)?)t).FirstOrDefault();
        DateTimeOffset? previous = today.Where(t => t.Time <= now).Select(t => (DateTimeOffset?)t.Time).LastOrDefault();
        var estimate = false;

        if (next is null && day.TimeOf(Prayer.Fajr) is { } fajr)
        {
            // After Isha: tomorrow's Fajr, estimated from today's until the source reports the new day.
            next = (Prayer.Fajr, calendar.AddDays(fajr, 1));
            estimate = true;
        }
        if (previous is null && day.TimeOf(Prayer.Isha) is { } isha)
        {
            previous = calendar.AddDays(isha, -1);
        }
        if (next is not { } upcoming)
        {
            return null;
        }

        var remaining = upcoming.Time - now;
        var phase = CountdownPhase.Normal;
        if (preAdhan.Second(upcoming.Prayer) is { } second && remaining <= TimeSpan.FromMinutes(second))
        {
            phase = CountdownPhase.PreAdhan2;
        }
        else if (preAdhan.First(upcoming.Prayer) is { } first && remaining <= TimeSpan.FromMinutes(first))
        {
            phase = CountdownPhase.PreAdhan1;
        }
        return new UpcomingPrayer(upcoming.Prayer, upcoming.Time, previous, phase, estimate);
    }
}
