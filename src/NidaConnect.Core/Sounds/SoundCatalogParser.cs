using System.Text.Json;

namespace NidaConnect.Core.Sounds;

/// <summary>
/// Reads a manifest of the Nida sound library, the same catalog the Nida integration uses. Only https files on the
/// library's own host with a SHA-256 are taken; anything else is skipped. Pure logic.
/// </summary>
public static class SoundCatalogParser
{
    public static IReadOnlyList<CatalogSound> Parse(string json, string host)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("items", out var items)
                || items.ValueKind != JsonValueKind.Array)
            {
                return [];
            }
            return [.. items.EnumerateArray().Select(item => Read(item, host)).OfType<CatalogSound>()];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static CatalogSound? Read(JsonElement item, string host)
    {
        if (item.ValueKind != JsonValueKind.Object
            || Text(item, "id") is not { } id || !CatalogSound.IsSafeId(id)
            || Text(item, "label") is not { Length: > 0 } label
            || Kind(Text(item, "type")) is not { } kind
            || !Uri.TryCreate(Text(item, "url"), UriKind.Absolute, out var url)
            || url.Scheme != Uri.UriSchemeHttps || !string.Equals(url.Host, host, StringComparison.OrdinalIgnoreCase)
            || Text(item, "sha256") is not { Length: 64 } sha || !sha.All(Uri.IsHexDigit))
        {
            return null;
        }
        return new CatalogSound(id, label, kind, url, sha.ToLowerInvariant());
    }

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static CatalogSoundKind? Kind(string? type) => type switch
    {
        "day" => CatalogSoundKind.Day,
        "fajr" => CatalogSoundKind.Fajr,
        "jingle" => CatalogSoundKind.Jingle,
        _ => null,
    };
}
