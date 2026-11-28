using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using NidaConnect.Core.Labels;
using Windows.UI;

namespace NidaConnect.App.Label;

/// <summary>The label's colours per tone. Gold and its ink are Nida's, as in the app icon.</summary>
internal static class LabelPalette
{
    public static readonly Color Gold = Color.FromArgb(0xFF, 0xF8, 0xCB, 0x5B);
    public static readonly Color GoldInk = Color.FromArgb(0xFF, 0x3A, 0x2A, 0x05);
    public static readonly Color Orange = Color.FromArgb(0xFF, 0xF7, 0x63, 0x0C);
    public static readonly Color Red = Color.FromArgb(0xFF, 0xE8, 0x11, 0x23);

    public static Brush Background(LabelTone tone) => tone == LabelTone.Gold
        ? new SolidColorBrush(Gold)
        : Theme("SolidBackgroundFillColorSecondaryBrush");

    public static Brush Foreground(LabelTone tone) => tone switch
    {
        LabelTone.Gold => new SolidColorBrush(GoldInk),
        LabelTone.PreAdhan1 => new SolidColorBrush(Orange),
        LabelTone.PreAdhan2 => new SolidColorBrush(Red),
        _ => Theme("TextFillColorPrimaryBrush"),
    };

    public static Brush Transparent { get; } = new SolidColorBrush(Colors.Transparent);

    private static Brush Theme(string key) => (Brush)Application.Current.Resources[key];
}
