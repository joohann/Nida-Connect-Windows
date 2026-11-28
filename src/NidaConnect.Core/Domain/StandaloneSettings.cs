using System.Collections.Immutable;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.Domain;

/// <summary>
/// Everything Nida normally provides, set in the app when it runs without Home Assistant.
/// Defaults are the macOS app's. Value object.
/// </summary>
public sealed record StandaloneSettings
{
    /// <summary>Aladhan calculation method; 3 is Muslim World League, Nida's default.</summary>
    public int Method { get; init; } = 3;

    /// <summary>A fixed place; null follows the PC's location.</summary>
    public NamedPlace? ManualPlace { get; init; }

    /// <summary>Minutes before the adhan; 0 means off.</summary>
    public int FirstMinutes { get; init; } = 25;

    public bool SecondEnabled { get; init; } = true;

    public int SecondMinutes { get; init; } = 10;

    public ImmutableHashSet<Prayer> PreAdhanDisabled { get; init; } = [];

    public bool PlaySounds { get; init; } = true;

    /// <summary>Library sound id per category (Nida's category names), as chosen; can be <see cref="LanguageJingle"/>.</summary>
    public ImmutableDictionary<string, string> Sounds { get; init; } = new Dictionary<string, string>
    {
        [SoundCategory.Adhan.Id()] = "adhan_day_ahmed_saeed_al_omrany",
        [SoundCategory.FajrAdhan.Id()] = "adhan_fajr_ahmed_saeed_al_omrany",
        [SoundCategory.PreAdhanJingle.Id()] = LanguageJingle,
    }.ToImmutableDictionary();

    /// <summary>0 to 100 per category (Nida's category names).</summary>
    public ImmutableDictionary<string, int> Volumes { get; init; } = new Dictionary<string, int>
    {
        [SoundCategory.Adhan.Id()] = 20,
        [SoundCategory.FajrAdhan.Id()] = 10,
        [SoundCategory.PreAdhanJingle.Id()] = 20,
    }.ToImmutableDictionary();

    /// <summary>
    /// The jingle choice that follows the app's language: the voiced Nida jingle (jingle_nida_&lt;language&gt;), which
    /// says the announcement itself. Languages without one get English.
    /// </summary>
    public const string LanguageJingle = "jingle_nida";

    public static IReadOnlySet<string> VoicedLanguages { get; } =
        new HashSet<string>(["ar", "de", "en", "fa", "fr", "id", "ms", "nl", "tr", "ur"], StringComparer.Ordinal);

    /// <summary>The choice as stored, which can be <see cref="LanguageJingle"/>.</summary>
    public string? SoundId(SoundCategory category) => Sounds.GetValueOrDefault(category.Id());

    /// <summary>The library sound that actually plays, for the app's language.</summary>
    public string? SoundId(SoundCategory category, string language) => SoundId(category) is not { } id ? null
        : id != LanguageJingle ? id
        : $"{LanguageJingle}_{(VoicedLanguages.Contains(language) ? language : "en")}";

    public int Volume(SoundCategory category) => Math.Clamp(Volumes.GetValueOrDefault(category.Id(), 20), 0, 100);

    public StandaloneSettings WithSound(SoundCategory category, string id) => this with { Sounds = Sounds.SetItem(category.Id(), id) };

    public StandaloneSettings WithVolume(SoundCategory category, int volume) =>
        this with { Volumes = Volumes.SetItem(category.Id(), Math.Clamp(volume, 0, 100)) };

    /// <summary>The same shape as Nida's sound settings, so planning and playing work unchanged.</summary>
    public NidaAudioSettings Audio(string language) => new(
        adhanDisabled: [],
        preAdhanAudio: true,
        sounds: SoundCategories.All
            .Select(c => (Category: c, Id: SoundId(c, language)))
            .Where(p => p.Id is not null)
            .ToDictionary(p => p.Category, p => CatalogSound.File(p.Id!)),
        volumes: SoundCategories.All.ToDictionary(c => c, Volume));

    public PreAdhanSettings PreAdhan => new(FirstMinutes, SecondEnabled, SecondMinutes, PreAdhanDisabled);

    public bool Equals(StandaloneSettings? other) =>
        other is not null
        && Method == other.Method
        && ManualPlace == other.ManualPlace
        && FirstMinutes == other.FirstMinutes
        && SecondEnabled == other.SecondEnabled
        && SecondMinutes == other.SecondMinutes
        && PreAdhanDisabled.SetEquals(other.PreAdhanDisabled)
        && PlaySounds == other.PlaySounds
        && Same(Sounds, other.Sounds)
        && Same(Volumes, other.Volumes);

    private static bool Same<T>(ImmutableDictionary<string, T> a, ImmutableDictionary<string, T> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var v) && EqualityComparer<T>.Default.Equals(v, p.Value));

    public override int GetHashCode() => HashCode.Combine(Method, ManualPlace, FirstMinutes, SecondEnabled, SecondMinutes, PlaySounds);
}
