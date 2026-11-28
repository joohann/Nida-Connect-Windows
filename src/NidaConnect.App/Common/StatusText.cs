using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.App.Common;

/// <summary>One line about where the times come from, or why they are missing.</summary>
internal sealed class StatusText(PrayerCoordinator state, IPreferencesStore preferences, ILocalizer l)
{
    public string Current() => state.UsesHomeAssistant ? Connection(state.Connection) : Standalone(state.Status);

    public string Connection(ConnectionState connection) => connection switch
    {
        ConnectionState.Connected => l.T("connection.connected"),
        ConnectionState.Connecting => l.T("connection.connecting"),
        ConnectionState.AuthFailed => l.T("connection.authFailed"),
        ConnectionState.NidaNotFound => l.T("connection.nidaNotFound"),
        ConnectionState.Unreachable => l.T("connection.unreachable"),
        _ => l.T("connection.notConfigured"),
    };

    private string Standalone(StandaloneStatus status) => status switch
    {
        StandaloneStatus.Ready => l.T("location.timesFor", preferences.Standalone.ManualPlace?.Name ?? l.T("location.here")),
        StandaloneStatus.LocationDenied => l.T("place.denied"),
        StandaloneStatus.NoLocation => l.T("place.needsPermission"),
        StandaloneStatus.Unavailable => l.T("times.unavailable"),
        _ => l.T("prayer.waiting"),
    };
}
