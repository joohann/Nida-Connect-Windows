using Microsoft.Win32;

namespace NidaConnect.App.Settings;

/// <summary>Opens the app when the user signs in to Windows, through the user's own startup list (HKCU Run).</summary>
internal sealed class StartupRegistration(string appName, string executable)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(appName) is string value && value.Contains(executable, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            key.SetValue(appName, $"\"{executable}\"");
        }
        else
        {
            key.DeleteValue(appName, throwOnMissingValue: false);
        }
    }
}
