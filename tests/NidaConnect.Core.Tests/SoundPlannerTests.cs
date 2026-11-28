using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.Tests;

public class SoundPlannerTests
{
    private readonly SoundPlanner _planner = new(T.Calendar);
    private readonly NidaAudioSettings _audio = NidaAudioSettings.NidaDefault;

    private PlannedSound? Due(DateTimeOffset last, DateTimeOffset now, NidaAudioSettings? audio = null, PreAdhanSettings? preAdhan = null) =>
        _planner.Due(last, now, T.Day(), preAdhan ?? T.PreAdhan(), audio ?? _audio);

    [Fact]
    public void Plays_the_adhan_on_the_tick_that_reaches_the_prayer_time()
    {
        var sound = Due(T.At(14, 20, 59), T.At(14, 21));

        Assert.Equal(new PlannedSound(Prayer.Asr, SoundKind.Adhan, "adhan/adhan_day_ahmed_saeed_al-omrany.mp3", 20), sound);
        Assert.Null(Due(T.At(14, 21), T.At(14, 21, 1)));
    }

    [Fact]
    public void Fajr_uses_the_fajr_adhan()
    {
        Assert.Equal(SoundCategory.FajrAdhan, NidaAudioSettings.CategoryFor(Prayer.Fajr));
        Assert.Equal(10, Due(T.At(6, 40, 59), T.At(6, 41))!.Volume);
    }

    [Fact]
    public void Plays_the_jingle_at_both_pre_adhans()
    {
        Assert.Equal(SoundKind.PreAdhan, Due(T.At(13, 55, 59), T.At(13, 56))!.Kind);
        Assert.Equal(SoundKind.PreAdhan, Due(T.At(14, 10, 59), T.At(14, 11))!.Kind);
    }

    [Fact]
    public void Skips_sounds_after_a_long_gap_such_as_sleep()
    {
        Assert.Null(Due(T.At(14, 20), T.At(14, 21, 1)));
    }

    [Fact]
    public void Guest_mode_mutes_until_its_end()
    {
        var guest = new NidaAudioSettings([], true, _audio.Sounds, _audio.Volumes, guestModeEnabled: true, guestModeUntil: T.At(15, 0));

        Assert.Null(Due(T.At(14, 20, 59), T.At(14, 21), guest));
        Assert.NotNull(Due(T.At(16, 42, 59), T.At(16, 43), guest));
    }

    [Fact]
    public void Respects_switched_off_adhan_and_pre_adhan_audio()
    {
        var quiet = new NidaAudioSettings([Prayer.Asr], false, _audio.Sounds, _audio.Volumes);

        Assert.Null(Due(T.At(14, 20, 59), T.At(14, 21), quiet));
        Assert.Null(Due(T.At(13, 55, 59), T.At(13, 56), quiet));
    }

    [Fact]
    public void Plays_tomorrows_fajr_after_midnight_before_the_new_day_arrives()
    {
        var tomorrow = T.Today.AddDays(1);

        Assert.Equal(Prayer.Fajr, Due(T.At(6, 40, 59, tomorrow), T.At(6, 41, 0, tomorrow))!.Prayer);
    }
}
