using Microsoft.UI.Dispatching;
using NidaConnect.Core.Sounds;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace NidaConnect.App.Sounds;

/// <summary>
/// Plays one sound at a time with the Windows media player. It stays out of the system media controls, so the
/// pause of other media never pauses the adhan itself.
/// </summary>
internal sealed class WindowsSoundPlayer : ISoundPlayer, IDisposable
{
    private readonly MediaPlayer _player = new() { AudioCategory = MediaPlayerAudioCategory.Media };
    private readonly DispatcherQueue _dispatcher;

    public WindowsSoundPlayer(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        _player.CommandManager.IsEnabled = false;
        _player.MediaEnded += (_, _) => _dispatcher.TryEnqueue(() => Finished?.Invoke());
        _player.MediaFailed += (_, _) => _dispatcher.TryEnqueue(() => Finished?.Invoke());
    }

    public event Action? Finished;

    public bool Play(string path, int volume)
    {
        if (!File.Exists(path))
        {
            return false;
        }
        _player.Source = MediaSource.CreateFromUri(new Uri(path));
        _player.Volume = Math.Clamp(volume, 0, 100) / 100.0;
        _player.Play();
        return true;
    }

    public void StopPlaying()
    {
        _player.Pause();
        _player.Source = null;
    }

    public void Dispose() => _player.Dispose();
}
