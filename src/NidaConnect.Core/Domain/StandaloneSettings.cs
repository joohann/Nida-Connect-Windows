using System.Collections.Immutable;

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

    public PreAdhanSettings PreAdhan => new(FirstMinutes, SecondEnabled, SecondMinutes, PreAdhanDisabled);

    public bool Equals(StandaloneSettings? other) =>
        other is not null
        && Method == other.Method
        && ManualPlace == other.ManualPlace
        && FirstMinutes == other.FirstMinutes
        && SecondEnabled == other.SecondEnabled
        && SecondMinutes == other.SecondMinutes
        && PreAdhanDisabled.SetEquals(other.PreAdhanDisabled)
        && PlaySounds == other.PlaySounds;

    public override int GetHashCode() => HashCode.Combine(Method, ManualPlace, FirstMinutes, SecondEnabled, SecondMinutes, PlaySounds);
}
