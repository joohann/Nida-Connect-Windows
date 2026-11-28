using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NidaConnect.App.Common;
using NidaConnect.App.Interop;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Localization;
using Windows.Foundation;
using Windows.Graphics;

namespace NidaConnect.App.HomeAssistant;

/// <summary>
/// Connects to Home Assistant: an address, then signing in on Home Assistant's own login page in the browser,
/// or a long-lived access token. Shows the connection state and lets the user sign out.
/// </summary>
public sealed partial class ConnectWindow : Window
{
    private readonly HomeAssistantConnection _connection;
    private readonly ILocalizer _l;
    private readonly StatusText _status;
    private readonly IServerDiscovery _discovery;
    private CancellationTokenSource? _signIn;
    private string? _error;

    /// <summary>True while the user changes a working connection; the form shows again.</summary>
    private bool _editing;

    /// <summary>The user chose to type an address.</summary>
    private bool _manual;

    /// <summary>Discovery had a few seconds; without results the address field shows by itself.</summary>
    private bool _searchedLongEnough;

    private static readonly TimeSpan SearchGrace = TimeSpan.FromSeconds(3);

    internal ConnectWindow(HomeAssistantConnection connection, IServerDiscovery discovery, ILocalizer l, StatusText status)
    {
        _connection = connection;
        _discovery = discovery;
        _l = l;
        _status = status;
        InitializeComponent();
        WindowIcon.Apply(this);
        Title = l.T("settings.homeAssistant");
        Heading.Text = l.T("settings.homeAssistant");
        FoundHeader.Text = l.T("settings.discovered");
        Searching.Text = l.T("settings.searching");
        Address.Header = l.T("settings.server");
        ManualLink.Content = l.T("settings.manualAddress");
        Address.PlaceholderText = l.T("settings.serverPlaceholder");
        Address.Text = connection.Server?.ToString() ?? string.Empty;
        TokenToggle.Content = l.T("settings.useToken");
        Token.PlaceholderText = l.T("settings.tokenPlaceholder");
        TokenHelp.Text = l.T("settings.tokenHelp");
        TokenButton.Content = l.T("action.connect");
        ForgetButton.Content = l.T("action.forget");
        ChangeButton.Content = l.T("action.change");
        DoneButton.Content = l.T("action.done");
        Root.FlowDirection = l.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        connection.Changed += Refresh;
        discovery.Changed += ShowFound;
        Closed += (_, _) =>
        {
            connection.Changed -= Refresh;
            discovery.Changed -= ShowFound;
            discovery.StopSearching();
            _signIn?.Cancel();
        };
        discovery.StartSearching();
        var grace = DispatcherQueue.CreateTimer();
        grace.Interval = SearchGrace;
        grace.IsRepeating = false;
        grace.Tick += (_, _) =>
        {
            _searchedLongEnough = true;
            ShowFound();
        };
        grace.Start();
        ShowFound();
    }

    /// <summary>Shows the window centred on the screen, sized to its content.</summary>
    public void ShowCentered()
    {
        Activate();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
        Root.Measure(new Size(Root.Width, double.PositiveInfinity));
        AppWindow.ResizeClient(new SizeInt32((int)Math.Ceiling(Root.Width * scale), (int)Math.Ceiling(Root.DesiredSize.Height * scale)));
        var work = DisplayArea.Primary.WorkArea;
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(work.X + (work.Width - size.Width) / 2, work.Y + (work.Height - size.Height) / 2));
    }

    private void Refresh()
    {
        var busy = _signIn is not null;
        var signedIn = _connection.IsConfigured;
        var state = _connection.State;
        var showForm = !signedIn || _editing || busy || state == ConnectionState.AuthFailed;

        // A clear status at the top while signed in: green when connected, otherwise what is wrong.
        StatusBar.IsOpen = signedIn;
        if (signedIn)
        {
            StatusBar.Severity = state switch
            {
                ConnectionState.Connected => InfoBarSeverity.Success,
                ConnectionState.Connecting => InfoBarSeverity.Informational,
                ConnectionState.AuthFailed or ConnectionState.NidaNotFound => InfoBarSeverity.Error,
                _ => InfoBarSeverity.Warning,
            };
            StatusBar.Title = _status.Connection(state);
            StatusBar.Message = _connection.SignedInWith switch
            {
                SignInMethod.LoginPage => $"{_l.T("settings.signedInLogin")} · {_connection.Server?.Display}",
                _ => $"{_l.T("settings.signedInToken")} · {_connection.Server?.Display}",
            };
        }

        Form.Visibility = showForm ? Visibility.Visible : Visibility.Collapsed;
        ChangeButton.Visibility = signedIn && !showForm ? Visibility.Visible : Visibility.Collapsed;
        ForgetButton.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
        LoginButton.Content = _l.T(busy ? "action.cancel" : "action.loginWithHA");
        Address.IsEnabled = TokenButton.IsEnabled = !busy;

        Message.Text = busy ? _l.T("login.waiting") : _error ?? (showForm ? Insecure() : string.Empty);
        Message.Visibility = Message.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        FitHeight();
    }

    /// <summary>Keeps the window as tall as its content when parts show or hide.</summary>
    private void FitHeight()
    {
        if (!AppWindow.IsVisible)
        {
            return;
        }
        var scale = NativeMethods.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        Root.Measure(new Size(Root.Width, double.PositiveInfinity));
        AppWindow.ResizeClient(new SizeInt32((int)Math.Ceiling(Root.Width * scale), (int)Math.Ceiling(Root.DesiredSize.Height * scale)));
    }

    private void OnChange(object sender, RoutedEventArgs e)
    {
        _editing = true;
        Refresh();
    }

    /// <summary>
    /// Home Assistants on the network, to pick from. The address field only shows when nothing is found, when the
    /// saved address is not among them, or when the user asks for it.
    /// </summary>
    private void ShowFound()
    {
        var servers = _discovery.Servers;
        if (Address.Text.Length == 0 && servers.Count > 0)
        {
            Address.Text = servers[0].Address;
        }
        var known = servers.Any(s => SameAddress(s.Address, Address.Text));
        var showAddress = _manual || (servers.Count == 0 && _searchedLongEnough) || (Address.Text.Length > 0 && !known && servers.Count > 0);

        // A list in the Windows 11 style: the chosen server gets a light background and an accent bar.
        var list = new ListView { SelectionMode = ListViewSelectionMode.Single, Padding = new Thickness(0), Margin = new Thickness(-4, 0, -4, 0) };
        foreach (var server in servers)
        {
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = server.Name });
            text.Children.Add(new TextBlock
            {
                Text = server.Version is { } v ? $"{server.Address} · {v}" : server.Address,
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Padding = new Thickness(0, 8, 0, 8) };
            label.Children.Add(HomeAssistantIcon.Create(32));
            label.Children.Add(text);
            list.Items.Add(new ListViewItem { Content = label, Tag = server });
        }
        list.SelectedIndex = servers.ToList().FindIndex(s => SameAddress(s.Address, Address.Text));
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is ListViewItem { Tag: DiscoveredServer chosen })
            {
                Address.Text = chosen.Address;
                _manual = false;
                ShowFound();
            }
        };
        Found.Children.Clear();
        Found.Children.Add(list);
        FoundHeader.Visibility = Found.Visibility = servers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Searching.Visibility = servers.Count == 0 && !_searchedLongEnough ? Visibility.Visible : Visibility.Collapsed;
        ManualLink.Visibility = servers.Count > 0 && !showAddress ? Visibility.Visible : Visibility.Collapsed;
        Address.Visibility = showAddress ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    private static bool SameAddress(string a, string b) => ServerAddress.Parse(a) is { } x && x == ServerAddress.Parse(b);

    private void OnManual(object sender, RoutedEventArgs e)
    {
        _manual = true;
        ShowFound();
        Address.Focus(FocusState.Programmatic);
    }

    /// <summary>A warning when an address outside the home network is not encrypted.</summary>
    private string Insecure() =>
        ServerAddress.Parse(Address.Text) is { IsEncrypted: false, IsLocal: false } ? _l.T("settings.insecure") : string.Empty;

    private void OnAddressChanged(object sender, TextChangedEventArgs e)
    {
        _error = null;
        Refresh();
    }

    private async void OnLogin(object sender, RoutedEventArgs e)
    {
        if (_signIn is { } running)
        {
            running.Cancel();
            return;
        }
        if (ServerAddress.Parse(Address.Text) is null)
        {
            _error = _l.T("settings.invalidServer");
            Refresh();
            return;
        }
        _error = null;
        using var signIn = new CancellationTokenSource();
        _signIn = signIn;
        Refresh();
        try
        {
            await _connection.SignInAsync(Address.Text, OpenBrowser, signIn.Token).ConfigureAwait(true);
            _editing = false;
        }
        catch (SignInException failure)
        {
            _error = failure.Error switch
            {
                SignInError.Rejected => _l.T("login.error.rejected"),
                SignInError.TimedOut => _l.T("login.error.timedOut"),
                SignInError.Denied => _l.T("login.error.denied"),
                SignInError.Unreachable => _l.T("login.error.unreachable"),
                _ => null,
            };
        }
        finally
        {
            _signIn = null;
        }
        Refresh();
        BringToFront();
    }

    /// <summary>
    /// Brings the window back in front of the browser. Windows does not let a background app take the focus,
    /// so the window is made topmost for a moment instead.
    /// </summary>
    private async void BringToFront()
    {
        if (AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            Activate();
            return;
        }
        presenter.IsAlwaysOnTop = true;
        Activate();
        await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(true);
        presenter.IsAlwaysOnTop = false;
    }

    private void OnTokenToggle(object sender, RoutedEventArgs e) =>
        TokenPanel.Visibility = TokenPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void OnSaveToken(object sender, RoutedEventArgs e)
    {
        if (ServerAddress.Parse(Address.Text) is null)
        {
            _error = _l.T("settings.invalidServer");
        }
        else if (!_connection.SaveToken(Address.Text, Token.Password))
        {
            _error = _l.T("settings.saveFailed");
        }
        else
        {
            _error = null;
            _editing = false;
            Token.Password = string.Empty;
            TokenPanel.Visibility = Visibility.Collapsed;
        }
        Refresh();
    }

    private void OnForget(object sender, RoutedEventArgs e)
    {
        _connection.SignOut();
        _error = null;
        _editing = false;
        Refresh();
    }

    private void OnDone(object sender, RoutedEventArgs e) => Close();

    private static void OpenBrowser(Uri uri) => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
}
