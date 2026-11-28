using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Tests;

public class SoundServiceTests
{
    private readonly HomeAssistantConnectionTests.FakeSource _source = new();
    private readonly MemoryPreferences _preferences = new() { LastStandaloneDay = T.Day() };
    private readonly Cache _cache = new();
    private readonly Player _player = new();
    private readonly Media _media = new();
    private readonly Discovery _discovery = new();
    private readonly SoundService _sounds;

    public SoundServiceTests()
    {
        var connection = new HomeAssistantConnection(_source, new HomeAssistantConnectionTests.MemoryCredentials(), _preferences,
            new HomeAssistantConnectionTests.FakeSignIn(), (_, _) => new HomeAssistantConnectionTests.FakeAuth(),
            (_, _) => Task.CompletedTask, T.Calendar, T.At(9, 0), NullLog.Instance);
        connection.SaveToken("http://192.168.0.200", "t");
        var location = new LocationTracker(new NoLocation(), NullLog.Instance);
        var standalone = new StandaloneDayService(new NoAladhan(), location, _preferences, T.Calendar, T.At(9, 0));
        var away = new AwayFromHome(new NoAladhan(), location, connection, 15, T.Calendar, NullLog.Instance);
        var coordinator = new PrayerCoordinator(_preferences, standalone, connection, away, NullLog.Instance);
        _sounds = new SoundService(new SoundPlanner(T.Calendar), coordinator, connection, _discovery, _cache, _player, _media,
            new StandaloneSoundLibrary(_preferences, new NoCatalog(), new NoDownloads(), "en", NullLog.Instance), NullLog.Instance);

        _source.Raise(new NidaEvent.State(ConnectionState.Connected));
        _source.Raise(new NidaEvent.Route(ServerAddress.Parse("http://192.168.0.200")!));
        _source.Raise(new NidaEvent.Day(T.Day()));
        _source.Raise(new NidaEvent.PreAdhan(T.PreAdhan()));
    }

    private void Tick(DateTimeOffset from, DateTimeOffset to)
    {
        for (var t = from; t <= to; t = t.AddSeconds(1))
        {
            _sounds.OnSecond(t);
        }
    }

    [Fact]
    public void Downloads_nidas_files_from_the_connected_address()
    {
        Assert.Equal("http://192.168.0.200", _cache.Server?.ToString());
        Assert.Contains("adhan/adhan_day_ahmed_saeed_al-omrany.mp3", _cache.Requested);
    }

    [Fact]
    public void At_home_the_default_mode_leaves_the_adhan_to_home_assistant()
    {
        Tick(T.At(14, 20, 58), T.At(14, 21, 1));

        Assert.Null(_player.Path);
    }

    [Fact]
    public void Always_plays_the_adhan_at_nidas_volume_and_pauses_other_media()
    {
        _preferences.Settings = new AppSettings { Playback = PlaybackMode.Always };
        _media.SomethingPlays = true;

        Tick(T.At(14, 20, 58), T.At(14, 21, 1));

        Assert.Equal("local/adhan/adhan_day_ahmed_saeed_al-omrany.mp3", _player.Path);
        Assert.Equal(20, _player.Volume);
        Assert.Equal(SoundKind.Adhan, _sounds.Playing?.Kind);
        Assert.True(_media.Paused);

        _player.Finish();

        Assert.Null(_sounds.Playing);
        Assert.True(_media.Resumed);
    }

    [Fact]
    public void Home_mode_plays_when_home_assistant_is_on_this_network()
    {
        _preferences.Settings = new AppSettings { Playback = PlaybackMode.Home };
        Tick(T.At(13, 55, 58), T.At(13, 56, 1));

        Assert.Equal(SoundKind.PreAdhan, _sounds.Playing?.Kind);
        Assert.True(_discovery.Searching);
    }

    [Fact]
    public void Opening_the_panel_stops_the_sound_and_resumes_media()
    {
        _preferences.Settings = new AppSettings { Playback = PlaybackMode.Always };
        _media.SomethingPlays = true;
        Tick(T.At(14, 20, 58), T.At(14, 21, 1));

        _sounds.Stop(StopReason.Panel, T.At(14, 21, 30));

        Assert.True(_player.Stopped);
        Assert.Null(_sounds.Playing);
        Assert.True(_media.Resumed);
    }

    [Fact]
    public void A_missing_file_does_not_pause_media()
    {
        _preferences.Settings = new AppSettings { Playback = PlaybackMode.Always };
        _cache.Missing = true;
        _media.SomethingPlays = true;

        Tick(T.At(14, 20, 58), T.At(14, 21, 1));

        Assert.Null(_sounds.Playing);
        Assert.False(_media.Paused);
    }

    [Fact]
    public void Without_home_assistant_plays_the_sounds_chosen_from_the_library()
    {
        _preferences.Settings = new AppSettings { Source = PrayerSource.Standalone, Playback = PlaybackMode.Off };

        Tick(T.At(14, 20, 58), T.At(14, 21, 1));

        Assert.Equal("local/catalog/adhan_day_ahmed_saeed_al_omrany.mp3", _player.Path);
        Assert.Equal(20, _player.Volume);
    }

    [Fact]
    public void Without_home_assistant_the_switch_turns_the_sounds_off()
    {
        _preferences.Settings = new AppSettings { Source = PrayerSource.Standalone, Playback = PlaybackMode.Always };
        _preferences.Standalone = _preferences.Standalone with { PlaySounds = false };

        Tick(T.At(14, 20, 58), T.At(14, 21, 1));

        Assert.Null(_player.Path);
    }

    private sealed class NoCatalog : ISoundCatalog
    {
        public Task<IReadOnlyList<CatalogSound>> LoadAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CatalogSound>>([]);
    }

    private sealed class NoDownloads : ICatalogDownloads
    {
        public Task<bool> FetchAsync(CatalogSound sound, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class Cache : ISoundCache
    {
        public bool Missing { get; set; }

        public ServerAddress? Server { get; private set; }

        public List<string> Requested { get; } = [];

        public string? LocalPath(string file) => Missing ? null : "local/" + file;

        public Task FetchAsync(IReadOnlyCollection<string> files, ServerAddress server, CancellationToken cancellationToken)
        {
            Server = server;
            Requested.AddRange(files);
            return Task.CompletedTask;
        }
    }

    private sealed class Player : ISoundPlayer
    {
        public event Action? Finished;

        public string? Path { get; private set; }

        public int Volume { get; private set; }

        public bool Stopped { get; private set; }

        public bool Play(string path, int volume)
        {
            Path = path;
            Volume = volume;
            return true;
        }

        public void StopPlaying() => Stopped = true;

        public void Finish() => Finished?.Invoke();
    }

    private sealed class Media : IMediaControl
    {
        public bool SomethingPlays { get; set; }

        public bool Paused { get; private set; }

        public bool Resumed { get; private set; }

        public Task<bool> PauseIfPlayingAsync()
        {
            Paused = SomethingPlays;
            return Task.FromResult(SomethingPlays);
        }

        public Task ResumeAsync()
        {
            Resumed = true;
            return Task.CompletedTask;
        }
    }

    private sealed class Discovery : IServerDiscovery
    {
        public event Action? Changed;

        public IReadOnlyList<DiscoveredServer> Servers => [];

        public bool Searching { get; private set; }

        public void StartSearching() => Searching = true;

        public void StopSearching() => Searching = false;

        public void Raise() => Changed?.Invoke();
    }

    private sealed class NoAladhan : IAladhanClient
    {
        public Task<PrayerDay> DayAsync(DateOnly day, Coordinate place, int method, CancellationToken cancellationToken) =>
            throw new PrayerTimesUnavailableException();
    }

    private sealed class NoLocation : ILocationProvider
    {
        public Task<LocationFix> CurrentAsync(CancellationToken cancellationToken) => Task.FromResult(new LocationFix(null, LocationStatus.Unknown));
    }
}
