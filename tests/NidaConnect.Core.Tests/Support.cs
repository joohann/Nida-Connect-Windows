using System.Globalization;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Prayers;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Tests;

/// <summary>Fixed times in Amsterdam, where the user lives, so daylight saving is covered.</summary>
internal static class T
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
    public static readonly LocalCalendar Calendar = new(Zone);
    public static readonly DateOnly Today = new(2026, 11, 22);

    public static DateTimeOffset At(int hour, int minute, int second = 0, DateOnly? date = null)
    {
        var d = date ?? Today;
        var wall = new DateTime(d.Year, d.Month, d.Day, hour, minute, second, DateTimeKind.Unspecified);
        return new DateTimeOffset(wall, Zone.GetUtcOffset(wall));
    }

    /// <summary>A full day: Fajr 06:41, Dhuhr 12:28, Asr 14:21, Maghrib 16:43, Isha 18:22.</summary>
    public static PrayerDay Day(DateOnly? date = null) => new(new Dictionary<Prayer, DateTimeOffset>
    {
        [Prayer.Fajr] = At(6, 41, date: date),
        [Prayer.Dhuhr] = At(12, 28, date: date),
        [Prayer.Asr] = At(14, 21, date: date),
        [Prayer.Maghrib] = At(16, 43, date: date),
        [Prayer.Isha] = At(18, 22, date: date),
    });

    public static PrayerClock Clock() => new(Calendar);

    public static TimeFormatter Time() => new(Calendar, CultureInfo.GetCultureInfo("nl-NL"));

    public static PreAdhanSettings PreAdhan(int first = 25, bool second = true, int secondMinutes = 10, params Prayer[] disabled) =>
        new(first, second, secondMinutes, disabled);
}

/// <summary>Language tables in memory.</summary>
internal sealed class MemoryLanguageSource(Dictionary<string, Dictionary<string, string>> tables) : ILanguageSource
{
    public IReadOnlyCollection<string> Languages => tables.Keys;

    public IReadOnlyDictionary<string, string> Load(string language) =>
        tables.TryGetValue(language, out var table) ? table : new Dictionary<string, string>();

    /// <summary>English only, with the keys the logic uses.</summary>
    public static ILocalizer English() => new FlatFileLocalizer(new MemoryLanguageSource(new()
    {
        ["en"] = new()
        {
            ["prayer.fajr"] = "Fajr",
            ["prayer.dhuhr"] = "Dhuhr",
            ["prayer.asr"] = "Asr",
            ["prayer.maghrib"] = "Maghrib",
            ["prayer.isha"] = "Isha",
            ["bar.noData"] = "Nida",
            ["notify.at"] = "At {0}",
            ["notify.soon.title"] = "{0} in {1} min",
            ["notify.now.title"] = "Time for {0}",
            ["notify.update.title"] = "Version {0} is available",
            ["notify.update.body"] = "Click to update.",
            ["prayer.at"] = "{0} at {1}",
            ["prayer.waiting"] = "Waiting",
            ["prayer.estimate"] = "Estimated",
            ["hijri.date"] = "{0} {1} {2}",
            ["hijri.month.6"] = "Jumada al-Akhirah",
            ["hijri.month.7"] = "Rajab",
        },
    }), CultureInfo.GetCultureInfo("en"));
}
