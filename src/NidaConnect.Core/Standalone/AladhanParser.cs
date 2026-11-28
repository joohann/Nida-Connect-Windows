using System.Globalization;
using System.Text.Json;
using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Standalone;

/// <summary>
/// Reads Aladhan's <c>/timings</c> answer. Times come as "HH:mm", sometimes with " (CET)", in the place's own
/// time zone (<c>data.meta.timezone</c>). Pure logic.
/// </summary>
public static class AladhanParser
{
    private static readonly Dictionary<Prayer, string> Names = new()
    {
        [Prayer.Fajr] = "Fajr",
        [Prayer.Dhuhr] = "Dhuhr",
        [Prayer.Asr] = "Asr",
        [Prayer.Maghrib] = "Maghrib",
        [Prayer.Isha] = "Isha",
    };

    /// <exception cref="PrayerTimesUnavailableException">The answer is not a complete prayer day.</exception>
    public static PrayerDay Parse(string json, DateOnly date)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var data = document.RootElement.GetProperty("data");
            var timings = data.GetProperty("timings");
            var zone = Zone(data);

            var times = new Dictionary<Prayer, DateTimeOffset>();
            foreach (var (prayer, name) in Names)
            {
                if (timings.TryGetProperty(name, out var value) && TryTime(value.GetString(), date, zone, out var time))
                {
                    times[prayer] = time;
                }
            }
            var day = new PrayerDay(times, Hijri(data));
            return day.IsComplete ? day : throw new PrayerTimesUnavailableException("Aladhan returned an incomplete day.");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new PrayerTimesUnavailableException("Aladhan returned an unexpected answer.", e);
        }
    }

    private static TimeZoneInfo Zone(JsonElement data)
    {
        if (data.TryGetProperty("meta", out var meta)
            && meta.TryGetProperty("timezone", out var id)
            && id.GetString() is { } name
            && TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone))
        {
            return zone;
        }
        return TimeZoneInfo.Local;
    }

    private static bool TryTime(string? raw, DateOnly date, TimeZoneInfo zone, out DateTimeOffset time)
    {
        time = default;
        var clock = raw?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (!TimeOnly.TryParseExact(clock, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
        {
            return false;
        }
        var wall = date.ToDateTime(t, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(wall))
        {
            wall = wall.AddMinutes(1);
        }
        time = new DateTimeOffset(wall, zone.GetUtcOffset(wall));
        return true;
    }

    private static HijriDate? Hijri(JsonElement data)
    {
        if (!data.TryGetProperty("date", out var date) || !date.TryGetProperty("hijri", out var h))
        {
            return null;
        }
        if (!int.TryParse(h.GetProperty("day").GetString(), CultureInfo.InvariantCulture, out var day)
            || !int.TryParse(h.GetProperty("year").GetString(), CultureInfo.InvariantCulture, out var year)
            || !h.GetProperty("month").TryGetProperty("number", out var number)
            || !number.TryGetInt32(out var month))
        {
            return null;
        }
        string? holiday = null;
        if (h.TryGetProperty("holidays", out var holidays) && holidays.ValueKind == JsonValueKind.Array && holidays.GetArrayLength() > 0)
        {
            holiday = holidays[0].GetString();
        }
        return new HijriDate(day, month, year, holiday);
    }
}
