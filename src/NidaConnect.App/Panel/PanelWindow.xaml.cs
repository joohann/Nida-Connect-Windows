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
        ToolTipService.SetToolTip(RefreshButton, l.T("action.refresh"));
        ToolTipService.SetToolTip(SettingsButton, l.T("action.settings"));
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

    void IPanelView.Open(PanelState state, PanelFooter footer)
    {
        Render(state, footer);
        FitAndPlace();
        Activate();
        // Once laid out in the window, the text has its real height: fit again so no empty band stays below.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FitAndPlace);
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

    void IPanelView.Render(PanelState state, PanelFooter footer) => Render(state, footer);

    private void Render(PanelState state, PanelFooter footer)
    {
        ArgumentNullException.ThrowIfNull(state);
        Heading.Text = state.Title;
        Hijri.Text = state.Hijri ?? string.Empty;
        Hijri.Visibility = Show(state.Hijri is not null);
        Countdown.Text = state.Countdown;
        Countdown.Visibility = Show(state.Countdown.Length > 0);
        Note.Text = state.Note ?? string.Empty;
        Note.Visibility = Show(state.Note is not null);
        var done = Math.Clamp(state.Progress ?? 0, 0, 1);
        ProgressDone.Width = new GridLength(done, GridUnitType.Star);
        ProgressLeft.Width = new GridLength(1 - done, GridUnitType.Star);
        Progress.Visibility = Show(state.Progress is not null);
        RenderRows(state.Rows);

        StateIcon.Glyph = footer.Healthy ? "\uE930" : "\uE7BA";
        StateIcon.Foreground = (Brush)Application.Current.Resources[footer.Healthy ? "SystemFillColorSuccessBrush" : "SystemFillColorCautionBrush"];
        Status.Text = footer.Status;
        RoutePanel.Visibility = Show(footer.Route is not null);
        Route.Text = footer.Route ?? string.Empty;
        RouteIcon.Glyph = footer.RouteGlyph ?? string.Empty;
    }

    private void RenderRows(IReadOnlyList<PanelRow> rows)
    {
        Rows.Children.Clear();
        foreach (var row in rows)
        {
            var brush = (Brush)Application.Current.Resources[row.IsPast && !row.IsNext ? "TextFillColorSecondaryBrush" : "TextFillColorPrimaryBrush"];
            var weight = row.IsNext ? FontWeights.SemiBold : FontWeights.Normal;
            var line = new Grid { ColumnSpacing = 12, Padding = new Thickness(0, 5, 0, 5) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock { Text = row.Name, Foreground = brush, FontWeight = weight, FontSize = 16 };
            var time = new TextBlock { Text = row.Time, Foreground = brush, FontWeight = weight, FontSize = 16 };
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
        // Measure the panel itself, not the window it sits in, so there is no empty band at the bottom.
        Root.Measure(new Size(Root.Width, double.PositiveInfinity));
        var width = (int)Math.Ceiling(Root.Width * scale);
        // After layout the panel's own height (it sits at the top of the window); before that, its measured height.
        var contentHeight = Root.ActualHeight > 0 ? Root.ActualHeight : Root.DesiredSize.Height;
        var height = (int)Math.Ceiling(contentHeight * scale);
        var margin = (int)Math.Round(Margin * scale);
        var work = DisplayArea.Primary.WorkArea;
        // Windows keeps an invisible frame on the sides of this borderless window but not above or below it:
        // size the width by the client area and the height by the outer size, so no empty band stays below.
        AppWindow.ResizeClient(new SizeInt32(width, height));
        var frame = AppWindow.Size.Width - AppWindow.ClientSize.Width;
        AppWindow.Resize(new SizeInt32(width + frame, height + 2));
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

    /// <summary>The Settings button was clicked.</summary>
    public event Action? SettingsRequested;

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        HidePanel();
        SettingsRequested?.Invoke();
    }

    private void HidePanel()
    {
        AppWindow.Hide();
        _closedAt = DateTimeOffset.Now;
    }

    /// <summary>The refresh button was clicked.</summary>
    public event Action? RefreshRequested;

    private void OnRefresh(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();
}
