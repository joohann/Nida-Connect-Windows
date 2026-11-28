using System.Text.Json;

namespace NidaConnect.Core.Localization;

/// <summary>Reads <c>&lt;language&gt;.json</c> files, each a flat object of key-to-text pairs, from one folder.</summary>
public sealed class JsonLanguageSource : ILanguageSource
{
    private readonly string _directory;

    public JsonLanguageSource(string directory)
    {
        _directory = directory;
        Languages = Directory.Exists(directory)
            ? [.. Directory.EnumerateFiles(directory, "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>()]
            : [];
    }

    public IReadOnlyCollection<string> Languages { get; }

    public IReadOnlyDictionary<string, string> Load(string language)
    {
        var path = Path.Combine(_directory, $"{language}.json");
        if (!Languages.Contains(language, StringComparer.OrdinalIgnoreCase) || !File.Exists(path))
        {
            return new Dictionary<string, string>();
        }
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
    }
}
