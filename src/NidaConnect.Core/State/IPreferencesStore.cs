using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Core.State;

/// <summary>Persists settings and the last known prayer day, for offline starts. Setters save at once.</summary>
public interface IPreferencesStore
{
    AppSettings Settings { get; set; }

    StandaloneSettings Standalone { get; set; }

    /// <summary>The last prayer day fetched without Home Assistant.</summary>
    PrayerDay? LastStandaloneDay { get; set; }

    /// <summary>The Home Assistant address chosen at sign-in.</summary>
    string? ServerAddress { get; set; }

    /// <summary>Home Assistant's internal, external and Nabu Casa addresses, as last reported.</summary>
    HaEndpoints? Endpoints { get; set; }

    /// <summary>The last complete prayer day from Nida, for offline starts.</summary>
    PrayerDay? LastNidaDay { get; set; }

    PreAdhanSettings? LastNidaPreAdhan { get; set; }

    /// <summary>True once the first-start setup was finished or closed.</summary>
    bool SetupDone { get; set; }
}
