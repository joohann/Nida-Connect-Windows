using NidaConnect.App.Common;
using NidaConnect.Core.Labels;
using NidaConnect.Core.Panel;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.App.Panel;

/// <summary>Opens the panel from the tray icon or the label, and keeps it current while it is open.</summary>
internal sealed class PanelController(
    PanelPresenter presenter,
    PrayerCoordinator state,
    PrayerSignalTracker signal,
    StatusText status,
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
        // Opening the panel ends the gold label, as on the Mac.
        signal.Dismiss(state.Day, state.Settings, now);
        view.Open(presenter.Present(state.Day, state.PreAdhan, now), status.Current());
    }

    public void OnSecond(DateTimeOffset now)
    {
        if (view.IsOpen)
        {
            view.Render(presenter.Present(state.Day, state.PreAdhan, now), status.Current());
            view.CloseIfInactive();
        }
    }
}
