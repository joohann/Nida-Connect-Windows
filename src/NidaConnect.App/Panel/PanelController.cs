using NidaConnect.App.Common;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Labels;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Panel;
using NidaConnect.Core.State;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.Time;

namespace NidaConnect.App.Panel;

/// <summary>Opens the panel from the tray icon or the label, and keeps it current while it is open.</summary>
internal sealed class PanelController(
    PanelPresenter presenter,
    PrayerCoordinator state,
    PrayerSignalTracker signal,
    StatusText status,
    SoundService sounds,
    ILocalizer l,
    IClock clock,
    IPanelView view) : ISecondListener
{
    public void Toggle()
    {
        if (view.IsOpen || view.JustClosed)
        {
            return;
        }
        var now = clock.Now;
        // Opening the panel stops a playing sound and ends the gold label, as on the Mac.
        sounds.Stop(StopReason.Panel, now);
        signal.Dismiss(state.Day, state.Settings, now);
        view.Open(presenter.Present(state.Day, state.PreAdhan, now), status.Footer());
    }

    /// <summary>The refresh button in the panel.</summary>
    public void Refresh() => state.Refresh(clock.Now);

    public void OnSecond(DateTimeOffset now)
    {
        if (view.IsOpen)
        {
            view.Render(presenter.Present(state.Day, state.PreAdhan, now), status.Footer());
            view.ShowPlaying(sounds.Playing is { } sound
                ? l.T(sound.Kind == SoundKind.Adhan ? "playing.adhan" : "playing.preAdhan", l.T(sound.Prayer.LocalizationKey()))
                : null);
            view.CloseIfInactive();
        }
    }
}
