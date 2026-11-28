using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Notifications;

namespace NidaConnect.App.Notifications;

/// <summary>
/// Windows notifications through the Windows App SDK. The app registers with its name from config.json and the
/// gold moon as picture; a click on a notification opens the panel. When Windows turns notifications off for the
/// app, nothing is shown and the moon and panel still work.
/// </summary>
internal sealed class WindowsNotifier(string appName, string iconPath, string stopText, DispatcherQueue dispatcher,
    Action onOpen, Action onStop, ILog log)
    : INotifier, IDisposable
{
    private bool _registered;

    public void Start()
    {
        if (!AppNotificationManager.IsSupported())
        {
            log.Info("notifications: not supported here");
            return;
        }
        var manager = AppNotificationManager.Default;
        manager.NotificationInvoked += (_, args) =>
        {
            var stop = args.Arguments.TryGetValue("action", out var action) && action == "stop";
            dispatcher.TryEnqueue(() => (stop ? onStop : onOpen)());
        };
        try
        {
            manager.Register(appName, new Uri(iconPath));
            _registered = true;
            log.Info($"notifications: registered, {manager.Setting}");
        }
        catch (Exception e) when (e is COMException or ArgumentException or UnauthorizedAccessException)
        {
            log.Info($"notifications: not registered ({e.GetType().Name}: {e.Message})");
        }
    }

    public void Show(PlannedNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        if (!_registered)
        {
            return;
        }
        var builder = new AppNotificationBuilder()
            .AddArgument("id", notification.Id)
            .AddText(notification.Title)
            .AddText(notification.Body);
        if (notification.Id.StartsWith("prayer.", StringComparison.Ordinal))
        {
            // The pre-adhan and adhan may play on this PC: Stop ends the sound, as on the Mac.
            builder.AddButton(new AppNotificationButton(stopText).AddArgument("action", "stop"));
        }
        var toast = builder.BuildNotification();
        // One notification per prayer and kind: a newer one replaces an older one with the same tag.
        toast.Tag = notification.Id;
        toast.Group = "prayer";
        AppNotificationManager.Default.Show(toast);
    }

    public void Dispose()
    {
        if (_registered)
        {
            AppNotificationManager.Default.Unregister();
            _registered = false;
        }
    }
}
