using Microsoft.Win32;

namespace NidaConnect.App.Tray;

/// <summary>Whether the taskbar is light or dark, so the moon in the tray stays visible.</summary>
internal static class TaskbarTheme
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
    }
}
