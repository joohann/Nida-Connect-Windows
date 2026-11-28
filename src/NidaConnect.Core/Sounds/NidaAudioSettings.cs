using System.Collections.Immutable;
using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Sounds;

/// <summary>The sounds Nida plays, from Nida's own settings. Value object.</summary>
public sealed record NidaAudioSettings
{
    public static NidaAudioSettings NidaDefault { get; } = new(
        adhanDisabled: [],
        preAdhanAudio: true,
        sounds: new Dictionary<SoundCategory, string>
        {
            [SoundCategory.FajrAdhan] = "adhan/adhan_fajr_ahmed_saeed_al-omrany.mp3",
            [SoundCategory.Adhan] = "adhan/adhan_day_ahmed_saeed_al-omrany.mp3",
            [SoundCategory.PreAdhanJingle] = "pre_adhan_jingle/announcement.mp3",
        },
        volumes: new Dictionary<SoundCategory, int>
        {
            [SoundCategory.FajrAdhan] = 10,
            [SoundCategory.Adhan] = 20,
            [SoundCategory.PreAdhanJingle] = 20,
        });

    public NidaAudioSettings(
        IEnumerable<Prayer> adhanDisabled,
        bool preAdhanAudio,
        IReadOnlyDictionary<SoundCategory, string> sounds,
        IReadOnlyDictionary<SoundCategory, int> volumes,
        bool guestModeEnabled = false,
        DateTimeOffset? guestModeUntil = null)
    {
        AdhanDisabled = [.. adhanDisabled];
        PreAdhanAudio = preAdhanAudio;
        Sounds = sounds.ToImmutableDictionary();
        Volumes = volumes.ToImmutableDictionary(p => p.Key, p => Math.Clamp(p.Value, 0, 100));
        GuestModeEnabled = guestModeEnabled;
        GuestModeUntil = guestModeUntil;
    }

    /// <summary>Prayers whose adhan is switched off in Nida.</summary>
    public ImmutableHashSet<Prayer> AdhanDisabled { get; }

    public bool PreAdhanAudio { get; }

    /// <summary>File per category, relative to Nida's sounds folder.</summary>
    public ImmutableDictionary<SoundCategory, string> Sounds { get; }

    /// <summary>0 to 100 per category, as set in Nida.</summary>
    public ImmutableDictionary<SoundCategory, int> Volumes { get; }

    public bool GuestModeEnabled { get; }

    public DateTimeOffset? GuestModeUntil { get; }

    /// <summary>Nida's guest mode mutes scheduled audio until a set moment, or until switched off.</summary>
    public bool GuestModeActive(DateTimeOffset now) =>
        GuestModeEnabled && (GuestModeUntil is not { } until || now < until);

    public static SoundCategory CategoryFor(Prayer prayer) =>
        prayer == Prayer.Fajr ? SoundCategory.FajrAdhan : SoundCategory.Adhan;

    public string File(SoundCategory category) => Sounds.GetValueOrDefault(category, string.Empty);

    public int Volume(SoundCategory category) => Volumes.GetValueOrDefault(category, 20);

    public bool Equals(NidaAudioSettings? other) =>
        other is not null
        && AdhanDisabled.SetEquals(other.AdhanDisabled)
        && PreAdhanAudio == other.PreAdhanAudio
        && Sounds.Count == other.Sounds.Count && Sounds.All(p => other.Sounds.TryGetValue(p.Key, out var v) && v == p.Value)
        && Volumes.Count == other.Volumes.Count && Volumes.All(p => other.Volumes.TryGetValue(p.Key, out var v) && v == p.Value)
        && GuestModeEnabled == other.GuestModeEnabled
        && GuestModeUntil == other.GuestModeUntil;

    public override int GetHashCode() => HashCode.Combine(PreAdhanAudio, GuestModeEnabled, GuestModeUntil, Sounds.Count, Volumes.Count);
}
