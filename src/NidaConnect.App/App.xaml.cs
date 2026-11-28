using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using NidaConnect.App.Common;
using NidaConnect.App.Label;
using NidaConnect.App.Location;
using NidaConnect.App.Panel;
using NidaConnect.App.Time;
using NidaConnect.App.Tray;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Labels;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Panel;
using NidaConnect.Core.Prayers;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;
using NidaConnect.Infrastructure.Aladhan;
using NidaConnect.Infrastructure.Diagnostics;
using NidaConnect.Infrastructure.Preferences;

namespace NidaConnect.App;

/// <summary>Composition root: builds the services once and wires them to the windows.</summary>
public partial class App : Application
{
    /// <summary>One client for the whole run, as HttpClient is meant to be used.</summary>
    private static readonly HttpClient Http = new();

    private CountdownLabelWindow? _label;
    private PanelWindow? _panel;
    private TrayIconView? _tray;
    private SecondTicker? _ticker;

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

        var standalone = new StandaloneDayService(new AladhanHttpClient(Http, config.Away.AladhanUrl),
            new WindowsLocationProvider(), preferences, calendar, clock.Now, log);
        var coordinator = new PrayerCoordinator(preferences, standalone, log);

        var status = new StatusText(coordinator, preferences, localizer);

        _panel = new PanelWindow(config, localizer);
        var panel = new PanelController(panelPresenter, coordinator, signal, status, clock, _panel);
        _label = new CountdownLabelWindow(config, localizer);
        _label.Clicked += panel.Toggle;
        _tray = new TrayIconView(config.AppName, panel.Toggle);

        var renderer = new LabelRenderer(presenter, signal, coordinator, status, [_label, _tray]);
        _ticker = new SecondTicker(clock, DispatcherQueue.GetForCurrentThread(), [coordinator, renderer, panel]);

        // The label shows itself without taking focus once its first state is drawn.
        _ticker.Start();
    }
}
