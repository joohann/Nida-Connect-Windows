using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.Time;

namespace NidaConnect.App.Settings;

/// <summary>Plays one chosen sound at its volume to hear it, from a play button next to it; a second click stops it.</summary>
internal sealed class SoundPreview(SoundService sounds, IClock clock)
{
    /// <summary>Something started or stopped playing.</summary>
    public event Action? Changed
    {
        add => sounds.Changed += value;
        remove => sounds.Changed -= value;
    }

    public bool IsPlaying(SoundCategory category) =>
        sounds.Playing is { } playing && playing.File == sounds.Audio.File(category);

    public void Toggle(SoundCategory category)
    {
        if (sounds.Playing is not null)
        {
            var same = IsPlaying(category);
            sounds.Stop(StopReason.StopButton, clock.Now);
            if (same)
            {
                return;
            }
        }
        var (prayer, kind) = category switch
        {
            SoundCategory.FajrAdhan => (Prayer.Fajr, SoundKind.Adhan),
            SoundCategory.Adhan => (Prayer.Dhuhr, SoundKind.Adhan),
            _ => (Prayer.Asr, SoundKind.PreAdhan),
        };
        _ = sounds.PlayAsync(new PlannedSound(prayer, kind, sounds.Audio.File(category), sounds.Audio.Volume(category)), clock.Now);
    }
}
