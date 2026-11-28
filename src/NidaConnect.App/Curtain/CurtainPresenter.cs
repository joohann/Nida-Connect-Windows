using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using NidaConnect.Core.Curtain;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.App.Curtain;

/// <summary>
/// Shows the prayer curtain over every screen while the controller has it closed. Holding Ctrl + Alt + Esc for
/// two seconds opens it; it opens by itself after 20 minutes, so the PC never stays locked. The keys are read
/// from the keyboard directly, so the shortcut also works when another window has the focus.
/// </summary>
internal sealed class CurtainPresenter : ISecondListener
{
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkEscape = 0x1B;

    private readonly CurtainController _controller;
    private readonly IPrayerState _state;
    private readonly ILocalizer _l;
    private readonly TimeFormatter _time;
    private readonly ILog _log;
    private readonly DispatcherQueueTimer _keys;
    private readonly List<CurtainWindow> _windows = [];
    private DateTimeOffset? _holdStart;

    public CurtainPresenter(CurtainController controller, IPrayerState state, ILocalizer l, TimeFormatter time,
        DispatcherQueue dispatcher, ILog log)
    {
        _controller = controller;
        _state = state;
        _l = l;
        _time = time;
        _log = log;
        _keys = dispatcher.CreateTimer();
        _keys.Interval = TimeSpan.FromMilliseconds(50);
        _keys.Tick += (_, _) => FollowHold();
    }

    public void OnSecond(DateTimeOffset now)
    {
        if (_controller.Tick(_state.Day, _state.Settings, now))
        {
            Apply();
        }
    }

    /// <summary>Closes the curtain at once for the upcoming prayer, to see what it looks like.</summary>
    public void Preview(Prayer prayer, DateTimeOffset now)
    {
        _controller.Preview(prayer, now, TimeSpan.FromSeconds(15));
        Apply();
    }

    private void Apply()
    {
        if (_controller.Current is { } moment)
        {
            if (_windows.Count == 0)
            {
                Close(moment);
            }
        }
        else
        {
            Open();
        }
    }

    private void Close(CurtainMoment moment)
    {
        _log.Info($"curtain: closed for {moment.Prayer}");
        var screens = DisplayArea.FindAll();
        var primary = DisplayArea.Primary;
        for (var i = 0; i < screens.Count; i++)
        {
            var screen = screens[i];
            var main = screen.DisplayId.Value == primary.DisplayId.Value;
            var window = new CurtainWindow(screen.WorkArea, main);
            window.SetTexts(_l.T(moment.Prayer.LocalizationKey()), _time.ShortTime(moment.Time), _l.T("curtain.title"),
                _l.T("curtain.hint"), _l.T("curtain.opensAt", _time.ShortTime(moment.OpensAt)));
            window.ShowCurtain(takeFocus: main);
            _windows.Add(window);
        }
        _keys.Start();
    }

    private void Open()
    {
        if (_windows.Count == 0)
        {
            return;
        }
        _log.Info("curtain: opened");
        _keys.Stop();
        _holdStart = null;
        foreach (var window in _windows)
        {
            window.Close();
        }
        _windows.Clear();
    }

    /// <summary>Follows Ctrl + Alt + Esc while held; two seconds open the curtain.</summary>
    private void FollowHold()
    {
        var held = Down(VkControl) && Down(VkMenu) && Down(VkEscape);
        if (!held)
        {
            _holdStart = null;
            SetHold(0);
            return;
        }
        var now = DateTimeOffset.Now;
        _holdStart ??= now;
        var progress = (now - _holdStart.Value) / CurtainController.HoldTime;
        SetHold(Math.Min(1, progress));
        if (progress >= 1 && _controller.Open())
        {
            _log.Info("curtain: opened with Ctrl + Alt + Esc");
            Open();
        }
    }

    private void SetHold(double progress)
    {
        foreach (var window in _windows)
        {
            window.SetHold(progress);
        }
    }

    private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
