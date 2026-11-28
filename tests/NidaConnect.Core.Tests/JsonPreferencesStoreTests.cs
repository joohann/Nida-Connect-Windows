using NidaConnect.Core.Domain;
using NidaConnect.Infrastructure.Preferences;

namespace NidaConnect.Core.Tests;

public sealed class JsonPreferencesStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "nida-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Starts_with_the_defaults_without_a_file()
    {
        var store = new JsonPreferencesStore(FilePath);

        Assert.Equal(new AppSettings(), store.Settings);
        Assert.Equal(new StandaloneSettings(), store.Standalone);
        Assert.Null(store.LastStandaloneDay);
    }

    [Fact]
    public void Keeps_everything_across_restarts()
    {
        var settings = new AppSettings { Style = LabelStyle.Precise, ShowMoon = true, Playback = PlaybackMode.Always };
        var standalone = new StandaloneSettings
        {
            Method = 13,
            ManualPlace = new NamedPlace("Amsterdam", new Coordinate(52.37, 4.9)),
            PreAdhanDisabled = [Prayer.Fajr],
        };
        var day = new PrayerDay(T.Day().Times, new HijriDate(12, 6, 1448, "Lailat-ul-Miraj"));

        var store = new JsonPreferencesStore(FilePath)
        {
            Settings = settings,
            Standalone = standalone,
            LastStandaloneDay = day,
        };
        var reopened = new JsonPreferencesStore(FilePath);

        Assert.Equal(settings, reopened.Settings);
        Assert.Equal(standalone, reopened.Standalone);
        Assert.Equal(day, reopened.LastStandaloneDay);
        Assert.Contains("\"precise\"", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void A_broken_file_starts_from_the_defaults()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ not json");

        Assert.Equal(new AppSettings(), new JsonPreferencesStore(FilePath).Settings);
    }
}
