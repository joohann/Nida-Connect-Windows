using NidaConnect.Core.Domain;
using NidaConnect.Core.Panel;

namespace NidaConnect.Core.Tests;

public class PanelPresenterTests
{
    private readonly PanelPresenter _presenter = new(T.Clock(), T.Time(), new HijriFormatter(MemoryLanguageSource.English()), MemoryLanguageSource.English());

    [Fact]
    public void Shows_the_next_prayer_with_its_countdown_and_todays_times()
    {
        var day = new PrayerDay(T.Day().Times, new HijriDate(12, 6, 1448, null));

        var state = _presenter.Present(day, T.PreAdhan(), T.At(13, 33, 51));

        Assert.Equal("Asr at 14:21", state.Title);
        Assert.Equal("00:47:09", state.Countdown);
        Assert.Null(state.Note);
        Assert.Equal(["Fajr", "Dhuhr", "Asr", "Maghrib", "Isha"], state.Rows.Select(r => r.Name));
        Assert.Equal("14:21", state.Rows[2].Time);
        Assert.True(state.Rows[2].IsNext);
        Assert.True(state.Rows[1].IsPast);
        Assert.False(state.Rows[3].IsPast);
        Assert.Equal("12 Jumada al-Akhirah 1448", state.Hijri);
    }

    [Fact]
    public void After_isha_marks_the_estimate_and_no_row_as_next()
    {
        var state = _presenter.Present(T.Day(), T.PreAdhan(), T.At(22, 0));

        Assert.Equal("Fajr at 06:41", state.Title);
        Assert.Equal("Estimated", state.Note);
        Assert.DoesNotContain(state.Rows, r => r.IsNext);
    }

    [Fact]
    public void Without_times_says_it_is_waiting()
    {
        var state = _presenter.Present(PrayerDay.Empty, T.PreAdhan(), T.At(9, 0));

        Assert.Equal("Waiting", state.Title);
        Assert.Empty(state.Rows);
        Assert.Equal(string.Empty, state.Countdown);
    }

    [Fact]
    public void Adds_a_holiday_to_the_hijri_date()
    {
        Assert.Equal("27 Rajab 1448 · Lailat-ul-Miraj",
            new HijriFormatter(MemoryLanguageSource.English()).Format(new HijriDate(27, 7, 1448, "Lailat-ul-Miraj")));
    }
}
