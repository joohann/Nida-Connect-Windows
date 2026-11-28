using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Diagnostics;

namespace NidaConnect.App.Updates;

/// <summary>
/// Updates through WinSparkle, the Windows sibling of Sparkle on the Mac: it reads the signed appcast from the
/// GitHub repository, shows its own update window and runs the downloaded installer, which needs the app to quit.
/// Without a repository or public key in config.json nothing is checked.
/// </summary>
internal sealed class WinSparkleUpdater(AppConfig config, string language, DispatcherQueue dispatcher, ILog log) : IDisposable
{
    private readonly ShutdownRequest _shutdown = () => dispatcher.TryEnqueue(() => Application.Current.Exit());
    private readonly CanShutdown _canShutdown = () => 1;
    private bool _started;

    private delegate void ShutdownRequest();

    private delegate int CanShutdown();

    public void Start(bool automatic)
    {
        if (!config.UpdatesEnabled)
        {
            log.Info("updates: off, no repository or key in config.json");
            return;
        }
        win_sparkle_set_appcast_url(config.FeedUrl);
        if (win_sparkle_set_eddsa_public_key(config.Update.PublicKey) != 1)
        {
            log.Info("updates: off, the public key is not valid");
            return;
        }
        win_sparkle_set_app_details(config.AppName, config.AppName, config.Version);
        win_sparkle_set_registry_path($@"Software\{config.AppName}\Updates");
        win_sparkle_set_lang(language);
        win_sparkle_set_automatic_check_for_updates(automatic ? 1 : 0);
        win_sparkle_set_update_check_interval(Math.Max(3600, config.Update.CheckSeconds));
        win_sparkle_set_can_shutdown_callback(_canShutdown);
        win_sparkle_set_shutdown_request_callback(_shutdown);
        win_sparkle_init();
        _started = true;
        log.Info($"updates: checking {config.FeedUrl}, automatic {automatic}");
    }

    public void SetAutomatic(bool automatic)
    {
        if (_started)
        {
            win_sparkle_set_automatic_check_for_updates(automatic ? 1 : 0);
        }
    }

    /// <summary>Checks now and shows WinSparkle's window with the result.</summary>
    public void CheckNow()
    {
        if (_started)
        {
            win_sparkle_check_update_with_ui();
        }
    }

    public void Dispose()
    {
        if (_started)
        {
            win_sparkle_cleanup();
            _started = false;
        }
    }

    private const string Dll = "WinSparkle.dll";

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_init();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_cleanup();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern void win_sparkle_set_appcast_url(string url);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int win_sparkle_set_eddsa_public_key(string key);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private static extern void win_sparkle_set_app_details(string company, string app, string version);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern void win_sparkle_set_registry_path(string path);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern void win_sparkle_set_lang(string language);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_set_automatic_check_for_updates(int state);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_set_update_check_interval(int seconds);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_set_can_shutdown_callback(CanShutdown callback);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_set_shutdown_request_callback(ShutdownRequest callback);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void win_sparkle_check_update_with_ui();
}
