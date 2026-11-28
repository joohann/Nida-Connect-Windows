using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Documents;
using NidaConnect.App.Interop;
using NidaConnect.Core.Configuration;
using NidaConnect.Core.Labels;
using NidaConnect.Core.Localization;
using Windows.Foundation;
using Windows.Graphics;

namespace NidaConnect.App.Label;

/// <summary>
/// The small borderless window above the taskbar clock that shows the countdown, always on top.
/// It only draws a <see cref="LabelState"/>; what to show is decided in Core.
/// </summary>
public sealed partial class CountdownLabelWindow : Window, ILabelView
{
    /// <summary>Distance from the taskbar and the screen edge, in view pixels.</summary>
    private const double Margin = 8;

    private const double DimmedOpacity = 0.55;

    /// <summary>Extra room in view pixels: so rounding never clips the last digit.</summary>
    private const double Slack = 2;

    private readonly nint _hwnd;
    private readonly TinyWindow _tiny;

    public CountdownLabelWindow(AppConfig config, ILocalizer l)
    {
        InitializeComponent();
        Title = config.AppName;
        Pill.FlowDirection = l.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _tiny = new TinyWindow(_hwnd);
        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
            // Without this Windows keeps a minimum width, and the label would run off the screen edge.
            presenter.PreferredMinimumWidth = 1;
            presenter.PreferredMinimumHeight = 1;
        }

        // Start small in the corner and stay hidden until the first label is drawn, so nothing flashes.
        var work = DisplayArea.Primary.WorkArea;
        AppWindow.MoveAndResize(new RectInt32(work.X + work.Width - 80, work.Y + work.Height - 32, 72, 24));
        Pill.Tapped += (_, _) => Clicked?.Invoke();
        Pill.RightTapped += (_, _) => Clicked?.Invoke();
    }

    /// <summary>The label was clicked; the panel opens.</summary>
    public event Action? Clicked;

    public void Render(LabelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.ShowLabel)
        {
            AppWindow.Hide();
            return;
        }

        Pill.Background = LabelPalette.Background(state.Tone);
        Pill.Opacity = state.Dimmed ? DimmedOpacity : 1;
        var ink = LabelPalette.Foreground(state.Tone);
        Moon.Foreground = ink;
        Moon.Visibility = state.ShowMoon ? Visibility.Visible : Visibility.Collapsed;
        SetText(state.Text, ink, state.HideColons);

        FitAndPlace();
        if (!AppWindow.IsVisible)
        {
            AppWindow.Show(activateWindow: false);
        }
    }

    /// <summary>The label has no room for the status; the panel shows it.</summary>
    public void ShowStatus(string text)
    {
    }

    /// <summary>Colons are drawn transparent while hidden, so the width never changes during the blink.</summary>
    private void SetText(string text, Microsoft.UI.Xaml.Media.Brush ink, bool hideColons)
    {
        Text.Inlines.Clear();
        foreach (var part in text.Split(':'))
        {
            if (Text.Inlines.Count > 0)
            {
                Text.Inlines.Add(new Run { Text = ":", Foreground = hideColons ? LabelPalette.Transparent : ink });
            }
            Text.Inlines.Add(new Run { Text = part, Foreground = ink });
        }
    }

    /// <summary>Sizes the window to the label and puts it just above the taskbar, at the clock's side.</summary>
    private void FitAndPlace()
    {
        var scale = NativeMethods.GetDpiForWindow(_hwnd) / 96.0;
        Pill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (Pill.DesiredSize.Width <= 0 || scale <= 0)
        {
            return; // Not laid out yet; the next second tries again.
        }
        var width = (int)Math.Ceiling((Pill.DesiredSize.Width + Slack) * scale);
        var height = (int)Math.Ceiling((Pill.DesiredSize.Height + Slack) * scale);
        var margin = (int)Math.Round(Margin * scale);

        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.ResizeClient(new SizeInt32(width, height));
        // Place by the size Windows actually gave the window, so it never runs past the edge.
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(work.X + work.Width - size.Width - margin, work.Y + work.Height - size.Height - margin));
    }

}
