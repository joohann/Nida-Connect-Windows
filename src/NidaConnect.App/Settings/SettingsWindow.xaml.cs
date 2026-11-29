using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.AppNotifications;
using NidaConnect.App.Common;
using NidaConnect.App.Interop;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Labels;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;
using Windows.Graphics;

namespace NidaConnect.App.Settings;

/// <summary>
/// The settings, laid out like Windows 11 Settings and grouped like the macOS app: alerts, sound and notifications,
/// prayer times, Home Assistant and general. Every change applies at once and is saved.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private static readonly PlaybackMode[] Modes = [PlaybackMode.Away, PlaybackMode.Always, PlaybackMode.Home, PlaybackMode.Off];

    private readonly IPreferencesStore _preferences;
    private readonly PrayerCoordinator _state;
    private readonly HomeAssistantConnection _homeAssistant;
    private readonly ILocalizer _l;
    private TextBlock? _colorHelp;
    private TextBlock? _homeAssistantStatus;
    private TextBlock? _playbackHelp;
    private TextBlock? _notifyPre1;
    private TextBlock? _notifyPre2;
    private StackPanel? _standalone;
    private StackPanel? _standaloneSounds;
    private ComboBox? _mode;
    private ToggleSwitch? _playSounds;
    private Button? _test;
    private Button? _openLocation;
    private TextBlock? _locationStatus;
    private StatusText? _status;
    private TextBlock? _sourceHelp;

    internal SettingsWindow(AppConfig config, ILocalizer l, IPreferencesStore preferences, PrayerCoordinator state,
        HomeAssistantConnection homeAssistant, StatusText status, SoundService sounds, StandaloneSoundLibrary library, PrayerSignalTracker signal,
        IClock clock, StartupRegistration startup, Action openHomeAssistant, Action previewCurtain, Action runSetup,
        Action<bool> automaticUpdates, Action checkForUpdates)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(l);
        _preferences = preferences;
        _state = state;
        _homeAssistant = homeAssistant;
        _l = l;
        InitializeComponent();
        WindowIcon.Apply(this);
        Title = l.T("settings.title");
        Sections.FlowDirection = l.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();

        var s = preferences.Settings;
        Sections.Children.Add(new TextBlock { Text = l.T("settings.title"), Style = (Style)Application.Current.Resources["TitleTextBlockStyle"] });

        // Alerts
        Sections.Children.Add(SettingsCard.Header(l.T("settings.alerts")));
        Sections.Children.Add(SettingsCard.Create("", l.T("alert.color"), null,
            SettingsCard.Switch(s.ColorPreAdhan, on => Update(x => x with { ColorPreAdhan = on })), out var colorHelp));
        _colorHelp = colorHelp;
        var minutes = new ComboBox();
        foreach (var m in AppSettings.PrayerSignalChoices)
        {
            minutes.Items.Add(l.T("settings.minutes", m));
        }
        minutes.SelectedIndex = Math.Max(0, AppSettings.PrayerSignalChoices.ToList().IndexOf(s.PrayerSignalMinutes));
        minutes.SelectionChanged += (_, _) => Update(x => x with { PrayerSignalMinutes = AppSettings.PrayerSignalChoices[minutes.SelectedIndex] });
        var preview = new Button { Content = l.T("action.test") };
        preview.Click += (_, _) => signal.Preview(clock.Now, TimeSpan.FromSeconds(10));
        var signalControls = SettingsCard.Row(minutes, preview,
            SettingsCard.Switch(s.PrayerSignal, on => Update(x => x with { PrayerSignal = on })));
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.prayerSignal"), l.T("alert.signal.body"), signalControls));

        var curtainTest = new Button { Content = l.T("action.test") };
        curtainTest.Click += (_, _) => previewCurtain();
        var curtainControls = SettingsCard.Row(curtainTest,
            SettingsCard.Switch(s.PrayerCurtain, on => Update(x => x with { PrayerCurtain = on })));
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.prayerCurtain"), l.T("settings.prayerCurtainHelp"), curtainControls));

        // Sound and notifications
        Sections.Children.Add(SettingsCard.Header(l.T("settings.soundAndNotifications")));
        var denied = AppNotificationManager.IsSupported() && AppNotificationManager.Default.Setting != AppNotificationSetting.Enabled;
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.notifyPreAdhan1"), null,
            SettingsCard.Switch(s.NotifyPreAdhan1, on => Update(x => x with { NotifyPreAdhan1 = on })), out _notifyPre1));
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.notifyPreAdhan2"), null,
            SettingsCard.Switch(s.NotifyPreAdhan2, on => Update(x => x with { NotifyPreAdhan2 = on })), out _notifyPre2));
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.notifyAtPrayer"),
            denied ? l.T("settings.notificationsDenied") : null,
            SettingsCard.Switch(s.NotifyAtPrayer, on => Update(x => x with { NotifyAtPrayer = on }))));

        var mode = new ComboBox();
        foreach (var m in Modes)
        {
            mode.Items.Add(l.T($"playback.{Id(m)}.title"));
        }
        mode.SelectedIndex = Array.IndexOf(Modes, s.Playback);
        mode.SelectionChanged += (_, _) =>
        {
            Update(x => x with { Playback = Modes[mode.SelectedIndex] });
            Refresh();
        };
        _mode = mode;
        var test = _test = new Button { Content = l.T("action.test") };
        test.Click += (_, _) => _ = sounds.PlayAsync(new PlannedSound(Prayer.Asr, SoundKind.PreAdhan,
            sounds.Audio.File(SoundCategory.PreAdhanJingle), sounds.Audio.Volume(SoundCategory.PreAdhanJingle)), clock.Now);
        // Without Home Assistant there is no home or away to follow: playing is simply on or off, like on the Mac.
        _playSounds = SettingsCard.Switch(library.PlaySounds, library.SetPlaySounds);
        var playbackControls = SettingsCard.Row(test, mode, _playSounds);
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.playback"), null, playbackControls, out _playbackHelp));
        var soundPreview = new SoundPreview(sounds, clock);
        _standaloneSounds = new StackPanel();
        Sections.Children.Add(_standaloneSounds);
        void ShowSounds()
        {
            _standaloneSounds.Children.Clear();
            foreach (var card in StandaloneCards.Sounds(l, library, soundPreview))
            {
                _standaloneSounds.Children.Add(card);
            }
        }
        ShowSounds();
        library.Changed += ShowSounds;
        Closed += (_, _) => library.Changed -= ShowSounds;
        _ = library.LoadAsync();
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.pauseMedia"), l.T("settings.pauseMediaHelp"),
            SettingsCard.Switch(s.PauseMedia, on => Update(x => x with { PauseMedia = on }))));

        // Prayer times
        Sections.Children.Add(SettingsCard.Header(l.T("settings.prayerTimes")));
        var source = new ComboBox();
        source.Items.Add(l.T("source.homeAssistant"));
        source.Items.Add(l.T("source.standalone"));
        source.SelectedIndex = s.Source == PrayerSource.Standalone ? 1 : 0;
        source.SelectionChanged += (_, _) =>
        {
            Update(x => x with { Source = source.SelectedIndex == 1 ? PrayerSource.Standalone : PrayerSource.HomeAssistant });
            Refresh();
        };
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.source"), null, source, out var sourceHelp));
        _sourceHelp = sourceHelp;

        _standalone = new StackPanel();
        _standalone.Children.Add(StandaloneCards.Method(l, preferences, () => state.Refresh(clock.Now)));
        // Whether the location is allowed, with a way to the Windows setting when it is not; like the setup's place step.
        _openLocation = new Button { Content = l.T("action.openLocationSettings") };
        _openLocation.Click += async (_, _) => await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-location"));
        _standalone.Children.Add(SettingsCard.Create("\uE707", l.T("settings.location"), null, _openLocation, out _locationStatus));
        var locationTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        locationTimer.Tick += (_, _) => RefreshLocation();
        locationTimer.Start();
        Closed += (_, _) => locationTimer.Stop();
        // Without Home Assistant there is no Nida to take the pre-adhan from: it is set here.
        foreach (var card in StandaloneCards.PreAdhan(l, preferences, Refresh))
        {
            _standalone.Children.Add(card);
        }
        Sections.Children.Add(_standalone);

        // Home Assistant
        Sections.Children.Add(SettingsCard.Header(l.T("settings.homeAssistant")));
        var open = new Button { Content = l.T("action.open") };
        open.Click += (_, _) => openHomeAssistant();
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.homeAssistant"), null, open, out _homeAssistantStatus));
        _status = status;

        // General
        Sections.Children.Add(SettingsCard.Header(l.T("settings.general")));
        Sections.Children.Add(SettingsCard.Create("", l.T("settings.launchAtLogin"), null,
            SettingsCard.Switch(startup.IsEnabled, startup.Set)));
        var checkNow = new Button { Content = l.T("action.checkNow"), IsEnabled = config.UpdatesEnabled };
        checkNow.Click += (_, _) => checkForUpdates();
        var updateControls = SettingsCard.Row(checkNow, SettingsCard.Switch(s.CheckForUpdates, on =>
        {
            Update(x => x with { CheckForUpdates = on });
            automaticUpdates(on);
        }));
        Sections.Children.Add(SettingsCard.Create("\uE895", l.T("settings.checkForUpdates"), null, updateControls));
        var setup = new Button { Content = l.T("action.open") };
        setup.Click += (_, _) => runSetup();
        Sections.Children.Add(SettingsCard.Create("\uE82F", l.T("settings.runSetup"), null, setup));
        // Quitting lives in the settings, as on the Mac; the panel stays for the prayers.
        var quit = new Button { Content = l.T("action.quit", config.AppName) };
        quit.Click += (_, _) => Application.Current.Exit();
        Sections.Children.Add(SettingsCard.Create("\uE7E8", l.T("action.quit", config.AppName), null, quit));
        Sections.Children.Add(new TextBlock
        {
            Text = $"{config.AppName} · {l.T("settings.version", config.Version)}",
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Margin = new Thickness(2, 12, 0, 0),
        });

        homeAssistant.Changed += Refresh;
        Closed += (_, _) => homeAssistant.Changed -= Refresh;
        Refresh();
    }

    /// <summary>Shows the window centred on the screen.</summary>
    public void ShowCentered()
    {
        Activate();
        var scale = NativeMethods.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new SizeInt32((int)(620 * scale), (int)(760 * scale)));
        var work = DisplayArea.Primary.WorkArea;
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(work.X + (work.Width - size.Width) / 2, work.Y + (work.Height - size.Height) / 2));
    }

    private void Update(Func<AppSettings, AppSettings> change) => _preferences.Settings = change(_preferences.Settings);

    /// <summary>Texts that follow Nida and the connection: the pre-adhan minutes, the playback help, the status.</summary>
    private void Refresh()
    {
        var preAdhan = _state.PreAdhan;
        var settings = _preferences.Settings;
        var standalone = settings.Source == PrayerSource.Standalone;
        var off = _l.T(standalone ? "state.off" : "settings.offInNida");
        Set(_colorHelp, _l.T(standalone ? "settings.colorPreAdhanHelpStandalone" : "settings.colorPreAdhanHelp",
            preAdhan.FirstMinutes, preAdhan.SecondMinutes));
        Set(_notifyPre1, preAdhan.FirstMinutes > 0 ? _l.T("settings.minutes", preAdhan.FirstMinutes) : off);
        Set(_notifyPre2, preAdhan.SecondEnabled ? _l.T("settings.minutes", preAdhan.SecondMinutes) : off);
        Set(_playbackHelp, standalone ? string.Empty : _l.T($"playback.{Id(settings.Playback)}.body"));
        Set(_sourceHelp, _l.T(settings.Source == PrayerSource.Standalone ? "source.standalone.body" : "source.homeAssistant.body"));
        Set(_homeAssistantStatus, _homeAssistant.IsConfigured && _status is not null
            ? $"{_status.Connection(_homeAssistant.State)} · {_homeAssistant.Server?.Display}"
            : _l.T("connection.notConfigured"));
        RefreshLocation();
        if (_standalone is not null)
        {
            _standalone.Visibility = settings.Source == PrayerSource.Standalone ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_standaloneSounds is not null && _mode is not null && _playSounds is not null)
        {
            _standaloneSounds.Visibility = standalone ? Visibility.Visible : Visibility.Collapsed;
            _mode.Visibility = standalone ? Visibility.Collapsed : Visibility.Visible;
            _playSounds.Visibility = standalone ? Visibility.Visible : Visibility.Collapsed;
            // Without Home Assistant each sound has its own play button.
            if (_test is not null)
            {
                _test.Visibility = standalone ? Visibility.Collapsed : Visibility.Visible;
            }
        }
    }

    /// <summary>The location card follows the times arriving and the Windows location setting.</summary>
    private void RefreshLocation()
    {
        if (_status is null || _openLocation is null)
        {
            return;
        }
        Set(_locationStatus, _status.Current());
        _openLocation.Visibility = _state.Status is StandaloneStatus.LocationDenied or StandaloneStatus.NoLocation
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static void Set(TextBlock? block, string text)
    {
        if (block is null)
        {
            return;
        }
        block.Text = text;
        block.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string Id(PlaybackMode mode) => mode.ToString().ToLowerInvariant();
}
