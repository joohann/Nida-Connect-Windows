using NidaConnect.Core.Domain;
using NidaConnect.Core.Labels;

namespace NidaConnect.Core.Tests;

public class PrayerSignalTrackerTests
{
    private readonly PrayerSignalTracker _tracker = new(T.Clock());
    private readonly AppSettings _settings = new() { PrayerSignalMinutes = 5 };

    [Fact]
    public void Shows_for_the_chosen_minutes_after_the_prayer_time()
    {
        Assert.Null(_tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(14, 20, 59)));
        Assert.Equal(Prayer.Asr, _tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(14, 21)));
        Assert.Equal(Prayer.Asr, _tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(14, 25, 59)));
        Assert.Null(_tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(14, 26)));
    }

    [Fact]
    public void Opening_the_panel_ends_it_for_this_prayer_only()
    {
        _tracker.Dismiss(T.Day(), _settings, T.At(14, 22));

        Assert.Null(_tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(14, 23)));
        Assert.Equal(Prayer.Maghrib, _tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(16, 44)));
    }

    [Fact]
    public void Switched_off_never_shows()
    {
        Assert.Null(_tracker.Current(T.Day(), T.PreAdhan(), _settings with { PrayerSignal = false }, T.At(14, 22)));
    }

    [Fact]
    public void Preview_shows_the_upcoming_prayer_for_a_while()
    {
        _tracker.Preview(T.At(13, 0), TimeSpan.FromSeconds(10));

        Assert.Equal(Prayer.Asr, _tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(13, 0, 5)));
        Assert.Null(_tracker.Current(T.Day(), T.PreAdhan(), _settings, T.At(13, 0, 10)));
    }
}
