using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;

namespace NidaConnect.App.Curtain;

/// <summary>A dark curtain over one screen, above everything but the taskbar. The main screen shows the prayer.</summary>
public sealed partial class CurtainWindow : Window
{
    private const int FoldCount = 8;

    public CurtainWindow(RectInt32 area, bool showsMessage)
    {
        InitializeComponent();
        Message.Visibility = showsMessage ? Visibility.Visible : Visibility.Collapsed;
        AddFolds();
        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
        }
        AppWindow.MoveAndResize(area);
    }

    public void SetTexts(string prayer, string time, string heading, string hint, string opensAt)
    {
        PrayerName.Text = prayer;
        PrayerTime.Text = time;
        Heading.Text = heading;
        Hint.Text = hint;
        OpensAt.Text = opensAt;
    }

    /// <summary>0 to 1: how long the open shortcut has been held.</summary>
    public void SetHold(double progress) => Hold.Value = progress;

    /// <summary>Shows the curtain and lets the prayer fade in, as the text does on the Mac.</summary>
    public void ShowCurtain(bool takeFocus)
    {
        if (takeFocus)
        {
            Activate();
        }
        else
        {
            AppWindow.Show(activateWindow: false);
        }
        var fade = new DoubleAnimation { From = 0, To = 1, Duration = TimeSpan.FromSeconds(1.2), BeginTime = TimeSpan.FromSeconds(0.4) };
        Storyboard.SetTarget(fade, Message);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var story = new Storyboard();
        story.Children.Add(fade);
        story.Begin();
    }

    /// <summary>Vertical bands a little lighter in the middle, for a cloth look.</summary>
    private void AddFolds()
    {
        for (var i = 0; i < FoldCount; i++)
        {
            Folds.ColumnDefinitions.Add(new Microsoft.UI.Xaml.Controls.ColumnDefinition());
            var band = new Microsoft.UI.Xaml.Shapes.Rectangle
            {
                Fill = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0, 0.5),
                    EndPoint = new Windows.Foundation.Point(1, 0.5),
                    GradientStops =
                    {
                        new GradientStop { Color = Windows.UI.Color.FromArgb(0, 255, 255, 255), Offset = 0 },
                        new GradientStop { Color = Windows.UI.Color.FromArgb(9, 255, 255, 255), Offset = 0.5 },
                        new GradientStop { Color = Windows.UI.Color.FromArgb(0, 255, 255, 255), Offset = 1 },
                    },
                },
            };
            Microsoft.UI.Xaml.Controls.Grid.SetColumn(band, i);
            Folds.Children.Add(band);
        }
    }
}
