using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Sounds;
using Windows.Media.Control;

namespace NidaConnect.App.Sounds;

/// <summary>
/// Pauses other media through the Windows media controls (the same as the play/pause key and the volume flyout):
/// every session that is playing, such as Spotify, a browser tab or a video player. Only those are resumed after.
/// </summary>
internal sealed class SystemMediaControl(ILog log) : IMediaControl
{
    private readonly List<string> _paused = [];

    public async Task<bool> PauseIfPlayingAsync()
    {
        _paused.Clear();
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        foreach (var session in manager.GetSessions())
        {
            if (session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                && await session.TryPauseAsync())
            {
                _paused.Add(session.SourceAppUserModelId);
            }
        }
        if (_paused.Count > 0)
        {
            log.Info($"media: paused {string.Join(", ", _paused)}");
        }
        return _paused.Count > 0;
    }

    public async Task ResumeAsync()
    {
        if (_paused.Count == 0)
        {
            return;
        }
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        foreach (var session in manager.GetSessions().Where(s => _paused.Contains(s.SourceAppUserModelId)))
        {
            if (session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)
            {
                await session.TryPlayAsync();
            }
        }
        _paused.Clear();
    }
}
