using NidaConnect.Core.Domain;
using NidaConnect.Core.Labels;

namespace NidaConnect.Core.Tests;

public class LabelPresenterTests
{
    private readonly LabelPresenter _presenter = new(T.Clock(), T.Time(), MemoryLanguageSource.English());

    // 14:21 is Asr; 13:33:51 leaves 47:09. An even second, so the colon shows.
    private static readonly DateTimeOffset Before = T.At(13, 33, 52);

    private LabelState Present(AppSettings settings, DateTimeOffset? now = null, Prayer? signal = null, PrayerDay? day = null) =>
        _presenter.Present(new LabelInput(day ?? T.Day(), T.PreAdhan(), settings, now ?? Before, signal));

    [Theory]
    [InlineData(LabelStyle.Compact, "47:08")]
    [InlineData(LabelStyle.Named, "Asr 47:08")]
    [InlineData(LabelStyle.Precise, "Asr 47:08")]
    [InlineData(LabelStyle.Time, "14:21")]
    public void Styles(LabelStyle style, string expected)
    {
        var state = Present(new AppSettings { Style = style });

        Assert.Equal(expected, state.Text);
        Assert.True(state.ShowLabel);
        Assert.Equal(LabelTone.Normal, state.Tone);
    }

    [Fact]
    public void Precise_shows_seconds_over_an_hour()
    {
        Assert.Equal("Dhuhr 02:14:05", Present(new AppSettings { Style = LabelStyle.Precise }, T.At(10, 13, 55)).Text);
        Assert.Equal("Dhuhr 02:15", Present(new AppSettings { Style = LabelStyle.Named }, T.At(10, 13, 55)).Text);
    }

    [Fact]
    public void Icon_style_hides_the_label_but_keeps_the_tone_for_the_tray()
    {
        var state = Present(new AppSettings { Style = LabelStyle.Icon }, T.At(14, 0));

        Assert.False(state.ShowLabel);
        Assert.Equal(LabelTone.PreAdhan1, state.Tone);
        Assert.Equal("Asr 21:00", state.Text);
    }

    [Theory]
    [InlineData(13, 50, LabelTone.Normal)]
    [InlineData(14, 0, LabelTone.PreAdhan1)]
    [InlineData(14, 15, LabelTone.PreAdhan2)]
    public void Tone_follows_the_phase(int hour, int minute, LabelTone expected)
    {
        Assert.Equal(expected, Present(new AppSettings(), T.At(hour, minute)).Tone);
    }

    [Fact]
    public void Colours_off_stays_normal()
    {
        Assert.Equal(LabelTone.Normal, Present(new AppSettings { ColorPreAdhan = false }, T.At(14, 15)).Tone);
    }

    [Fact]
    public void Gold_label_shows_the_prayer_name_and_pulses_with_the_seconds()
    {
        var even = Present(new AppSettings { Style = LabelStyle.Icon }, T.At(14, 22, 0), Prayer.Asr);
        var odd = Present(new AppSettings { Style = LabelStyle.Icon }, T.At(14, 22, 1), Prayer.Asr);

        Assert.True(even.ShowLabel);
        Assert.Equal("Asr", even.Text);
        Assert.Equal(LabelTone.Gold, even.Tone);
        Assert.False(even.Dimmed);
        Assert.True(odd.Dimmed);
    }

    [Fact]
    public void Colon_blinks_on_odd_seconds_unless_switched_off()
    {
        Assert.False(Present(new AppSettings()).HideColons);
        Assert.True(Present(new AppSettings(), Before.AddSeconds(1)).HideColons);
        Assert.False(Present(new AppSettings { BlinkColon = false }, Before.AddSeconds(1)).HideColons);
    }

    [Fact]
    public void Moon_shows_only_with_the_name_styles()
    {
        Assert.True(Present(new AppSettings { Style = LabelStyle.Named, ShowMoon = true }).ShowMoon);
        Assert.False(Present(new AppSettings { Style = LabelStyle.Compact, ShowMoon = true }).ShowMoon);
    }

    [Fact]
    public void Windows_starts_with_only_the_moon()
    {
        Assert.Equal(LabelStyle.Icon, new AppSettings().Style);
    }

    [Fact]
    public void Without_times_the_label_says_so()
    {
        Assert.Equal("Nida", Present(new AppSettings(), day: PrayerDay.Empty).Text);
    }
}
