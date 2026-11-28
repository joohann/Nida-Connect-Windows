using NidaConnect.App.Common;
using NidaConnect.Core.Labels;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.App.Label;

/// <summary>Pushes the label state and the source status to the label and the tray icon on every second.</summary>
internal sealed class LabelRenderer(
    LabelPresenter presenter,
    PrayerSignalTracker signal,
    PrayerCoordinator state,
    StatusText status,
    IReadOnlyList<ILabelView> views) : ISecondListener
{
    private string? _status;

    public void OnSecond(DateTimeOffset now)
    {
        var prayer = signal.Current(state.Day, state.PreAdhan, state.Settings, now);
        var label = presenter.Present(new LabelInput(state.Day, state.PreAdhan, state.Settings, now, prayer));
        var text = status.Current();
        foreach (var view in views)
        {
            view.Render(label);
            if (text != _status)
            {
                view.ShowStatus(text);
            }
        }
        _status = text;
    }
}
