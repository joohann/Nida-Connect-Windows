using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NidaConnect.App.Tray;

/// <summary>
/// Draws the tray icon: a filled crescent in one colour, or a dark crescent on a gold tile at the adhan.
/// Drawn large, so Windows scales it down sharply at every display scale.
/// </summary>
internal static class MoonIcon
{
    private const int Size = 64;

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

    /// <summary>Saves the moon as a PNG, for places that take a picture file, such as notifications.</summary>
    public static void SavePng(string path, Color ink, Color? tile)
    {
        using var bitmap = Draw(ink, tile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static Bitmap Draw(Color ink, Color? tile)
    {
        var bitmap = new Bitmap(Size, Size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            if (tile is { } background)
            {
                using var path = RoundedSquare(new RectangleF(0, 0, Size, Size), 14);
                using var fill = new SolidBrush(background);
                g.FillPath(fill, path);
            }
            DrawCrescent(g, ink, tile is null ? 4 : 12);
        }
        return bitmap;
    }

    /// <summary>A disc with a smaller disc cut away towards the upper right.</summary>
    private static void DrawCrescent(Graphics g, Color ink, float inset)
    {
        var outer = new RectangleF(inset, inset, Size - 2 * inset, Size - 2 * inset);
        var cut = outer;
        cut.Offset(outer.Width * 0.30f, -outer.Height * 0.12f);
        cut.Inflate(-outer.Width * 0.04f, -outer.Height * 0.04f);

        using var region = new Region(Ellipse(outer));
        region.Exclude(Ellipse(cut));
        using var brush = new SolidBrush(ink);
        g.FillRegion(brush, region);
    }

    private static GraphicsPath Ellipse(RectangleF bounds)
    {
        var path = new GraphicsPath();
        path.AddEllipse(bounds);
        return path;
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
