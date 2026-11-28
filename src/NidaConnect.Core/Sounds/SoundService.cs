using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Sounds;

/// <summary>Why a sound stopped early, for the log.</summary>
public enum StopReason
{
    Panel,
    Notification,
    StopButton,
}

/// <summary>
/// Plays the pre-adhan jingle and adhan on this PC. With Home Assistant: Nida's files and volumes, when the playback
/// mode says so (by default only away from home, where Home Assistant's speakers cannot be heard). Without it: the
/// sounds chosen from the Nida library, when "play on this PC" is on. Other media pauses while it plays and resumes
/// after. Keeps local copies of the files, so they also play offline.
/// </summary>
public sealed class SoundService : ISecondListener
{
    private readonly SoundPlanner _planner;
    private readonly PrayerCoordinator _state;
    private readonly HomeAssistantConnection _homeAssistant;
    private readonly IServerDiscovery _discovery;
    private readonly ISoundCache _cache;
    private readonly ISoundPlayer _player;
    private readonly IMediaControl _media;
    private readonly StandaloneSoundLibrary _library;
    private readonly ILog _log;
    private DateTimeOffset? _last;
    private DateTimeOffset _started;
    private bool _pausedMedia;
    private bool _searching;
    private string? _fetchedKey;

    public SoundService(SoundPlanner planner, PrayerCoordinator state, HomeAssistantConnection homeAssistant,
        IServerDiscovery discovery, ISoundCache cache, ISoundPlayer player, IMediaControl media, StandaloneSoundLibrary library, ILog log)
    {
        ArgumentNullException.ThrowIfNull(homeAssistant);
        ArgumentNullException.ThrowIfNull(player);
        _planner = planner;
        _state = state;
        _homeAssistant = homeAssistant;
        _discovery = discovery;
        _cache = cache;
        _player = player;
        _media = media;
        _library = library;
        _log = log;
        player.Finished += OnFinished;
        homeAssistant.Changed += FetchFiles;
    }

    /// <summary>Something started or stopped playing.</summary>
    public event Action? Changed;

    /// <summary>The sound playing right now, shown in the panel.</summary>
    public PlannedSound? Playing { get; private set; }

    /// <summary>True when this Home Assistant announces itself on the PC's network, so the PC is at home.</summary>
    public bool OnHomeNetwork =>
        _homeAssistant.Endpoints.LocationName is { } name && _discovery.Servers.Any(s => s.Name == name);

    public bool PlaysHere => (_state.UsesHomeAssistant || Standalone)
        && PlaybackPolicy.PlaysHere(_state.Settings, _homeAssistant.RouteKind, OnHomeNetwork, standalonePlays: _library.PlaySounds);

    /// <summary>The sounds that play: Nida's with Home Assistant, the ones chosen from the library without it.</summary>
    public NidaAudioSettings Audio => Standalone ? _library.Audio : _homeAssistant.Audio;

    private bool Standalone => _state.Settings.Source == PrayerSource.Standalone;

    public void OnSecond(DateTimeOffset now)
    {
        KeepSearchingWhileNeeded();
        var last = _last;
        _last = now;
        if (last is not { } previous || !(_state.UsesHomeAssistant || Standalone))
        {
            return;
        }
        if (_planner.Due(previous, now, _state.Day, _state.PreAdhan, Audio) is not { } sound)
        {
            return;
        }
        if (!PlaysHere)
        {
            _log.Info(Standalone
                ? "sound: not played (play on this PC is off)"
                : $"sound: not played ({_state.Settings.Playback} mode, {(PlaybackPolicy.IsAwayFromHome(_homeAssistant.RouteKind, OnHomeNetwork) ? "away" : "at home")})");
            return;
        }
        _ = PlayAsync(sound, now);
    }

    /// <summary>Plays a sound now, replacing one that plays.</summary>
    public async Task PlayAsync(PlannedSound sound, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (_cache.LocalPath(sound.File) is not { } path)
        {
            _log.Info($"sound: not available locally: {sound.File}");
            return;
        }
        if (_state.Settings.PauseMedia && !_pausedMedia)
        {
            try
            {
                _pausedMedia = await _media.PauseIfPlayingAsync().ConfigureAwait(true);
                _log.Info($"sound: other media {(_pausedMedia ? "paused" : "not playing")}");
            }
#pragma warning disable CA1031 // The sound matters more than pausing other media: log and play anyway.
            catch (Exception e)
#pragma warning restore CA1031
            {
                _log.Info($"sound: could not pause other media ({e.GetType().Name}: {e.Message})");
            }
        }
        if (_player.Play(path, sound.Volume))
        {
            Playing = sound;
            _started = now;
            _log.Info($"sound: started {sound.Kind} for {sound.Prayer}: {sound.File} at {sound.Volume}%");
            Changed?.Invoke();
        }
        else
        {
            _log.Info($"sound: could not play {sound.File}");
            await ResumeMediaAsync().ConfigureAwait(true);
        }
    }

    public void Stop(StopReason reason, DateTimeOffset now)
    {
        if (Playing is null)
        {
            return;
        }
        _log.Info($"sound: stopped by {reason} after {(int)(now - _started).TotalSeconds} s");
        _player.StopPlaying();
        Playing = null;
        Changed?.Invoke();
        _ = ResumeMediaAsync();
    }

    private void OnFinished()
    {
        if (Playing is null)
        {
            return;
        }
        _log.Info("sound: finished");
        Playing = null;
        Changed?.Invoke();
        _ = ResumeMediaAsync();
    }

    private async Task ResumeMediaAsync()
    {
        if (!_pausedMedia)
        {
            return;
        }
        _pausedMedia = false;
        try
        {
            await _media.ResumeAsync().ConfigureAwait(true);
            _log.Info("sound: other media resumed");
        }
#pragma warning disable CA1031 // Resuming is a courtesy; a failure must not break the app.
        catch (Exception e)
#pragma warning restore CA1031
        {
            _log.Info($"sound: could not resume other media ({e.GetType().Name}: {e.Message})");
        }
    }

    /// <summary>Home detection needs the network search while playback depends on being home or away.</summary>
    private void KeepSearchingWhileNeeded()
    {
        var needed = _state.UsesHomeAssistant && _state.Settings.Playback is PlaybackMode.Away or PlaybackMode.Home;
        if (needed == _searching)
        {
            return;
        }
        _searching = needed;
        if (needed)
        {
            _discovery.StartSearching();
        }
        else
        {
            _discovery.StopSearching();
        }
    }

    /// <summary>Keeps local copies of Nida's chosen files, fetched over whichever address is in use.</summary>
    private void FetchFiles()
    {
        if (_homeAssistant.Route is not { } route || _homeAssistant.State != ConnectionState.Connected)
        {
            return;
        }
        var files = _homeAssistant.Audio.Sounds.Values.Distinct().Order(StringComparer.Ordinal).ToList();
        var key = $"{route}|{string.Join('|', files)}";
        if (key == _fetchedKey)
        {
            return;
        }
        _fetchedKey = key;
        _ = FetchAsync(files, route);
    }

    private async Task FetchAsync(IReadOnlyCollection<string> files, ServerAddress route)
    {
        try
        {
            await _cache.FetchAsync(files, route, CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Top-level boundary of fire-and-forget work: log every failure.
        catch (Exception e)
#pragma warning restore CA1031
        {
            _fetchedKey = null;
            _log.Info($"sound: download failed: {e.Message}");
        }
    }
}
