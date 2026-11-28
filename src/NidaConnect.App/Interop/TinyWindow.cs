using System.Runtime.InteropServices;

namespace NidaConnect.App.Interop;

/// <summary>
/// Lets a window be smaller than Windows normally allows. Windows answers WM_GETMINMAXINFO with a minimum
/// size of about a title bar, which would make the label far wider and taller than its text.
/// </summary>
internal sealed class TinyWindow
{
    // Kept in a field so the garbage collector never frees the callback Windows holds on to.
    private readonly NativeMethods.SubclassProc _callback;

    public TinyWindow(nint hwnd)
    {
        _callback = OnMessage;
        NativeMethods.SetWindowSubclass(hwnd, _callback, 1, 0);
    }

    private nint OnMessage(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        var result = NativeMethods.DefSubclassProc(hwnd, message, wParam, lParam);
        if (message == NativeMethods.WmGetMinMaxInfo && lParam != 0)
        {
            var info = Marshal.PtrToStructure<NativeMethods.MinMaxInfo>(lParam);
            info.MinTrackSize = new NativeMethods.Point { X = 1, Y = 1 };
            Marshal.StructureToPtr(info, lParam, false);
        }
        return result;
    }
}
