using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using NidaConnect.App.Common;
using NidaConnect.App.Curtain;
using NidaConnect.App.HomeAssistant;
using NidaConnect.App.Label;
using NidaConnect.App.Location;
using NidaConnect.App.Notifications;
using NidaConnect.App.Panel;
using NidaConnect.App.Settings;
using NidaConnect.App.Setup;
using NidaConnect.App.Sounds;
using NidaConnect.App.Time;
using NidaConnect.App.Tray;
using NidaConnect.App.Updates;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Curtain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Labels;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Notifications;
using NidaConnect.Core.Panel;
using NidaConnect.Core.Prayers;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;
using NidaConnect.Infrastructure.Aladhan;
using NidaConnect.Infrastructure.Diagnostics;
using NidaConnect.Infrastructure.HomeAssistant;
using NidaConnect.Infrastructure.Preferences;
using NidaConnect.Infrastructure.Places;
using NidaConnect.Infrastructure.Sounds;
using NidaConnect.Core.Sounds;

namespace NidaConnect.App;

/// <summary>Composition root: builds the services once and wires them to the windows.</summary>
public partial class App : Application
{
    /// <summary>One client for the whole run, as HttpClient is meant to be used.</summary>
    private static readonly HttpClient Http = new();

    private PanelWindow? _panel;
    private TrayIconView? _tray;
    private WindowsNotifier? _notifier;
    private WinSparkleUpdater? _updater;
    private WindowsSoundPlayer? _player;
    private TrayPromotion? _trayPromotion;
    private DispatcherQueueTimer? _testTimer;
    private HomeAssistantClient? _homeAssistantClient;
    private ConnectWindow? _connectWindow;
    private SettingsWindow? _settingsWindow;
    private SetupWindow? _setupWindow;
    private DnssdServerDiscovery? _discovery;
    private SecondTicker? _ticker;
    private FileLog? _log;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var root = AppContext.BaseDirectory;
        var config = new JsonConfigLoader(Path.Combine(root, "config.json")).Load();
        var localizer = new FlatFileLocalizer(new JsonLanguageSource(Path.Combine(root, "Strings")), CultureInfo.CurrentUICulture);
        var dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), config.AppName);
        var preferences = new JsonPreferencesStore(Path.Combine(dataFolder, "settings.json"));
        var log = new FileLog(Path.Combine(dataFolder, "log.txt"));
        _log = log;
        log.Info($"started {config.AppName} {config.Version}, language {localizer.Culture.Name}");
        UnhandledException += (_, e) => log.Info($"crash: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Info($"crash: {e.ExceptionObject}");

        var clock = new SystemClock();
        var calendar = new LocalCalendar(clock.TimeZone);
        var prayerClock = new PrayerClock(calendar);
        var timeFormatter = new TimeFormatter(calendar, CultureInfo.CurrentCulture);
        var presenter = new LabelPresenter(prayerClock, timeFormatter, localizer);
        var panelPresenter = new PanelPresenter(prayerClock, timeFormatter, new HijriFormatter(localizer), localizer);
        var signal = new PrayerSignalTracker(prayerClock);

        var location = new LocationTracker(new WindowsLocationProvider(), log);
        var aladhan = new AladhanHttpClient(Http, config.Away.AladhanUrl);
        var standalone = new StandaloneDayService(aladhan,
            location, preferences, calendar, clock.Now, log);
        var tokenApi = new TokenApi(Http);
        var page = CallbackPage.Load(Path.Combine(root, "Assets", "login-callback.html"), localizer, config.AppName);
        _homeAssistantClient = new HomeAssistantClient(config.HomeAssistant.IntegrationDomain,
            config.HomeAssistant.ReconnectSeconds, config.HomeAssistant.MaxReconnectSeconds, log);
        var homeAssistant = new HomeAssistantConnection(
            _homeAssistantClient,
            new DpapiCredentialStore(Path.Combine(dataFolder, "credential.bin"), config.AppId),
            preferences,
            new LoopbackSignIn(tokenApi, config.HomeAssistant.LoginPort, page.Render, TimeSpan.FromMinutes(5)),
            (credential, seed) => new HomeAssistantAuth(credential, tokenApi, () => clock.Now, seed),
            (server, credential) => credential is HaCredential.OAuth o ? tokenApi.RevokeAsync(server, o.RefreshToken) : Task.CompletedTask,
            calendar, clock.Now, log);
        var away = new AwayFromHome(aladhan, location, homeAssistant, config.Away.DistanceKm, calendar, log);
        var coordinator = new PrayerCoordinator(preferences, standalone, homeAssistant, away, log);

        var status = new StatusText(coordinator, preferences, localizer);

        var dispatcher = DispatcherQueue.GetForCurrentThread();
        _discovery = new DnssdServerDiscovery(dispatcher, log);
        _player = new WindowsSoundPlayer(dispatcher);
        var soundFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), config.AppName, "sounds");
        var soundCache = new FileSoundCache(soundFolder, Http, log);
        var library = new StandaloneSoundLibrary(preferences, new NidaSoundCatalog(Http, config.Standalone.SoundLibraryUrl), soundCache,
            localizer.Culture.TwoLetterISOLanguageName, log);
        var placeSearch = new OpenMeteoPlaceSearch(Http, config.Standalone.PlaceSearchUrl);
        var sounds = new SoundService(new SoundPlanner(calendar), coordinator, homeAssistant, _discovery,
            soundCache, _player, new SystemMediaControl(log), library, log);
        if (preferences.Settings.Source == Core.Domain.PrayerSource.Standalone)
        {
            // Makes sure the chosen library sounds are on the PC, so they also play offline.
            _ = library.LoadAsync();
        }

        _panel = new PanelWindow(config, localizer);
        var panel = new PanelController(panelPresenter, coordinator, signal, status, sounds, localizer, clock, _panel);
        _panel.StopRequested += () => sounds.Stop(StopReason.StopButton, clock.Now);
        _panel.RefreshRequested += panel.Refresh;
        _tray = new TrayIconView(config.AppName, panel.Toggle);
        _trayPromotion = new TrayPromotion(Environment.ProcessPath ?? Path.Combine(root, config.ExecutableName + ".exe"), dispatcher, log);
        _trayPromotion.Start();
        var curtain = new CurtainPresenter(new CurtainController(), coordinator, localizer, timeFormatter, dispatcher, log);
        void PreviewCurtain() => curtain.Preview(prayerClock.Upcoming(coordinator.Day, coordinator.PreAdhan, clock.Now)?.Prayer ?? Core.Domain.Prayer.Dhuhr, clock.Now);
        var notificationIcon = WindowIcon.Picture;
        _updater = new WinSparkleUpdater(config, localizer.Culture.Name, dispatcher, log);
        _updater.Start(preferences.Settings.CheckForUpdates);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _updater?.Dispose();
        var updater = _updater;
        var startup = new StartupRegistration(config.AppName, Environment.ProcessPath ?? Path.Combine(root, config.ExecutableName + ".exe"));
        void ShowSetup()
        {
            if (_setupWindow is null)
            {
                _setupWindow = new SetupWindow(config, localizer, preferences, coordinator, homeAssistant, status, prayerClock,
                    timeFormatter, clock, startup, () => ShowConnectWindow(homeAssistant, localizer, status), library,
                    new SoundPreview(sounds, clock), placeSearch, log, notificationIcon);
                _setupWindow.Closed += (_, _) => _setupWindow = null;
            }
            _setupWindow.ShowCentered();
        }

        _panel.SettingsRequested += () =>
        {
            if (_settingsWindow is null)
            {
                _settingsWindow = new SettingsWindow(config, localizer, preferences, coordinator, homeAssistant, status, sounds, library, placeSearch, log, signal,
                    clock, startup, () => ShowConnectWindow(homeAssistant, localizer, status), PreviewCurtain, ShowSetup, updater.SetAutomatic, updater.CheckNow);
                _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            }
            _settingsWindow.ShowCentered();
        };

        _notifier = new WindowsNotifier(config.AppName, notificationIcon, localizer.T("action.stop"), dispatcher, panel.Toggle,
            () => sounds.Stop(StopReason.Notification, clock.Now), log);
        _notifier.Start();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _notifier?.Dispose();
        var notifications = new NotificationScheduler(new NotificationPlanner(localizer, timeFormatter, calendar), coordinator, _notifier, log);
        if (Environment.GetCommandLineArgs().Contains("--test-notification"))
        {
            // Shows one sample notification at start, to check how notifications look.
            _notifier.Show(new PlannedNotification("prayer.test", localizer.T("notify.soon.title", localizer.T("prayer.asr"), 25),
                localizer.T("notify.at", timeFormatter.ShortTime(clock.Now.AddMinutes(25))), null));
        }

        if (Environment.GetCommandLineArgs().Contains("--test-sound"))
        {
            // Plays the pre-adhan jingle after a moment, once the files had time to download, to check the volume.
            // Kept in a field: a timer that nothing references is collected before it fires.
            var test = _testTimer = dispatcher.CreateTimer();
            test.Interval = TimeSpan.FromSeconds(10);
            test.IsRepeating = false;
            test.Tick += (_, _) => _ = sounds.PlayAsync(new PlannedSound(Core.Domain.Prayer.Asr, SoundKind.PreAdhan,
                sounds.Audio.File(SoundCategory.PreAdhanJingle), sounds.Audio.Volume(SoundCategory.PreAdhanJingle)), clock.Now);
            test.Start();
        }

        if (Environment.GetCommandLineArgs().Contains("--test-curtain"))
        {
            // Closes the curtain for 15 seconds at start, to see what it looks like.
            PreviewCurtain();
        }

        var renderer = new LabelRenderer(presenter, signal, coordinator, status, [_tray]);
        _ticker = new SecondTicker(clock, DispatcherQueue.GetForCurrentThread(), [coordinator, renderer, panel, notifications, sounds, curtain]);

        _ticker.Start();
        homeAssistant.Start();
        // Someone already signed in (from a version without setup) does not need it; it stays in the settings.
        if (homeAssistant.IsConfigured && !preferences.SetupDone)
        {
            preferences.SetupDone = true;
        }
        if (!preferences.SetupDone || Environment.GetCommandLineArgs().Contains("--setup"))
        {
            ShowSetup();
        }
    }

    private void ShowConnectWindow(HomeAssistantConnection connection, ILocalizer localizer, StatusText status)
    {
        if (_connectWindow is null)
        {
            _connectWindow = new ConnectWindow(connection, _discovery!, localizer, status);
            _connectWindow.Closed += (_, _) => _connectWindow = null;
        }
        _connectWindow.ShowCentered();
    }
}
