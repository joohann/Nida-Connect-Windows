using System.Text.Json;

namespace NidaConnect.Core.Configuration;

/// <summary>Reads config.json, which the build copies next to the executable.</summary>
public sealed class JsonConfigLoader(string path) : IConfigLoader
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public AppConfig Load()
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<AppConfig>(stream, Options)
            ?? throw new InvalidDataException($"{path} is empty.");
    }
}
