using H.NotifyIcon;
using NidaConnect.App.Common;
using NidaConnect.App.Label;
using NidaConnect.Core.Labels;
using DrawingColor = System.Drawing.Color;

namespace NidaConnect.App.Tray;

/// <summary>
/// Nida's mosque in the notification area, in the label's colours: the taskbar's own colour, orange, red, or gold
/// at the adhan. A tray icon cannot show text, so the countdown is in its tooltip. A click opens the panel.
/// </summary>
internal sealed class TrayIconView : ILabelView, IDisposable
{
    private readonly TaskbarIcon _icon;
    private System.Drawing.Icon? _image;
    private LabelTone? _tone;
    private string _text = string.Empty;
    private string _status = string.Empty;

    public TrayIconView(string appName, Action onClick)
    {
        var click = new ActionCommand(onClick);
        _icon = new TaskbarIcon
        {
            ToolTipText = appName,
            NoLeftClickDelay = true,
            LeftClickCommand = click,
            RightClickCommand = click,
        };
        SetIcon(LabelTone.Normal);
        _icon.ForceCreate(false);
    }

    public void Render(LabelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Tone != _tone)
        {
            SetIcon(state.Tone);
        }
        if (state.Text != _text)
        {
            _text = state.Text;
            UpdateToolTip();
        }
    }

    public void ShowStatus(string text)
    {
        _status = text;
        UpdateToolTip();
    }

    public void Dispose()
    {
        _icon.Dispose();
        _image?.Dispose();
    }

    private void UpdateToolTip() => _icon.ToolTipText = $"{_text}\n{_status}";

    private void SetIcon(LabelTone tone)
    {
        _tone = tone;
        var previous = _image;
        _image = TrayLogoIcon.Create(Ink(tone), tone == LabelTone.Gold ? Convert(LabelPalette.Gold) : null);
        _icon.UpdateIcon(_image);
        previous?.Dispose();
    }

    private static DrawingColor Ink(LabelTone tone) => tone switch
    {
        LabelTone.PreAdhan1 => Convert(LabelPalette.Orange),
        LabelTone.PreAdhan2 => Convert(LabelPalette.Red),
        LabelTone.Gold => Convert(LabelPalette.GoldInk),
        _ => TaskbarTheme.IsLight() ? DrawingColor.Black : DrawingColor.White,
    };

    private static DrawingColor Convert(Windows.UI.Color c) => DrawingColor.FromArgb(c.A, c.R, c.G, c.B);
}
