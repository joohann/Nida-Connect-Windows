using Microsoft.UI.Xaml;

namespace NidaConnect.App.Common;

/// <summary>Gives a window the Nida app icon in its title bar and the taskbar.</summary>
internal static class WindowIcon
{
    public static string IconFile => Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");

    public static string Picture => Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon-256.png");

    public static void Apply(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (File.Exists(IconFile))
        {
            window.AppWindow.SetIcon(IconFile);
        }
    }
}
