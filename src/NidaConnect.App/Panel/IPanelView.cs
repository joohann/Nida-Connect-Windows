using NidaConnect.Core.Panel;

namespace NidaConnect.App.Panel;

internal interface IPanelView
{
    bool IsOpen { get; }

    /// <summary>True for a moment after the panel closed itself, so the click that closed it does not reopen it.</summary>
    bool JustClosed { get; }

    void Open(PanelState state, PanelFooter footer);

    void Render(PanelState state, PanelFooter footer);

    /// <summary>The sound playing right now with a Stop button, or nothing.</summary>
    void ShowPlaying(string? text);

    /// <summary>Closes the panel when another window has the focus, like the Windows flyouts.</summary>
    void CloseIfInactive();
}
