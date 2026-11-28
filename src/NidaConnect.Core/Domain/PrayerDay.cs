using System.Collections.Immutable;

namespace NidaConnect.Core.Domain;

/// <summary>Today's prayer times as reported by Nida or Aladhan, plus the hijri date. Value object.</summary>
public sealed class PrayerDay : IEquatable<PrayerDay>
{
    public static PrayerDay Empty { get; } = new(ImmutableDictionary<Prayer, DateTimeOffset>.Empty);

    public PrayerDay(IReadOnlyDictionary<Prayer, DateTimeOffset> times, HijriDate? hijri = null)
    {
        ArgumentNullException.ThrowIfNull(times);
        Times = times.ToImmutableSortedDictionary();
        Hijri = hijri;
    }

    public ImmutableSortedDictionary<Prayer, DateTimeOffset> Times { get; }

    public HijriDate? Hijri { get; }

    public bool IsComplete => PrayerExtensions.All.All(Times.ContainsKey);

    public DateTimeOffset? TimeOf(Prayer prayer) => Times.TryGetValue(prayer, out var time) ? time : null;

    /// <summary>The known times in the order of the day.</summary>
    public IEnumerable<(Prayer Prayer, DateTimeOffset Time)> Ordered() =>
        PrayerExtensions.All.Where(Times.ContainsKey).Select(p => (p, Times[p]));

    public bool Equals(PrayerDay? other) =>
        other is not null
        && Equals(Hijri, other.Hijri)
        && Times.Count == other.Times.Count
        && Times.All(pair => other.Times.TryGetValue(pair.Key, out var time) && time == pair.Value);

    public override bool Equals(object? obj) => Equals(obj as PrayerDay);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (prayer, time) in Times)
        {
            hash.Add(prayer);
            hash.Add(time);
        }
        hash.Add(Hijri);
        return hash.ToHashCode();
    }
}
