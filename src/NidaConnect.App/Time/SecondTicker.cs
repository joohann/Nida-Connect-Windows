using Microsoft.UI.Dispatching;
using NidaConnect.Core.Time;

namespace NidaConnect.App.Time;

/// <summary>
/// Ticks on every whole second of the system clock, on the UI thread. Each tick schedules the next from the
/// clock itself, so it never drifts and the colon blinks together with the taskbar clock.
/// </summary>
internal sealed class SecondTicker(IClock clock, DispatcherQueue dispatcher, IReadOnlyList<ISecondListener> listeners)
{
    private DispatcherQueueTimer? _timer;

    public void Start()
    {
        _timer = dispatcher.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Tick();
        Tick();
    }

    private void Tick()
    {
        var now = clock.Now;
        foreach (var listener in listeners)
        {
            listener.OnSecond(now);
        }
        if (_timer is not null)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(1000 - clock.Now.Millisecond + 5);
            _timer.Start();
        }
    }
}
