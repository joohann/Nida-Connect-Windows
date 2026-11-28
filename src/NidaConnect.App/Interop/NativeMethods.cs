using System.Runtime.InteropServices;

namespace NidaConnect.App.Interop;

/// <summary>The few Win32 calls WinUI does not offer.</summary>
internal static class NativeMethods
{
    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(nint hwnd);
}
