using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Infrastructure.Preferences;

/// <summary>The settings file as stored on disk.</summary>
internal sealed class PreferencesFile
{
    public AppSettings? Settings { get; set; }

    public StandaloneSettings? Standalone { get; set; }

    public StoredPrayerDay? LastStandaloneDay { get; set; }

    public string? ServerAddress { get; set; }

    public HaEndpoints? Endpoints { get; set; }

    public StoredPrayerDay? LastNidaDay { get; set; }

    public StoredPreAdhan? LastNidaPreAdhan { get; set; }

    public bool SetupDone { get; set; }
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

/// <summary>Pre-adhan settings on disk.</summary>
internal sealed class StoredPreAdhan
{
    public int FirstMinutes { get; set; }

    public bool SecondEnabled { get; set; }

    public int SecondMinutes { get; set; }

    public List<Prayer> DisabledPrayers { get; set; } = [];

    public static StoredPreAdhan From(PreAdhanSettings s) => new()
    {
        FirstMinutes = s.FirstMinutes,
        SecondEnabled = s.SecondEnabled,
        SecondMinutes = s.SecondMinutes,
        DisabledPrayers = [.. s.DisabledPrayers.Order()],
    };

    public PreAdhanSettings ToSettings() => new(FirstMinutes, SecondEnabled, SecondMinutes, DisabledPrayers);
}
