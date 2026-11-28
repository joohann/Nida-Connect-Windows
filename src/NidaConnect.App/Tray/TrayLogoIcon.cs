using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NidaConnect.App.Tray;

/// <summary>
/// Draws the tray icon from Nida's mosque, the same silhouette the macOS app shows in the menu bar (cut from the
/// app icon by the macOS app's Icon/MenuBarLogo tool, 64 pixels high): in one colour, or dark on a gold tile at the
/// adhan. Drawn large, so Windows scales it down sharply at every display scale.
/// </summary>
internal static class TrayLogoIcon
{
    private const int Size = 64;

    private static readonly Lazy<Bitmap?> Logo = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "TrayLogo.png");
        return File.Exists(path) ? new Bitmap(path) : null;
    });

    public static Icon Create(Color ink, Color? tile)
    {
        using var bitmap = Draw(ink, tile);
        var handle = bitmap.GetHicon();
        try
        {
            // Clone so the icon owns its own handle and the one from GetHicon can be released.
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static Bitmap Draw(Color ink, Color? tile)
    {
        var bitmap = new Bitmap(Size, Size);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Color.Transparent);
        if (tile is { } background)
        {
            using var path = RoundedSquare(new RectangleF(0, 0, Size, Size), 14);
            using var fill = new SolidBrush(background);
            g.FillPath(fill, path);
        }
        if (Logo.Value is { } logo)
        {
            var inset = tile is null ? 0 : 9;
            var box = Size - 2 * inset;
            var scale = Math.Min((float)box / logo.Width, (float)box / logo.Height);
            var width = logo.Width * scale;
            var height = logo.Height * scale;
            var target = new RectangleF((Size - width) / 2, (Size - height) / 2, width, height);
            g.DrawImage(logo, Rectangle.Round(target), 0, 0, logo.Width, logo.Height, GraphicsUnit.Pixel, Tint(ink));
        }
        return bitmap;
    }

    /// <summary>Paints every pixel in the ink colour while keeping the silhouette's own transparency.</summary>
    private static ImageAttributes Tint(Color ink)
    {
        var matrix = new ColorMatrix(
        [
            [0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
            [0, 0, 0, ink.A / 255f, 0],
            [ink.R / 255f, ink.G / 255f, ink.B / 255f, 0, 1],
        ]);
        var attributes = new ImageAttributes();
        attributes.SetColorMatrix(matrix);
        return attributes;
    }

    private static GraphicsPath RoundedSquare(RectangleF r, float radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint handle);
}
