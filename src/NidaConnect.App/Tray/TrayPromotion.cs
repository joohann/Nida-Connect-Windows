using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using NidaConnect.Core.Diagnostics;

namespace NidaConnect.App.Tray;

/// <summary>
/// Windows 11 hides a new notification-area icon behind the "^" until the user drags it out. Like the clock-side
/// label on the Mac, Nida's icon is meant to be seen: once Windows has registered it (under the user's
/// NotifyIconSettings, one entry per program path), it is set to show, but only when the user never chose. A choice
/// made in the taskbar settings is left alone.
/// </summary>
internal sealed class TrayPromotion(string executable, DispatcherQueue dispatcher, ILog log)
{
    private const string SettingsKey = @"Control Panel\NotifyIconSettings";
    private const string Promoted = "IsPromoted";
    private static readonly TimeSpan[] Tries = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(60)];
    private readonly List<DispatcherQueueTimer> _timers = [];

    /// <summary>Tries a few times: Windows writes the entry a moment after the icon first appears.</summary>
    public void Start()
    {
        foreach (var delay in Tries)
        {
            var timer = dispatcher.CreateTimer();
            timer.Interval = delay;
            timer.IsRepeating = false;
            timer.Tick += (_, _) => TryPromote();
            timer.Start();
            _timers.Add(timer);
        }
    }

    private void TryPromote()
    {
        try
        {
            using var settings = Registry.CurrentUser.OpenSubKey(SettingsKey);
            if (settings is null)
            {
                return;
            }
            foreach (var name in settings.GetSubKeyNames())
            {
                using var entry = settings.OpenSubKey(name, writable: true);
                if (entry?.GetValue("ExecutablePath") is not string path
                    || !string.Equals(Path.GetFullPath(path), Path.GetFullPath(executable), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (entry.GetValue(Promoted) is null)
                {
                    entry.SetValue(Promoted, 1, RegistryValueKind.DWord);
                    log.Info("tray: shown next to the clock");
                }
                StopTrying();
                return;
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or ArgumentException)
        {
            log.Info($"tray: could not change its visibility ({e.GetType().Name})");
        }
    }

    private void StopTrying()
    {
        foreach (var timer in _timers)
        {
            timer.Stop();
        }
    }
}
