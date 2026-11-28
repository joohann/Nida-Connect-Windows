using System.Collections.Immutable;

namespace NidaConnect.Core.Domain;

/// <summary>Pre-adhan reminders as configured in Nida, so the colours match Home Assistant. Value object.</summary>
public sealed record PreAdhanSettings
{
    /// <summary>Nida's own defaults.</summary>
    public static PreAdhanSettings NidaDefault { get; } = new(25, false, 10, []);

    public PreAdhanSettings(int firstMinutes, bool secondEnabled, int secondMinutes, IEnumerable<Prayer> disabledPrayers)
    {
        FirstMinutes = firstMinutes;
        SecondEnabled = secondEnabled;
        SecondMinutes = secondMinutes;
        DisabledPrayers = [.. disabledPrayers];
    }

    /// <summary>Minutes before the adhan for the first reminder; 0 means off.</summary>
    public int FirstMinutes { get; }

    public bool SecondEnabled { get; }

    public int SecondMinutes { get; }

    /// <summary>Prayers whose pre-adhan reminders are switched off in Nida.</summary>
    public ImmutableHashSet<Prayer> DisabledPrayers { get; }

    public int? First(Prayer prayer) =>
        FirstMinutes > 0 && !DisabledPrayers.Contains(prayer) ? FirstMinutes : null;

    public int? Second(Prayer prayer) =>
        SecondEnabled && SecondMinutes > 0 && !DisabledPrayers.Contains(prayer) ? SecondMinutes : null;

    public bool Equals(PreAdhanSettings? other) =>
        other is not null
        && FirstMinutes == other.FirstMinutes
        && SecondEnabled == other.SecondEnabled
        && SecondMinutes == other.SecondMinutes
        && DisabledPrayers.SetEquals(other.DisabledPrayers);

    public override int GetHashCode() =>
        HashCode.Combine(FirstMinutes, SecondEnabled, SecondMinutes, DisabledPrayers.Aggregate(0, (h, p) => h | (1 << (int)p)));
}
