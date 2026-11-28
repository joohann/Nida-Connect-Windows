using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NidaConnect.App.Interop;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Panel;
using Windows.Foundation;
using Windows.Graphics;

namespace NidaConnect.App.Panel;

/// <summary>
/// The panel above the tray: the next prayer with its countdown, today's five times, the hijri date and
/// where the times come from. It closes when it loses focus, like the Windows flyouts.
/// </summary>
public sealed partial class PanelWindow : Window, IPanelView
{
    private const double Margin = 12;
    private static readonly TimeSpan ReopenGuard = TimeSpan.FromMilliseconds(400);

    private readonly nint _hwnd;
    private DateTimeOffset _closedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _openedAt = DateTimeOffset.MinValue;

    /// <summary>A moment for Windows to hand over the focus before the panel checks it.</summary>
    private static readonly TimeSpan FocusGrace = TimeSpan.FromSeconds(1);

    public PanelWindow(AppConfig config, ILocalizer l)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(l);
        InitializeComponent();
        Title = config.AppName;
        QuitButton.Content = l.T("action.quit", config.AppName);
        HomeAssistantButton.Content = l.T("settings.homeAssistant");
        StopButton.Content = l.T("action.stop");
        Root.FlowDirection = l.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        SystemBackdrop = new DesktopAcrylicBackdrop();

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            // A border without title bar gives the Windows 11 rounded corners and shadow.
            presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
        }
        Activated += OnActivated;
    }

    bool IPanelView.IsOpen => AppWindow.IsVisible;

    bool IPanelView.JustClosed => DateTimeOffset.Now - _closedAt < ReopenGuard;

    void IPanelView.Open(PanelState state, string status)
    {
        Render(state, status);
        FitAndPlace();
        Activate();
        // Opened from the tray, Windows lets the app take the focus; ask for it, so a click elsewhere closes the panel.
        NativeMethods.SetForegroundWindow(_hwnd);
        _openedAt = DateTimeOffset.Now;
    }

    void IPanelView.ShowPlaying(string? text)
    {
        PlayingText.Text = text ?? string.Empty;
        PlayingRow.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>The Stop button next to a playing sound was clicked.</summary>
    public event Action? StopRequested;

    private void OnStop(object sender, RoutedEventArgs e) => StopRequested?.Invoke();

    void IPanelView.CloseIfInactive()
    {
        if (AppWindow.IsVisible && DateTimeOffset.Now - _openedAt > FocusGrace && NativeMethods.GetForegroundWindow() != _hwnd)
        {
            HidePanel();
        }
    }

    public void Render(PanelState state, string status)
    {
        ArgumentNullException.ThrowIfNull(state);
        Heading.Text = state.Title;
        Countdown.Text = state.Countdown;
        Countdown.Visibility = Show(state.Countdown.Length > 0);
        Progress.Value = state.Progress ?? 0;
        Progress.Visibility = Show(state.Progress is not null);
        Note.Text = state.Note ?? string.Empty;
        Note.Visibility = Show(state.Note is not null);
        Hijri.Text = state.Hijri ?? string.Empty;
        Hijri.Visibility = Show(state.Hijri is not null);
        Status.Text = status;
        RenderRows(state.Rows);
    }

    private void RenderRows(IReadOnlyList<PanelRow> rows)
    {
        Rows.Children.Clear();
        foreach (var row in rows)
        {
            var brush = (Brush)Application.Current.Resources[row.IsPast && !row.IsNext ? "TextFillColorSecondaryBrush" : "TextFillColorPrimaryBrush"];
            var weight = row.IsNext ? FontWeights.SemiBold : FontWeights.Normal;
            var line = new Grid { ColumnSpacing = 12 };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock { Text = row.Name, Foreground = brush, FontWeight = weight };
            var time = new TextBlock { Text = row.Time, Foreground = brush, FontWeight = weight };
            Grid.SetColumn(time, 1);
            line.Children.Add(name);
            line.Children.Add(time);
            Rows.Children.Add(line);
        }
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Sizes the window to its content and puts it above the tray, at the screen's corner.</summary>
    private void FitAndPlace()
    {
        var scale = NativeMethods.GetDpiForWindow(_hwnd) / 96.0;
        Root.Measure(new Size(Root.Width, double.PositiveInfinity));
        var width = (int)Math.Ceiling(Root.DesiredSize.Width * scale);
        var height = (int)Math.Ceiling(Root.DesiredSize.Height * scale);
        var margin = (int)Math.Round(Margin * scale);
        var work = DisplayArea.Primary.WorkArea;
        // Size the area inside the frame, so the content keeps its padding on every side.
        AppWindow.ResizeClient(new SizeInt32(width, height));
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(work.X + work.Width - size.Width - margin, work.Y + work.Height - size.Height - margin));
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated && AppWindow.IsVisible)
        {
            HidePanel();
        }
    }

    /// <summary>The Home Assistant button was clicked.</summary>
    public event Action? HomeAssistantRequested;

    private void OnHomeAssistant(object sender, RoutedEventArgs e)
    {
        AppWindow.Hide();
        HomeAssistantRequested?.Invoke();
    }

    private void HidePanel()
    {
        AppWindow.Hide();
        _closedAt = DateTimeOffset.Now;
    }

    private void OnQuit(object sender, RoutedEventArgs e) => Application.Current.Exit();
}
