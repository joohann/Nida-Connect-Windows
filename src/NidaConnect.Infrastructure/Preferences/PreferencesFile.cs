using NidaConnect.Core.Domain;

namespace NidaConnect.Infrastructure.Preferences;

/// <summary>The settings file as stored on disk.</summary>
internal sealed class PreferencesFile
{
    public AppSettings? Settings { get; set; }

    public StandaloneSettings? Standalone { get; set; }

    public StoredPrayerDay? LastStandaloneDay { get; set; }
}

/// <summary>A prayer day on disk: times by Nida's prayer id, as ISO 8601 with offset.</summary>
internal sealed class StoredPrayerDay
{
    public Dictionary<string, DateTimeOffset> Times { get; set; } = [];

    public HijriDate? Hijri { get; set; }

    public static StoredPrayerDay From(PrayerDay day) => new()
    {
        Times = day.Times.ToDictionary(p => p.Key.Id(), p => p.Value),
        Hijri = day.Hijri,
    };

    public PrayerDay ToDay()
    {
        var times = new Dictionary<Prayer, DateTimeOffset>();
        foreach (var prayer in PrayerExtensions.All)
        {
            if (Times.TryGetValue(prayer.Id(), out var time))
            {
                times[prayer] = time;
            }
        }
        return new PrayerDay(times, Hijri);
    }
}
