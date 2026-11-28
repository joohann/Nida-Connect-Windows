using System.Globalization;
using System.Text.Json;
using NidaConnect.Core.Domain;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>Entity ids of Nida's sensors in this Home Assistant, and its config entry. Value object.</summary>
public sealed record NidaEntities(IReadOnlyDictionary<Prayer, string> Prayers, string? HijriDate, string? HijriHoliday, string? EntryId)
{
    private static readonly string[] Empty = ["None", "none", "unknown", "unavailable", ""];

    public bool IsComplete => PrayerExtensions.All.All(Prayers.ContainsKey);

    public IReadOnlyList<string> All => [.. Prayers.Values, .. new[] { HijriDate, HijriHoliday }.OfType<string>()];

    /// <summary>
    /// From <c>config/entity_registry/list</c>: Nida's unique ids are "&lt;entry_id&gt;_&lt;suffix&gt;". Survives renamed
    /// entities. Only the first Nida instance is used.
    /// </summary>
    public static NidaEntities FromRegistry(JsonElement registry, string domain)
    {
        var prayers = new Dictionary<Prayer, string>();
        string? hijriDate = null, holiday = null, entry = null;
        if (registry.ValueKind != JsonValueKind.Array)
        {
            return new NidaEntities(prayers, null, null, null);
        }
        foreach (var e in registry.EnumerateArray())
        {
            if (Text(e, "platform") != domain || Text(e, "entity_id") is not { } entityId || !entityId.StartsWith("sensor.", StringComparison.Ordinal)
                || Text(e, "unique_id") is not { } unique || Text(e, "config_entry_id") is not { } entryId
                || !unique.StartsWith(entryId + "_", StringComparison.Ordinal))
            {
                continue;
            }
            entry ??= entryId;
            if (entryId != entry)
            {
                continue;
            }
            var suffix = unique[(entryId.Length + 1)..];
            if (PrayerExtensions.All.Where(p => p.Id() == suffix).Cast<Prayer?>().FirstOrDefault() is { } prayer)
            {
                prayers[prayer] = entityId;
            }
            if (suffix == "hijri_date")
            {
                hijriDate = entityId;
            }
            if (suffix == "hijri_holiday")
            {
                holiday = entityId;
            }
        }
        return new NidaEntities(prayers, hijriDate, holiday, entry);
    }

    /// <summary>Nida's default entity ids, for users who may not read the entity registry.</summary>
    public static NidaEntities Defaults(string domain, string? entryId) => new(
        PrayerExtensions.All.ToDictionary(p => p, p => $"sensor.{domain}_{p.Id()}"),
        $"sensor.{domain}_hijri_date",
        $"sensor.{domain}_hijri_holiday",
        entryId);

    /// <summary>The prayer day from the sensors' states: ISO timestamps, and the hijri date as "DD-MM-YYYY".</summary>
    public PrayerDay Day(IReadOnlyDictionary<string, string> states)
    {
        var times = new Dictionary<Prayer, DateTimeOffset>();
        foreach (var (prayer, id) in Prayers)
        {
            if (states.TryGetValue(id, out var s)
                && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                times[prayer] = time;
            }
        }
        HijriDate? hijri = null;
        if (HijriDate is { } dateId && states.TryGetValue(dateId, out var raw))
        {
            var parts = raw.Split('-');
            if (parts.Length == 3 && parts.All(p => int.TryParse(p, CultureInfo.InvariantCulture, out _)))
            {
                var holiday = HijriHoliday is { } h && states.TryGetValue(h, out var value) && !Empty.Contains(value) ? value : null;
                hijri = new HijriDate(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture),
                    int.Parse(parts[2], CultureInfo.InvariantCulture), holiday);
            }
        }
        return new PrayerDay(times, hijri);
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
