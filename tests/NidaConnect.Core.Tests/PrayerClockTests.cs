using NidaConnect.Core.Domain;
using NidaConnect.Core.Prayers;

namespace NidaConnect.Core.Tests;

public class PrayerClockTests
{
    private readonly PrayerClock _clock = T.Clock();

    [Fact]
    public void Empty_day_has_no_upcoming_prayer()
    {
        Assert.Null(_clock.Upcoming(PrayerDay.Empty, T.PreAdhan(), T.At(12, 0)));
    }

    [Fact]
    public void Between_prayers_the_next_one_is_upcoming_with_the_previous_one()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(), T.At(13, 0))!;

        Assert.Equal(Prayer.Asr, next.Prayer);
        Assert.Equal(T.At(14, 21), next.Time);
        Assert.Equal(T.At(12, 28), next.Previous);
        Assert.Equal(CountdownPhase.Normal, next.Phase);
        Assert.False(next.IsEstimate);
        Assert.Equal(TimeSpan.FromMinutes(81), next.Remaining(T.At(13, 0)));
    }

    [Fact]
    public void Before_fajr_the_previous_prayer_is_yesterdays_isha()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(), T.At(3, 0))!;

        Assert.Equal(Prayer.Fajr, next.Prayer);
        Assert.Equal(T.At(18, 22, date: T.Today.AddDays(-1)), next.Previous);
    }

    [Fact]
    public void At_the_exact_prayer_time_the_next_prayer_is_upcoming()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(), T.At(14, 21))!;

        Assert.Equal(Prayer.Maghrib, next.Prayer);
    }

    [Fact]
    public void After_isha_tomorrows_fajr_is_estimated_from_today()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(), T.At(22, 0))!;

        Assert.Equal(Prayer.Fajr, next.Prayer);
        Assert.Equal(T.At(6, 41, date: T.Today.AddDays(1)), next.Time);
        Assert.True(next.IsEstimate);
    }

    [Fact]
    public void Estimated_fajr_keeps_the_wall_clock_time_across_a_daylight_saving_change()
    {
        // Summer time ends in Amsterdam on Sunday 25 October 2026.
        var saturday = new DateOnly(2026, 10, 24);
        var next = _clock.Upcoming(T.Day(saturday), T.PreAdhan(), T.At(22, 0, date: saturday))!;

        Assert.Equal(T.At(6, 41, date: saturday.AddDays(1)), next.Time);
        Assert.Equal(TimeSpan.FromHours(1), next.Time.Offset);
    }

    [Theory]
    [InlineData(13, 55, CountdownPhase.Normal)]     // 26 min before Asr
    [InlineData(13, 56, CountdownPhase.PreAdhan1)]  // 25 min before
    [InlineData(14, 11, CountdownPhase.PreAdhan2)]  // 10 min before
    [InlineData(14, 20, CountdownPhase.PreAdhan2)]
    public void Phase_follows_the_pre_adhan_minutes(int hour, int minute, CountdownPhase expected)
    {
        Assert.Equal(expected, _clock.Upcoming(T.Day(), T.PreAdhan(), T.At(hour, minute))!.Phase);
    }

    [Fact]
    public void Second_pre_adhan_off_stays_at_the_first()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(second: false), T.At(14, 15))!;

        Assert.Equal(CountdownPhase.PreAdhan1, next.Phase);
    }

    [Fact]
    public void Pre_adhan_switched_off_for_a_prayer_stays_normal()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(disabled: Prayer.Asr), T.At(14, 15))!;

        Assert.Equal(CountdownPhase.Normal, next.Phase);
    }

    [Fact]
    public void Progress_runs_from_the_previous_prayer_to_the_next()
    {
        var next = _clock.Upcoming(T.Day(), T.PreAdhan(), T.At(13, 0))!;

        Assert.Equal(0.0, next.Progress(T.At(12, 28)));
        Assert.Equal(1.0, next.Progress(T.At(15, 0)));
        Assert.InRange(next.Progress(T.At(13, 24, 30))!.Value, 0.49, 0.51);
    }

    [Fact]
    public void Just_started_finds_the_prayer_within_the_duration()
    {
        var started = PrayerClock.JustStarted(T.Day(), T.At(14, 25), TimeSpan.FromMinutes(5));

        Assert.Equal(new StartedPrayer(Prayer.Asr, T.At(14, 21)), started);
        Assert.Null(PrayerClock.JustStarted(T.Day(), T.At(14, 26), TimeSpan.FromMinutes(5)));
        Assert.Null(PrayerClock.JustStarted(T.Day(), T.At(14, 20), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Days_with_the_same_times_are_equal()
    {
        Assert.Equal(T.Day(), T.Day());
        Assert.NotEqual(T.Day(), T.Day(T.Today.AddDays(1)));
        Assert.True(T.Day().IsComplete);
    }
}
