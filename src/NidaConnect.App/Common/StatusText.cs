using NidaConnect.Core.Localization;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.App.Common;

/// <summary>One line about where the times come from, or why they are missing.</summary>
internal sealed class StatusText(PrayerCoordinator state, IPreferencesStore preferences, ILocalizer l)
{
    public string Current() => state.Status switch
    {
        StandaloneStatus.Ready => l.T("location.timesFor", preferences.Standalone.ManualPlace?.Name ?? l.T("location.here")),
        StandaloneStatus.LocationDenied => l.T("place.denied"),
        StandaloneStatus.NoLocation => l.T("place.needsPermission"),
        StandaloneStatus.Unavailable => l.T("times.unavailable"),
        _ => l.T("prayer.waiting"),
    };
}
