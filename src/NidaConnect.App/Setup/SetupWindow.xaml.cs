using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using NidaConnect.App.Common;
using NidaConnect.App.Interop;
using NidaConnect.App.Settings;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Prayers;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;
using Windows.Graphics;
using Windows.System;

namespace NidaConnect.App.Setup;

/// <summary>
/// The first-start setup, step by step like the macOS app: welcome, where the times come from, connecting (or the
/// place), alerts, sound and done. The macOS menu bar style step is left out: on Windows only the icon shows.
/// Closing it counts as finished; it can be run again from the settings.
/// </summary>
public sealed partial class SetupWindow : Window
{
    private enum Step
    {
        Welcome,
        Source,
        Connect,
        PreAdhan,
        Alerts,
        Sound,
        Done,
    }

    private static readonly PlaybackMode[] Modes = [PlaybackMode.Away, PlaybackMode.Always, PlaybackMode.Home, PlaybackMode.Off];

    private readonly AppConfig _config;
    private readonly ILocalizer _l;
    private readonly IPreferencesStore _preferences;
    private readonly PrayerCoordinator _state;
    private readonly HomeAssistantConnection _homeAssistant;
    private readonly StatusText _status;
    private readonly PrayerClock _prayerClock;
    private readonly TimeFormatter _time;
    private readonly IClock _clock;
    private readonly StartupRegistration _startup;
    private readonly Action _openHomeAssistant;
    private readonly StandaloneSoundLibrary _library;
    private readonly SoundPreview _preview;
    private readonly string _iconPath;
    private Step _step = Step.Welcome;
    private bool _launchAtLogin = true;
    private TextBlock? _connectStatus;
    private Button? _openLocation;
    private StackPanel? _times;
    private PrayerDay? _shownDay;
    private StackPanel? _voice;
    private readonly DispatcherTimer _placeTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    internal SetupWindow(AppConfig config, ILocalizer l, IPreferencesStore preferences, PrayerCoordinator state,
        HomeAssistantConnection homeAssistant, StatusText status, PrayerClock prayerClock, TimeFormatter time, IClock clock,
        StartupRegistration startup, Action openHomeAssistant, StandaloneSoundLibrary library, SoundPreview preview, string iconPath)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(l);
        _config = config;
        _l = l;
        _preferences = preferences;
        _state = state;
        _homeAssistant = homeAssistant;
        _status = status;
        _prayerClock = prayerClock;
        _time = time;
        _clock = clock;
        _startup = startup;
        _openHomeAssistant = openHomeAssistant;
        _library = library;
        _preview = preview;
        _iconPath = iconPath;
        InitializeComponent();
        WindowIcon.Apply(this);
        Title = l.T("setup.windowTitle", config.AppName);
        Root.FlowDirection = l.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        BackButton.Content = l.T("setup.back");
        LaterButton.Content = l.T("setup.later");
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        homeAssistant.Changed += RefreshConnect;
        library.Changed += ShowVoice;
        // The times and the location arrive in the background: follow them while the place step shows.
        _placeTimer.Tick += (_, _) => RefreshPlace();
        _placeTimer.Start();
        Closed += (_, _) =>
        {
            _placeTimer.Stop();
            homeAssistant.Changed -= RefreshConnect;
            library.Changed -= ShowVoice;
            preferences.SetupDone = true;
        };
        Show();
    }

    public void ShowCentered()
    {
        Activate();
        var scale = NativeMethods.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.ResizeClient(new SizeInt32((int)(540 * scale), (int)(600 * scale)));
        var work = DisplayArea.Primary.WorkArea;
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(work.X + (work.Width - size.Width) / 2, work.Y + (work.Height - size.Height) / 2));
    }

    private bool UsesHomeAssistant => _preferences.Settings.Source == PrayerSource.HomeAssistant;

    /// <summary>
    /// The steps for the chosen source: without Home Assistant the pre-adhan minutes are set here, since there is no
    /// Nida to take them from, and the sound step chooses the adhan's voice from the Nida library.
    /// </summary>
    private Step[] Steps => UsesHomeAssistant
        ? [Step.Welcome, Step.Source, Step.Connect, Step.Alerts, Step.Sound, Step.Done]
        : [Step.Welcome, Step.Source, Step.Connect, Step.PreAdhan, Step.Alerts, Step.Sound, Step.Done];

    private void Show()
    {
        Page.Children.Clear();
        _connectStatus = null;
        _openLocation = null;
        _times = null;
        _shownDay = null;
        _voice = null;
        switch (_step)
        {
            case Step.Welcome:
                Page.Children.Add(new Image { Source = new BitmapImage(new Uri(_iconPath)), Width = 72, Height = 72 });
                Heading(_l.T("setup.welcome.title", _config.AppName), _l.T("setup.welcome.body"));
                break;
            case Step.Source:
                Heading(_l.T("setup.source.title"), _l.T("setup.source.body"));
                Page.Children.Add(Choices(
                    [(_l.T("source.homeAssistant"), _l.T("source.homeAssistant.body")), (_l.T("source.standalone"), _l.T("source.standalone.body"))],
                    UsesHomeAssistant ? 0 : 1,
                    i => Update(x => x with { Source = i == 0 ? PrayerSource.HomeAssistant : PrayerSource.Standalone })));
                break;
            case Step.Connect when UsesHomeAssistant:
                Heading(_l.T("setup.connect.title"), _l.T("setup.connect.body"));
                var signIn = new Button { Content = _l.T("action.loginWithHA"), Style = (Style)Application.Current.Resources["AccentButtonStyle"], HorizontalAlignment = HorizontalAlignment.Center };
                signIn.Click += (_, _) => _openHomeAssistant();
                Page.Children.Add(signIn);
                _connectStatus = Caption(string.Empty);
                Page.Children.Add(_connectStatus);
                RefreshConnect();
                break;
            case Step.Connect:
                // Like the Mac: the place and the method, and here also today's times, so the choice shows at once.
                Heading(_l.T("setup.place.title"), _l.T("setup.place.body"));
                _openLocation = new Button { Content = _l.T("action.openLocationSettings") };
                _openLocation.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-location"));
                Page.Children.Add(SettingsCard.Create("\uE707", _l.T("settings.location"), null, _openLocation, out var location));
                _connectStatus = location;
                Page.Children.Add(StandaloneCards.Method(_l, _preferences, () => _state.Refresh(_clock.Now)));
                _times = new StackPanel { Spacing = 2, Margin = new Thickness(0, 6, 0, 0) };
                Page.Children.Add(SettingsCard.Below("\uE823", _l.T("setup.place.today"), _times));
                RefreshPlace();
                break;
            case Step.PreAdhan:
                Heading(_l.T("setup.preAdhan.title"), _l.T("setup.preAdhan.body"));
                foreach (var card in StandaloneCards.PreAdhan(_l, _preferences))
                {
                    Page.Children.Add(card);
                }
                break;
            case Step.Alerts:
                Heading(_l.T("setup.alerts.title"), _l.T("setup.alerts.body"));
                var s = _preferences.Settings;
                Page.Children.Add(SettingsCard.Create("", _l.T("alert.notifications"), _l.T("alert.notifications.body"),
                    SettingsCard.Switch(s.NotifyPreAdhan1 || s.NotifyPreAdhan2 || s.NotifyAtPrayer,
                        on => Update(x => x with { NotifyPreAdhan1 = on, NotifyPreAdhan2 = on, NotifyAtPrayer = on }))));
                Page.Children.Add(SettingsCard.Create("", _l.T("alert.color"), _l.T("alert.color.body"),
                    SettingsCard.Switch(s.ColorPreAdhan, on => Update(x => x with { ColorPreAdhan = on }))));
                Page.Children.Add(SettingsCard.Create("", _l.T("alert.signal"), _l.T("alert.signal.body"),
                    SettingsCard.Switch(s.PrayerSignal, on => Update(x => x with { PrayerSignal = on }))));
                Page.Children.Add(SettingsCard.Create("", _l.T("alert.curtain"), _l.T("alert.curtain.body"),
                    SettingsCard.Switch(s.PrayerCurtain, on => Update(x => x with { PrayerCurtain = on }))));
                break;
            case Step.Sound when !UsesHomeAssistant:
                Heading(_l.T("setup.sound.title"), _l.T("setup.sound.body"));
                Page.Children.Add(Choices(
                    [(_l.T("sound.yes"), _l.T("sound.yes.body")), (_l.T("sound.no"), _l.T("sound.no.body"))],
                    _library.PlaySounds ? 0 : 1,
                    i => _library.SetPlaySounds(i == 0)));
                _voice = new StackPanel();
                Page.Children.Add(_voice);
                ShowVoice();
                _ = _library.LoadAsync();
                break;
            case Step.Sound:
                Heading(_l.T("setup.sound.title"), _l.T("setup.sound.bodyHA"));
                Page.Children.Add(Choices(
                    [.. Modes.Select(m => (_l.T($"playback.{Id(m)}.title"), _l.T($"playback.{Id(m)}.body")))],
                    Array.IndexOf(Modes, _preferences.Settings.Playback),
                    i => Update(x => x with { Playback = Modes[i] })));
                break;
            case Step.Done:
                Heading(_l.T("setup.done.title"), null);
                if (_prayerClock.Upcoming(_state.Day, _state.PreAdhan, _clock.Now) is { } next)
                {
                    var countdown = CountdownFormatter.Label(next.Remaining(_clock.Now), showSeconds: false);
                    Page.Children.Add(Centered(_l.T("setup.done.next", _l.T(next.Prayer.LocalizationKey()), _time.ShortTime(next.Time), countdown), 18));
                }
                Page.Children.Add(Caption(_l.T("setup.done.body")));
                Page.Children.Add(SettingsCard.Create("", _l.T("settings.launchAtLogin"), null,
                    SettingsCard.Switch(_launchAtLogin, on => _launchAtLogin = on)));
                break;
        }

        var steps = Steps;
        var index = Array.IndexOf(steps, _step);
        BackButton.Visibility = index > 0 ? Visibility.Visible : Visibility.Collapsed;
        LaterButton.Visibility = _step is Step.Connect or Step.PreAdhan or Step.Alerts or Step.Sound ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Content = _l.T(_step switch { Step.Welcome => "setup.start", Step.Done => "setup.finish", _ => "setup.next" });
        Dots.Children.Clear();
        for (var i = 0; i < steps.Length; i++)
        {
            Dots.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = (Brush)Application.Current.Resources[i == index ? "AccentFillColorDefaultBrush" : "ControlStrongFillColorDisabledBrush"],
            });
        }
    }

    private void RefreshConnect()
    {
        if (_connectStatus is not null && _step == Step.Connect && UsesHomeAssistant)
        {
            _connectStatus.Text = _homeAssistant.IsConfigured
                ? $"{_status.Connection(_homeAssistant.State)} · {_homeAssistant.Server?.Display}"
                : _l.T("connection.notConfigured");
        }
    }

    /// <summary>The adhan's voice from the library, shown again once the library has loaded.</summary>
    private void ShowVoice()
    {
        if (_voice is null)
        {
            return;
        }
        _voice.Children.Clear();
        _voice.Children.Add(StandaloneCards.Voice(_l, _library, _preview));
        if (_library.CatalogFailed)
        {
            _voice.Children.Add(Caption(_l.T("library.failed")));
        }
    }

    /// <summary>The place step without Home Assistant: whether the location is allowed, and today's times.</summary>
    private void RefreshPlace()
    {
        if (_step != Step.Connect || UsesHomeAssistant || _connectStatus is null || _openLocation is null || _times is null)
        {
            return;
        }
        var status = _state.Status;
        _connectStatus.Text = _status.Current();
        _connectStatus.Visibility = Visibility.Visible;
        _openLocation.Visibility = status is StandaloneStatus.LocationDenied or StandaloneStatus.NoLocation
            ? Visibility.Visible
            : Visibility.Collapsed;

        var day = status == StandaloneStatus.Ready ? _state.Day : PrayerDay.Empty;
        if (day.Equals(_shownDay))
        {
            return;
        }
        _shownDay = day;
        _times.Children.Clear();
        if (!day.IsComplete)
        {
            _times.Children.Add(new TextBlock
            {
                Text = _l.T("times.fetching"),
                Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
            return;
        }
        foreach (var (prayer, time) in day.Ordered())
        {
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(new TextBlock { Text = _l.T(prayer.LocalizationKey()) });
            var at = new TextBlock { Text = _time.ShortTime(time) };
            Grid.SetColumn(at, 1);
            line.Children.Add(at);
            _times.Children.Add(line);
        }
    }

    private void Heading(string title, string? body)
    {
        Page.Children.Add(new TextBlock
        {
            Text = title,
            Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        if (body is not null)
        {
            Page.Children.Add(Caption(body));
        }
    }

    private static TextBlock Caption(string text) => new()
    {
        Text = text,
        TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        Margin = new Thickness(0, 0, 0, 8),
    };

    private static TextBlock Centered(string text, double size) => new()
    {
        Text = text,
        FontSize = size,
        TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>A list in the Windows 11 style with a title and a line of explanation per choice.</summary>
    private static ListView Choices(IReadOnlyList<(string Title, string Body)> items, int selected, Action<int> chosen)
    {
        var list = new ListView { SelectionMode = ListViewSelectionMode.Single };
        foreach (var (title, body) in items)
        {
            var texts = new StackPanel { Padding = new Thickness(0, 8, 0, 8) };
            texts.Children.Add(new TextBlock { Text = title });
            texts.Children.Add(new TextBlock
            {
                Text = body,
                TextWrapping = TextWrapping.Wrap,
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
            list.Items.Add(new ListViewItem { Content = texts });
        }
        list.SelectedIndex = selected;
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                chosen(list.SelectedIndex);
            }
        };
        return list;
    }

    private void Update(Func<AppSettings, AppSettings> change) => _preferences.Settings = change(_preferences.Settings);

    private void Go(int delta)
    {
        var steps = Steps;
        var index = Array.IndexOf(steps, _step) + delta;
        if (index >= steps.Length)
        {
            _startup.Set(_launchAtLogin);
            Close();
            return;
        }
        _step = steps[Math.Max(0, index)];
        Show();
    }

    private void OnBack(object sender, RoutedEventArgs e) => Go(-1);

    private void OnLater(object sender, RoutedEventArgs e) => Go(1);

    private void OnNext(object sender, RoutedEventArgs e) => Go(1);

    private static string Id(PlaybackMode mode) => mode.ToString().ToLowerInvariant();
}
