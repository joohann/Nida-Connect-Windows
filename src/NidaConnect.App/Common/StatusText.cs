using NidaConnect.App.Panel;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.App.Common;

/// <summary>One line about where the times come from, or why they are missing.</summary>
internal sealed class StatusText(PrayerCoordinator state, IPreferencesStore preferences, ILocalizer l)
{
    public string Current() => !state.UsesHomeAssistant ? Standalone(state.Status)
        : state.Away is { } away && state.Connection == ConnectionState.Connected
            ? l.T("location.timesFor", l.T("location.away", l.T("location.here"), (int)Math.Round(away.DistanceKm)))
            : Connection(state.Connection);

    /// <summary>The panel's bottom line: the state with a check or a warning, and the route Home Assistant is reached on.</summary>
    public PanelFooter Footer()
    {
        var healthy = state.UsesHomeAssistant ? state.Connection == ConnectionState.Connected : state.Status == StandaloneStatus.Ready;
        var (route, glyph) = state.Route switch
        {
            RouteKind.NabuCasa => (l.T("route.nabuCasa"), "\uE753"),
            RouteKind.External => (l.T("route.external"), "\uE774"),
            RouteKind.Home => (l.T("route.home"), "\uE80F"),
            _ => ((string?)null, (string?)null),
        };
        return new PanelFooter(Current(), healthy, route, glyph);
    }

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
