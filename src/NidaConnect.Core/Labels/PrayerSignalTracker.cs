using NidaConnect.Core.Domain;
using NidaConnect.Core.Prayers;

namespace NidaConnect.Core.Labels;

/// <summary>
/// Decides when the gold label shows: the prayer's time began less than the chosen minutes ago and the
/// panel has not been opened since. Also shows it for a while as a preview from the settings.
/// </summary>
public sealed class PrayerSignalTracker(PrayerClock clock)
{
    private DateTimeOffset? _dismissed;
    private DateTimeOffset? _previewUntil;

    public Prayer? Current(PrayerDay day, PreAdhanSettings preAdhan, AppSettings settings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (_previewUntil is { } until && now < until)
        {
            return clock.Upcoming(day, preAdhan, now)?.Prayer ?? Prayer.Dhuhr;
        }
        if (!settings.PrayerSignal || Started(day, settings, now) is not { } started || started.Time == _dismissed)
        {
            return null;
        }
        return started.Prayer;
    }

    /// <summary>Shows the gold label for the upcoming prayer for a while, to see what it looks like.</summary>
    public void Preview(DateTimeOffset now, TimeSpan duration) => _previewUntil = now + duration;

    /// <summary>Opening the panel ends the gold label for this prayer.</summary>
    public void Dismiss(PrayerDay day, AppSettings settings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _previewUntil = null;
        if (settings.PrayerSignal && Started(day, settings, now) is { } started)
        {
            _dismissed = started.Time;
        }
    }

    private static StartedPrayer? Started(PrayerDay day, AppSettings settings, DateTimeOffset now) =>
        PrayerClock.JustStarted(day, now, TimeSpan.FromMinutes(settings.PrayerSignalMinutes));
}
