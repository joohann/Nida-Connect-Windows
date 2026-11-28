using System.Globalization;
using System.Text.Json;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>
/// Nida's settings as <c>nida/get_settings</c> returns them, read with Nida's own defaults for missing keys.
/// </summary>
public sealed class NidaOptions(IReadOnlyDictionary<string, JsonElement> options)
{
    public static NidaOptions Parse(JsonElement result)
    {
        var map = new Dictionary<string, JsonElement>();
        if (result.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in result.EnumerateObject())
            {
                map[property.Name] = property.Value.Clone();
            }
        }
        return new NidaOptions(map);
    }

    public PreAdhanSettings PreAdhan() => new(
        Int("pre_adhan_minutes", 25),
        Bool("pre_adhan_two_enabled") ?? false,
        Int("pre_adhan_minutes_2", 10),
        PrayerExtensions.All.Where(p => Bool($"pre_adhan_enabled_{p.Id()}") == false));

    /// <summary>The Aladhan method Nida calculates with.</summary>
    public int Method => Int("method", 3);

    /// <summary>Nida's own location (a city picked in Nida); null when Nida follows Home Assistant's home.</summary>
    public Coordinate? Home => Double("latitude") is { } lat && Double("longitude") is { } lon ? new Coordinate(lat, lon) : null;

    public NidaAudioSettings Audio()
    {
        var defaults = NidaAudioSettings.NidaDefault;
        var sounds = new Dictionary<SoundCategory, string>();
        var volumes = new Dictionary<SoundCategory, int>();
        foreach (var category in SoundCategories.All)
        {
            var file = String($"sound_{category.Id()}");
            sounds[category] = !string.IsNullOrEmpty(file) && IsSafeFile(file) ? file : defaults.File(category);
            volumes[category] = Math.Clamp(Int($"volume_{category.Id()}", defaults.Volume(category)), 0, 100);
        }
        var until = String("guest_mode_until") is { } raw
            && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : (DateTimeOffset?)null;
        return new NidaAudioSettings(
            PrayerExtensions.All.Where(p => Bool($"enabled_{p.Id()}") == false),
            Bool("pre_adhan_audio_enabled") ?? true,
            sounds,
            volumes,
            Bool("guest_mode_enabled") ?? false,
            until);
    }

    /// <summary>A relative file under Nida's sounds folder: no parent paths, no absolute paths, no odd characters.</summary>
    public static bool IsSafeFile(string file) =>
        file.Length < 256
        && !file.StartsWith('/')
        && !file.Contains("..", StringComparison.Ordinal)
        && file.All(c => char.IsAsciiLetterOrDigit(c) || c is '/' or '_' or '-' or '.');

    private int Int(string key, int fallback)
    {
        if (!options.TryGetValue(key, out var v))
        {
            return fallback;
        }
        return v.ValueKind switch
        {
            JsonValueKind.Number when v.TryGetInt32(out var n) => n,
            JsonValueKind.Number => (int)Math.Round(v.GetDouble()),
            JsonValueKind.String when int.TryParse(v.GetString(), CultureInfo.InvariantCulture, out var n) => n,
            _ => fallback,
        };
    }

    private double? Double(string key) =>
        options.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private bool? Bool(string key) =>
        options.TryGetValue(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

    private string? String(string key) =>
        options.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
