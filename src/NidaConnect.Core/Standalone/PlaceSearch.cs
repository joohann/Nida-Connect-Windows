using System.Text.Json;
using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Standalone;

/// <summary>A place found by name: the place itself, and where it lies (region and country) to tell places apart. Value object.</summary>
public sealed record FoundPlace(NamedPlace Place, string Detail);

/// <summary>Finds places by name, for choosing a fixed place without Home Assistant.</summary>
public interface IPlaceSearch
{
    /// <summary>Places matching <paramref name="query"/>, named in <paramref name="language"/>; throws when the search cannot be reached.</summary>
    Task<IReadOnlyList<FoundPlace>> SearchAsync(string query, string language, CancellationToken cancellationToken);
}

/// <summary>Reads Open-Meteo's geocoding answer (<c>results[]</c> with name, admin1, country, latitude, longitude). Pure logic.</summary>
public static class OpenMeteoPlaceParser
{
    public static IReadOnlyList<FoundPlace> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("results", out var results)
                || results.ValueKind != JsonValueKind.Array)
            {
                return [];
            }
            return [.. results.EnumerateArray().Select(Read).OfType<FoundPlace>()];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static FoundPlace? Read(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || Text(item, "name") is not { Length: > 0 } name
            || Number(item, "latitude") is not { } latitude || latitude is < -90 or > 90
            || Number(item, "longitude") is not { } longitude || longitude is < -180 or > 180)
        {
            return null;
        }
        var detail = string.Join(" · ", new[] { Text(item, "admin1"), Text(item, "country") }
            .Where(part => !string.IsNullOrWhiteSpace(part) && part != name));
        return new FoundPlace(new NamedPlace(name, new Coordinate(latitude, longitude)), detail);
    }

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? Number(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
}
