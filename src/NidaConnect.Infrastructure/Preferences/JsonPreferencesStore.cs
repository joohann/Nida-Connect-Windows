using System.Text.Json;
using System.Text.Json.Serialization;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.State;

namespace NidaConnect.Infrastructure.Preferences;

/// <summary>
/// Keeps the preferences in one JSON file (in %APPDATA% on Windows). Every change is written at once,
/// through a temporary file so a crash never leaves half a file. A broken file starts from the defaults.
/// </summary>
public sealed class JsonPreferencesStore : IPreferencesStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _path;
    private readonly PreferencesFile _file;

    public JsonPreferencesStore(string path)
    {
        _path = path;
        _file = Read(path);
    }

    public AppSettings Settings
    {
        get => _file.Settings ?? new AppSettings();
        set => Save(() => _file.Settings = value);
    }

    public StandaloneSettings Standalone
    {
        get => _file.Standalone ?? new StandaloneSettings();
        set => Save(() => _file.Standalone = value);
    }

    public PrayerDay? LastStandaloneDay
    {
        get => _file.LastStandaloneDay?.ToDay();
        set => Save(() => _file.LastStandaloneDay = value is null ? null : StoredPrayerDay.From(value));
    }

    public string? ServerAddress
    {
        get => _file.ServerAddress;
        set => Save(() => _file.ServerAddress = value);
    }

    public HaEndpoints? Endpoints
    {
        get => _file.Endpoints;
        set => Save(() => _file.Endpoints = value);
    }

    public PrayerDay? LastNidaDay
    {
        get => _file.LastNidaDay?.ToDay();
        set => Save(() => _file.LastNidaDay = value is null ? null : StoredPrayerDay.From(value));
    }

    public PreAdhanSettings? LastNidaPreAdhan
    {
        get => _file.LastNidaPreAdhan?.ToSettings();
        set => Save(() => _file.LastNidaPreAdhan = value is null ? null : StoredPreAdhan.From(value));
    }

    public bool SetupDone
    {
        get => _file.SetupDone;
        set => Save(() => _file.SetupDone = value);
    }

    private static PreferencesFile Read(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<PreferencesFile>(File.ReadAllText(path), Options) ?? new PreferencesFile()
                : new PreferencesFile();
        }
        catch (JsonException)
        {
            return new PreferencesFile();
        }
    }

    private void Save(Action change)
    {
        change();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(_file, Options));
        File.Move(temporary, _path, overwrite: true);
    }
}
